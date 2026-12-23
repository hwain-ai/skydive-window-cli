using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

internal static class VmImageTests {
    static void Reject(byte[] input) {
        try {VmImage.Png(input);}
        catch(InvalidDataException) {return;}
        throw new Exception("Invalid VM thumbnail was accepted.");
    }
    static void Verify(byte[] input) {
        using(var stream=new MemoryStream(VmImage.Png(input)))
        using(var image=new Bitmap(stream)) {
            if(image.Width!=1024 || image.Height!=768 || image.RawFormat.Guid!=ImageFormat.Png.Guid)
                throw new Exception("Unexpected VM image size or format.");
            if(image.GetPixel(0,0).ToArgb()!=Color.Red.ToArgb() ||
               image.GetPixel(1,0).ToArgb()!=Color.Lime.ToArgb() ||
               image.GetPixel(1023,0).ToArgb()!=Color.Blue.ToArgb() ||
               image.GetPixel(0,1).ToArgb()!=Color.FromArgb(8,4,8).ToArgb() ||
               image.GetPixel(512,384).ToArgb()!=Color.Black.ToArgb() ||
               image.GetPixel(1023,767).ToArgb()!=Color.White.ToArgb())
                throw new Exception("VM thumbnail row order or RGB565 conversion failed.");
        }
    }
    internal static void Run() {
        var pixels=new byte[1024*768*2];
        pixels[1]=0xf8;
        pixels[2]=0xe0; pixels[3]=0x07;
        pixels[2046]=0x1f;
        pixels[2048]=0x21; pixels[2049]=0x08;
        pixels[pixels.Length-2]=pixels[pixels.Length-1]=0xff;
        Verify(pixels);
        var framed=new byte[pixels.Length+4];
        Buffer.BlockCopy(pixels,0,framed,4,pixels.Length);
        framed[1]=0x18; framed[3]=0x04;
        Verify(framed);
        framed[3]=0;
        Reject(framed);
        Reject(null);
        Reject(new byte[0]);
        Reject(new byte[pixels.Length-1]);
        Reject(new byte[pixels.Length+1]);
        Reject(new byte[pixels.Length+5]);
    }
}
