# Keep working on your PC while an agent operates a Hyper-V virtual machine

Use a Windows virtual machine (VM, the guest) as a separate work computer. Watch it through VMConnect, the Hyper-V viewer, on your physical PC (the host). A second monitor alone still shares the host's mouse and keyboard.

| Goal | Where to run the tools |
|---|---|
| Let an agent on the host operate the VM directly | Run `skyvm` on the host. The agent reads a VM image and chooses individual keystrokes and clicks. This mode uses no Skydive app. |
| Give Skydive a natural-language task | Run ChatGPT, Skydive, the agent and `skydive` **inside the guest**. Running `skydive run` on the host still controls the host. |

Run the target application inside the VM in both cases. Use only one controller at a time.

## When to use a VM

| Situation | Suggested environment | Reason |
|---|---|---|
| You need the keyboard or mouse for other work at the same time | VM | The agent operates the guest desktop. Keep input focus outside its viewer while you work on the host. |
| Repeated tests or long waits for applications | A prepared VM | Keep the test environment open while you work elsewhere. |
| A short one-off check when you can stop typing | Current PC | VM startup, sign-in and file transfer can take longer than the task. |
| Physical GPU performance, camera, USB device or an existing app session matters | The PC with those resources | Virtual hardware and remote display behavior can change the outcome. |
| Documents or accounts are only on the host | Check transfer permissions first | Host file paths and sign-ins are not automatically available to the guest. Transfer only authorized material. |

For recurring work, compare **host time freed** against **setup, data transfer and recovery time**. A slow VM or limited bandwidth may increase display latency. Moving to a VM does not guarantee lower Skydive usage.

## Prerequisites

- The Windows host needs Hyper-V Management Tools, permission to use the local VM and an existing Windows guest. The viewer does not create VMs or change permissions.
- For host control, use `skyvm.exe` installed alongside `skydive.exe`. For Skydive inside the guest, complete the official app setup and approvals there.
- Prefer a dedicated test account and folder. Avoid a VM already in use by another person. Watch in **VMConnect basic session mode**. Avoid enhanced sessions and Remote Desktop (RDP), which can show a different desktop from the one receiving input.
- Choose one command at a time from the repository root in PowerShell 7 on the host.

## Optional Windows 11 VM creation

Skip this section if you already have a suitable VM. The separate creation script previews settings by default. Review them before using `-Create` from a terminal with local Hyper-V management rights.

```powershell
# Preview
.\tools\New-SkydiveVM.ps1

# Only for a new VM. Supply the absolute path to a trusted local Windows ISO.
.\tools\New-SkydiveVM.ps1 -VMName 'Skydive-QA' -IsoPath 'C:\ISO\Windows11.iso' -Create
```

The default name is `Skydive-QA`. The generation 2 VM uses four virtual CPUs, 8 GB of RAM, a virtual TPM (security chip), Secure Boot and a dynamically growing virtual disk capped at 80 GB. Storage uses the Hyper-V default locations. The tool only connects a verified [Default Switch](https://techcommunity.microsoft.com/blog/Virtualization/hyper-v-virtual-machine-gallery-and-networking-improvements/382375). Otherwise it leaves the guest disconnected. Verify internet access inside the guest.

The VM remains off. Check the Windows ISO source and integrity yourself. Omitting the ISO creates a blank VM. The tool does not install Windows, activate a license or sign you in. Use the exact VM name in the viewer commands below and add `-Start` for the first boot.

The script refuses name and path collisions. After a partial failure, inspect the reported VM ID and paths in Hyper-V Manager. Finish configuring the VM manually or choose a new name. The script never deletes partial disks or VMs.

## Choose a display

The viewer uses the current Windows display layout. `-Preview` reports the monitor number, position and size without connecting to a VM.

| Displays | Default placement | Preview |
|---|---|---|
| One | A smaller, regular window on the right, normally half the usable width and 80% of the usable height. The monitor number need not be 1. | Reports the proposed window bounds in the terminal without opening a window. |
| Two | The secondary display is selected automatically. | Reports its work area in the terminal without opening a window. |
| Three or more | Pick a secondary monitor on the display map. | Choose a display and click **Confirm selection** to see the proposed placement in the terminal. |

With multiple displays the primary display is reserved. If a selected monitor disappears, the viewer will not move the VM to the primary display. Even with a single screen, the VM is the input target. Other windows on the host remain in place.

```powershell
# Preview the monitor layout without opening a VM.
.\tools\Watch-SkydiveVM.ps1 -Preview

# List display numbers and coordinates.
.\tools\Watch-SkydiveVM.ps1 -List

# Print placement for a given monitor without opening a window.
.\tools\Watch-SkydiveVM.ps1 -Monitor 3 -DryRun
```

Specify `-Monitor` to bypass the map. Replace 3 in the example with an available number from `-List`. Monitor numbers come from the Windows display device names. Recheck the layout after reconnecting cables.

```powershell
# Use the exact name of a running local VM. The picker opens only with three or more displays.
.\tools\Watch-SkydiveVM.ps1 -VMName 'Skydive-QA'

# Or choose a display by number.
.\tools\Watch-SkydiveVM.ps1 -VMName 'Skydive-QA' -Monitor 3

# Only add -Start if you want to power on an existing VM that is off.
.\tools\Watch-SkydiveVM.ps1 -VMName 'Skydive-QA' -Start
```

Only the newly launched VMConnect window moves into the chosen display's work area, excluding the taskbar. The script verifies **window placement**. It cannot confirm guest sign-in, Skydive readiness or task completion. It will not move other windows when a matching viewer already exists or the display layout changes. If setup fails, it leaves any newly opened viewer or powered-on VM intact.

## First boot from a Windows ISO

1. Use `-Start` when the VM is off. The script opens VMConnect and verifies that its window fits the selected area before powering on the VM. It never restarts an already running guest.
2. For the initial installation, if **Press any key to boot from CD or DVD** appears, promptly click inside VMConnect and press a key once. The script never sends keystrokes or resets the guest. If you miss the prompt, check in Hyper-V Manager that the Windows ISO is attached and the virtual DVD drive is first in the firmware boot order. A blank disk alone cannot start Windows Setup.
3. During subsequent Windows Setup restarts, let the same prompt pass without pressing a key. Setup should continue from the virtual hard disk. Once installation is complete, eject the ISO and confirm that the guest boots from the disk with Windows installed.

## Control a VM from the host with `skyvm`

Run `.\build.ps1 -Tests` followed by `.\install.ps1 -VmOnly` in the repository. This installs the VM tool, skill and license while preserving the existing Skydive executable. If the command is missing from your path, use `& "$HOME\.local\bin\skyvm.exe" Skydive-QA status`.

Replace the example name with your VM's name. **Power on the VM first**, then use a regular PowerShell terminal on the host. The `start` command requests control of a running VM.

```powershell
skyvm Skydive-QA start
skyvm Skydive-QA status
skyvm Skydive-QA frame
```

Approve the Windows administrator prompt once per session. Keep the session window open to send further tasks from the same Windows login session using the same executable. Approval is bound to one VM ID. Other applications running under your account can invoke the same CLI, so use it only with trusted programs.

`frame` saves a 1024×768 PNG of the guest display and returns its path. The agent inspects the image, then sends one action at a time. These examples open the guest's Run dialog, type a sample word and dismiss the dialog without executing anything.

```powershell
skyvm Skydive-QA key win+r
skyvm Skydive-QA type "Hello"
skyvm Skydive-QA key esc
```

`type` accepts one line of up to 100 UTF-16 units. Most letters count as one unit and some emoji count as two. Coordinates start at the **top left of the latest PNG**. To move the guest pointer 300 pixels right and 220 pixels down from that corner, use `skyvm Skydive-QA move 300 220`. Run `skyvm Skydive-QA click 300 220` only after confirming that the intended button is there. Get a fresh image whenever the display size or contents change.

- Local Hyper-V management handles input and images. The controls leave the host keyboard and mouse alone. This connection requires no network and stores no credentials.
- Keep passwords and verification codes out of the clipboard and command arguments. Delete the saved PNGs after review as they may contain sensitive information.
- If a reply is missing, input may already have taken effect. Never retry automatically. Inspect a fresh `frame` first.
- A black image might mean the display is asleep. For an authorized interactive task, move the guest pointer once and inspect a fresh frame. Keyboard layout can affect text. Verify what appeared before submitting it.
- Run `skyvm Skydive-QA stop` or close the session window when finished. Locking or disconnecting the host may end the session. Rebooting or closing the window requires a fresh approval. VM power is managed separately.

[Microsoft virtual display image API](https://learn.microsoft.com/en-us/windows/win32/hyperv_v2/getvirtualsystemthumbnailimage-msvm-virtualsystemmanagementservice) · [Virtual keyboard](https://learn.microsoft.com/en-us/windows/win32/hyperv_v2/msvm-keyboard) · [Virtual mouse](https://learn.microsoft.com/en-us/windows/win32/hyperv_v2/msvm-syntheticmouse)

## While watching

Keep input focus outside the viewer while you work on the host. With default settings, press `Ctrl+Alt+Left Arrow` and move the pointer outside the window to return input to the host. If the desktop is cropped, adjust guest resolution or VMConnect zoom. If you used Skydive in the guest, stop its task and approval session there. Closing the viewer and shutting down the guest are separate actions.

[Microsoft VMConnect guide](https://learn.microsoft.com/en-us/windows-server/virtualization/hyper-v/virtual-machine-connection) · [Official Skydive guide](https://learn.chatgpt.com/docs/features/skydive) · [한국어](vm.ko.md)
