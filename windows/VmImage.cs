using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

internal static class VmImage {
    const int Width=1024, Height=768, PixelBytes=Width*Height*2;

    internal static byte[] Png(byte[] raw) {
        if(raw==null || (raw.Length!=PixelBytes && raw.Length!=PixelBytes+4))
            throw new InvalidDataException("Expected a 1024x768 RGB565 thumbnail.");
        int offset=raw.Length-PixelBytes;
        // Some Hyper-V providers prepend the total byte count in network order.
        if(offset==4 && ((raw[0]<<24)|(raw[1]<<16)|(raw[2]<<8)|raw[3])!=raw.Length)
            throw new InvalidDataException("Invalid Hyper-V thumbnail length prefix.");

        using(var bitmap=new Bitmap(Width,Height,PixelFormat.Format24bppRgb)) {
            var bits=bitmap.LockBits(new Rectangle(0,0,Width,Height),ImageLockMode.WriteOnly,bitmap.PixelFormat);
            try {
                var row=new byte[Width*3];
                for(int y=0;y<Height;y++) {
                    for(int x=0;x<Width;x++,offset+=2) {
                        int pixel=raw[offset]|(raw[offset+1]<<8);
                        int red=pixel>>11, green=(pixel>>5)&63, blue=pixel&31;
                        // GDI+ uses BGR order. Repeat high bits to fill each 8-bit channel.
                        row[3*x]=(byte)((blue<<3)|(blue>>2));
                        row[3*x+1]=(byte)((green<<2)|(green>>4));
                        row[3*x+2]=(byte)((red<<3)|(red>>2));
                    }
                    Marshal.Copy(row,0,IntPtr.Add(bits.Scan0,y*bits.Stride),row.Length);
                }
            } finally { bitmap.UnlockBits(bits); }
            using(var stream=new MemoryStream()) {
                bitmap.Save(stream,ImageFormat.Png);
                return stream.ToArray();
            }
        }
    }
}
