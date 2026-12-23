# No changes to the real repository. Both failing commits below run in a fresh scratch repository.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$base=[IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$name='skydive-hook-test-'+[guid]::NewGuid().ToString('N')
$fixture=Join-Path $base $name
$null=New-Item -ItemType Directory -Path $fixture
function Test-HookCommand([string]$Command,[int]$Expected,[string]$Tool='Bash'){
    $payload=@{hook_event_name='PreToolUse';tool_name=$Tool;tool_input=@{command=$Command}}|ConvertTo-Json -Compress
    $payload | pwsh -NoProfile -NonInteractive -File tools/pre-tool-use.ps1
    if ($LASTEXITCODE -ne $Expected){throw "Unexpected hook exit for $Command ($LASTEXITCODE)."}
}
function Test-GitCommit([bool]$ExpectedSuccess) {
    git commit -q -m 'Synthetic regression test'
    if (($LASTEXITCODE -eq 0) -ne $ExpectedSuccess){throw "Unexpected commit result $LASTEXITCODE"}
}
Push-Location -LiteralPath $fixture
try {
    git init -q
    if ($LASTEXITCODE) { throw 'Test git init failed' }
    git config --local user.name 'Regression test'
    git config --local user.email 'test@example.invalid'
    git config --local commit.gpgSign false
    git config --local core.hooksPath '.git/hooks'
    $null=New-Item -ItemType Directory -Path 'tools','.githooks'
    foreach($path in 'tools/enable-hooks.ps1','tools/check-staged.ps1','tools/pre-tool-use.ps1','.githooks/pre-commit'){
        Copy-Item -LiteralPath (Join-Path $root $path) -Destination $path
    }
    & ./tools/enable-hooks.ps1
    Set-Content -LiteralPath build.ps1 -Value 'param([switch]$Tests); throw "intentional fixture failure"'
    git add -- build.ps1
    # An unstaged fix must not cause the staged failure to be ignored.
    Set-Content -LiteralPath build.ps1 -Value 'param([switch]$Tests); if (!$Tests) {throw "missing -Tests"}'
    Test-HookCommand 'git status' 0
    Test-HookCommand 'git commit -m sample' 2
    Test-HookCommand 'git -C "some project" -c commit.gpgSign=false commit' 2 'PowerShell'
    Test-GitCommit $false
    git add -- build.ps1
    Test-HookCommand 'git.exe commit -m pass' 0
    # A changed staged tree invalidates the agent receipt.
    Set-Content -LiteralPath build.ps1 -Value 'exit 17'
    git add -- build.ps1
    Test-GitCommit $false
    Set-Content -LiteralPath build.ps1 -Value 'param([switch]$Tests); if (!$Tests) {throw "missing -Tests"}'
    git add -- build.ps1
    Test-HookCommand 'git commit -m pass' 0
    Test-GitCommit $true
    if ((git rev-list --count HEAD) -ne '1') {throw 'Unexpected commit count.'}
    Write-Output 'PASS: non-commit ignored, two agent denials, staged failure blocked, stale receipt rejected, matching commit passed.'
} finally {
    Pop-Location
    $item=Get-Item -LiteralPath $fixture -Force
    if ($item.FullName -ne [IO.Path]::GetFullPath((Join-Path $base $name)) -or $item.Name -ne $name -or
        ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {throw 'Unexpected test directory.'}
    Remove-Item -LiteralPath $item.FullName -Recurse -Force
}
