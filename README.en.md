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

## Three tools on the same task

On the same local Chrome test page, each driver selected a requested product, clicked Confirm, and read a fresh six-digit receipt. Both the click sequence and the returned number had to match. Each driver performed three trials with different targets.

| Tool | Passed | Median duration | Observed text tokens per task | Human interventions during tasks |
|---|---:|---:|---:|---:|
| Playwright, prewritten script | 3/3 | 0.102 s | 30 | 0 |
| Skydive CLI | 3/3 | 6.781 s | 45 | 0 |
| Windows Computer Use | 3/3 | 10.595 s | 351 | 0 |

**Playwright was fastest on this fixed web test.** The script was ready before timing began. Skydive received a single instruction. The Computer Use measurement included an agent interpreting three accessibility observations and deciding what to click. Browser setup and one initial Windows approval for Skydive were excluded. This small pilot does not establish a general ranking.

Token counts cover the common instruction and the text each tool returned to the agent, using the same tokenizer. **Total model tokens, including internal processing and visual inputs, and actual charges were not available.** [Methods and reproduction](benchmarks/README.md) · [Individual trials](benchmarks/results.csv)

### Do I need Skydive inside the VM?

**For this fixed layout, `skyvm` alone was sufficient.** We repeated the same three cases in one virtual machine.

| VM method | Passed | Median time | Human interventions during the task |
|---|---:|---:|---:|
| Host-side `skyvm` with fixed coordinates and optical character recognition | 3/3 | 3.405 s | 0 |
| One natural-language request per case to Skydive CLI inside the guest | 3/3 | 5.048 s | 0 |

Direct control required code tailored to the page. When layouts change, you can delegate the intermediate steps to Skydive. Both times exclude setup and approval. The earlier Playwright run used the physical host. [VM methodology and limitations](benchmarks/README.md#hyper-v) · [Per-case results](benchmarks/vm-results.csv)

### Which tool fits?

- **Playwright** works well for repeated browser checks with different inputs, precise element assertions and network inspection.
- **Skydive** can exercise an actual Windows application alongside the browser. Playwright can fill an editor from a file directly. Testing the Open dialog and copy operation in Windows Notepad as part of the same workflow would require additional desktop automation.

## Long documents and instructions

**Use `--plan` for a procedure with branches.** The [cart example](examples/cart.en.md) adds a product only if the cart is empty, adjusts the quantity if necessary and checks the subtotal in one request.

```powershell
skydive run --plan ".\examples\cart.en.md" --timeout 300 "Use only the local test shop. Never order or pay."
```

Short plans go directly into the request. If the plan, scope and guidance exceed 800 UTF-16 units, the request asks Skydive to read the plan in Notepad on the same PC. Add `--dry-run` to check the mode without submitting. Use only procedures you reviewed.

**Use `--file` for text to copy unchanged.** Supply a file path and a destination. Here is a draft-only example.

```powershell
skydive run --file "C:\QA\post.txt" "Paste once into the empty draft in Chrome. Do not publish."
```

The CLI passes the path. Skydive opens the source in Notepad on the same PC and copies the text. In a separate trial, all 2,974 characters including line breaks matched in 29.185 seconds. The path can remain in task history and the operation can replace your clipboard. Review the result before publishing.

We also tested long instructions displayed on the task page. A fixed 835-character card took 6.967 seconds. A card that initially contained 865 characters and changed after the first selection took 24.365 seconds. Both worked once. This does not establish that an agent will notice arbitrary live edits. Advance each card only after the current step finishes and recheck consequential actions.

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

To check progress, `skydive frame vmconnect --capture-only` saves just the VMConnect window as a local PNG without sending another task or moving the pointer or keyboard focus. Windows may briefly highlight the captured window.

### Keep working on your own desktop

To let your agent operate a [Hyper-V guest](docs/vm.en.md) while you work on the host, power on the VM and ask your agent to use `skyvm`. It uses the guest's virtual display, keyboard and pointer directly. It consumes no Skydive allowance. Your agent's own usage still applies.

> Start a skyvm approval session for Skydive-QA. Run QA inside that VM only while I use the host. Keep the session open.

Approve Windows once per session. Other programs under the same Windows login can use the session. Keep the approval window open and leave input focus outside the VM viewer. When finished, run `skyvm Skydive-QA stop`. This leaves the VM running.

In a live Windows 11 Pro guest, one approval covered opening Run, typing digits and clicking Cancel with the guest pointer. The host also registered input. [Commands and precautions](docs/vm.en.md) · [Agent skill](.agents/skills/skyvm/SKILL.md)

For natural-language commands executed by Skydive itself, run the agent and Skydive **inside the guest**. Use physical hardware when testing real GPU performance, USB devices or a session available only on the host.

The viewer opens on the right in a smaller window with one display, uses the secondary screen with two, and shows a display picker with three or more. Substitute the name of your existing VM.

```powershell
.\tools\Watch-SkydiveVM.ps1 -Preview
.\tools\Watch-SkydiveVM.ps1 -VMName "Skydive-QA" -Start
```

## Before you use it

- This is an independent project. It reads results from local Skydive task records. App updates can break this integration, and automatic retrieval may conflict with the automated extraction restriction in the [OpenAI Terms of Use](https://openai.com/policies/terms-of-use/).
- Other programs in your Windows login session can also invoke the installed CLI while the session is open. Close it when you finish.
- The app may retain requests and replies. Keep passwords and verification codes out of tasks. Check the previous task before resending a delayed request.

[Command reference, troubleshooting, and regression tests](docs/reference.en.md) · [MIT license](LICENSE)

Based on [Wangnov’s Windows implementation](https://github.com/Wangnov/skydive-cli), with ideas from [PallavAg’s Mac CLI](https://github.com/PallavAg/skydive-mac-cli).
