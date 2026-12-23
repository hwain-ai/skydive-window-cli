[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$bin=Join-Path $HOME '.local\bin'
$skill=Join-Path $HOME '.agents\skills\skydive'
$files=@(
    @{Source='build\skydive.exe'; Destination=(Join-Path $bin 'skydive.exe')},
    @{Source='LICENSE'; Destination=(Join-Path $bin 'skydive.LICENSE')},
    @{Source='.agents\skills\skydive\SKILL.md'; Destination=(Join-Path $skill 'SKILL.md')}
)
foreach($dir in @((Join-Path $HOME '.local'),$bin,(Join-Path $HOME '.agents'),(Join-Path $HOME '.agents\skills'),$skill)) {
    if ((Test-Path -LiteralPath $dir) -and ((Get-Item -LiteralPath $dir -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {throw "연결 폴더를 변경하지 않습니다. $dir"}
}
$old=Get-Command skydive -All -ErrorAction SilentlyContinue
if ($old | Where-Object Source -ne $files[0].Destination) {throw '기존 skydive 명령을 확인하세요. 다른 설치본을 보존합니다.'}
foreach($item in $files) {
    $item.Source=Join-Path $PSScriptRoot $item.Source
    $item.Hash=(Get-FileHash -LiteralPath $item.Source).Hash
    if (Test-Path -LiteralPath $item.Destination) {
        $current=Get-Item -LiteralPath $item.Destination -Force
        if (($current.Attributes -band [IO.FileAttributes]::ReparsePoint) -or (Get-FileHash -LiteralPath $item.Destination).Hash -ne $item.Hash) {
            throw "기존 파일 보존 $($item.Destination)"
        }
    }
}
foreach ($item in $files) {
    $path=$item.Destination
    if (![IO.File]::Exists($path)) {
        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path)) | Out-Null
        [IO.File]::Copy($item.Source,$path,$false)
    }
    if ((Get-FileHash -LiteralPath $path).Hash -ne $item.Hash) {throw "복사 확인 실패 $path"}
    Write-Output $path
}
& $files[0].Destination --version
if ($LASTEXITCODE) {throw '버전 확인 실패'}
