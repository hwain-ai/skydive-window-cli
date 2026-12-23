[CmdletBinding()]
param([switch]$VmOnly)
$ErrorActionPreference='Stop'
$uiLanguage=if ($env:SKYDIVE_LANG) { $env:SKYDIVE_LANG } else { [Globalization.CultureInfo]::CurrentUICulture.TwoLetterISOLanguageName }
function Get-SetupMessage([string]$Ko,[string]$En) {
    if ($uiLanguage -eq 'ko') {return $Ko}
    return $En
}
$bin=Join-Path $HOME '.local\bin'
$skill=Join-Path $HOME '.agents\skills\skydive'
$vmSkill=Join-Path $HOME '.agents\skills\skyvm'
$files=@(
    @{Source='build\skydive.exe'; Destination=(Join-Path $bin 'skydive.exe')},
    @{Source='build\skyvm.exe'; Destination=(Join-Path $bin 'skyvm.exe')},
    @{Source='.agents\skills\skyvm\SKILL.md'; Destination=(Join-Path $vmSkill 'SKILL.md')},
    @{Source='LICENSE'; Destination=(Join-Path $bin 'skydive.LICENSE')},
    @{Source='.agents\skills\skydive\SKILL.md'; Destination=(Join-Path $skill 'SKILL.md')}
)
if($VmOnly){$files=@($files | Where-Object Source -in 'build\skyvm.exe','.agents\skills\skyvm\SKILL.md','LICENSE')}
$dirs=@((Join-Path $HOME '.local'),$bin,(Join-Path $HOME '.agents'),(Join-Path $HOME '.agents\skills'),$vmSkill)
if(!$VmOnly){$dirs+=$skill}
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
        if (($current.Attributes -band [IO.FileAttributes]::ReparsePoint) -or (Get-FileHash -LiteralPath $item.Destination).Hash -ne $item.Hash) {
            throw (Get-SetupMessage "기존 파일 보존 $($item.Destination)" "Preserved existing file $($item.Destination)")
        }
    }
}
foreach ($item in $files) {
    $path=$item.Destination
    if (![IO.File]::Exists($path)) {
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path)) | Out-Null
        [IO.File]::Copy($item.Source,$path,$false)
    }
    if ((Get-FileHash -LiteralPath $path).Hash -ne $item.Hash) {throw (Get-SetupMessage "복사 확인 실패 $path" "File verification failed for $path")}
    Write-Output $path
}
foreach($exe in $files | Where-Object Destination -like '*.exe'){
    & $exe.Destination --version
    if ($LASTEXITCODE) {throw (Get-SetupMessage '버전 확인 실패' 'Version check failed.')}
}
