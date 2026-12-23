[CmdletBinding()]
param([ValidateSet('Agent','Git')][string]$Source='Git')
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
function Read-GitValue {
    $value=& git @args
    if ($LASTEXITCODE -ne 0 -or !$value) {throw "git $args failed"}
    return $value
}
Push-Location -LiteralPath $root
try {
    $tree=Read-GitValue write-tree
    $gitDir=Read-GitValue rev-parse --absolute-git-dir
    $receipt=Join-Path $gitDir 'skydive-pretooluse-tree'
    # One timely, matching PreToolUse pass can cover its following Git hook.
    if ($Source -eq 'Git' -and [IO.File]::Exists($receipt)) {
        $age=[DateTime]::UtcNow-[IO.File]::GetLastWriteTimeUtc($receipt)
        $passed=[IO.File]::ReadAllText($receipt)
        [IO.File]::Delete($receipt)
        if ($age.TotalSeconds -ge 0 -and $age.TotalSeconds -lt 120 -and $passed -ceq $tree) {
            Write-Output "[skydive] PreToolUse already tested exact staged tree $tree"
            return
        }
    }
    # Materialize only the files about to be committed. Never build unstaged work here.
    $temp=[IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    $name='skydive-git-'+[guid]::NewGuid().ToString('N')
    $snapshot=Join-Path $temp $name
    $null=New-Item -ItemType Directory -Path $snapshot
    try {
        $prefix=$snapshot.Replace('\','/')+'/'
        & git checkout-index --all "--prefix=$prefix"
        if ($LASTEXITCODE -ne 0) {throw 'Cannot export the Git index.'}
        $build=Join-Path $snapshot 'build.ps1'
        if (![IO.File]::Exists($build)) {throw 'Stage the project, including build.ps1, before committing.'}
        Write-Output "[skydive] $Source regression check $tree"
        & pwsh -NoProfile -NonInteractive -File $build -Tests
        if ($LASTEXITCODE -ne 0) {throw 'Regression checks failed. Commit blocked.'}
        if ((Read-GitValue write-tree) -cne $tree) {throw 'Staged files changed during tests. Run the checks again.'}
        if ($Source -eq 'Agent') { [IO.File]::WriteAllText($receipt,$tree) }
    } finally {
        $item=Get-Item -LiteralPath $snapshot -Force
        if ($item.FullName -ne [IO.Path]::GetFullPath((Join-Path $temp $name)) -or
            $item.Name -ne $name -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Unexpected test directory. Cleanup refused.'
        }
        Remove-Item -LiteralPath $item.FullName -Recurse -Force
    }
} finally { Pop-Location }
