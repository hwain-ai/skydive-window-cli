#requires -Version 7.0
[CmdletBinding(DefaultParameterSetName='Watch')]
param(
    [Parameter(Mandatory,ParameterSetName='List')][switch]$List,
    [Parameter(ParameterSetName='Watch')][string]$VMName,
    [Parameter(ParameterSetName='Watch')][ValidateRange(1,65535)][int]$Monitor,
    [Parameter(ParameterSetName='Watch')][Alias('DryRun')][switch]$Preview,
    [Parameter(ParameterSetName='Watch')][switch]$Start
)
$ErrorActionPreference='Stop'
function Get-ViewerText([string]$Korean,[string]$English) {
    $lang=if($env:SKYDIVE_LANG -in @('en','ko')){$env:SKYDIVE_LANG}else{[Globalization.CultureInfo]::CurrentUICulture.TwoLetterISOLanguageName}
    if($lang -eq 'ko'){return $Korean}
    return $English
}

# Query the current topology again before placement. All coordinates are physical pixels.
function Initialize-ViewerApi {
    if ('SkydiveViewer.Native' -as [type]) {return}
    Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Collections.Generic;
namespace SkydiveViewer {
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    public struct Display {
        public int Size;
        public Rect Bounds,Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
    }
    public static class Native {
        delegate bool Visitor(IntPtr screen,IntPtr dc,IntPtr rect,IntPtr arg);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,Visitor callback,IntPtr data);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr screen,ref Display data);
        [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int owner);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd,int command);
        [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Rect rect);
        public static Display[] Screens() {
            var screens=new List<Display>();
            if (!EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,delegate(IntPtr h,IntPtr dc,IntPtr r,IntPtr a){
                var d=new Display{Size=Marshal.SizeOf(typeof(Display))};
                if(!GetMonitorInfo(h,ref d))return false;
                screens.Add(d);
                return true;
            },IntPtr.Zero) || screens.Count==0) throw new InvalidOperationException("Cannot read the display layout.");
            return screens.ToArray();
        }
        public static bool Owns(IntPtr hwnd,int pid) {
            int owner;
            return hwnd!=IntPtr.Zero && GetWindowThreadProcessId(hwnd,out owner)!=0 && owner==pid &&
                IsWindowVisible(hwnd) && IsWindowEnabled(hwnd);
        }
        public static void Place(IntPtr hwnd,int pid,int x,int y,int width,int height) {
            if (!Owns(hwnd,pid))throw new InvalidOperationException("VMConnect window unavailable.");
            if (IsIconic(hwnd) || IsZoomed(hwnd)) ShowWindow(hwnd,9);
            if (!Owns(hwnd,pid))throw new InvalidOperationException("VMConnect window changed.");
            // SWP_NOZORDER | SWP_NOACTIVATE
            if(!SetWindowPos(hwnd,IntPtr.Zero,x,y,width,height,0x14))throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        public static Rect Bounds(IntPtr hwnd,int pid) {
            Rect value;
            if(!Owns(hwnd,pid) || !GetWindowRect(hwnd,out value))throw new InvalidOperationException("Cannot verify VMConnect window.");
            return value;
        }
    }
}
'@
}

function Get-ViewerDisplays {
    foreach($d in [SkydiveViewer.Native]::Screens()){
        if($d.Name -notmatch '^\\\\\.\\DISPLAY(\d+)$'){throw "Unexpected Windows display name $($d.Name)"}
        [pscustomobject]@{
            Monitor=[int]$Matches[1];Primary=[bool]($d.Flags -band 1)
            X=$d.Bounds.Left;Y=$d.Bounds.Top;Width=($d.Bounds.Right-$d.Bounds.Left);Height=($d.Bounds.Bottom-$d.Bounds.Top)
            WorkX=$d.Work.Left;WorkY=$d.Work.Top;WorkWidth=($d.Work.Right-$d.Work.Left);WorkHeight=($d.Work.Bottom-$d.Work.Top)
        }
    }
}
function Assert-ViewerName([string]$Name){
    if([string]::IsNullOrWhiteSpace($Name) -or $Name -ne $Name.Trim() -or $Name -match '(^[-/]|[\p{Cc}"\\/*?\[\]])'){
        throw (Get-ViewerText '기존 로컬 VM 이름 하나를 정확히 지정하세요.' 'Specify one exact local VM name.')
    }
}
function Resolve-ViewerMonitor([array]$Layout,[int]$Number){
    if(@($Layout | Where-Object Primary).Count -ne 1 -or
       @($Layout | Group-Object Monitor | Where-Object Count -ne 1).Count -ne 0){
        throw (Get-ViewerText '모니터 구성을 확인할 수 없습니다.' 'The display layout is ambiguous.')
    }
    if(!$Number) {
        if($Layout.Count -eq 1){return $Layout[0].Monitor}
        if($Layout.Count -eq 2){return ($Layout | Where-Object {!$_.Primary}).Monitor}
        return 0 # More than one secondary screen. Ask the user to choose.
    }
    $targets=@($Layout | Where-Object Monitor -eq $Number)
    if($targets.Count -ne 1){
        throw (Get-ViewerText '화면 번호를 확인하세요. 다른 화면으로 옮기지 않습니다.' 'Cannot identify the target display. No fallback.')
    }
    if($Layout.Count -gt 1 -and $targets[0].Primary){throw (Get-ViewerText '주 화면은 사용자 전용입니다. 보조 화면을 지정하세요.' 'The primary display is reserved. Choose another monitor.')}
    return $Number
}
function Get-ViewerTarget([array]$Layout,[int]$Number){
    $selected=Resolve-ViewerMonitor $Layout $Number
    if(!$selected){throw (Get-ViewerText '보조 화면을 선택하세요.' 'Choose a secondary display.')}
    $d=$Layout | Where-Object Monitor -eq $selected
    if($d.WorkWidth -lt 320 -or $d.WorkHeight -lt 240 -or $d.WorkX -lt $d.X -or $d.WorkY -lt $d.Y -or
        $d.WorkX+$d.WorkWidth -gt $d.X+$d.Width -or $d.WorkY+$d.WorkHeight -gt $d.Y+$d.Height){
        throw (Get-ViewerText '모니터 작업 영역을 확인할 수 없습니다.' 'Invalid display work area.')
    }
    if($Layout.Count -gt 1){return $d}
    # Keep the original topology intact for validation after moving the window.
    $window=$d.PSObject.Copy()
    $window.WorkWidth=[Math]::Max(320,[int][Math]::Floor($d.WorkWidth/2))
    $window.WorkHeight=[Math]::Max(240,[int][Math]::Floor($d.WorkHeight*0.8))
    if($window.WorkWidth -ge $d.WorkWidth -or $window.WorkHeight -ge $d.WorkHeight){
        throw (Get-ViewerText '한 화면에서 창을 나눠 보기에 공간이 부족합니다.' 'Not enough space for a smaller shared window.')
    }
    $window.WorkX=$d.WorkX+$d.WorkWidth-$window.WorkWidth
    $window.WorkY=$d.WorkY+[int][Math]::Floor(($d.WorkHeight-$window.WorkHeight)/2)
    return $window
}
function Get-ViewerHint([int]$Count) {
    if($Count -eq 1){return Get-ViewerText '화면 한 대 · VM을 오른쪽의 작은 창으로 표시합니다.' 'One display · VM in a smaller window on the right.'}
    if($Count -eq 2){return Get-ViewerText '화면 두 대 · 보조 화면을 자동으로 선택합니다.' 'Two displays · The secondary display is selected automatically.'}
    return Get-ViewerText '화면 세 대 이상 · 선택한 보조 화면에 배치합니다.' 'Three or more displays · Using the selected secondary display.'
}
function Assert-ViewerLayout($Initial,$Current) {
    $before=$Initial | Sort-Object Monitor | ConvertTo-Json -Compress
    $now=$Current | Sort-Object Monitor | ConvertTo-Json -Compress
    if($before -cne $now){throw (Get-ViewerText '모니터 배치가 변경됐습니다. 화면을 다시 선택하세요.' 'Displays changed. Select a monitor again.')}
}
function Get-ViewerMap($Layout,[int]$Width,[int]$Height) {
    $left=($Layout.X | Measure-Object -Minimum).Minimum
    $top=($Layout.Y | Measure-Object -Minimum).Minimum
    $right=($Layout | ForEach-Object {$_.X+$_.Width} | Measure-Object -Maximum).Maximum
    $bottom=($Layout | ForEach-Object {$_.Y+$_.Height} | Measure-Object -Maximum).Maximum
    $scale=[Math]::Min(($Width-16)/($right-$left),($Height-16)/($bottom-$top))
    foreach($d in $Layout){
        [pscustomobject]@{
            Screen=$d
            X=[int](($Width-($right-$left)*$scale)/2+($d.X-$left)*$scale)+4
            Y=[int](($Height-($bottom-$top)*$scale)/2+($d.Y-$top)*$scale)+4
            W=[Math]::Max(1,[int]($d.Width*$scale)-8)
            H=[Math]::Max(1,[int]($d.Height*$scale)-8)
        }
    }
}
function Select-ViewerDisplay($Layout,[string]$Name,[bool]$PreviewOnly) {
    Add-Type -AssemblyName System.Windows.Forms
    $form=[Windows.Forms.Form]::new()
    try {
        $form.Text='Skydive  /  Hyper-V'
        $form.StartPosition='CenterScreen'
        $form.FormBorderStyle='FixedDialog'
        $form.MaximizeBox=$false
        $form.ClientSize=[Drawing.Size]::new(770,542)
        $form.BackColor=[Drawing.ColorTranslator]::FromHtml('#F3F6FB')
        $form.Font=[Drawing.Font]::new('Segoe UI',10)
        $heading=[Windows.Forms.Label]::new()
        $heading.Font=[Drawing.Font]::new('Segoe UI',17,[Drawing.FontStyle]::Bold)
        $heading.SetBounds(24,17,720,40)
        $heading.Text=Get-ViewerText '가상 머신을 볼 화면을 선택하세요' 'Choose a display for the virtual machine'
        $hint=[Windows.Forms.Label]::new()
        $hint.SetBounds(26,61,720,30)
        $hint.Text=if($PreviewOnly){Get-ViewerText '미리보기 · 보조 화면을 선택해 배치만 확인하세요. VM은 열지 않습니다.' 'Preview · Select a secondary display to check placement. No VM will open.'}else{"Hyper-V   /   $Name"}
        $hint.AutoEllipsis=$true
        $hint.UseMnemonic=$false
        $form.Controls.AddRange(@($heading,$hint))
        $buttons=@()
        $submit=[Windows.Forms.Button]::new()
        $submit.SetBounds(535,478,205,44)
        $submit.FlatStyle='Flat'
        $submit.FlatAppearance.BorderSize=0
        $submit.BackColor=[Drawing.ColorTranslator]::FromHtml('#1749A3')
        $submit.ForeColor=[Drawing.Color]::White
        $submit.Text=if($PreviewOnly){Get-ViewerText '선택 확인' 'Confirm selection'}else{Get-ViewerText 'VM 연결 창 열기' 'Open VM window'}
        $submit.DialogResult='OK'
        $submit.Enabled=$false
        $choice=[Windows.Forms.Label]::new()
        $choice.SetBounds(26,481,500,40)
        $choice.Text=Get-ViewerText '주 화면은 내 작업용으로 남겨 둡니다.' 'The primary display stays available for your work.'
        $choice.TextAlign='MiddleLeft'
        $form.Controls.AddRange(@($choice,$submit))
        foreach($box in Get-ViewerMap $Layout 730 366) {
            $d=$box.Screen
            $button=[Windows.Forms.Button]::new()
            $button.SetBounds((20+$box.X),(92+$box.Y),$box.W,$box.H)
            $button.Tag=$d
            $button.Font=[Drawing.Font]::new('Segoe UI',12,[Drawing.FontStyle]::Bold)
            $button.FlatStyle='Flat'
            $button.FlatAppearance.BorderSize=1
            $button.FlatAppearance.BorderColor=[Drawing.ColorTranslator]::FromHtml('#B3C4DB')
            $button.BackColor=[Drawing.Color]::White
            $button.ForeColor=[Drawing.ColorTranslator]::FromHtml('#19385F')
            $button.Enabled=!$d.Primary
            $label=if($d.Primary){Get-ViewerText '주 화면' 'Primary'}else{Get-ViewerText '보조 화면' 'Available'}
            $button.Text="$($d.Monitor)  $label"+[Environment]::NewLine+"$($d.Width) × $($d.Height)"
            if(!$d.Primary) {
                $button.Cursor=[Windows.Forms.Cursors]::Hand
                $button.Add_Click({
                    foreach($peer in $buttons){
                        $picked=$peer -eq $this
                        $peer.BackColor=if($picked){[Drawing.ColorTranslator]::FromHtml('#1749A3')}else{[Drawing.Color]::White}
                        $peer.ForeColor=if($picked){[Drawing.Color]::White}else{[Drawing.ColorTranslator]::FromHtml('#19385F')}
                    }
                    $form.Tag=$this.Tag.Monitor
                    $choice.Text=(Get-ViewerText '선택한 모니터 ' 'Selected display ')+$form.Tag+"   ·   $($this.Tag.Width) × $($this.Tag.Height)"
                    $submit.Enabled=$true
                })
                $buttons+=$button
            }
            $form.Controls.Add($button)
        }
        if ($form.ShowDialog() -eq 'OK') {return $form.Tag}
    } finally {$form.Dispose()}
}

function Test-ViewerPlacement($Screen,$Rect) {
    return $Rect.Left -ge $Screen.WorkX -and $Rect.Top -ge $Screen.WorkY -and
        $Rect.Right -le ($Screen.WorkX+$Screen.WorkWidth) -and $Rect.Bottom -le ($Screen.WorkY+$Screen.WorkHeight) -and
        $Rect.Right -gt $Rect.Left -and $Rect.Bottom -gt $Rect.Top
}
function Test-ViewerTitle([string]$Title,[string]$Name) {
    # VMConnect localizes the surrounding title. Match a bounded literal VM name,
    # including the Korean possessive, without confusing QA with QA2 or QA-build.
    if([string]::IsNullOrWhiteSpace($Title) -or [string]::IsNullOrWhiteSpace($Name)){return $false}
    $pattern='(?<![\p{L}\p{M}\p{N}_.-])'+[regex]::Escape($Name)+'(?=$|[^\p{L}\p{M}\p{N}_.-]|의\s)'
    return [regex]::IsMatch($Title,$pattern,[Text.RegularExpressions.RegexOptions]'IgnoreCase,CultureInvariant')
}
function Test-ViewerStartRequired($Machine,[bool]$AllowStart) {
    if ($Machine.State -eq 'Running'){return $false}
    if ($Machine.State -eq 'Off' -and $AllowStart){return $true}
    throw (Get-ViewerText 'VM이 실행 중이지 않습니다. 꺼진 VM을 켜려면 -Start를 명시하세요.' 'VM is not running. Specify -Start to power on an existing Off VM.')
}
function Assert-ViewerIdentity($Viewer,$Window,[string]$Name,$Layout) {
    Assert-ViewerLayout $Layout @(Get-ViewerDisplays)
    $Viewer.Refresh()
    if($Viewer.HasExited -or $Viewer.MainWindowHandle -ne $Window -or
        !(Test-ViewerTitle $Viewer.MainWindowTitle $Name) -or ![SkydiveViewer.Native]::Owns($Window,$Viewer.Id)) {
        throw (Get-ViewerText 'VM 연결 창이 바뀌었습니다. 작업을 중단합니다.' 'VMConnect window changed. Stopping.')
    }
}
function Set-ViewerPlacement($Viewer,$Window,[string]$Name,$Layout,$Screen) {
    # The first cross-DPI move can cause the window to adjust its own dimensions.
    for($attempt=0;$attempt -lt 2;$attempt++){
        Assert-ViewerIdentity $Viewer $Window $Name $Layout
        [SkydiveViewer.Native]::Place($Window,$Viewer.Id,$Screen.WorkX,$Screen.WorkY,$Screen.WorkWidth,$Screen.WorkHeight)
        Start-Sleep -Milliseconds 450
        Assert-ViewerIdentity $Viewer $Window $Name $Layout
        $rect=[SkydiveViewer.Native]::Bounds($Window,$Viewer.Id)
        if(Test-ViewerPlacement $Screen $rect){return}
    }
    throw (Get-ViewerText '선택한 모니터 안에 창이 들어오지 않습니다. 게스트 해상도와 확대 설정을 확인하세요.' 'The window does not fit. Check guest resolution and VMConnect zoom.')
}
function Open-ViewerWindow([string]$Name,$Layout,$Screen,[bool]$AllowStart) {
    $exe=Join-Path $env:WINDIR 'System32\vmconnect.exe'
    if (!(Test-Path -LiteralPath $exe -PathType Leaf)) {throw 'Install Hyper-V Management Tools / Hyper-V 관리 도구가 필요합니다.'}
    $machines=@(Hyper-V\Get-VM -ErrorAction Stop | Where-Object Name -eq $Name)
    if ($machines.Count -ne 1){throw (Get-ViewerText '로컬 VM 한 대를 정확히 지정하세요.' 'No unique local VM with this name.')}
    $machine=$machines[0]
    $old=@(Get-Process -Name vmconnect -ErrorAction SilentlyContinue)
    if ($old | Where-Object {Test-ViewerTitle $_.MainWindowTitle $Name}) {
        throw (Get-ViewerText '해당 VM의 연결 창이 이미 열려 있습니다.' 'An existing VMConnect window matches this VM.')
    }
    $startAfterPlacement=Test-ViewerStartRequired $machine $AllowStart
    Assert-ViewerLayout $Layout @(Get-ViewerDisplays)
    $info=[Diagnostics.ProcessStartInfo]::new($exe)
    $info.UseShellExecute=$false
    $info.ArgumentList.Add('localhost')
    $info.ArgumentList.Add($machine.Name)
    $viewer=[Diagnostics.Process]::Start($info)
    try {
        if($viewer.Id -in $old.Id){throw 'VMConnect reused an existing process. No window moved.'}
        $clock=[Diagnostics.Stopwatch]::StartNew()
        do {
            Start-Sleep -Milliseconds 180
            $viewer.Refresh()
            if($viewer.HasExited){throw 'The new VMConnect process exited. Existing windows are unchanged.'}
            $window=$viewer.MainWindowHandle
            if([SkydiveViewer.Native]::Owns($window,$viewer.Id) -and
               (Test-ViewerTitle $viewer.MainWindowTitle $Name)){break}
            if($clock.Elapsed.TotalSeconds -gt 20){throw 'VMConnect is not ready. Check the connection dialog and permissions.'}
        } while($true)
        Set-ViewerPlacement $viewer $window $Name $Layout $Screen
        if($startAfterPlacement) {
            # Start only after an off VM has its own visible, correctly positioned console.
            $fresh=Hyper-V\Get-VM -Id $machine.Id -ErrorAction Stop
            if($fresh.Name -ne $Name -or $fresh.State -ne 'Off'){
                throw (Get-ViewerText 'VM 이름이나 전원 상태가 바뀌어 시작하지 않았습니다.' 'VM name or state changed. No start requested.')
            }
            Assert-ViewerIdentity $viewer $window $Name $Layout
            if(!(Test-ViewerPlacement $Screen ([SkydiveViewer.Native]::Bounds($window,$viewer.Id)))){
                throw (Get-ViewerText 'VM 창 위치가 변경되어 시작하지 않았습니다.' 'Viewer moved. No start requested.')
            }
            Hyper-V\Start-VM -VM $fresh -ErrorAction Stop
            # Guest video may resize the console. Do not send keys or restart the VM.
            Start-Sleep -Milliseconds 450
            Assert-ViewerIdentity $viewer $window $Name $Layout
            if(!(Test-ViewerPlacement $Screen ([SkydiveViewer.Native]::Bounds($window,$viewer.Id)))){
                Set-ViewerPlacement $viewer $window $Name $Layout $Screen
            }
        }
        return $viewer.Id
    } finally {$viewer.Dispose()}
}

if ($MyInvocation.InvocationName -eq '.') {return}
if (!$IsWindows) {throw 'Windows required.'}
if (!$List -and (!$Preview -or $PSBoundParameters.ContainsKey('VMName'))) {Assert-ViewerName $VMName}
if ($Preview -and $Start) {throw 'Use either -Preview or -Start.'}
Initialize-ViewerApi
$priorDpi=[SkydiveViewer.Native]::SetThreadDpiAwarenessContext([IntPtr](-4))
if($priorDpi -eq [IntPtr]::Zero){throw 'Unable to determine physical display coordinates.'}
try {
    $layout=@(Get-ViewerDisplays | Sort-Object Monitor)
    if($List) {return $layout}
    $selected=Resolve-ViewerMonitor $layout $Monitor
    if(!$selected){
        $selected=Select-ViewerDisplay $layout $VMName $Preview
        if($null -eq $selected){return}
    }
    $screen=Get-ViewerTarget $layout $selected
    Assert-ViewerLayout $layout @(Get-ViewerDisplays)
    $viewerId=$null
    if(!$Preview){$viewerId=Open-ViewerWindow $VMName $layout $screen $Start}
    [pscustomobject]@{
        Mode=if($Preview){'Preview'}else{'Window placed'}
        DisplayCount=$layout.Count;Placement=if($layout.Count -eq 1){'Windowed'}else{'Secondary'}
        DisplayHint=Get-ViewerHint $layout.Count
        VMName=$VMName;Monitor=$selected;ViewerPid=$viewerId
        X=$screen.WorkX;Y=$screen.WorkY;Width=$screen.WorkWidth;Height=$screen.WorkHeight
    }
} finally { [void][SkydiveViewer.Native]::SetThreadDpiAwarenessContext($priorDpi) }
