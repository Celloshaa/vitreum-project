#!/usr/bin/env python3
"""Synthetic launcher/guard fixtures only; never runs product code or a provider."""
import contextlib
import importlib.util
import io
import json
from pathlib import Path
import subprocess
import tempfile
from unittest import mock


def load(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


repo = Path(__file__).resolve().parents[2]
launcher = load('local_loop', repo / 'ops/development/local-loop.py')
guard = load('vitreum_guard', repo / '.claude/hooks/guard-vitreum-bash.py')
lifecycle = load('loop_lifecycle', Path('/var/lib/developer/.claude/hooks/local-loop-hooks.py'))
project = 'backend/tests/Vitreum.AI.Tests/Vitreum.AI.Tests.csproj'
test_class = 'Vitreum.AI.Tests.AiChatRoutingTests'
command = ['python3', 'ops/development/local-loop.py', 'test', '--project', project,
           '--class', test_class]
passed = 0


def check(condition):
    global passed
    assert condition
    passed += 1


def permitted(tokens):
    output = io.StringIO()
    with contextlib.redirect_stdout(output):
        try:
            guard.guard_local_iteration(tokens, str(repo))
        except SystemExit:
            return False
    return True


check(permitted(command))
check(permitted(command + ['--restore']))
check(permitted(command + ['--method', 'OneTest']))
check(permitted(command + ['--method', 'OneTest', '--restore']))
check(not permitted(command + ['--method', '*']))
check(not permitted(command + ['--method', 'Other.Class.Test']))
check(not permitted(command[:-2]))
check(not permitted(command[:-1] + ['*']))
check(not permitted(command[:4] + ['../outside.csproj'] + command[5:]))
check(not permitted(command + ['--env-file', '/private/provider.env']))
check(not permitted(['python3', command[1], '_test', *command[3:]]))
check(not permitted(['dotnet', 'test', project]))
check(launcher.focused_test_project(project) == repo / project)
try:
    launcher.focused_test_project('../../outside.csproj')
except ValueError:
    check(True)
else:
    check(False)

with tempfile.TemporaryDirectory() as temporary:
    state = Path(temporary)
    for code in (0, 2):
        with mock.patch.object(launcher, 'STATE', state), \
             mock.patch.object(launcher, 'internal_boundary') as boundary, \
             mock.patch.object(launcher, 'peak', return_value=123), \
             mock.patch.object(launcher, 'memory_observation', return_value={'synthetic': 'native-memory-snapshot'}), \
             mock.patch.object(launcher.subprocess, 'run',
                               return_value=subprocess.CompletedProcess([], code)) as run, \
             mock.patch.dict(launcher.os.environ, {'AI__ApiKey': 'synthetic-not-a-credential'}), \
             contextlib.redirect_stdout(io.StringIO()):
            try:
                launcher.focused_test(repo / project, test_class, restore=(code == 0), test_method='OneTest')
            except SystemExit as error:
                check(error.code == code and code != 0)
            boundary.assert_called_once_with(launcher.TEST_UNIT)
            calls = run.call_args_list
            test_call = calls[-1]
            args = test_call.args[0]
            check(args[1:4] == ['test', '--project', str(repo / project)])
            check(args[args.index('--filter-class') + 1] == test_class)
            check(args[args.index('--filter-method') + 1] == test_class + '.OneTest')
            check('--no-restore' in args and '--no-launch-profile' in args)
            check('AI__ApiKey' not in test_call.kwargs['env'])
            check(test_call.kwargs['env']['DOTNET_GCConserveMemory'] == '9')
            check(str(state / 'artifacts') in args)
            check('-p:BuildProjectReferences=false' not in args and '--no-build' not in args)
            if code == 0:
                check(len(calls) == 2 and '--locked-mode' in calls[0].args[0])
            receipt = json.loads((state / 'test-observation.json').read_text())
            check(receipt['status'] == ('PASS' if code == 0 else 'FAIL'))
            check(receipt['exitCode'] == code)
            check(receipt['sliceMemoryBefore'] == receipt['sliceMemoryAfter'] == {'synthetic': 'native-memory-snapshot'})
            check(receipt['childProcessUsage'] is not None)
with mock.patch.object(launcher.subprocess, 'run') as run:
    launcher.root(['true'], capture_output=False)
    check(run.call_args.kwargs['capture_output'] is False)

with mock.patch.object(launcher, 'pg_environment', return_value={'PGPASSWORD': 'synthetic-only'}), \
     mock.patch.object(launcher, 'pg_command') as pg:
    env = {}
    try:
        with launcher.test_database(repo / 'backend/tests/Vitreum.Social.Tests/Vitreum.Social.Tests.csproj', env):
            check('Port=55433;' in env['ConnectionStrings__Default'])
            check(env['ZERNIO_PUBLIC_BASE'] == 'https://localhost')
            check('Database=vitreum_test_' in env['ConnectionStrings__Default'])
            raise RuntimeError('synthetic failed test')
    except RuntimeError:
        pass
    check(pg.call_args_list[0].args[0] == 'createdb')
    check(pg.call_args_list[-1].args[:3] == ('dropdb', '--if-exists', '--force'))
    check(pg.call_args_list[0].args[1] == pg.call_args_list[-1].args[3])
with tempfile.TemporaryDirectory() as temporary:
    state = Path(temporary)
    with mock.patch.object(lifecycle, 'STATE', state), \
         mock.patch.object(lifecycle, 'OWNER', state / 'hook-owner.json'), \
         mock.patch.object(lifecycle, 'query_state', return_value=('active', {})), \
         mock.patch.object(lifecycle, 'read_observation', return_value={'status': 'PASS'}), \
         mock.patch.object(lifecycle, 'run_launcher',
                           return_value=subprocess.CompletedProcess([], 0)) as run, \
         contextlib.redirect_stdout(io.StringIO()):
        lifecycle.save_owner('writer', 'codex', False)
        lifecycle.session_start({'session_id': 'review'}, 'claude')
        check(lifecycle.read_owner()['session_id'] == 'writer')
        lifecycle.session_end({'session_id': 'review'}, 'claude')
        check(not run.called)
        lifecycle.post_tool_use({'session_id': 'resumed-writer', 'tool_input': {
            'file_path': str(repo / 'backend/src/Vitreum.Admin/ConversationCore.cs')}}, 'codex')
        check(lifecycle.read_owner()['session_id'] == 'resumed-writer')
        lifecycle.session_end({'session_id': 'resumed-writer'}, 'codex')
        check(run.call_args.args[0] == ['stop'] and not lifecycle.OWNER.exists())
print(f'PASS: {passed} synthetic launcher/guard/lifecycle checks; no product/provider execution')
