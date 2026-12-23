# No live windows, Hyper-V permissions, VMs or monitors required.
$ErrorActionPreference='Stop'
$scriptPath=Join-Path $PSScriptRoot '..\tools\Watch-SkydiveVM.ps1'
. $scriptPath
function Assert-ViewerTest([bool]$Condition,[string]$Label) {
    if(!$Condition){throw "Viewer test failed: $Label"}
}
function Assert-ViewerRejection([scriptblock]$Action) {
    try { & $Action | Out-Null } catch {return}
    throw "Unsafe viewer input was accepted: $Action"
}
function New-FakeDisplay([int]$Number,[int]$Left,[int]$Top,[bool]$Main=$false) {
    [pscustomobject]@{
        Monitor=$Number;Primary=$Main;X=$Left;Y=$Top;Width=1920;Height=1080
        WorkX=$Left;WorkY=$Top;WorkWidth=1920;WorkHeight=1032
    }
}
$screens=@(
    New-FakeDisplay 1 1920 0
    New-FakeDisplay 2 0 0 $true
    New-FakeDisplay 3 445 -1080
)
Assert-ViewerName 'QA Windows'
Assert-ViewerName '테스트 01'
foreach($title in 'QA on server - Virtual Machine Connection','localhost의 qa - 가상 컴퓨터 연결','QA의 연결','(QA)') {
    Assert-ViewerTest (Test-ViewerTitle $title 'QA') 'localized console title'
}
foreach($title in 'QA2 on host','Skydive-QA - guest','QA.1','QA_Build','QA-Backup','QA한글','HostQA','') {
    Assert-ViewerTest (!(Test-ViewerTitle $title 'QA')) 'exclude different VM names'
}
Assert-ViewerTest (Test-ViewerTitle 'VM (QA+) on localhost' 'VM (QA+)') 'literal regex characters in name'
$off=[pscustomobject]@{State='Off'}
$running=[pscustomobject]@{State='Running'}
Assert-ViewerTest (Test-ViewerStartRequired $off $true) 'explicit cold start'
Assert-ViewerRejection {Test-ViewerStartRequired $off $false}
Assert-ViewerTest (!(Test-ViewerStartRequired $running $true)) 'do not restart with -Start'
Assert-ViewerTest (!(Test-ViewerStartRequired $running $false)) 'connect only'
foreach($state in 'Saved','Paused','Starting','Stopping') {
    Assert-ViewerRejection {Test-ViewerStartRequired ([pscustomobject]@{State=$state}) $true}
}
foreach($name in @('','*','-Switch','  prefix','x/y','abc?','"vm"')){Assert-ViewerRejection {Assert-ViewerName $name}}
$target=Get-ViewerTarget $screens 3
$single=@(New-FakeDisplay 7 0 0 $true)
$single[0].WorkX=41
$single[0].WorkWidth=1879
$single[0].WorkY=11
$single[0].WorkHeight=1021
$one=Get-ViewerTarget $single 0
Assert-ViewerTest ($one.Monitor -eq 7 -and $one.WorkX -eq 981 -and $one.WorkWidth -eq 939 -and
    $one.WorkY -eq 113 -and $one.WorkHeight -eq 816) 'one screen, non-default number, odd work area with top and left inset'
Assert-ViewerTest ($single[0].WorkWidth -eq 1879 -and $single[0].WorkX -eq 41) 'original layout unchanged'
Assert-ViewerTest ((Get-ViewerTarget $single 7).WorkX -eq $one.WorkX) 'explicit single display'
Assert-ViewerRejection {Get-ViewerTarget $single 1}
$tiny=New-FakeDisplay 7 0 0 $true
$tiny.WorkWidth=320
Assert-ViewerRejection {Get-ViewerTarget @($tiny) 7}
$dual=@($screens[1],$screens[2])
$two=Get-ViewerTarget $dual 0
Assert-ViewerTest ($two.Monitor -eq 3 -and $two.WorkY -eq -1080 -and $two.WorkWidth -eq 1920) 'two screens choose secondary'
Assert-ViewerTest ((Resolve-ViewerMonitor $dual[1..0] 0) -eq 3) 'independent of order'
Assert-ViewerRejection {Get-ViewerTarget $dual 2}
Assert-ViewerTest ((Resolve-ViewerMonitor $screens 0) -eq 0) 'three displays require a user choice'
Assert-ViewerRejection {Get-ViewerTarget $screens 0}
$four=@($screens)+(New-FakeDisplay 8 -1920 0)
Assert-ViewerTest ((Resolve-ViewerMonitor $four 0) -eq 0 -and (Get-ViewerTarget $four 8).WorkX -eq -1920) 'four displays and explicit choice'
Assert-ViewerRejection {Get-ViewerTarget $four 2}
Assert-ViewerRejection {Assert-ViewerLayout $dual $single}
Assert-ViewerRejection {Get-ViewerTarget ($dual+$screens[2]) 0}
Assert-ViewerRejection {Get-ViewerTarget @() 0}
Assert-ViewerTest ((Get-ViewerHint 1) -ne (Get-ViewerHint 2) -and (Get-ViewerHint 2) -ne (Get-ViewerHint 3)) 'distinct preview guidance'
Assert-ViewerTest ($target.WorkX -eq 445 -and $target.WorkY -eq -1080) 'negative work area'
Assert-ViewerRejection {Get-ViewerTarget $screens 2}
Assert-ViewerRejection {Get-ViewerTarget $screens 4}
Assert-ViewerRejection {Get-ViewerTarget ($screens+$screens[0]) 1}
Assert-ViewerRejection {Get-ViewerTarget @($screens[0]) 1}
Assert-ViewerRejection {Assert-ViewerLayout $screens $screens[0..1]}
Assert-ViewerLayout $screens $screens[2..0]
$map=@(Get-ViewerMap $screens 730 366)
Assert-ViewerTest ($map.Count -eq 3 -and $map[2].Y -lt $map[1].Y -and $map[0].X -gt $map[1].X) 'screen map'
foreach($box in $map){
    Assert-ViewerTest ($box.X -ge 0 -and $box.Y -ge 0 -and $box.X+$box.W -le 730 -and $box.Y+$box.H -le 366) 'preview bounds'
}
$rect=[pscustomobject]@{Left=445;Top=-1080;Right=2365;Bottom=-48}
Assert-ViewerTest (Test-ViewerPlacement $target $rect) 'work area'
$rect.Bottom=0
Assert-ViewerTest (!(Test-ViewerPlacement $target $rect)) 'taskbar overlap'
$rect.Bottom=-48;$rect.Left=444
Assert-ViewerTest (!(Test-ViewerPlacement $target $rect)) 'one pixel overflow'
Assert-ViewerRejection {& $scriptPath -VMName QA -Start -Preview -Monitor 1}
Write-Output 'PASS: synthetic display selection, topology guard, containment, localized VM titles and start guards.'
