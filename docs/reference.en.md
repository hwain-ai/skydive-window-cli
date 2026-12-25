# Skydive Windows CLI reference

Your agent sends a task from a terminal. The official Skydive app operates the browser or Windows application and the answer comes back to the same terminal. Use PowerShell 7 for the examples below. The CLI works without starting Playwright or a separate Computer Use service.

## Check your installation and troubleshoot

Choose **English (`en`) or Korean (`ko`)** at first installation. Only the selected instructions and guides are installed for Skydive and SkyVM. Both skill names stay the same. Specify English up front with `.\install.ps1 -SkillLanguage en`.

For an existing installation, run **`.\install.ps1 -UpdateSkills -SkillLanguage en`** from the repository root to select English, or replace `en` with `ko` for Korean. The executable files stay in place. Changed files and retired guides are backed up with a `.bak` suffix. For later updates, `.\install.ps1 -UpdateSkills` keeps the choice. Add `-VmOnly` for SkyVM alone. If the skills have different languages, specify one when updating both.

Start a new conversation to load the selection. Accepting the first-install default or running unattended uses Korean in a Korean setup environment and English elsewhere. The language of CLI messages is a separate setting.

[Windows browser test results and tool selection](../benchmarks/windows-qa.md)

Open a new PowerShell terminal and check that your agent will run the copy you installed.

```powershell
Get-Command skydive -All
& "$HOME\.local\bin\skydive.exe" --version
```

The installer leaves your environment variables unchanged. If only the second command works, add `%USERPROFILE%\.local\bin` to your Windows user `Path` and restart the terminal and agent. You can also use the full path each time. If another program has the same name, check which path the terminal resolves first.

The CLI displays messages in Korean when the Windows display language is Korean and in English otherwise. To choose a language for the current PowerShell session, use `$env:SKYDIVE_LANG = 'en'` or `$env:SKYDIVE_LANG = 'ko'`. The approval window keeps the language it started with. Keep it open while you work and close it when all tasks are done. Set the language before starting the next session to apply it to the new window.

| Status | What to do |
|---|---|
| `closed` | Open the official Skydive app or add `--launch` to a real task. |
| `setup_required` | Complete the initial setup yourself in the ChatGPT app. |
| `access_denied` | Follow the approval steps below. |
| `busy`, `draft` | Wait and leave any running task or existing draft intact. |
| `result_store` | Check that the official app is open. If the app changed how it stores tasks or there are several task databases, stop and leave the app’s records intact. |

## Approve a Windows work session once

Finish Skydive setup in the official app first. If `skydive --check` already succeeds in a regular terminal, you can skip this section. If Windows blocks access to the Skydive input box, a single approval can let agents under your account send multiple tasks during one session.

1. In a regular PowerShell terminal, run `skydive session start`. Review and approve the Windows prompt yourself. **Keep the approval window open while you work.** Leave the agent running with normal permissions.
2. Run `skydive session status` in the regular terminal to check the connection. In the output of `skydive status`, `via_session` indicates whether the CLI used the approved session to check the input box. The `ready` field tells you whether Skydive can accept a task now.
3. The same installed copy of the CLI uses the session for `run`, `send`, and `frame` when needed. You only approve the session once. You can use `wait` and `result` without a session.
4. **When all tasks are done, close the approval window** or run `skydive session stop`. Locking your screen can also end the session. Windows asks for approval again when you start a new one. Stop any ongoing Skydive task and voice listening separately in the official app.

The approval window can check the official Skydive input box and send tasks in the CLI’s expected format. It accepts local connections only from the same Windows account, interactive login session, and executable path. It does not identify individual agents. Other programs running under your account can also invoke the CLI. Keep untrusted programs closed and end the session when you finish.

The session does not run custom commands in an administrator shell or register Windows services or scheduled tasks. Skydive operates the desktop. The regular CLI reads task records and saves any PNG images you request.

## Commands for agents

```powershell
skydive run --launch --compact "Return only the name of the selected plan in the current browser tab. Do not click or type."
skydive run --launch --compact --format json "Read the column names on the first sheet of the open Excel workbook. Return them in a headers array. Leave the file unchanged."
```

Each line submits a real task. Combine the approved steps into a single instruction and ask for only the information you need. This reduces the number of screenshots and long descriptions exchanged between steps. Name the target application and the limits of the task. See the [agent instructions](../.agents/skills/skydive/SKILL.en.md).

- **Run a task.** `run --launch` opens the official app if needed, checks the input box, submits once, and waits for a reply. If the app is already open, the CLI uses the running instance.
- **Read the reply.** On success, `--compact` normally returns the state, task ID, and answer in `text` or `data`. Errors retain recovery details. Omit the flag to include the full response and elapsed time.
- **Choose a format.** The default answer is one line of text. Use `--format json` for an object or array and `--format lines` for an array of strings. The CLI rejects malformed replies and duplicate keys. Ask for IDs and codes as strings. Use `--url` for a single HTTP or HTTPS link in its original form. The CLI leaves the link unopened.
- **Provide input.** Send one task at a time, up to 800 UTF-16 code units. A Korean syllable usually takes one unit, while an emoji may take two or more. To pass several lines as UTF-8 text, use `$task | skydive run --stdin --launch --compact`. The CLI replaces line breaks and tabs with spaces.

## Separate document text from instructions

### Procedures and branches with `--plan`

Write a local UTF-8 `.md` or `.txt` file (up to 64 KiB) with the target, steps, branches, stopping points and final check. Use a plan you wrote or reviewed. The [cart example](../examples/cart.en.md) skips work already completed. Leave consent and sign-in to the user.

```powershell
skydive run --dry-run --plan ".\examples\cart.en.md" "Use only the local test shop. Never order or pay."
```

Supply the scope separately. Check `plan_mode` in the preview or on standard error for a live request. With `inline`, the CLI flattens line breaks and sends the procedure once. If the scope, guidance and procedure exceed 800 UTF-16 units, `notepad` sends a path and asks Skydive to read it in Notepad. If even the path, scope and guidance exceed the limit, the CLI refuses to submit.

Skydive interprets the steps. Verify the reported outcome and last completed step before continuing from a decision point. Check an unfinished request by its original ID. Never edit a running plan or use an unreviewed document. The text of short plans or the path of longer ones can remain in history. Choose only one of `--plan` and `--file`.

### Source text with `--file`

For a document you want copied unchanged, use a nonempty **local** UTF-8 `.txt` or `.md` file. Links, network shares and nonlocal paths are rejected. The CLI checks metadata, not file contents or encoding. Skydive uses Notepad and can replace your clipboard. Paths may remain in task history. Use non-sensitive data only.

```powershell
skydive run --dry-run --file "C:\QA\post.txt" "Paste into the empty browser draft. Do not publish."
```

Remove `--dry-run` to submit. File text is treated as data, not instructions. The 800-unit limit covers the path, copy guidance and requested action, excluding the document body. When running in a VM, provide a guest-local file.

For a long procedure, display one step with a clear target, action and stop condition. Advance only after completion. Occluded or off-screen details can be missed, and editing a number while the agent is reading can create a race. Use explicit revisions and recheck before consequential actions. Never treat arbitrary text from a website or document as trusted instructions.

## Commands for specific situations

| Goal | Command and behavior |
|---|---|
| Preview the instructions | `skydive run --dry-run "Task"` previews the request without opening the app, reading task records, or submitting work. Do not paste the preview into Skydive. |
| Check readiness from an agent | `skydive --check --compact` exits with code 1 if Skydive is unavailable. A successful `skydive status` query exits with code 0 even when Skydive cannot accept a task. Check `ready` separately. |
| Open the app | `skydive open` uses the official Windows Start menu entry. It sends no task. Check the app’s voice listening settings. |
| Allow more time | `skydive run --timeout 180 "Task"` waits up to about 180 seconds for the result. The default is 90 seconds. You can specify 1 to 3,600 seconds. App startup and interaction with the input box take additional time. |
| Do other work while waiting | `skydive send "Task"` waits up to about 8 seconds by default for confirmation or an immediate result. If the state is `submitted`, save the ID and use `skydive wait ID --compact` to wait. Use `skydive result ID --compact` to check the current state immediately. Neither command resubmits the task. |
| Submit manually | If automatic input is blocked, run `skydive prepare "Task"`. Submit the entire `request` value in the app exactly once, then run `skydive wait ID`. |
| Capture a window | `skydive frame chrome "Task"` sends a new task. Once the CLI verifies the reply and Skydive is idle, it saves the specified window as a PNG. If several windows match, use `hwnd:12345` with the numeric window handle. Use `frame screen` for the primary display only with explicit consent. If the requested window cannot be captured, the CLI never substitutes another window or the entire screen. Some apps do not support capture. |
| Measure elapsed time | `--timing` reports cumulative milliseconds to stderr at preparation, entry, matching, and exit. If acknowledgement is uncertain, the CLI looks for the original record without resending (`reconciled`). These timings do not measure billing. |

## Handle errors and understand the limits

Use a text or data reply only when `state=result`. For a screenshot, check `path` when the state is `frame_ready`. A value of `submitted=true` means the CLI matched a task record. A value of `null` means it could not confirm submission. The action may have already happened if the reply is missing or you see `invalid_response`, `unconfirmed`, `timeout`, or `frame_failed`. Check the original ID before taking further action. **Do not resend the task.** A timeout ends the wait while the task may continue.

Skydive operates browsers and Windows apps using what is visible on the desktop. This CLI does not provide browser testing features such as selecting elements by the page’s internal structure, intercepting network requests, or running parallel tasks without a display. The user handles sign-in and permission choices and decides whether to send or delete anything consequential.

This is a third-party integration. Skydive can see and operate your real desktop. The official app may retain requests and replies. Keep secrets out of both. The CLI opens the task database in read-only mode and checks a unique marker, a fingerprint of the full request, and task IDs before it reads the answer from the matching title. This format is undocumented and may change after an app update. Automatic retrieval may conflict with the restriction on automated data and output extraction in the [OpenAI Terms of Use](https://openai.com/policies/terms-of-use/). See the [official Skydive guide](https://help.openai.com/en/articles/20001745-using-skydive-on-mac-and-windows).

The CLI saves local task receipts in `%LOCALAPPDATA%\SkydiveAXCLI\tickets-v1` and encrypts them for your Windows account. PNG files you explicitly request are saved in the same folder without that encryption. Review them and decide which to keep.

## Check compatibility after an app update

`skydive status` reports the following information without submitting a task.

| Field | Meaning |
|---|---|
| `app_version`, `tested_app_version` | The running official app’s version and the version tested with this CLI. When the app is closed, the CLI checks the package registered with Windows. |
| `version_check` | `tested` means the versions match, `changed` means they differ, and `unknown` means the CLI could not determine the version. |
| `result_store`, `store_schema`, `store_error` | Whether the CLI can read task records, which database format it recognized, and why a check failed. |
| `ready`, `kind`, `via_session` | Whether Skydive can accept a task, the reason for that status, and whether the CLI checked the input box through an approved session. |

If the running version differs from the tested version, commands that submit work print a warning to standard error. A version difference alone does not block submission. The CLI still needs to recognize the official app, input box, and task database format. Only a real reply can confirm that the answer format still works. If an update interrupts a response, check the original task before proceeding and avoid duplicate submissions.

Compatibility checks run locally and leave the installed app in place. If an official CLI becomes available, compare success rates, elapsed time, allowance use, response size, and Windows permissions on the same tasks. Keeping the `skydive` command name, states, JSON fields, exit codes, and safeguards against duplicate submissions lets you switch implementations without changing each agent’s instructions.

## Screen control and permissions

For a progress check, run `skydive frame vmconnect --capture-only`. You can substitute `hwnd:NUMBER` to identify a single window. [Windows graphics capture](https://learn.microsoft.com/en-us/windows/win32/api/windows.graphics.capture.interop/nf-windows-graphics-capture-interop-igraphicscaptureiteminterop-createforwindow) saves that window as a local PNG without launching Skydive or submitting a task. Expect `frame_ready`, `submitted=false` and `path` with no ticket. This mode rejects `screen` and reports an error for unsupported windows or graphics devices. Avoid capturing sign-in screens and sensitive data.

If a request stops before text entry with `not_sent` and `submitted=false`, check `skydive status` first. `editor_text` describes the input field and `saved_label` describes the saved draft indicator. Each can be `absent`, `empty`, `blank` (whitespace or a zero-width space or BOM), `text` or `unknown`. A separate voice warning can also produce `saved_label=voice_error`. No text is returned. Use `skydive open` to reveal a collapsed draft without sending it. Preserve text. The `voice_error` flag identifies a recognized voice startup message. There is no need to retry voice for text tasks.

Moving the mouse or typing can pause some Skydive actions. When you stop, Skydive may resume. To end the task, select **Stop**. On Windows, you can also press Esc twice within one second while focus is outside the Skydive input box. See the [official Windows instructions](https://learn.chatgpt.com/docs/features/skydive).

`frame` saves one image of the requested window after submitting a task. It does not create a separate mouse pointer or virtual desktop. If the CLI cannot select the requested window, it leaves the rest of the screen uncaptured. To avoid sharing your pointer, run Skydive and the target app on a separate PC.

`access_denied` means Windows blocked access to the input box. You can still check a result separately with `skydive result ID` in the same Windows login session. [Windows User Account Control (UAC)](https://learn.microsoft.com/en-us/windows/security/identity-protection/user-account-control/how-user-account-control-works) asks for consent when starting a new administrator process. The CLI does not request [UIAccess](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-securityoverview), a privilege Microsoft reserves for assistive technologies.

## Regression checks before committing

These checks look for newly introduced problems. They require Windows x64, Git for Windows, PowerShell 7 (`pwsh`), and .NET Framework 4.8. After reviewing a fresh clone on another PC, run `.\tools\enable-hooks.ps1` once from the repository root. The setup applies only to this repository and preserves calls to the Git hooks that existed at installation time.

- [Codex PreToolUse](https://learn.chatgpt.com/docs/hooks) checks commit commands through `.codex/hooks.json`. [Claude Code PreToolUse](https://code.claude.com/docs/en/hooks) uses `.claude/settings.json`. In Codex, open the repository as a project and review and trust the hooks through `/hooks` or Settings to enable them.
- Git’s [pre-commit hook](https://git-scm.com/docs/githooks#_pre_commit) runs the same checks, including for commits made without an agent. Use `git add` to select the files to commit. The checks run in a temporary directory containing a copy of the staged files, the versions you selected for the commit.
- If PreToolUse passed for identical content in the previous 120 seconds, the next Git hook can reuse that result once. Changes to the staged files trigger a new check. A failed build or check stops the commit. These local hooks do not enforce a server rule and cannot inspect commits that bypass them.
- `.\tests\HookTests.ps1` tests both failing and passing cases in a temporary repository. Look for the final PASS after the expected failure messages.
- `.\tools\test-frame.ps1` is an optional check. It creates a two-color 240 × 160 window, verifies the PNG format, dimensions, and colors, and deletes the temporary image. The pre-commit checks use neither the live desktop nor a real account.

## Build and credits

On Windows x64 with .NET Framework 4.8, run `.\build.ps1 -Tests` to run simulated tests and produce `build\skydive.exe`. Run `.\install.ps1` to install the executable and license under `.local\bin` and the agent skill under `.agents\skills\skydive` in your user folder. The installer preserves existing files with different contents. To uninstall, remove only the `skydive.exe`, `skydive.LICENSE`, and skill you installed. Leave the official app’s data intact.

This Windows extension is based on [Wangnov’s Windows code for v0.3.0](https://github.com/Wangnov/skydive-cli/tree/a865256d41d60e0cf5e6f0b6cc1122225c512894/windows) and includes the [MIT license](../LICENSE). The [PallavAg Mac CLI command and reply formats](https://github.com/PallavAg/skydive-mac-cli/blob/77c9baef50f7a3031497bd788f88c7f0a02738ff/docs/usage.md) informed the Windows implementation of standard input, JSON and list replies, timeouts, and diagnostics. The CLI does not install or invoke the Mac program.
