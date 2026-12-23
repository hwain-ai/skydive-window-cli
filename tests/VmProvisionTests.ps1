#requires -Version 5.1
# Local-only validation. No Hyper-V cmdlet or desktop task is invoked.
$ErrorActionPreference='Stop'
$source=Join-Path $PSScriptRoot '..\tools\New-SkydiveVM.ps1'
. $source
function Assert-VmProvisionTest([bool]$Ok,[string]$Label) {if(!$Ok){throw "Failed: $Label"}}
function Assert-VmProvisionReject([scriptblock]$Action) {
    try {& $Action | Out-Null} catch {return}
    throw "Expected rejection: $Action"
}
$plan=& $source
Assert-VmProvisionTest ($plan.Mode -eq 'Preview' -and !$plan.StartVM -and !$plan.InstallWindows -and !$plan.IsoPath) 'no side effects by default'
Assert-VmProvisionTest ($plan.ProcessorCount -eq 4 -and $plan.MemoryBytes -eq 8GB -and $plan.DiskBytes -eq 80GB) 'hardware'
Assert-VmProvisionTest ($plan.Generation -eq 2 -and $plan.VirtualTPM -and $plan.AutomaticStartAction -eq 'Nothing') 'Gen2 TPM and startup'
Assert-SkydiveVmName 'Skydive-QA'
foreach($bad in 'CON','com1','..','VM*','..\foo','a/b',' VM','VM.','-Switch','X:Y','a"b') {
    Assert-VmProvisionReject {Assert-SkydiveVmName $bad}
}
Assert-VmProvisionReject {Get-SkydiveIso '\\server\share\Windows.iso'}
Assert-VmProvisionReject {Get-SkydiveIso $source}
$valid=[pscustomobject]@{Name='Default Switch';Id=[guid]'c08cb7b8-9b3c-408e-8e30-5e16a3aeb444';SwitchType='Internal'}
$other=[pscustomobject]@{Name='Default Switch';Id=[guid]::NewGuid();SwitchType='Internal'}
Assert-VmProvisionTest ((Select-SkydiveDefaultSwitch @($valid,$other)).Id -eq $valid.Id) 'default switch only'
Assert-VmProvisionTest ($null -eq (Select-SkydiveDefaultSwitch @($other))) 'do not trust the name'
Assert-VmProvisionTest ($null -eq (Select-SkydiveDefaultSwitch @($valid,$valid))) 'ambiguous network'
$valid.SwitchType='External'
Assert-VmProvisionTest ($null -eq (Select-SkydiveDefaultSwitch @($valid))) 'no external adapter'
$base=Join-Path $PSScriptRoot ([guid]::NewGuid().ToString('N'))
$mock=@([pscustomobject]@{Name='skydive-QA'})
Assert-SkydiveFreeTarget $plan @() $base "$base.vhdx" 100GB
Assert-VmProvisionReject {Assert-SkydiveFreeTarget $plan $mock $base "$base.vhdx" 100GB}
Assert-VmProvisionReject {Assert-SkydiveFreeTarget $plan @() $base "$base.vhdx" 79GB}
Assert-VmProvisionReject {Assert-SkydiveFreeTarget $plan @() $PSScriptRoot "$base.vhdx" 100GB}
Assert-VmProvisionReject {Assert-SkydiveFreeTarget $plan @() $base $source 100GB}
Write-Output 'PASS: VM preview, local names and media, switch identity, resource sizing and collision guards.'
