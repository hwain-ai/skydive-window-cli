# View the Skydive VM on one or more monitors

Use a Windows virtual machine (VM) as a separate work computer. Run ChatGPT, Skydive, the target application, the agent and the CLI **inside the guest**. On your physical PC, watch that desktop through VMConnect, the Hyper-V viewer. A second monitor alone still shares the host's mouse and keyboard.

## When to use a VM

| Situation | Suggested environment | Reason |
|---|---|---|
| You need the keyboard or mouse for other work at the same time | VM | Skydive works on the guest desktop. Keep input focus outside its viewer while you work on the host. |
| Repeated tests or long waits for applications | A prepared VM | Keep the test environment open while you work elsewhere. |
| A short one-off check when you can stop typing | Current PC | VM startup, sign-in and file transfer can take longer than the task. |
| Physical GPU performance, camera, USB device or an existing app session matters | The PC with those resources | Virtual hardware and remote display behavior can change the outcome. |
| Documents or accounts are only on the host | Check transfer permissions first | Host file paths and sign-ins are not automatically available to the guest. Transfer only authorized material. |

For recurring work, compare **host time freed** against **setup, data transfer and recovery time**. A slow VM or limited bandwidth may increase display latency. Moving to a VM does not guarantee lower Skydive usage.

## Prerequisites

- The Windows host needs Hyper-V Management Tools, permission to use the local VM and an existing Windows guest. The viewer does not create VMs or change permissions.
- Verify that the official Skydive app and CLI work inside the guest. Complete setup and start any approval session there. Running `skydive run` on the host still controls the host.
- Prefer a dedicated test account and folder. Try a basic session first. In enhanced sessions, review shared resources such as clipboard and drive redirection. Avoid a VM already in use by another person.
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

With multiple displays the primary display is reserved. If a selected monitor disappears, the viewer will not move the VM to the primary display. Even when sharing a single screen, **run the agent and Skydive inside the guest**. Other windows on the host remain in place.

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

## While watching

Click inside the viewer only to control the guest yourself. With default settings, press `Ctrl+Alt+Left Arrow` and move the pointer outside the window to return input to the host. If the desktop is cropped or the viewer cannot fit, adjust guest resolution or VMConnect zoom. Do not assume automation will continue after locking, disconnecting or minimizing. When done, stop the task and approval session in the guest. Closing the viewer and shutting down the guest are separate actions.

[Microsoft VMConnect guide](https://learn.microsoft.com/en-us/windows-server/virtualization/hyper-v/virtual-machine-connection) · [Official Skydive guide](https://learn.chatgpt.com/docs/features/skydive) · [한국어](vm.ko.md)
