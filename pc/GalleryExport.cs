using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;

partial class PanelWindow {
    public static void Export(){
        const int width=800,height=760;
        var gif=new GifBitmapEncoder();
        var window=new PanelWindow(true);
        var typeface=new Typeface("Segoe UI Semibold");
        var background=new SolidColorBrush(Color.FromRgb(10,27,34));
        var mint=new SolidColorBrush(Color.FromRgb(117,238,202));
        for(int ms=0;ms<6000;ms+=80){
            var visual=new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.NearestNeighbor);
            using(var dc=visual.RenderOpen()){
                dc.DrawRectangle(background,null,new Rect(0,0,width,height));
                for(int i=0;i<24;i++){
                    int x=i%4*200,y=i/4*126+5;
                    var bitmap=(WriteableBitmap)window.thumbnails[i].Source;
                    window.Paint(bitmap,i,ms);
                    dc.DrawRoundedRectangle(Brushes.Black,null,new Rect(x+6,y,188,119),10,10);
                    dc.DrawImage(bitmap,new Rect(x+20,y+6,160,80));
                    var label=new FormattedText(faces[i],CultureInfo.GetCultureInfo("fr-FR"),FlowDirection.LeftToRight,typeface,16,mint,1);
                    dc.DrawText(label,new Point(x+100-label.Width/2,y+89));
                }
            }
            var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            bmp.Render(visual);
            var meta=new BitmapMetadata("gif");
            meta.SetQuery("/grctlext/Delay",(ushort)8);
            gif.Frames.Add(BitmapFrame.Create(bmp,null,meta,null));
        }
        using var buffer=new MemoryStream();
        gif.Save(buffer);
        byte[] bytes=buffer.ToArray();
        int at=13+((bytes[10]&128)==0?0:3*(2<<(bytes[10]&7)));
        using var output=File.Create("Galerie.gif");
        output.Write(bytes,0,at);
        output.Write(new byte[]{33,255,11});
        output.Write("NETSCAPE2.0"u8);
        output.Write(new byte[]{3,1,0,0,0});
        output.Write(bytes,at,bytes.Length-at);
    }
}
