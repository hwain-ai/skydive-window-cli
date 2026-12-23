#requires -Version 5.1
# Local, create-only provisioning. A preview does not load Hyper-V or request elevation.
[CmdletBinding(SupportsShouldProcess)]
param(
    [Alias('Name')][string]$VMName='Skydive-QA',
    [Alias('ISO')][string]$IsoPath,
    [switch]$Create
)
$ErrorActionPreference='Stop'

function Assert-SkydiveVmName([string]$Name) {
    if($Name -notmatch '^[\p{L}\p{Nd}_][\p{L}\p{Nd}_. -]{0,63}\z' -or
       $Name -ne $Name.TrimEnd(' ','.') -or $Name -match '^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)'){
        throw 'Use a simple VM name without paths, wildcards or device names.'
    }
}

function Get-SkydiveLocalPath([string]$Value) {
    if($Value -notmatch '^[a-z]:\\' -or $Value.Substring(2) -match '[:*?]' -or $Value.Contains('/')){
        throw 'Use an absolute local drive path.'
    }
    $full=[IO.Path]::GetFullPath($Value)
    $drive=[IO.DriveInfo]::new([IO.Path]::GetPathRoot($full))
    if ($drive.DriveType -ne 'Fixed' -or !$drive.IsReady){throw "A local fixed disk is required: $full"}
    # Refuse junctions and symlinks, including those higher up the path.
    $part=$full
    while($part) {
        if (Test-Path -LiteralPath $part) {
            $item=Get-Item -LiteralPath $part -Force
            if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Linked paths are unsupported: $part"}
        }
        $part=[IO.Path]::GetDirectoryName($part)
    }
    return $full
}

function Get-SkydiveIso([string]$Value) {
    if ([string]::IsNullOrEmpty($Value)){return $null}
    $full=Get-SkydiveLocalPath $Value
    if([IO.Path]::GetExtension($full) -ne '.iso' -or !(Test-Path -LiteralPath $full -PathType Leaf) -or
        (Get-Item -LiteralPath $full -Force).Length -eq 0){
        throw 'Specify an existing non-empty local Windows ISO file.'
    }
    return $full
}

function Select-SkydiveDefaultSwitch($Switches) {
    # Microsoft documents this stable ID for the managed Default Switch.
    $matchesById=@($Switches | Where-Object { $_.Id -eq [guid]'c08cb7b8-9b3c-408e-8e30-5e16a3aeb444' })
    if ($matchesById.Count -eq 1 -and $matchesById[0].SwitchType -eq 'Internal') {return $matchesById[0]}
    return $null
}

function Assert-SkydiveFreeTarget($Plan,$Existing,[string]$Config,[string]$Disk,[long]$FreeBytes) {
    if (@($Existing | Where-Object Name -eq $Plan.VMName).Count) {throw 'This VM name already exists. No changes made.'}
    foreach($target in $Config,$Disk) {
        if (Test-Path -LiteralPath $target) {throw "Already exists. Nothing overwritten: $target"}
    }
    if ($FreeBytes -lt $Plan.DiskBytes) {throw 'Insufficient space for the virtual disk to grow to its maximum size.'}
}

if ($MyInvocation.InvocationName -eq '.') {return}
Assert-SkydiveVmName $VMName
$media=Get-SkydiveIso $IsoPath
$plan=[pscustomobject]@{
    Mode='Preview'; VMName=$VMName; Generation=2; ProcessorCount=4; MemoryBytes=8GB
    DiskBytes=80GB; DiskType='Dynamic VHDX'; Storage='Hyper-V defaults'
    SecureBoot='MicrosoftWindows'; VirtualTPM=$true; AutomaticStartAction='Nothing'
    Network='Verified Hyper-V Default Switch only, otherwise disconnected'
    IsoPath=$media; InstallWindows=$false; StartVM=$false
}
if(!$Create -or !$PSCmdlet.ShouldProcess($VMName,'Create a new powered-off Hyper-V VM')) {return $plan}

Import-Module Hyper-V -ErrorAction Stop
$server=Hyper-V\Get-VMHost -ErrorAction Stop
$configRoot=Get-SkydiveLocalPath $server.VirtualMachinePath
$diskRoot=Get-SkydiveLocalPath $server.VirtualHardDiskPath
$config=Join-Path $configRoot $VMName
$disk=Join-Path $diskRoot "$VMName.vhdx"
$drive=[IO.DriveInfo]::new([IO.Path]::GetPathRoot($disk))
$existing=@(Hyper-V\Get-VM -ErrorAction Stop)
Assert-SkydiveFreeTarget $plan $existing $config $disk $drive.AvailableFreeSpace
$network=Select-SkydiveDefaultSwitch @(Hyper-V\Get-VMSwitch -ErrorAction Stop)
if(!$network) {Write-Warning 'Default Switch unavailable or ambiguous. The new VM will be disconnected.'}

$phase='Create VM'
$identity='not yet returned'
try {
    $machine=Hyper-V\New-VM -Name $VMName -Path $config -Generation $plan.Generation -MemoryStartupBytes $plan.MemoryBytes -NewVHDPath $disk -NewVHDSizeBytes $plan.DiskBytes -ErrorAction Stop
    $identity=$machine.Id
    $phase='Configure CPU and startup'
    Hyper-V\Set-VM -VM $machine -ProcessorCount $plan.ProcessorCount -StaticMemory -AutomaticStartAction Nothing -ErrorAction Stop

    $phase='Enable Secure Boot and virtual TPM'
    Hyper-V\Set-VMFirmware -VM $machine -EnableSecureBoot On -SecureBootTemplate MicrosoftWindows -ErrorAction Stop
    Hyper-V\Set-VMKeyProtector -VM $machine -NewLocalKeyProtector -ErrorAction Stop
    Hyper-V\Enable-VMTPM -VM $machine -ErrorAction Stop

    if($media) {
        $phase='Attach Windows ISO'
        $dvd=Hyper-V\Add-VMDvdDrive -VM $machine -Path $media -Passthru -ErrorAction Stop
        Hyper-V\Set-VMFirmware -VM $machine -FirstBootDevice $dvd -ErrorAction Stop
    }

    $phase='Configure VM adapter'
    $adapter=@(Hyper-V\Get-VMNetworkAdapter -VM $machine -ErrorAction Stop)
    if ($adapter.Count -ne 1) {throw 'Expected one VM network adapter.'}
    if ($network) {
        Hyper-V\Connect-VMNetworkAdapter -VMNetworkAdapter $adapter[0] -VMSwitch $network -ErrorAction Stop
    } elseif ($adapter[0].SwitchName) {
        Hyper-V\Disconnect-VMNetworkAdapter -VMNetworkAdapter $adapter[0] -ErrorAction Stop
    }

    $phase='Verify configuration'
    $vm=Hyper-V\Get-VM -Id $identity -ErrorAction Stop
    $firmware=Hyper-V\Get-VMFirmware -VM $vm -ErrorAction Stop
    $security=Hyper-V\Get-VMSecurity -VM $vm -ErrorAction Stop
    $vhd=Hyper-V\Get-VHD -Path $disk -ErrorAction Stop
    $nic=Hyper-V\Get-VMNetworkAdapter -VM $vm -ErrorAction Stop
    if ($vm.State -ne 'Off' -or $vm.Generation -ne $plan.Generation -or $vm.MemoryStartup -ne $plan.MemoryBytes -or
        $vm.ProcessorCount -ne $plan.ProcessorCount -or $vm.AutomaticStartAction -ne 'Nothing' -or
        $firmware.SecureBoot -ne 'On' -or !$security.TpmEnabled -or $vhd.Size -ne $plan.DiskBytes -or
        $vhd.VhdType -ne 'Dynamic' -or ($network -and $nic.SwitchId -ne $network.Id) -or (!$network -and $nic.SwitchName)) {
        throw 'The created VM did not match the requested configuration.'
    }
    if ($media -and (Hyper-V\Get-VMDvdDrive -VM $vm -ErrorAction Stop).Path -ne $media) {throw 'ISO verification failed.'}
    $plan.Mode='Created'
    $plan.Storage=$disk
    $plan.Network=if($network){$network.Name}else{'Disconnected'}
    $plan | Add-Member -NotePropertyMembers @{Id=$identity;State=[string]$vm.State;ConfigurationPath=$vm.Path} -PassThru
} catch {
    throw "Provisioning stopped at '$phase'. $($_.Exception.Message) Inspect '$VMName' ($identity) in Hyper-V Manager and check '$config' and '$disk' before retrying. Partial files and VMs are preserved."
}
