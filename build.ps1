[CmdletBinding()]
param([switch]$Tests)
$ErrorActionPreference='Stop'
$fw=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc=Join-Path $fw 'csc.exe'
if (!(Test-Path -LiteralPath $csc)) { throw 'The x64 .NET Framework compiler is required. / .NET Framework x64 컴파일러가 필요합니다.' }
$out=Join-Path $PSScriptRoot 'build'
[IO.Directory]::CreateDirectory($out) | Out-Null
$stage=Join-Path $out ([guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($stage) | Out-Null
Push-Location -LiteralPath $stage
try {
    # Read the OS type library without registering COM components or installing an SDK.
    & $csc /nologo /platform:x64 /out:ImportUI.exe "$PSScriptRoot\tools\ImportUI.cs"
    if ($LASTEXITCODE) { throw 'ImportUI build failed' }
    & .\ImportUI.exe
    if ($LASTEXITCODE) { throw 'UI Automation import failed' }
    $base=@('Messages','WindowsDesktop','LocalChannel') | ForEach-Object { "$PSScriptRoot\windows\$_.cs" }
    $sources=$base+@(@('Native','Client','TaskStore','Ticket','Options','PayloadFile','ReplyFormat','WindowFrame','GraphicsFrame','Session','Program') | ForEach-Object { "$PSScriptRoot\windows\$_.cs" })
    $vmSources=$base+@(@('VmConsole','VmCommand','VmImage','SkyVm') | ForEach-Object { "$PSScriptRoot\windows\$_.cs" })
    $vmFlags=@('/nologo','/optimize+','/platform:x64','/codepage:65001','/target:exe','/r:System.Management.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll')
    & $csc /out:skyvm.exe @vmFlags @vmSources
    if ($LASTEXITCODE) { throw 'VM client build failed' }
    $common=@('/nologo','/optimize+','/platform:x64','/codepage:65001','/target:exe','/link:UIANative.dll','/r:System.Security.dll','/r:System.Web.Extensions.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll')
    $common+=@(& "$PSScriptRoot\tools\frame-refs.ps1")
    & $csc /out:skydive.exe @common @sources
    if ($LASTEXITCODE) { throw 'CLI build failed' }
    if ($Tests) {
        & $csc /out:upstream.exe /main:Tests @common @sources "$PSScriptRoot\windows\Tests.cs"
        if ($LASTEXITCODE) { throw 'Original tests build failed' }
        & .\upstream.exe
        if ($LASTEXITCODE) { throw 'Original tests failed' }
        $extra=@('AgentTests','WindowFrameTests','ReplyFormatTests','PayloadFileTests') | ForEach-Object { "$PSScriptRoot\tests\$_.cs" }
        & $csc /out:agent.exe /main:AgentTests /define:LOCAL_TESTS @common @sources @extra
        if ($LASTEXITCODE) { throw 'Agent tests build failed' }
        & .\agent.exe
        if ($LASTEXITCODE) { throw 'Agent tests failed' }
        & "$PSScriptRoot\tests\LanguageTests.ps1" -Executable "$stage\skydive.exe"
        & pwsh -NoProfile -NonInteractive -File "$PSScriptRoot\tests\SkillInstallTests.ps1"
        if ($LASTEXITCODE) { throw 'Skill installation tests failed' }
        & "$PSScriptRoot\tests\VmViewerTests.ps1"
        & "$PSScriptRoot\tests\VmProvisionTests.ps1"
        & $csc /out:vmtests.exe /main:VmTests @vmFlags @vmSources "$PSScriptRoot\tests\VmImageTests.cs" "$PSScriptRoot\tests\VmTests.cs"
        if ($LASTEXITCODE) { throw 'VM tests build failed' }
        & .\vmtests.exe
        if ($LASTEXITCODE) { throw 'VM tests failed' }
    }
    foreach($name in 'skydive.exe','skyvm.exe'){
        $target=Join-Path $out $name
        if ([IO.File]::Exists($target)) { [IO.File]::Replace("$stage\$name",$target,[System.Management.Automation.Language.NullString]::Value) }
        else { [IO.File]::Move("$stage\$name",$target) }
        Write-Output $target
    }
} finally {
    Pop-Location
    foreach ($name in 'ImportUI.exe','UIANative.dll','upstream.exe','agent.exe','skydive.exe','skyvm.exe','vmtests.exe') {
        $file=Join-Path $stage $name
        if ([IO.File]::Exists($file)) { [IO.File]::Delete($file) }
    }
    [IO.Directory]::Delete($stage,$false)
}
