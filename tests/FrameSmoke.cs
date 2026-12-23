#if FRAME_SMOKE
#if !LOCAL_TESTS
#error FrameSmoke must use an isolated, temporary Ticket.Root.
#endif
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

// This optional test accepts no target. Only the test's own two-color window is eligible.
internal sealed class FrameSmoke : Form {
    const string TestId = "ZK123456";
    protected override bool ShowWithoutActivation { get { return true; } }

    FrameSmoke() {
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(0, 0);
        ClientSize = new Size(240, 160);
    }

    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(Color.CornflowerBlue);
        e.Graphics.FillRectangle(Brushes.DarkOrange, ClientSize.Width / 2, 0,
            ClientSize.Width / 2, ClientSize.Height);
    }

    static void CheckFrame() {
        if (Directory.Exists(Ticket.Root)) throw new IOException("Expected a fresh test directory.");
        string path = null;
        try {
            using (var form = new FrameSmoke()) {
                form.Show();
                form.Refresh();
                var handle = form.Handle;
                if (!form.Visible || Native.Pid(handle) != Process.GetCurrentProcess().Id)
                    throw new InvalidOperationException("The test window is not owned by this process.");
                string target = "hwnd:" + handle.ToInt64().ToString(CultureInfo.InvariantCulture);
                foreach(bool direct in new[]{false,true}) {
                    string captured = direct ? WindowFrame.CaptureOnly(target) : WindowFrame.Capture(target, TestId);
                    if (Path.GetDirectoryName(captured) != Ticket.Root ||
                        !Path.GetFileName(captured).StartsWith((direct ? "window" : TestId) + "-", StringComparison.Ordinal) ||
                        Path.GetExtension(captured) != ".png")
                        throw new IOException("Unexpected image path.");
                    path = captured;
                    using (var png = new Bitmap(path)) {
                        if (png.RawFormat.Guid != ImageFormat.Png.Guid || png.Size != form.ClientSize ||
                            png.GetPixel(png.Width / 4, png.Height / 2).ToArgb() != Color.CornflowerBlue.ToArgb() ||
                            png.GetPixel(3 * png.Width / 4, png.Height / 2).ToArgb() != Color.DarkOrange.ToArgb())
                            throw new InvalidDataException("PNG type, dimensions or test colors did not match.");
                    }
                    File.Delete(path);
                    path=null;
                }
            }
        } finally {
            if (path != null) File.Delete(path);
            if (Directory.Exists(Ticket.Root)) Directory.Delete(Ticket.Root, false);
        }
    }

    [MTAThread]
    static int Main() {
        try {
            Native.SetProcessDpiAwarenessContext(new IntPtr(-4));
            CheckFrame();
            Console.WriteLine("PASS: PrintWindow and Windows.Graphics.Capture verified using two-color test window. PNGs removed.");
            return 0;
        } catch (Exception ex) {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }
}
#endif
