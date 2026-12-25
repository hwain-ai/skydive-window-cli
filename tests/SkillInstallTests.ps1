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
    # A project entry point can be discovered before the installed skill.
    foreach ($name in 'skydive','skyvm') {
        foreach ($folder in '.agents','.claude') {
            $file=Join-Path $root "$folder\skills\$name\SKILL.md"
            $text=Get-Content -LiteralPath $file -Raw
            if (!$text.Contains("~/.agents/skills/$name/SKILL.md") -or $text -match '[가-힣]') {
                throw "Project entry must defer to the installed language without Korean prompts: $file"
            }
        }
    }
    function Assert-InstalledLanguage([string]$Name,[string]$Language) {
        $dir=Join-Path $base $Name
        $src=Join-Path $root ".agents\skills\$Name"
        $entry=Join-Path $dir 'SKILL.md'
        $guide="references\$Language.md"
        if ((Get-FileHash -LiteralPath $entry).Hash -ne (Get-FileHash -LiteralPath (Join-Path $src "SKILL.$Language.md")).Hash -or
            (Get-FileHash -LiteralPath (Join-Path $dir $guide)).Hash -ne (Get-FileHash -LiteralPath (Join-Path $src $guide)).Hash) {
            throw "$Name does not use the requested $Language files."
        }
        $refs=@(Get-ChildItem -LiteralPath (Join-Path $dir 'references') -File -Filter '*.md')
        if ($refs.Count -ne 1 -or !(Select-String -LiteralPath $entry -SimpleMatch "references/$Language.md" -Quiet)) {
            throw "$Name must link to one installed guide."
        }
        foreach ($file in $entry,$refs[0].FullName) {
            $korean=(Get-Content -LiteralPath $file -Raw) -match '[가-힣]'
            if ($korean -ne ($Language -eq 'ko')) {throw "Wrong language: $file"}
        }
    }

    $env:SKYDIVE_LANG='ko'
    $english=& $install -UpdateSkills -VmOnly -SkillLanguage en
    if ($english -notcontains 'Selected skill language is English.' -or $english -notcontains 'Skills updated. Start a new chat with your agent.') {
        throw 'Explicit English choice must control subsequent setup messages.'
    }
    if (Test-Path -LiteralPath (Join-Path $base 'skydive')) {throw 'VM-only installed Skydive.'}
    Assert-InstalledLanguage skyvm en
    $entry=Join-Path $base 'skyvm\SKILL.md'
    # Simulate an earlier bilingual installation with a user edit.
    [IO.File]::WriteAllText($entry,'old instructions')
    [IO.File]::WriteAllText((Join-Path $base 'skyvm\references\ko.md'),'old guide')
    & $install -UpdateSkills -SkillLanguage en | Out-Null
    foreach ($s in 'skyvm','skydive') { Assert-InstalledLanguage $s en }
    $backups=@(Get-ChildItem -LiteralPath $base -Filter '*.bak' -Recurse -File)
    $content=@($backups | ForEach-Object { [IO.File]::ReadAllText($_.FullName) })
    if ($backups.Count -ne 2 -or 'old instructions' -notin $content -or 'old guide' -notin $content) {
        throw 'Previous entry and guide were not preserved.'
    }

    & $install -UpdateSkills -SkillLanguage ko | Out-Null
    foreach ($s in 'skyvm','skydive') { Assert-InstalledLanguage $s ko }
    $env:SKYDIVE_LANG='en'
    $korean=& $install -UpdateSkills
    if ($korean -notcontains '선택한 스킬 언어는 한국어입니다.') {throw 'The saved language must control setup messages.'}
    foreach ($s in 'skyvm','skydive') { Assert-InstalledLanguage $s ko }
    $count=@(Get-ChildItem -LiteralPath $base -Filter '*.bak' -Recurse -File).Count
    if ($count -ne 6) {throw 'Reinstallation should not create extra backups.'}

    & $install -UpdateSkills -VmOnly -SkillLanguage en | Out-Null
    Assert-InstalledLanguage skyvm en
    Assert-InstalledLanguage skydive ko
    $rejected=$false
    try { & $install -UpdateSkills | Out-Null } catch { $rejected=$_.Exception.Message -like '*-SkillLanguage*' }
    if (!$rejected) {throw 'Conflicting preferences require an explicit selection.'}
    & $install -UpdateSkills -SkillLanguage en | Out-Null
    foreach ($s in 'skyvm','skydive') { Assert-InstalledLanguage $s en }
    if(Test-Path -LiteralPath (Join-Path $profileDir '.local')) { throw 'Unexpected binary installation.' }
    Write-Output 'PASS: one selected language, VM-only, migration, backups, switches, saved preference, repeat install.'
} finally {
    Set-Variable -Name HOME -Value $previousHome -Force
    $temp=Get-Item -LiteralPath $profileDir -Force
    if($temp.Parent.FullName -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath()) -and
       $temp.Name -like 'skydive-skill-test-*' -and !($temp.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        Remove-Item -LiteralPath $temp.FullName -Recurse -Force
    } else {throw 'Refusing cleanup outside the temporary test directory.'}
}
