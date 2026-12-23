using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;

// A single frame from the OS compositor. No display target or desktop rectangle.
internal static class GraphicsFrame {
    [ComImport,Guid("3628e81b-3cac-4c60-b7f4-23ce0e0c3356"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface CaptureInterop {
        IntPtr CreateForWindow(IntPtr hwnd, ref Guid iid);
    }
    [DllImport("d3d11.dll")]
    static extern int D3D11CreateDevice(IntPtr adapter,int driver,IntPtr software,uint flags,
        IntPtr levels,uint count,uint sdk,out IntPtr device,IntPtr level,IntPtr context);
    [DllImport("d3d11.dll")]
    static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi,out IntPtr result);

    static IDirect3DDevice Device() {
        IntPtr d3d=IntPtr.Zero,dxgi=IntPtr.Zero,device=IntPtr.Zero;
        try {
            // Hardware, BGRA support, D3D11 SDK version.
            Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,0x20,IntPtr.Zero,0,7,
                out d3d,IntPtr.Zero,IntPtr.Zero));
            var iid=new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(d3d,ref iid,out dxgi));
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi,out device));
            return (IDirect3DDevice)Marshal.GetObjectForIUnknown(device);
        } finally {
            if(device!=IntPtr.Zero)Marshal.Release(device);
            if(dxgi!=IntPtr.Zero)Marshal.Release(dxgi);
            if(d3d!=IntPtr.Zero)Marshal.Release(d3d);
        }
    }
    static GraphicsCaptureItem Item(IntPtr hwnd) {
        var factory=(CaptureInterop)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem));
        var iid=new Guid("79c3f95b-31f7-4ec2-a464-632ef5d30760");
        var ptr=factory.CreateForWindow(hwnd,ref iid);
        try {return (GraphicsCaptureItem)Marshal.GetObjectForIUnknown(ptr);}
        finally {if(ptr!=IntPtr.Zero)Marshal.Release(ptr);}
    }
    static Bitmap ReadPixels(Direct3D11CaptureFrame frame) {
        var operation=SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface);
        var timer=Stopwatch.StartNew();
        while(operation.Status==Windows.Foundation.AsyncStatus.Started) {
            if(timer.ElapsedMilliseconds>3000) {
                operation.Cancel();
                throw new IOException(Messages.Pick("이미지 변환 시간 초과","Image conversion timed out."));
            }
            Thread.Sleep(10);
        }
        using(var copy=operation.GetResults()) {
            int w=copy.PixelWidth,h=copy.PixelHeight;
            if(copy.BitmapPixelFormat!=BitmapPixelFormat.Bgra8 || w!=frame.ContentSize.Width || h!=frame.ContentSize.Height)
                throw new IOException(Messages.Pick("캡처 중 창 크기 또는 픽셀 형식이 변경됐습니다.","Window size or pixel format changed during capture."));
            var pixels=new byte[checked(w*h*4)];
            var buffer=new Windows.Storage.Streams.Buffer((uint)pixels.Length);
            copy.CopyToBuffer(buffer);
            using(var reader=Windows.Storage.Streams.DataReader.FromBuffer(buffer))reader.ReadBytes(pixels);
            var image=new Bitmap(w,h,PixelFormat.Format32bppRgb);
            try {
                var bits=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,image.PixelFormat);
                try {Marshal.Copy(pixels,0,bits.Scan0,pixels.Length);}
                finally {image.UnlockBits(bits);}
                return image;
            } catch {image.Dispose();throw;}
        }
    }
    internal static Bitmap Capture(IntPtr hwnd) {
        if(hwnd==IntPtr.Zero || !GraphicsCaptureSession.IsSupported())
            throw new IOException(Messages.Pick("Windows 창 캡처를 사용할 수 없습니다.","Windows graphics capture is unavailable."));
        var item=Item(hwnd);
        var size=item.Size;
        if(size.Width<=0 || size.Height<=0 || (long)size.Width*size.Height>40000000)
            throw new IOException(Messages.Pick("캡처할 수 없는 창 크기입니다.","Unsupported window size."));
        using(var device=Device())
        using(var pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device,DirectXPixelFormat.B8G8R8A8UIntNormalized,1,size))
        using(var session=pool.CreateCaptureSession(item)) {
            session.StartCapture();
            var timer=Stopwatch.StartNew();
            while(timer.ElapsedMilliseconds<3000) {
                using(var frame=pool.TryGetNextFrame()) {
                    if(frame!=null) {
                        if(frame.ContentSize.Width!=size.Width || frame.ContentSize.Height!=size.Height)break;
                        return ReadPixels(frame);
                    }
                }
                Thread.Sleep(20);
            }
        }
        throw new IOException(Messages.Pick("대상 창에서 안정된 이미지를 받지 못했습니다.","No stable frame from the selected window."));
    }
}
