[CmdletBinding()]
param(
    [switch]$VmOnly,
    [switch]$UpdateSkills,
    [ValidateSet('ko','en')][string]$SkillLanguage
)
$ErrorActionPreference='Stop'
$uiLanguage=if ($env:SKYDIVE_LANG) { $env:SKYDIVE_LANG } else { [Globalization.CultureInfo]::CurrentUICulture.TwoLetterISOLanguageName }
function Get-SetupMessage([string]$Ko,[string]$En) {
    if ($uiLanguage -eq 'ko') {return $Ko}
    return $En
}
$bin=Join-Path $HOME '.local\bin'
$skills=@('skyvm')
if(!$VmOnly){$skills+='skydive'}
$dirs=@((Join-Path $HOME '.agents'),(Join-Path $HOME '.agents\skills'))
$files=@()
if(!$UpdateSkills){
    $dirs+=(Join-Path $HOME '.local'),$bin
    $files+=@{Source='LICENSE'; Destination=(Join-Path $bin 'skydive.LICENSE')}
}
foreach($name in $skills){
    if(!$UpdateSkills){$files+=@{Source="build\$name.exe"; Destination=(Join-Path $bin "$name.exe")}}
    $dir=Join-Path $HOME ".agents\skills\$name"
    $dirs+=$dir,(Join-Path $dir 'references')
}
foreach($dir in $dirs) {
    if ((Test-Path -LiteralPath $dir) -and ((Get-Item -LiteralPath $dir -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {throw (Get-SetupMessage "연결 폴더를 변경하지 않습니다. $dir" "Cannot install through a linked directory. $dir")}
}

# Read the language from installed entry points, never from the current conversation.
function Assert-RegularFile([string]$Path) {
    $current=Get-Item -LiteralPath $Path -Force
    if ($current.PSIsContainer -or ($current.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw (Get-SetupMessage "연결 파일이나 폴더를 변경하지 않습니다. $Path" "Refusing linked file or directory: $Path")
    }
}
$base=Join-Path $HOME '.agents\skills'
if (!$SkillLanguage) {
    $saved=foreach ($name in $skills) {
        $entry=Join-Path $base "$name\SKILL.md"
        if (Test-Path -LiteralPath $entry) {
            Assert-RegularFile $entry
            $head=Get-Content -LiteralPath $entry -TotalCount 7
            if (($head -join [char]10) -match '(?m)^  language: (ko|en)$') { $Matches[1] }
        }
    }
    $choices=@($saved | Sort-Object -Unique)
    if ($choices.Count -gt 1) {
        throw (Get-SetupMessage '기존 스킬 언어가 다릅니다. -SkillLanguage ko 또는 en을 지정하세요.' 'Different installed languages. Specify -SkillLanguage ko or en.')
    }
    if ($choices.Count) { $SkillLanguage=$choices[0] }
}
if (!$SkillLanguage) {
    $default=if ($uiLanguage -eq 'ko') {'ko'} else {'en'}
    $interactive=[Environment]::UserInteractive -and ![Console]::IsInputRedirected -and
        !([Environment]::GetCommandLineArgs() -match '^-(NonInteractive|NonI)$') -and !$env:CI
    if (!$interactive) { $SkillLanguage=$default }
    while (!$SkillLanguage) {
        $answer=Read-Host "스킬 언어 / Skill language (1 = 한국어, 2 = English) [$default]"
        if ($null -eq $answer) {throw 'Specify -SkillLanguage ko or en.'}
        $choice=$answer.Trim()
        if (!$choice) { $SkillLanguage=$default }
        elseif ($choice -in '1','ko','한국어','한글') { $SkillLanguage='ko' }
        elseif ($choice -in '2','en','English','영어') { $SkillLanguage='en' }
        else { Write-Host '1 또는 2를 선택하세요. Choose 1 or 2.' }
    }
}
$SkillLanguage=$SkillLanguage.ToLowerInvariant()
$other=if ($SkillLanguage -eq 'ko') {'en'} else {'ko'}
$inactive=@()
foreach ($name in $skills) {
    $dir=Join-Path $base $name
    $guide="references\$SkillLanguage.md"
    $files+=@{Source=".agents\skills\$name\$guide"; Destination=(Join-Path $dir $guide)}
    $files+=@{Source=".agents\skills\$name\SKILL.$SkillLanguage.md"; Destination=(Join-Path $dir 'SKILL.md')}
    $unused=Join-Path $dir "references\$other.md"
    if ($UpdateSkills -and (Test-Path -LiteralPath $unused)) {
        Assert-RegularFile $unused
        $inactive+=$unused
    }
}
Write-Output "Skill language: $SkillLanguage"
foreach($exe in $files | Where-Object Source -like '*.exe') {
    $command=[IO.Path]::GetFileNameWithoutExtension($exe.Source)
    $old=Get-Command $command -All -ErrorAction SilentlyContinue
    if ($old | Where-Object Source -ne $exe.Destination) {throw (Get-SetupMessage "다른 $command 명령을 보존합니다." "Another $command command already exists. Its files have been preserved.")}
}
foreach($item in $files) {
    $item.Source=Join-Path $PSScriptRoot $item.Source
    $item.Hash=(Get-FileHash -LiteralPath $item.Source).Hash
    if (Test-Path -LiteralPath $item.Destination) {
        Assert-RegularFile $item.Destination
        $item.Original=(Get-FileHash -LiteralPath $item.Destination).Hash
        if (!$UpdateSkills -and $item.Original -ne $item.Hash) {
            throw (Get-SetupMessage "기존 파일 보존 $($item.Destination)" "Preserved existing file $($item.Destination)")
        }
    }
}
foreach ($item in $files) {
    $path=$item.Destination
    if (![IO.File]::Exists($path)) {
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path)) | Out-Null
        [IO.File]::Copy($item.Source,$path,$false)
    } elseif ($UpdateSkills -and $item.Original -ne $item.Hash) {
        $temp=$path+'.'+[guid]::NewGuid().ToString('N')
        $backup=$temp+'.bak'
        [IO.File]::Copy($item.Source,$temp,$false)
        try {
            if((Get-FileHash -LiteralPath $path).Hash -ne $item.Original){throw "File changed: $path"}
            [IO.File]::Replace($temp,$path,$backup)
            Write-Output (Get-SetupMessage "이전 스킬 백업 $backup" "Previous skill saved to $backup")
        } finally {
            if([IO.File]::Exists($temp)){[IO.File]::Delete($temp)}
        }
    }
    if ((Get-FileHash -LiteralPath $path).Hash -ne $item.Hash) {throw (Get-SetupMessage "복사 확인 실패 $path" "File verification failed for $path")}
    Write-Output $path
}
# Archive only after all replacement files are installed and verified.
foreach ($path in $inactive) {
    Assert-RegularFile $path
    $backup=$path+'.'+[guid]::NewGuid().ToString('N')+'.bak'
    [IO.File]::Move($path,$backup)
    Write-Output (Get-SetupMessage "이전 안내 백업 $backup" "Previous guide saved to $backup")
}
foreach($exe in $files | Where-Object Destination -like '*.exe'){
    & $exe.Destination --version
    if ($LASTEXITCODE) {throw (Get-SetupMessage '버전 확인 실패' 'Version check failed.')}
}
