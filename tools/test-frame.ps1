[CmdletBinding()]
param([switch]$CompileOnly)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = foreach ($name in 'Messages','WindowsDesktop','Native','TaskStore','Ticket','ReplyFormat','WindowFrame','GraphicsFrame') {
    Join-Path $root "windows\$name.cs"
}
$refs = @('/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Security.dll','/r:System.Web.Extensions.dll')
$refs+=@(& "$PSScriptRoot\frame-refs.ps1")
$stage = Join-Path $root ("build\frame-smoke-" + [Guid]::NewGuid().ToString('N'))
$exe = Join-Path $stage 'FrameSmoke.exe'
[IO.Directory]::CreateDirectory($stage) | Out-Null
try {
    & $csc /nologo /platform:x64 /target:exe /codepage:65001 "/out:$exe" /main:FrameSmoke '/define:LOCAL_TESTS;FRAME_SMOKE' @refs @sources "$root\tests\FrameSmoke.cs"
    if ($LASTEXITCODE) { throw 'Frame test compilation failed.' }
    if ($CompileOnly) {
        Write-Output 'Frame test compiled. No window opened or captured.'
        return
    }
    & $exe
    if ($LASTEXITCODE) { throw 'Frame test failed.' }
} finally {
    if ([IO.File]::Exists($exe)) { [IO.File]::Delete($exe) }
    [IO.Directory]::Delete($stage, $false)
}
