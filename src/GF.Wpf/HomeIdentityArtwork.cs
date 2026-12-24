using System.Windows;
using System.Windows.Media;
using System.Text.RegularExpressions;

namespace GerenciadorAplicativos;

// Pure visual projection: no inventory query, vendor inference or new motor.
internal static class HomeIdentityArtwork
{
    internal static bool HasVerifiedArt(int index,string name)
    {
        if(string.IsNullOrWhiteSpace(name))return false;
        // Assets depict Ryzen 7 family and RTX 5060 Ti desktop respectively.
        // Use deliberately narrow allowlists: unknown or different models use neutral art.
        var value=name.Trim();
        return index switch {
            0=>Regex.IsMatch(value,@"^AMD Ryzen 7 5700X(?: 8-Core Processor)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant),
            1=>Regex.IsMatch(value,@"^(?:NVIDIA )?GeForce RTX 5060 Ti$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant),
            _=>false
        };
    }
    static readonly Lazy<DrawingImage> neutralCpu=new(()=>Create(false));
    static readonly Lazy<DrawingImage> neutralGpu=new(()=>Create(true));
    internal static DrawingImage Neutral(int index)=>index==0?neutralCpu.Value:neutralGpu.Value;
    static DrawingImage Create(bool gpu)
    {
        static SolidColorBrush Brush(string hex)
        {
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));b.Freeze();return b;
        }
        var border=Brush("#517895");var surface=Brush("#102A3C");var panel=Brush("#17394E");
        var accent=Brush(gpu?"#72C4ED":"#F9BD74");var secondary=Brush("#7CABC3");
        var dark=Brush("#0A2030");
        var g=new DrawingGroup();
        using(var d=g.Open())
        {
            d.DrawRoundedRectangle(surface,new Pen(border,1.5),new Rect(0.75,0.75,140.5,140.5),12,12);
            d.DrawRoundedRectangle(panel,new Pen(border,1.2),new Rect(11,11,120,120),9,9);
            if(!gpu)
            {
                d.DrawRoundedRectangle(dark,new Pen(accent,2.5),new Rect(40,40,62,62),7,7);
                d.DrawRoundedRectangle(panel,new Pen(secondary,1.4),new Rect(52,52,38,38),3,3);
                var p=new Pen(accent,2.5);
                for(int n=0;n<5;n++){double q=47+n*12;d.DrawLine(p,new Point(q,30),new Point(q,40));d.DrawLine(p,new Point(q,102),new Point(q,112));d.DrawLine(p,new Point(30,q),new Point(40,q));d.DrawLine(p,new Point(102,q),new Point(112,q));}
                d.DrawGeometry(null,new Pen(secondary,1.5),Geometry.Parse("M16,28 H30 L38,36 M104,36 L112,28 H126 M16,114 H30 L38,106 M104,106 L112,114 H126"));
            }
            else
            {
                d.DrawRoundedRectangle(dark,new Pen(accent,2.4),new Rect(20,43,102,57),7,7);
                d.DrawRoundedRectangle(panel,new Pen(secondary,1.4),new Rect(31,52,79,39),4,4);
                foreach(double x in new[]{51d,91d}){
                    d.DrawEllipse(dark,new Pen(accent,1.8),new Point(x,71.5),16,16);
                    d.DrawEllipse(accent,null,new Point(x,71.5),3,3);
                    for(int i=0;i<4;i++){double a=i*Math.PI/2;d.DrawLine(new Pen(secondary,2),new Point(x+4*Math.Cos(a),71.5+4*Math.Sin(a)),new Point(x+12*Math.Cos(a+.36),71.5+12*Math.Sin(a+.36)));}
                }
                d.DrawGeometry(null,new Pen(accent,2),Geometry.Parse("M33,100 V108 H56 V100 M62,100 V108 H92 V100 M20,52 H15 V91 H20 M122,56 H128 V86 H122"));
            }
            d.DrawRectangle(Brush("#1C4A64"),null,new Rect(20,119,102,2));
        }
        g.Freeze();var image=new DrawingImage(g);image.Freeze();return image;
    }
}
