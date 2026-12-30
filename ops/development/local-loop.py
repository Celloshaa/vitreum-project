#!/usr/bin/env python3
"""Bounded working-tree observation, never canonical verification. See LOCAL-LOOP.md."""
import argparse
import base64
import contextlib
import hashlib
import http.cookiejar
import json
import os
from pathlib import Path
import queue
import re
import resource
import secrets
import shlex
import shutil
import signal
import socket
import subprocess
import sys
import tarfile
import tempfile
import threading
import time
import urllib.request
import uuid

REPO = Path(__file__).resolve().parents[2]
STATE = Path('/var/lib/developer/runtime/vitreum-local-loop')
DOTNET = Path('/var/lib/developer/.dotnet/dotnet')
NODE = Path('/var/lib/developer/.local/bin/node').resolve()
HOST = REPO / 'backend/src/Vitreum.Host/Vitreum.Host.csproj'
UNIT = 'vitreum-local-loop'
PREPARE_UNIT = 'vitreum-local-prepare'
TEST_UNIT = 'vitreum-local-test'
LOCAL_SLICE = 'vitreum-local.slice'
CGROUP_BASE = Path('/sys/fs/cgroup/vitreum.slice') / LOCAL_SLICE
START_TIMEOUT = 600  # Cold C# analyzers exceeded 180s at the measured one-CPU cap.
NPM_VERSION = '12.2.3'
NPM_INTEGRITY = 'ovmNRRe76Jvcp1E6iOePQ6H9Zr4XMOrqgfaeGNhtRvP3XSl2Lo/a9C1N5/jRlLLrsqCem/omgGdZHpZ5a6yn1Q=='
SCRATCH = ('postgres-data', 'socket', 'pg-password', 'fixture.json', 'browser-cookie.json')
SSH = ['ssh', '-F', '/dev/null', '-i', '/var/lib/developer/instance/root-ssh/id_ed25519',
       '-o', 'UserKnownHostsFile=/var/lib/developer/instance/root-ssh/known_hosts',
       '-o', 'BatchMode=yes', '-o', 'ConnectTimeout=5', 'root@127.0.0.1']


def save(name, value):
    STATE.mkdir(mode=0o700, parents=True, exist_ok=True)
    path = STATE / name
    path.write_text(json.dumps(value, indent=2) + '\n')
    path.chmod(0o600)


def parse_env_file(path):
    """Read a private KEY=VALUE file, including names systemd rejects (such as dotted keys)."""
    parsed = {}
    for line in path.read_text(encoding='utf-8').splitlines():
        line = line.strip()
        if not line or line.startswith(('#', ';')) or '=' not in line:
            continue
        key, value = line.split('=', 1)
        key = key.strip()
        value = value.strip()
        if len(value) >= 2 and value[0] == value[-1] and value[0] in ('"', "'"):
            value = value[1:-1]
        if key:
            parsed[key] = value
    return parsed


def environment(configured=False, extra=None):
    """Backend may consume a native EnvironmentFile; isolation settings win."""
    for folder in ('home', 'tmp', 'logs'):
        (STATE / folder).mkdir(mode=0o700, parents=True, exist_ok=True)
    env = dict(os.environ) if configured else {}
    if extra:
        env.update(extra)
    env.update({'HOME': str(STATE / 'home'), 'TMPDIR': str(STATE / 'tmp'),
            'PATH': f'{NODE.parent}:{DOTNET.parent}:/usr/bin:/bin',
            'LANG': 'C.UTF-8', 'DOTNET_ROOT': str(DOTNET.parent),
            'DOTNET_CLI_HOME': str(STATE / 'home'), 'NUGET_PACKAGES': str(STATE / 'nuget'),
            'DOTNET_CLI_TELEMETRY_OPTOUT': '1', 'DOTNET_SKIP_FIRST_TIME_EXPERIENCE': '1',
            'DOTNET_PROCESSOR_COUNT': '1', 'NODE_OPTIONS': '--max-old-space-size=256',
            'DOTNET_GCConserveMemory': '9',
            'npm_config_cache': str(STATE / 'npm-cache'), 'npm_config_userconfig': '/dev/null',
            'npm_config_registry': 'https://registry.npmjs.org/',
            'npm_config_fetch_retries': '0', 'npm_config_fetch_timeout': '30000',
            'CI': 'true', 'NO_COLOR': '1'})
    return env


def root(args, timeout=30, check=True, capture_output=True):
    return subprocess.run(SSH + [shlex.join(args)], check=check, timeout=timeout,
                          capture_output=capture_output, text=True)


def peak(name=UNIT):
    path = CGROUP_BASE / f'{name}.service/memory.peak'
    return int(path.read_text()) if path.exists() else None


def memory_observation():
    return {name: (CGROUP_BASE / name).read_text().strip() for name in
            ('memory.current', 'memory.peak', 'memory.events', 'memory.pressure')}


def unit_args(name):
    return ['systemd-run', '--collect', f'--unit={name}', '--uid=developer', '--gid=developer',
            f'--slice={LOCAL_SLICE}',
            '--property=CPUQuota=100%', '--property=MemoryHigh=1G',
            '--property=MemoryMax=1280M', '--property=MemorySwapMax=0',
            '--property=TasksMax=256', '--property=TimeoutStopSec=10s',
            '--property=KillMode=mixed', '--property=UMask=0077',
            f'--property=WorkingDirectory={REPO}']


def internal_boundary(name):
    """Private operations only inside the fixed, resource-limited system unit."""
    group = Path('/proc/self/cgroup').read_text()
    if f'/{name}.service' not in group:
        raise RuntimeError('Internal mode requires the managed local-loop unit')
    cg = CGROUP_BASE / f'{name}.service'
    if int((cg / 'memory.max').read_text()) != 1280 * 1024 * 1024:
        raise RuntimeError('Required memory bound absent')
    quota, period = map(int, (cg / 'cpu.max').read_text().split())
    if quota > period:
        raise RuntimeError('Required CPU bound absent')
    os.umask(0o077)


def lock_digest():
    digest = hashlib.sha256((REPO / 'frontend/package-lock.json').read_bytes())
    for path in sorted((REPO / 'backend').rglob('packages.lock.json')):
        digest.update(path.read_bytes())
    return digest.hexdigest()


def require_idle():
    for name in (UNIT, PREPARE_UNIT, TEST_UNIT):
        result = root(['systemctl', 'show', f'{name}.service', '-p', 'ActiveState', '--value'])
        if result.stdout.strip() not in ('inactive', 'failed'):
            raise RuntimeError('A local-loop unit already owns the state; leave it untouched')


def setup():
    internal_boundary(PREPARE_UNIT)
    started = time.monotonic()
    env = environment()
    if not DOTNET.is_file() or not NODE.is_file():
        raise RuntimeError('Installed .NET 10 SDK and Node 26 are required')
    npm = STATE / 'npm/package/bin/npm-cli.js'
    if not npm.exists():
        # Official npm/cli distribution, pinned version and SHA-512; no global installation.
        with urllib.request.urlopen(f'https://registry.npmjs.org/npm/-/npm-{NPM_VERSION}.tgz', timeout=30) as response:
            data = response.read(32 * 1024 * 1024 + 1)
        if base64.b64encode(hashlib.sha512(data).digest()).decode() != NPM_INTEGRITY:
            raise RuntimeError('npm distribution integrity mismatch')
        with tempfile.TemporaryFile() as archive:
            archive.write(data)
            archive.seek(0)
            with tarfile.open(fileobj=archive, mode='r:gz') as package:
                # Python 3.11 here predates extraction filters. Only ordinary package files.
                for member in package.getmembers():
                    if (Path(member.name).is_absolute() or '..' in Path(member.name).parts
                            or not (member.isfile() or member.isdir())):
                        raise RuntimeError('Unexpected npm archive member')
                package.extractall(STATE / 'npm')
    pgroot = STATE / 'postgres-root'
    if not pgroot.exists():
        source = Path('/var/lib/developer/runtime/vitreum-development/current/postgres/root').resolve()
        shutil.copytree(source, pgroot, symlinks=True)
    # One bounded dependency materialization. Failure is final for this attempt.
    with (STATE / 'logs/prepare.log').open('w') as log:
        subprocess.run([str(NODE), str(npm), 'ci', '--no-audit', '--no-fund'],
                       cwd=REPO / 'frontend', env=env, stdout=log, stderr=log,
                       check=True, timeout=300)
        subprocess.run([str(DOTNET), 'restore', str(HOST), '--locked-mode',
                        '-p:UseArtifactsOutput=true', f'-p:ArtifactsPath={STATE / "artifacts"}'],
                       cwd=REPO, env=env, stdout=log, stderr=log, check=True, timeout=240)
    save('prepared.json', {'status': 'PASS', 'seconds': time.monotonic() - started,
                           'npm': NPM_VERSION, 'lockDigest': lock_digest(),
                           'peakBytes': peak(PREPARE_UNIT)})


def pg_environment(env):
    pgroot = STATE / 'postgres-root'
    return dict(env, LD_LIBRARY_PATH=f'{pgroot}/usr/lib/x86_64-linux-gnu:{pgroot}/lib/x86_64-linux-gnu',
                PGPASSWORD=(STATE / 'pg-password').read_text(), PGUSER='loop',
                PGHOST='127.0.0.1', PGPORT='55433', PGDATABASE='vitreum_loop')


def pg_command(name, *args, env, input=None):
    command = [str(STATE / 'postgres-root/usr/lib/postgresql/15/bin' / name), *args]
    return subprocess.run(command, env=env, input=input, capture_output=True,
                          text=True, timeout=40, check=True)


def seed(env):
    # Same v1 password encoding as VitreumPasswordHasher; synthetic, scratch-only identity.
    password = secrets.token_urlsafe(24)
    salt = secrets.token_bytes(16)
    digest = hashlib.pbkdf2_hmac('sha256', password.encode(), salt, 210000, 32)
    encoded = '$'.join(('v1', '210000', base64.b64encode(salt).decode(),
                        base64.b64encode(digest).decode()))
    user, tenant = str(uuid.uuid4()), str(uuid.uuid4())
    pg_command('psql', '-X', '-v', 'ON_ERROR_STOP=1', env=env, input=
               'INSERT INTO "VitreumUsers" ("Id","TenantId","Username","PasswordHash") '
               f"VALUES ('{user}','{tenant}','local-loop','{encoded}');")
    save('fixture.json', {'username': 'local-loop', 'password': password})


def authenticate():
    """Cookie jar stays private; output contains only assertions, never credentials."""
    credentials = json.loads((STATE / 'fixture.json').read_text())
    cookies = http.cookiejar.CookieJar()
    opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cookies),
                                       urllib.request.ProxyHandler({}))
    request = urllib.request.Request('http://127.0.0.1:5173/api/auth/session',
                                    data=json.dumps(credentials).encode(),
                                    headers={'Content-Type': 'application/json'})
    with opener.open(request, timeout=10) as response:
        result = json.load(response)
        header = response.headers.get('Set-Cookie', '')
    with opener.open('http://127.0.0.1:5173/api/auth/session', timeout=10) as response:
        authenticated = json.load(response)
    if not result.get('authenticated') or not authenticated.get('authenticated'):
        raise RuntimeError('Synthetic login/session observation failed')
    if ('httponly' not in header.lower() or 'samesite=lax' not in header.lower()
            or 'secure' in header.lower()):
        raise RuntimeError('Unexpected local session cookie contract')
    save('browser-cookie.json', [{'name': c.name, 'value': c.value, 'url': 'http://127.0.0.1:5173',
                                  'httpOnly': True, 'sameSite': 'Lax'} for c in cookies])
    return {'session': 'PASS', 'httpOnly': 'httponly' in header.lower(),
            'sameSiteLax': 'samesite=lax' in header.lower(),
            'localHttpSecureAbsent': 'secure' not in header.lower()}


def serve(env_file=None):
    internal_boundary(UNIT)
    started = time.monotonic()
    if not (STATE / 'prepared.json').exists():
        raise RuntimeError('Run prepare first; no implicit install/restore during observation')
    if json.loads((STATE / 'prepared.json').read_text())['lockDigest'] != lock_digest():
        raise RuntimeError('Dependency locks changed; prepare explicitly before starting')
    for port in (5173, 5056, 55433):
        with socket.socket() as check:
            # Match native listener restart semantics; TIME_WAIT is not an active owner.
            check.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
            check.bind(('127.0.0.1', port))
    env = environment()
    events = queue.Queue()
    children = []
    backend_diagnostics = []
    diagnostic_pattern = re.compile(r'\berror (?:CS|CA|MSB|NU|NETSDK|VSTHRD|IDE)\d+\b|:\s*error\s')
    def interrupted(*_):
        events.put(('stop', None))
    signal.signal(signal.SIGTERM, interrupted)
    signal.signal(signal.SIGINT, interrupted)
    def launch(name, command, child_env, cwd, ready):
        child = subprocess.Popen(command, env=child_env, cwd=cwd, stdout=subprocess.PIPE,
                                 stderr=subprocess.STDOUT, text=True, start_new_session=True)
        children.append(child)
        def read():
            seen_ready = False
            failed = False
            with (STATE / f'logs/{name}.log').open('w') as log:
                for line in child.stdout:
                    log.write(line)
                    log.flush()
                    if ready in line:
                        seen_ready = True
                        events.put(('ready', name))
                    if name == 'backend' and not seen_ready:
                        plain = re.sub(r'\x1b\[[0-9;]*m', '', line)
                        plain = plain.replace(str(REPO) + '/', '')
                        plain = re.sub(r'\s+\[[^\]]+\.(?:csproj|fsproj|sln)\]\s*$', '', plain.strip())
                        plain = ''.join(ch for ch in plain if ch.isprintable())[:420]
                        if (plain and len(backend_diagnostics) < 8
                                and (diagnostic_pattern.search(plain)
                                     or 'Failed to create CoreCLR' in plain)
                                and plain not in backend_diagnostics):
                            backend_diagnostics.append(plain)
                        if not failed and ('Failed to create CoreCLR' in line
                                or 'Build FAILED.' in line
                                or 'Fix the error to continue or press Ctrl+C to exit.' in line
                                or ('dotnet watch' in line and '] Exited' in line)):
                            failed = True
                            events.put(('failure', name))
            events.put(('exit', (name, child.wait())))
        threading.Thread(target=read, daemon=True).start()
    def wait_ready(name):
        deadline = started + START_TIMEOUT
        while True:
            kind, value = events.get(timeout=max(0.01, deadline - time.monotonic()))
            if kind == 'ready' and value == name:
                return
            if kind in ('exit', 'stop', 'failure'):
                raise RuntimeError(f'Startup interrupted: {kind} {value}')
    pg_started = False
    receipt = {'status': 'FAIL', 'claim': 'observed from working-tree source'}
    try:
        pgdata = STATE / 'postgres-data'
        if pgdata.exists():
            raise RuntimeError('Stale scratch DB exists; stop/clean before a new attempt')
        (STATE / 'pg-password').write_text(secrets.token_urlsafe(24))
        (STATE / 'socket').mkdir(mode=0o700, exist_ok=True)
        pg_env = pg_environment(env)
        pg_command('initdb', '-D', str(pgdata), '-L', str(STATE / 'postgres-root/usr/share/postgresql/15'),
                   '-U', 'loop', '--auth=scram-sha-256', f'--pwfile={STATE / "pg-password"}',
                   '--encoding=UTF8', '--locale=C', env=pg_env)
        pg_command('pg_ctl', '-D', str(pgdata), '-l', str(STATE / 'logs/postgres.log'), '-w', '-t', '30',
                   '-o', f'-h 127.0.0.1 -p 55433 -k {STATE / "socket"} '
                   '-c shared_buffers=32MB -c max_connections=16 -c work_mem=2MB '
                   '-c maintenance_work_mem=32MB', 'start', env=pg_env)
        pg_started = True
        pg_command('createdb', 'vitreum_loop', env=pg_env)
        backend_overrides = parse_env_file(env_file) if env_file is not None else None
        backend_env = dict(environment(configured=True, extra=backend_overrides),
                           ASPNETCORE_URLS='http://127.0.0.1:5056',
                           ASPNETCORE_CONTENTROOT=str(STATE / 'home'),
                           ASPNETCORE_ENVIRONMENT='Development', DOTNET_ENVIRONMENT='Development',
                           DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER='1',
                           DOTNET_WATCH_RESTART_ON_RUDE_EDIT='1',
                           DOTNET_WATCH_SUPPRESS_BROWSER_REFRESH='1',
                           ConnectionStrings__Default='Host=127.0.0.1;Port=55433;Database=vitreum_loop;'
                           f'Username=loop;Password={pg_env["PGPASSWORD"]};Maximum Pool Size=8')
        backend_env.setdefault('ZERNIO_PUBLIC_BASE', 'https://localhost')
        launch('backend', [str(DOTNET), 'watch', '--project', str(HOST), '--non-interactive', '--no-hot-reload',
                           '--no-restore', '--no-launch-profile',
                           '--disable-build-servers',
                           '--artifacts-path', str(STATE / 'artifacts')],
               backend_env, REPO, 'Application started.')
        wait_ready('backend')
        with urllib.request.urlopen('http://127.0.0.1:5056/health/ready', timeout=5) as response:
            if response.status != 200:
                raise RuntimeError('Backend readiness failed')
        seed(pg_env)
        launch('frontend', [str(NODE), str(REPO / 'frontend/node_modules/vite/bin/vite.js'),
                            '--host', '127.0.0.1', '--port', '5173', '--strictPort', '--clearScreen', 'false'],
               dict(env, VITREUM_LOCAL_LOOP='1', VITE_API_BASE_URL='/'), REPO / 'frontend', 'Local:')
        wait_ready('frontend')
        receipt.update(status='PASS', coldSeconds=time.monotonic() - started, auth=authenticate(),
                       peakBytes=peak())
        save('observation.json', receipt)
        # Native systemd readiness: start waits for this, not a shell polling loop.
        with socket.socket(socket.AF_UNIX, socket.SOCK_DGRAM) as notify:
            address = os.environ['NOTIFY_SOCKET']
            notify.connect('\0' + address[1:] if address.startswith('@') else address)
            notify.sendall(b'READY=1\nSTATUS=Isolated source observation ready')
        while True:
            kind, value = events.get()
            if kind == 'stop':
                break
            if kind in ('exit', 'failure'):
                raise RuntimeError(f'Local process exited: {value}')
    except Exception as error:
        detail = ''.join(ch for ch in str(error) if ch.isprintable() or ch == ' ')[:600]
        if backend_diagnostics and 'Startup interrupted' in detail:
            detail = (detail + ': ' + ' | '.join(backend_diagnostics))[:1400]
        receipt.update(status='FAIL', reason=type(error).__name__,
                       detail=detail or type(error).__name__,
                       elapsedSeconds=time.monotonic() - started)
        raise
    finally:
        receipt['peakBytes'] = peak()
        save('observation.json', receipt)
        for child in children:
            if child.poll() is None:
                try:
                    os.killpg(child.pid, signal.SIGTERM)
                except ProcessLookupError:
                    pass
        for child in children:
            try:
                child.wait(timeout=3)
            except subprocess.TimeoutExpired:
                try:
                    os.killpg(child.pid, signal.SIGKILL)
                except ProcessLookupError:
                    pass
                child.wait(timeout=2)
        if pg_started:
            try:
                pg_command('pg_ctl', '-D', str(STATE / 'postgres-data'), '-w', '-t', '5', '-m', 'fast',
                           'stop', env=pg_env)
                receipt['postgresStop'] = 'PASS'
                save('observation.json', receipt)
            except (subprocess.SubprocessError, OSError):
                # systemd's control-group kill is the final owner if native stop fails.
                receipt['postgresStop'] = 'UNVERIFIED; systemd control-group cleanup required'
                save('observation.json', receipt)
        # ExecStopPost owns scratch cleanup even if Python is killed by the cgroup.


def focused_test_project(value):
    path = (REPO / value).resolve()
    if not path.is_relative_to(REPO / 'backend/tests') or path.suffix != '.csproj' or not path.is_file():
        raise ValueError('Select one existing backend/tests project')
    return path


@contextlib.contextmanager
def test_database(project, env):
    if project.parent.name != 'Vitreum.Social.Tests':
        yield
        return
    pg_env = pg_environment(env)
    database = 'vitreum_test_' + uuid.uuid4().hex
    pg_command('createdb', database, env=pg_env)
    env['ZERNIO_PUBLIC_BASE'] = 'https://localhost'
    env['ConnectionStrings__Default'] = (
        f'Host=127.0.0.1;Port=55433;Database={database};Username=loop;'
        f'Password={pg_env["PGPASSWORD"]};Maximum Pool Size=8')
    try:
        yield
    finally:
        pg_command('dropdb', '--if-exists', '--force', database, env=pg_env)


def focused_test(project, test_class, restore=False, test_method=None):
    """Native MTP/xUnit execution; no product credentials or live-provider work."""
    internal_boundary(TEST_UNIT)
    started = time.monotonic()
    env = environment()
    env['TESTINGPLATFORM_TELEMETRY_OPTOUT'] = '1'
    # Production references share their existing RID pivot; tests retain theirs.
    # Let native incremental checks rebuild only invalidated inputs.
    artifacts = STATE / 'artifacts'
    common = ['-p:UseArtifactsOutput=true', f'-p:ArtifactsPath={artifacts}',
              '-p:UseSharedCompilation=false', '-p:BuildInParallel=false']
    log_path = STATE / 'logs/test.log'
    selection = ['--filter-class', test_class]
    memory_before = memory_observation()
    child_usage = None
    if test_method:
        selection += ['--filter-method', f'{test_class}.{test_method}']
    with log_path.open('w') as log, test_database(project, env):
        code = 0
        if restore:
            print(json.dumps({'phase': 'locked-restore', 'project': str(project.relative_to(REPO))}), flush=True)
            code = subprocess.run([str(DOTNET), 'restore', str(project), '--locked-mode', *common],
                                  cwd=REPO, env=env, stdout=log, stderr=log).returncode
        if code == 0:
            print(json.dumps({'phase': 'incremental-compile-and-test',
                              'class': test_class, 'method': test_method}), flush=True)
            usage_before = resource.getrusage(resource.RUSAGE_CHILDREN)
            code = subprocess.run([
                str(DOTNET), 'test', '--project', str(project), '--no-restore',
                '--artifacts-path', str(artifacts), '--no-launch-profile',
                '--max-parallel-test-modules', '1', *selection,
                '--parallel', 'none', '--minimum-expected-tests', '1',
                '--results-directory', str(STATE / 'test-results'), *common],
                cwd=REPO, env=env, stdout=log, stderr=log).returncode
            usage_after = resource.getrusage(resource.RUSAGE_CHILDREN)
            child_usage = {'userCpuSeconds': usage_after.ru_utime - usage_before.ru_utime,
                           'kernelCpuSeconds': usage_after.ru_stime - usage_before.ru_stime,
                           'majorPageFaults': usage_after.ru_majflt - usage_before.ru_majflt}
    receipt = {'status': 'PASS' if code == 0 else 'FAIL',
               'claim': 'focused working-tree development tests; not hosted verification',
               'project': str(project.relative_to(REPO)), 'class': test_class,
               'method': test_method, 'isolatedDatabase': project.parent.name == 'Vitreum.Social.Tests',
               'exitCode': code, 'seconds': time.monotonic() - started,
               'peakBytes': peak(TEST_UNIT), 'log': str(log_path)}
    receipt.update(childProcessUsage=child_usage, sliceMemoryBefore=memory_before,
                   sliceMemoryAfter=memory_observation())
    save('test-observation.json', receipt)
    print(json.dumps(receipt), flush=True)
    if code:
        sys.exit(code)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('action', choices=('prepare', 'start', 'stop', 'status', 'clean', 'test', '_prepare', '_serve', '_test'))
    parser.add_argument('--env-file', type=Path, help='Existing private systemd EnvironmentFile for backend configuration')
    parser.add_argument('--project', help='One backend/tests .csproj for focused deterministic tests')
    parser.add_argument('--class', dest='test_class', help='Exact fully qualified xUnit class; no wildcards')
    parser.add_argument('--method', dest='test_method', help='Optional exact method name within the selected class')
    parser.add_argument('--restore', action='store_true', help='Explicit locked test dependency setup when needed')
    options = parser.parse_args()
    action = options.action
    if action in ('test', '_test'):
        if not options.project or not re.fullmatch(r'[A-Za-z_][\w]*(?:\.[A-Za-z_][\w]*)+', options.test_class or ''):
            parser.error('test requires --project and one exact fully qualified --class')
        project = focused_test_project(options.project)
        if options.test_method is not None and not re.fullmatch(r'[A-Za-z_]\w*', options.test_method):
            parser.error('--method requires one exact method name without wildcards')
    elif options.project or options.test_class or options.test_method or options.restore:
        parser.error('--project, --class and --restore require test')
    if options.env_file is not None:
        path = options.env_file
        if (action not in ('start', '_serve') or not path.is_absolute() or not path.is_file()
                or path.stat().st_mode & 0o077 or path.resolve().is_relative_to(REPO)):
            parser.error('--env-file requires start and an existing private absolute path outside the repository')
    if action == '_prepare':
        started = time.monotonic()
        try:
            setup()
        except Exception as error:
            save('prepare-failure.json', {'status': 'FAIL', 'reason': type(error).__name__,
                 'seconds': time.monotonic() - started, 'peakBytes': peak(PREPARE_UNIT)})
            raise
    elif action == '_serve':
        serve(options.env_file)
    elif action == '_test':
        focused_test(project, options.test_class, options.restore, options.test_method)
    elif action == 'test':
        active = root(['systemctl', 'is-active', f'{UNIT}.service'], check=False)
        if active.stdout.strip() != 'active':
            raise RuntimeError('Focused tests require the active healthy managed loop')
        with urllib.request.urlopen('http://127.0.0.1:5056/health/ready') as response:
            if response.status != 200:
                raise RuntimeError('Managed loop is not ready')
        internal = ['/usr/bin/python3', str(Path(__file__).resolve()), '_test',
                    '--project', str(project.relative_to(REPO)), '--class', options.test_class]
        if options.test_method:
            internal += ['--method', options.test_method]
        if options.restore:
            internal.append('--restore')
        result = root(unit_args(TEST_UNIT) + ['--wait', '--pipe',
                      f'--property=Requisite={UNIT}.service', f'--property=After={UNIT}.service',
                      f'--property=PartOf={UNIT}.service', *internal], timeout=None, check=False,
                      capture_output=False)
        if result.stdout:
            print(result.stdout.strip())
        if result.returncode:
            raise RuntimeError('Focused tests failed; inspect private logs/test.log')
    elif action == 'prepare':
        require_idle()
        try:
            root(unit_args(PREPARE_UNIT) + ['--wait', '--pipe', '--property=RuntimeMaxSec=600s',
                 '/usr/bin/python3', str(Path(__file__).resolve()), '_prepare'], timeout=620)
        except Exception as error:
            save('launch-failure.json', {'status': 'FAIL', 'phase': 'prepare',
                 'reason': type(error).__name__, 'diagnostic': getattr(error, 'stderr', '')})
            root(['systemctl', 'stop', f'{PREPARE_UNIT}.service'], check=False)
            raise
        print('PASS: locked dependency setup; private log under local-loop state')
    elif action == 'start':
        require_idle()
        save('observation.json', {'status': 'UNVERIFIED', 'claim': 'observed from working-tree source',
                                  'phase': 'starting'})
        try:
            config = [f'--property=EnvironmentFile={options.env_file}'] if options.env_file else []
            internal = ['/usr/bin/python3', str(Path(__file__).resolve()), '_serve']
            if options.env_file is not None:
                internal += ['--env-file', str(options.env_file)]
            root(unit_args(UNIT) + config + ['--property=Type=notify', '--property=NotifyAccess=main',
                 f'--property=TimeoutStartSec={START_TIMEOUT}s',
                 '--property=ExecStopPost=/usr/bin/rm -rf ' + ' '.join(str(STATE / p) for p in SCRATCH),
                 ] + internal, timeout=START_TIMEOUT + 15)
            receipt = json.loads((STATE / 'observation.json').read_text())
            if receipt['status'] != 'PASS':
                raise RuntimeError('Runtime did not retain a successful readiness observation')
            (STATE / 'launch-failure.json').unlink(missing_ok=True)
            print(json.dumps(receipt, indent=2))
        except Exception as error:
            save('launch-failure.json', {'status': 'FAIL', 'phase': 'start',
                 'reason': type(error).__name__, 'diagnostic': getattr(error, 'stderr', '')})
            root(['systemctl', 'stop', f'{UNIT}.service'], check=False)
            if json.loads((STATE / 'observation.json').read_text()).get('status') == 'UNVERIFIED':
                save('observation.json', {'status': 'FAIL', 'phase': 'start',
                                         'reason': type(error).__name__})
            raise
    elif action in ('stop', 'clean'):
        for name in (TEST_UNIT, UNIT, PREPARE_UNIT):
            result = root(['systemctl', 'stop', f'{name}.service'], check=False)
            if result.returncode not in (0, 5):
                raise RuntimeError('Could not confirm local-loop stop; private state retained')
        if action == 'clean' and STATE.exists():
            shutil.rmtree(STATE)
        print('PASS: local-loop units stopped' + ('; private caches/state removed' if action == 'clean' else ''))
    else:
        result = root(['systemctl', 'show', f'{UNIT}.service', '-p', 'LoadState', '-p', 'ActiveState',
                       '-p', 'Result', '-p', 'CPUQuotaPerSecUSec', '-p', 'MemoryHigh', '-p', 'MemoryMax'])
        values = dict(line.split('=', 1) for line in result.stdout.splitlines() if '=' in line)
        if values.get('LoadState') != 'loaded':
            receipt = STATE / 'observation.json'
            last = json.loads(receipt.read_text()).get('status', 'UNVERIFIED') if receipt.exists() else 'UNVERIFIED'
            print(f'INACTIVE: no live loop unit or live limit evidence; last observation={last}')
        else:
            print(json.dumps(values, indent=2))


if __name__ == '__main__':
    try:
        main()
    except Exception as error:
        # Do not echo subprocess stdout/stderr/argv: these may contain private fixture values.
        detail = f' errno={error.errno}' if isinstance(error, OSError) else ''
        print(f'FAIL: {type(error).__name__}{detail}; inspect private local-loop logs', file=sys.stderr)
        sys.exit(1)
