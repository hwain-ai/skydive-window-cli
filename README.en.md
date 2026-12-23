# Skydive Windows CLI

[한국어](README.md) · **English**

Give ChatGPT Skydive a task from Claude Code, Codex, or Antigravity on Windows. Get the result back in the same conversation.

> Use Skydive to test the store we just updated. Add a product to the cart, change the quantity to two, and check the total. Stop before checkout.

Your agent sends the request to Skydive, reads the result, and checks whether the total is correct. If something goes wrong, you can ask the agent to fix the code and repeat the test in the same conversation.

## What changes when I use the CLI?

A command-line interface (CLI) lets you control a program by typing commands in a terminal. Your agent can run those commands for you.

| | Using Skydive directly | Using the CLI |
|---|---|---|
| Giving instructions | You speak or type | Your agent turns the conversation into a task and sends it |
| Operating the screen | Skydive | The same Skydive app |
| Checking the result | You read the answer and decide what to do | Your agent uses the answer to plan the next step |
| Repeating a task | You give another instruction | Your agent can request another task within the scope you approved |

## Why I built it

I wanted to bring Skydive’s fast desktop interactions into my development and testing workflow. Two things kept slowing me down.

- **Explaining the task again used part of my allowance.** Skydive [starts counting usage](https://help.openai.com/en/articles/20001745-using-skydive-on-mac-and-windows) when you start typing or it starts listening. I wanted to avoid repeating instructions I had already given my agent.
- **Step-by-step browser control took time and consumed tokens.** Tokens are units of text an AI reads or writes. In my Playwright and Computer Use workflows, the agent often needed a fresh view of the page after each action. The CLI lets it send several steps together and request a short result.

For one live calculation, the same answer took 274 bytes in the default response and 53 bytes with `--compact`. This measures output size. Actual time and cost vary by task. Skydive and Codex may share your plan’s usage allowance.

## Getting started

### 1. Set up once

On a Windows x64 PC, open [Skydive in the ChatGPT desktop app](https://learn.chatgpt.com/docs/features/skydive) and finish setup. You need PowerShell 7 and .NET Framework 4.8. Download the repository, open PowerShell in its root folder, and run these commands.

```powershell
.\build.ps1 -Tests
.\install.ps1
```

Open a new terminal and run `skydive --version`. If the command is missing, try `& "$HOME\.local\bin\skydive.exe" --version` and check whether that folder is on your user PATH.

### 2. Start a work session

Use an agent with local terminal access on the same Windows desktop. A remote cloud environment cannot directly operate your PC.

> Use the locally installed skydive command to control the browser and Windows apps. Check the session first. If you need permission to enter tasks, run skydive session start once. I’ll handle the Windows approval. Send one task at a time and return a short result.

| Agent | How to start |
|---|---|
| [Claude Code](https://code.claude.com/docs/en/skills) | In this repository, type `/skydive` followed by your request. In another folder, use the prompt above. |
| [Codex CLI](https://developers.openai.com/codex/skills/) | Start a new conversation, select `$skydive`, and add your request. |
| [Antigravity](https://antigravity.google/docs/customization-discovery/?tab=cli) | Ask for Skydive in a local workspace. In the CLI, check `/skills` and invoke `/skydive`. |

Approve the Windows prompt yourself if it appears. While the session window stays open, agents using the same executable in the same Windows login session can submit more tasks. Closing the session or restarting the PC ends that approval. Your agent may separately ask for permission to run terminal commands.

### 3. Give your agent a task

> Use Skydive to check search and filtering in the current browser tab.

> Find duplicate order numbers in the open Excel sheet. Leave the original unchanged.

> After changing the setting, capture just that application window and show it to me.

Here is an example command your agent can run.

```powershell
skydive run --launch --compact "Read the current browser tab title. Do not click or type."
```

### 4. End the session

> Close the Skydive approval session.

You can also run `skydive session stop`. Stop ongoing tasks and voice listening separately in the official app.

## Can I keep using my computer?

You can take over with the mouse and keyboard. You share the desktop with Skydive, so your input can pause or interfere with its work. The `frame` command saves an image of the requested window after a task. It does not create a separate desktop.

## Before you use it

- This is an independent project. It reads results from local Skydive task records. App updates can break this integration, and automatic retrieval may conflict with the automated extraction restriction in the [OpenAI Terms of Use](https://openai.com/policies/terms-of-use/).
- Other programs in your Windows login session can also invoke the installed CLI while the session is open. Close it when you finish.
- The app may retain requests and replies. Keep passwords and verification codes out of tasks. Check the previous task before resending a delayed request.

[Command reference, troubleshooting, and regression tests (Korean)](docs/reference.ko.md) · [MIT license](LICENSE)

Based on [Wangnov’s Windows implementation](https://github.com/Wangnov/skydive-cli), with ideas from [PallavAg’s Mac CLI](https://github.com/PallavAg/skydive-mac-cli).
