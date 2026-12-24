# Run in its own PowerShell process. Never install into the user's profile.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$install=Join-Path $root 'install.ps1'
$profileDir=[IO.Directory]::CreateTempSubdirectory('skydive-skill-test-').FullName
$previousHome=$HOME
try {
    Set-Variable -Name HOME -Value $profileDir -Force
    if ($HOME -ne $profileDir -or $HOME -eq $previousHome) { throw 'Test profile not isolated.' }
    $base=Join-Path $profileDir '.agents\skills'
    & $install -UpdateSkills -VmOnly | Out-Null
    if (Test-Path -LiteralPath (Join-Path $base 'skydive')) {throw 'VM-only installed Skydive.'}
    $entry=Join-Path $base 'skyvm\SKILL.md'
    [IO.File]::WriteAllText($entry,'old instructions')
    & $install -UpdateSkills | Out-Null
    & $install -UpdateSkills | Out-Null
    if(Test-Path -LiteralPath (Join-Path $profileDir '.local')) { throw 'Unexpected binary installation.' }
    $backups=@(Get-ChildItem -LiteralPath $base -Filter '*.bak' -Recurse -File)
    if($backups.Count -ne 1 -or [IO.File]::ReadAllText($backups[0].FullName) -cne 'old instructions') {
        throw 'Changed skill should be backed up exactly once.'
    }
    foreach ($skill in 'skyvm','skydive') {
        foreach ($name in 'SKILL.md','references\ko.md','references\en.md') {
            $source=Join-Path $root ".agents\skills\$skill\$name"
            $copy=Join-Path $base "$skill\$name"
            if((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $copy).Hash){
                throw "Skill installation mismatch: $copy"
            }
        }
    }
    Write-Output 'PASS: VM-only and bilingual skills, upgrade backup, repeat installation, no binary changes.'
} finally {
    Set-Variable -Name HOME -Value $previousHome -Force
    $temp=Get-Item -LiteralPath $profileDir -Force
    if($temp.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath()) -and
       $temp.Name -like 'skydive-skill-test-*' -and !($temp.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        Remove-Item -LiteralPath $temp.FullName -Recurse -Force
    } else {throw 'Refusing cleanup outside the temporary test directory.'}
}
