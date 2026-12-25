# Skydive Windows CLI

[한국어](README.md) · **English**

**Ask your coding agent to try a Windows app.** For example, open Notepad and try this request.

> Use the Skydive skill to open Notepad’s File menu and tell me the shortcut shown next to Open. Leave the files untouched.

Skydive lets ChatGPT see your desktop and use the mouse and keyboard. This tool returns the result to the same conversation in Claude Code, Codex, or Antigravity.

[Setup and first request](#getting-started) · [Compare the three tools](#three-tools-on-the-same-task) · [Takeaways](#takeaways)

## Which skill should I use?

A skill is **a set of instructions your agent reads**. Once you’ve installed the tools, name the skill and describe the result you want. The agent runs the commands for you.

| What you want | What to ask your agent |
|---|---|
| Operate a Windows app on your desktop | “Use the [Skydive skill](.agents/skills/skydive/SKILL.en.md) to check the File menu in Notepad.” |
| Keep working while the agent uses a virtual machine (VM), a separate computer running inside your PC | “Use the [SkyVM skill](.agents/skills/skyvm/SKILL.en.md) to open Notepad only inside the VM. I’ll keep using my own desktop.” |

## What changes compared with using Skydive directly?

A command-line interface (CLI) lets you control a program from a terminal, a window where you enter commands. Skydive Windows CLI gives your agent a way to send tasks to Skydive from there.

| | Using Skydive directly | Using the CLI |
|---|---|---|
| Giving instructions | You speak or type | Your agent turns the conversation into a task and sends it |
| Operating the screen | Skydive | The same Skydive app |
| Checking the result | You read the answer and decide what to do | Your agent uses the answer to plan the next step |
| Repeating a task | You give another instruction | Your agent can request another task within the scope you approved |

### Why I built it

I kept repeating instructions to Skydive that I’d just given my coding agent. Skydive [starts counting usage](https://help.openai.com/en/articles/20001745-using-skydive-on-mac-and-windows) when you start typing or it starts listening. Depending on your plan, it may share an allowance with Codex. I wanted to spend less time explaining the same task twice.

In my earlier workflow, the agent read the state of the screen after each click to decide what to do next. Now it can delegate several steps at once and ask for just the values it needs. If the cart contains two $5 items, the agent can check the subtotal Skydive saw against the $10 it calculated.

## Getting started

### 1. Install once

On GitHub, choose **Code → Download ZIP** and extract the archive. Open **PowerShell 7** in the folder containing `build.ps1` and `install.ps1`. You need 64-bit Windows and .NET Framework 4.8.

Run the first line to build and test the tools. Once the tests pass, run the second line to install them.

```powershell
.\build.ps1 -Tests
.\install.ps1
```

**Select one language for both skills.** Enter `2` for English or `1` for Korean, then press Enter.

```text
Skydive / SkyVM
  1  한국어
  2  English
1 / 2  (Enter = 2)
```

The number in parentheses is the default if you just press Enter. It depends on the setup environment. [Change the language later](docs/reference.en.md)

When you see **Installation complete**, prepare just the environment you plan to use.

- **On your own desktop**, finish [Skydive setup in the ChatGPT app](https://learn.chatgpt.com/docs/features/skydive). You don’t need a VM.
- **To work independently**, [prepare a Hyper-V VM](docs/vm.en.md). Installing SkyVM does not create a VM.

Installation alone sends no tasks and operates no apps.

### 2. Ask your agent to start

Open a new conversation with an agent that can run terminal commands on this PC. An agent running solely on a remote server can’t access your desktop directly.

| Agent | How to choose a skill |
|---|---|
| [Claude Code](https://code.claude.com/docs/en/skills) | In this repository, type `/skydive` or `/skyvm` followed by your request. |
| [Codex](https://developers.openai.com/codex/skills/) | Select `$skydive` or `$skyvm` and add your request. |
| [Antigravity](https://antigravity.google/docs/customization-discovery/?tab=cli) | Open this project and name the skill and task. Use `/skills` to see the available skills. |

**Check readiness without operating your desktop**

> Use the Skydive skill to check readiness only. Do not send a task.

**When you can spare your desktop**

> Use the Skydive skill. Start an approval session if needed. I’ll handle the Windows prompt. In Notepad, open the File menu and read the shortcut for Open. Do not open any files.

**When you want to keep using your desktop** (replace `Skydive-QA` with the name of your VM)

> Use the SkyVM skill to start an approval session for Skydive-QA. Open Notepad only inside that VM, type “Test” in a new document and verify it on screen. Do not save. I’ll keep using my desktop.

An approval session lets you reuse a connection for several tasks. Review any Windows prompt yourself. **Keep the terminal that opens after approval (the session window) open until the work is done.**

Each tool reuses its own connection as long as the Windows login and installed executable stay the same. Your agent may separately ask for permission to run commands.

### 3. Hand off long text or a task with several steps

**For text you want copied exactly, give the file path and destination.**

> Use the Skydive skill to paste the contents of `C:\QA\post.txt` once into the empty draft open in Chrome. Check the line breaks against the original. Leave it unpublished.

Save the original as a `.txt` or `.md` file with UTF-8 text encoding on the PC running Skydive. If Skydive is inside a VM, the file needs to be there too.

Skydive opens the file in Notepad and copies the text. In one separate trial, all 2,974 characters including line breaks matched in 29.185 seconds. The file path can appear in task history, and copying can replace your clipboard contents.

**When the next step depends on what’s on screen, ask the agent to write the procedure.**

> Use the Skydive skill to test the local store. If the cart is empty, add one product. If it’s already there, don’t add another. Set the quantity to two and check that the item subtotal is twice the unit price. Write the steps to a file and send the whole task in one request. Never order or pay.

The agent writes [a procedure like this](examples/cart.en.md). Short procedures go directly into the request. For longer ones, Skydive opens the file on the same PC. Review any instructions from outside sources before using them. [On-screen instructions and file-copy trials](benchmarks/README.md#hyper-v)

### 4. Check the result and close the connection

The CLI gives each request a unique tag. Skydive puts the tag and a short answer in the task title. The CLI looks up the matching request in the PC’s local task history and returns the answer to your agent.

A total can be correct even if the last digit is cut off on screen. Here’s how to check the layout too.

> Show me a screenshot of just the browser window with the cart you checked.

The agent saves an image of that window. It can do this without repeating the task or moving your mouse.

> We’re done. Close the approval session we used.

Closing the SkyVM connection leaves the VM running. Stop any active Skydive task or voice listening separately in the ChatGPT app. After you close the session window or restart Windows, the next session needs a new approval.

## How can the agent work while I use my PC?

When Skydive is clicking on your desktop, typing in another window [can interrupt its work, and it may resume when you pause](https://learn.chatgpt.com/docs/features/skydive). Even with two monitors, you share the mouse and keyboard.

**With the SkyVM skill**, the agent on your PC gets a still image of the VM’s display. It finds the button in that image, uses the VM’s own mouse and keyboard, then checks a fresh image. Direct control uses no Skydive allowance. Your agent’s own usage still applies.

**To have Skydive handle several steps at once**, run ChatGPT, Skydive CLI, and the target app inside the VM. You can ask your agent on the host to use the SkyVM skill to launch the CLI inside the VM. Avoid sending other input to the VM while Skydive is working.

The [VM viewer](docs/vm.en.md) opens in a small window on the right with one monitor, on the secondary display with two, and on a display you choose with three or more. Click outside the viewer before typing on your own PC. Test on physical hardware when graphics performance or an attached USB device matters.

## Three tools on the same task

On a mock order page in Chrome, each tool selected a product, clicked Confirm, and read a fresh six-digit receipt. A pass required both clicks exactly once in order and the correct number. No real orders were placed.

| Tool | Passed | Median duration | Text tokens per task | Human interventions during tasks |
|---|---:|---:|---:|---:|
| Playwright, prewritten script | 3/3 | 0.102 s | 30 | 0 |
| Skydive CLI | 3/3 | 6.781 s | 45 | 0 |
| Windows Computer Use | 3/3 | 10.595 s | 351 | 0 |

The median is the middle of three times sorted from fastest to slowest. We excluded script writing, browser setup, and initial Windows approval.

- **Playwright**, a browser automation tool, ran a prewritten script.
- **Skydive** received one instruction per product. Timing included the wait for its answer.
- **Windows Computer Use** let the agent operate the screen directly. Timing included reading control names and screen state three times and deciding what to do.

Tokens are units used to count the text an AI reads or writes. We counted only the common instruction and the text returned to the agent. **We couldn’t measure total token usage or charges. Images and internal model processing are excluded.** [Methods](benchmarks/README.md) · [Individual trials](benchmarks/results.csv)

### Did the VM need Skydive?

SkyVM and a small program that read numbers from the image handled this fixed layout without Skydive. We repeated the three product checks in the same VM.

| Method in the VM | Passed | Median time | Human interventions during the task |
|---|---:|---:|---:|
| SkyVM clicked preset positions and local software read the receipt from the image | 3/3 | 3.405 s | 0 |
| Skydive CLI inside the VM received one instruction per product | 3/3 | 5.048 s | 0 |

The first method used code tailored to the layout. In the second, Skydive found the buttons. Both excluded setup and approval. For the second, we timed only the command inside the VM through its response. These trials were separate from the host measurements. [Timing details](benchmarks/README.md#hyper-v) · [Individual trials](benchmarks/vm-results.csv)

## Takeaways

**Skydive CLI could replace Windows Computer Use for this mock order. But for a repeatable web test, the prewritten Playwright script was fastest.** Three trials per tool are too few to predict the ranking for other tasks.

- **Playwright** works well for repeated browser checks with different inputs and for checking exact values on a page or in a server response.
- **Skydive** can exercise Windows apps alongside a browser, including the menus and dialogs a person would use. For example, Playwright can fill a web form directly from a file. But to test opening the file through Notepad’s File menu and copying its contents, you also need Windows desktop automation.
- **Use a VM if you need your desktop.** Skydive’s clicks and typing can interfere with your work on the same desktop. Running the task in a VM lets you keep writing code or using other apps on the host.

## Before you use it

- This is an independent project. It reads results from local Skydive task records. App updates can break this integration, and automatic retrieval may conflict with the automated extraction restriction in the [OpenAI Terms of Use](https://openai.com/policies/terms-of-use/).
- Other programs in your Windows login session can also invoke the installed CLI while the session is open. Close it when you finish.
- The app may retain requests and replies. Keep passwords and verification codes out of tasks. Check the previous task before resending a delayed request.

[Command reference, troubleshooting, and regression tests](docs/reference.en.md) · [MIT license](LICENSE)

Based on [Wangnov’s Windows implementation](https://github.com/Wangnov/skydive-cli), with ideas from [PallavAg’s Mac CLI](https://github.com/PallavAg/skydive-mac-cli).
