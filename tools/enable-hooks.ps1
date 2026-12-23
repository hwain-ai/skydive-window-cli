# Installs repository-local wrappers only. Keep all existing global/legacy hooks in the chain.
$ErrorActionPreference='Stop'
Push-Location -LiteralPath (Join-Path $PSScriptRoot '..')
try {
    $root=(git rev-parse --show-toplevel)
    if ($LASTEXITCODE -ne 0 -or [IO.Path]::GetFullPath($root) -ne [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))) {
        throw 'Run this script inside the Skydive repository.'
    }
    $dir=(git rev-parse --absolute-git-dir)
    if ($LASTEXITCODE -ne 0) {throw 'No Git metadata.'}
    $hooks="$dir/skydive-hooks"
    $previous=(git config --path --get core.hooksPath)
    if ($previous -eq $hooks) { $previous=git config --local --get skydive.previousHooksPath }
    if (!$previous) {$previous="$dir/hooks"}
    if ($previous -eq $hooks -or $previous -eq '.githooks' -or $previous -eq "$root/.githooks") {
        throw 'Refusing recursive hook configuration.'
    }
    $null=[IO.Directory]::CreateDirectory($hooks)
    $proxy=@'
#!/bin/sh
set -eu
# skydive-worktree-hook-v1
name=$(basename "$0")
prior=$(git config --local --get skydive.previousHooksPath)
if [ -x "$prior/$name" ]; then
    "$prior/$name" "$@"
fi
if [ "$name" = pre-commit ]; then
    exec sh "$(git rev-parse --show-toplevel)/.githooks/pre-commit" "$@"
fi
'@
    $names=@('pre-commit')
    if (Test-Path -LiteralPath $previous -PathType Container) {
        $names+=Get-ChildItem -LiteralPath $previous -File | Where-Object Name -Match '^[a-z]+(-[a-z0-9]+)*$' | Select-Object -ExpandProperty Name
    }
    foreach($name in ($names|Sort-Object -Unique)){
        $target=Join-Path $hooks $name
        if([IO.File]::Exists($target) -and ![IO.File]::ReadAllText($target).Contains('# skydive-worktree-hook-v1')) {
            throw "Preserving existing hook $target"
        }
        [IO.File]::WriteAllText($target,$proxy.Replace([string][char]13,'')+[char]10)
    }
    git config --local skydive.previousHooksPath $previous
    if ($LASTEXITCODE) {throw 'Cannot record previous hooks path.'}
    git config --local core.hooksPath $hooks
    if ($LASTEXITCODE) {throw 'Cannot set repository hooks path.'}
    Write-Output "Skydive hooks $hooks. Forwarding previous hooks in $previous"
} finally {Pop-Location}
