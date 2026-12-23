using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal static class WindowFrame {
    const uint RenderFullContent = 2;
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr hwnd, out uint affinity);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr hwnd);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int key, out int value, int size);

    internal static bool ValidTarget(string target) {
        if (String.IsNullOrWhiteSpace(target) || target.Length > 255 || target.Trim() != target) return false;
        if (target.Equals("screen", StringComparison.OrdinalIgnoreCase)) return target == "screen";
        if (target.StartsWith("hwnd:", StringComparison.Ordinal)) {
            uint number;
            return Regex.IsMatch(target, @"\Ahwnd:[1-9][0-9]{0,9}\z") &&
                UInt32.TryParse(target.Substring(5), NumberStyles.None, CultureInfo.InvariantCulture, out number);
        }
        return Regex.IsMatch(target, @"\A[\p{L}\p{N}_][\p{L}\p{N}_. ()-]*\z");
    }

    internal static IntPtr SingleWindow(IntPtr[] candidates) {
        if (candidates.Length == 0) throw new IOException(Messages.Pick("표시 중인 대상 창이 없습니다. 숨김 또는 최소화 상태를 확인하세요.","No visible target window. Check whether it is hidden or minimized."));
        if (candidates.Length != 1) throw new IOException(Messages.Pick("창이 여러 개입니다. 원하는 창 번호를 지정하세요. ","Multiple windows found. Specify a window handle. ") +
            String.Join(", ", candidates.Select(h => "hwnd:" + h.ToInt64().ToString(CultureInfo.InvariantCulture))));
        return candidates[0];
    }

    static IntPtr Resolve(string target) {
        var visible = Native.Windows(0);
        if (target.StartsWith("hwnd:", StringComparison.Ordinal)) {
            var handle = new IntPtr(Int64.Parse(target.Substring(5), CultureInfo.InvariantCulture));
            return SingleWindow(visible.Where(h => h == handle).ToArray());
        }
        string name = target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ?
            target.Substring(0, target.Length - 4) : target;
        var owners = new HashSet<int>();
        foreach (var p in Process.GetProcessesByName(name)) using (p) owners.Add(p.Id);
        return SingleWindow(visible.Where(h => owners.Contains(Native.Pid(h))).ToArray());
    }

    static Rectangle WindowBounds(IntPtr handle, int owner) {
        Native.Rect r;
        int cloaked;
        uint affinity;
        if (owner == 0 || Native.Pid(handle) != owner || !Native.Windows(owner).Contains(handle) ||
            DwmGetWindowAttribute(handle, 14, out cloaked, sizeof(int)) != 0 || cloaked != 0 ||
            !Native.GetWindowRect(handle, out r) || IsHungAppWindow(handle))
            throw new IOException(Messages.Pick("대상 창이 사라졌거나 표시 상태를 확인할 수 없습니다.","The target window disappeared or its visibility could not be verified."));
        if (GetWindowDisplayAffinity(handle, out affinity) && affinity != 0)
            throw new IOException(Messages.Pick("화면 캡처가 제한된 창입니다.","This window restricts screen capture."));
        return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
    }

    static void RenderWindow(Graphics graphics, IntPtr handle) {
        // Do not copy the desktop rectangle. Another window may cover this one.
        var dc = graphics.GetHdc();
        try {
            if (!PrintWindow(handle, dc, RenderFullContent))
                throw new IOException(Messages.Pick("앱이 창 이미지 요청을 처리하지 못했습니다.","The app could not provide an image of its window."));
        } finally { graphics.ReleaseHdc(dc); }
    }

    static bool Blank(Bitmap image) {
        // Some accelerated windows report success but only return black pixels.
        for (int y = 0; y < image.Height; y += Math.Max(1, image.Height / 32))
            for (int x = 0; x < image.Width; x += Math.Max(1, image.Width / 32))
                if ((image.GetPixel(x, y).ToArgb() & 0xffffff) != 0) return false;
        return true;
    }

    static string Save(Bitmap image, string id) {
        string root = Ticket.Root;
        Ticket.EnsureRoot();
        string path = Path.Combine(root, id + "-" + Guid.NewGuid().ToString("N") + ".png");
        string temp = path + ".tmp";
        var stream = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try {
            using (stream) image.Save(stream, ImageFormat.Png);
            File.Move(temp, path);
            return path;
        } finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    internal static string Capture(string target, string id) {
        if (!ValidTarget(target) || !Ticket.ValidId(id)) throw new ArgumentException(Messages.Pick("캡처 대상 또는 작업 번호가 올바르지 않습니다.","Invalid capture target or task ID."));
        return CaptureCore(target,id,false);
    }

    internal static string CaptureOnly(string target) {
        if (!ValidTarget(target) || target=="screen") throw new ArgumentException(Messages.Pick("창 하나를 지정하세요.","Specify one window."));
        return CaptureCore(target,"window",true);
    }

    static string CaptureCore(string target, string id, bool graphicsCapture) {
        if (!Native.HasDesktop()) throw new IOException(Messages.Pick("잠금이 해제된 데스크톱이 필요합니다.","Unlock the desktop first."));
        bool screen = target == "screen";
        IntPtr handle = screen ? IntPtr.Zero : Resolve(target);
        int pid = screen ? 0 : Native.Pid(handle);
        Rectangle bounds = screen ? Screen.PrimaryScreen.Bounds : WindowBounds(handle, pid);
        if (bounds.Width < 1 || bounds.Height < 1 || (long)bounds.Width * bounds.Height > 40000000)
            throw new IOException(Messages.Pick("캡처 대상 크기가 지원 범위를 벗어났습니다.","Unsupported capture size."));
        using (var image = graphicsCapture ? GraphicsFrame.Capture(handle) : new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppRgb)) {
            if (!graphicsCapture) using (var g = Graphics.FromImage(image)) {
                if (screen) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                else RenderWindow(g, handle);
            }
            if (!Native.HasDesktop() || (!screen && (Resolve(target) != handle || WindowBounds(handle, pid) != bounds)))
                throw new IOException(Messages.Pick("캡처 중 대상이 변경되어 저장하지 않았습니다.","The target changed during capture. No image was saved."));
            if (Blank(image)) throw new IOException(Messages.Pick("검은 화면만 반환되어 저장하지 않았습니다.","The captured image was black. No image was saved."));
            return Save(image, id);
        }
    }
}
