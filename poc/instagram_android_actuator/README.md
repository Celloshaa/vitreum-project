# Instagram Android Actuator QA Harness

Scope: Phase 1E-R1 only. This harness qualifies the official Instagram Android app driven deterministically through Appium/UiAutomator2. It is restricted to the two authorized QA identities: `vitreum_1` and `vitreum_2`.

## Safety boundary

- No credentials, cookies, OTPs, private/mobile sessions, or provider tokens are accepted by this harness.
- The official Instagram app owns the authenticated session.
- The harness refuses actors or follow targets outside `vitreum_1` / `vitreum_2`.
- Media actions accept only `https://www.instagram.com/...` URLs and must be used only against QA-owned media during qualification.
- The harness verifies an own-profile marker before any write so it does not act when the currently active Instagram identity is unproven.
- Any login-required, challenge, checkpoint, suspicious-login, restriction, feedback, suspension, or wait signal is a typed hard stop. There is no retry-login loop, proxy rotation, or model-driven recovery.
- Each write is read-before-write and read-back verified. Existing state is returned as an idempotent no-op.
- Comment cleanup is available through a single deterministic long-press/delete path; failure to find or verify cleanup is a typed failure, not a retry loop.

## Local toolchain

Pinned QA toolchain:

- Appium: `4.0.1`
- Appium UiAutomator2 driver: `10.4.0`

All installed tool state lives under the gitignored `.state/` directory.

Install only:

```powershell
powershell -ExecutionPolicy Bypass -File poc\instagram_android_actuator\bootstrap_appium.ps1 -InstallOnly
```

Start the isolated Appium server:

```powershell
powershell -ExecutionPolicy Bypass -File poc\instagram_android_actuator\bootstrap_appium.ps1
```

The server binds only to `127.0.0.1:4723`.

## Device preconditions

1. Connect the authorized Android QA device.
2. Approve the standard Android USB debugging prompt so `adb devices -l` reports `device`, not `unauthorized`.
3. The official package `com.instagram.android` must already be installed.
4. The desired QA identity must already be logged into the official app. Do not use this harness to log in or recover a challenged account.

## Commands

Probe the currently active QA identity and capture a device-side Instagram resource snapshot:

```powershell
python poc\instagram_android_actuator\actuator.py --device <serial> --actor vitreum_1 probe
```

Qualify Follow between the two authorized QA identities:

```powershell
python poc\instagram_android_actuator\actuator.py --device <serial> --actor vitreum_1 follow --target vitreum_2
```

Qualify Like on QA-owned media:

```powershell
python poc\instagram_android_actuator\actuator.py --device <serial> --actor vitreum_1 like --media-url "https://www.instagram.com/p/<qa-post>/"
```

Qualify Comment with read-back and deterministic cleanup:

```powershell
python poc\instagram_android_actuator\actuator.py --device <serial> --actor vitreum_1 comment --media-url "https://www.instagram.com/p/<qa-post>/" --text "vitreum-r1-qa-<unique>" --cleanup
```

Clean up a Like when required:

```powershell
python poc\instagram_android_actuator\actuator.py --device <serial> --actor vitreum_1 unlike --media-url "https://www.instagram.com/p/<qa-post>/"
```

Optional JSON evidence may be written only under the local ignored `.state/` directory with `--result-file`.

## Restart/session persistence acceptance

For each QA actor:

1. Run `probe` and record the successful actor confirmation and resource snapshot.
2. Delete the Appium session by allowing the command to exit normally.
3. Stop and restart only the isolated Appium server.
4. Run `probe` again without logging into Instagram.
5. The official app must remain authenticated and the own-profile precondition must still pass.

If the app requests login, identity confirmation, challenge, checkpoint, feedback/wait, or restriction handling at any point, qualification for that account stops immediately.

## Resource/cost evidence

The harness records the Instagram process PID, TOTAL PSS from `dumpsys meminfo`, and a one-shot Android `top` line before completion. R1 qualification must additionally record the host-side Appium Node RSS/CPU while idle and during one action.

Production acceptance is not granted merely because one phone works. The measured topology must plausibly support approximately 10 customers with pooled/serialized execution and without one permanently running VM/browser/emulator per customer. If official-app safety requires permanent per-account Android compute, record that as a Phase-1 cost failure unless measured safety evidence justifies it.
