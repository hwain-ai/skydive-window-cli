[CmdletBinding()]
param([switch]$VmOnly, [switch]$UpdateSkills)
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
    # Install the guides before linking to them from the entry point.
    foreach($file in 'references\ko.md','references\en.md','SKILL.md'){
        $files+=@{Source=".agents\skills\$name\$file"; Destination=(Join-Path $dir $file)}
    }
}
foreach($dir in $dirs) {
    if ((Test-Path -LiteralPath $dir) -and ((Get-Item -LiteralPath $dir -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {throw (Get-SetupMessage "연결 폴더를 변경하지 않습니다. $dir" "Cannot install through a linked directory. $dir")}
}
foreach($exe in $files | Where-Object Source -like '*.exe') {
    $command=[IO.Path]::GetFileNameWithoutExtension($exe.Source)
    $old=Get-Command $command -All -ErrorAction SilentlyContinue
    if ($old | Where-Object Source -ne $exe.Destination) {throw (Get-SetupMessage "다른 $command 명령을 보존합니다." "Another $command command already exists. Its files have been preserved.")}
}
foreach($item in $files) {
    $item.Source=Join-Path $PSScriptRoot $item.Source
    $item.Hash=(Get-FileHash -LiteralPath $item.Source).Hash
    if (Test-Path -LiteralPath $item.Destination) {
        $current=Get-Item -LiteralPath $item.Destination -Force
        if ($current.PSIsContainer -or ($current.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw (Get-SetupMessage "연결 파일이나 폴더를 변경하지 않습니다. $current" "Refusing linked file or directory: $current")
        }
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
foreach($exe in $files | Where-Object Destination -like '*.exe'){
    & $exe.Destination --version
    if ($LASTEXITCODE) {throw (Get-SetupMessage '버전 확인 실패' 'Version check failed.')}
}
