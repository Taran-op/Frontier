using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using Frontier;
class IconMaker {
    [STAThread]
    public static void Main() {
        int[] sizes={16,24,32,48,64,128,256};
        var bytes=sizes.Select(size=>{
            var tile=new Border{Width=size,Height=size,Background=Design.B("#151413"),CornerRadius=new CornerRadius(size*.2),Child=Design.Mark(size*.87)};
            tile.Measure(new Size(size,size));tile.Arrange(new Rect(0,0,size,size));tile.UpdateLayout();
            var bitmap=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);bitmap.Render(tile);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            var stream=new MemoryStream();encoder.Save(stream);return stream.ToArray();
        }).ToArray();
        using(var w=new BinaryWriter(File.Create("build/Frontier.ico"))) {
            w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);
            int start=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++) {
                w.Write((byte)sizes[i]);w.Write((byte)sizes[i]);w.Write((short)0);w.Write((short)1);w.Write((short)32);
                w.Write(bytes[i].Length);w.Write(start);start+=bytes[i].Length;
            }
            foreach(var image in bytes) w.Write(image);
        }
    }
}
