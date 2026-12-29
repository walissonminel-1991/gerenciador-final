using System.Globalization;
using System.Windows;
using System.Windows.Media;
namespace GerenciadorAplicativos;
internal static class StudioMemoryArtwork
{
    static Brush B(string hex)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
    static Brush G(string a,string b,double angle=90)=>new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a),(Color)ColorConverter.ConvertFromString(b),angle);
    static Brush Metal(string bright,string middle,string dark,double angle=90)
    {
        var brush=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(Math.Cos(angle*Math.PI/180),Math.Sin(angle*Math.PI/180))};
        foreach(var (hex,offset) in new[]{(bright,0.0),(middle,.21),(dark,.48),(middle,.72),(dark,1.0)})
            brush.GradientStops.Add(new((Color)ColorConverter.ConvertFromString(hex),offset));
        return brush;
    }
    static Pen P(string color,double w=0.7)=>new(B(color),w);
    static void R(DrawingContext d,double x,double y,double w,double h,Brush fill,string border="#00000000",double radius=1)
        =>d.DrawRoundedRectangle(fill,P(border),new Rect(x,y,w,h),radius,radius);
    static void L(DrawingContext d,double x,double y,double x2,double y2,string color,double width=.65)
        =>d.DrawLine(P(color,width),new Point(x,y),new Point(x2,y2));
    static void Shape(DrawingContext d,Brush brush,string stroke,params Point[] pts)
    {
        var g=new StreamGeometry();using(var c=g.Open()){c.BeginFigure(pts[0],true,true);c.PolyLineTo(pts.Skip(1).ToArray(),true,false);}g.Freeze();d.DrawGeometry(brush,P(stroke),g);
    }
    static void Chip(DrawingContext d,double x,double y,double w,double h)
    {
        R(d,x,y,w,h,G("#253745","#0B1118"),"#46535F",1.4);
        L(d,x+2,y+2,x+w-2,y+2,"#526473",.8);
        for(int i=1;i<4;i++){L(d,x+i*w/4,y-1,x+i*w/4,y,"#94A5AA");L(d,x+i*w/4,y+h,x+i*w/4,y+h+1,"#94A5AA");}
    }
    static void Rim(DrawingContext d,double x,double y,double x2,double y2,string tint,string highlight)
    {
        // Controlled luminous edge, rather than flat line-art or an arbitrary
        // photo. Each vector remains scalable and the glow is inside the card.
        foreach(var (alpha,width) in new[]{(15,8.0),(30,5.0),(60,2.8)})
        {
            var c=(Color)ColorConverter.ConvertFromString(tint);c.A=(byte)alpha;
            d.DrawLine(new Pen(new SolidColorBrush(c),width),new Point(x,y),new Point(x2,y2));
        }
        L(d,x,y,x2,y2,highlight,1.35);
    }
    static void StickFace(DrawingContext d,int n)
    {
        string pcb=n==3?"#248A4D":n==4?"#16191E":"#075CC8";
        string low=n==3?"#10472D":n==4?"#080A0D":"#063066";
        string trim=n==3?"#7BEBA3":n==4?"#A4B2BC":"#56D6FF";
        // Deep, offset sidewall makes the installed modules read as solid hardware.
        Shape(d,G("#273C48","#060B12",135),"#182B38",new(1,2),new(120,1),new(124,5),new(124,35),new(120,39),new(2,38),new(0,35));
        R(d,1,4,120,36,B("#030910"),"#08101B",2.8);
        Shape(d,Metal(pcb,pcb,low,85),n==3?"#526F54":n==4?"#3B444B":"#416D9F",new(0,1),new(2,-1),new(118,-1),new(120,1),new(120,35),new(0,35));
        L(d,1,2,119,2,n==3?"#79D795":n==4?"#515B63":"#63BAFF",1);
        // Gold edge contacts are hidden under the slot rail in installed art.
        double notch=n==3?49:n==4?59:64;
        for(int i=0;i<39;i++){double x=3+i*2.95;if(Math.Abs(x-notch)>3)R(d,x,31,1.7,5,G("#F6D78A","#A67331"),radius:.25);}
        R(d,notch-2,30,4,6,B("#071824"),radius:0);
        if(n==3)
        {
            for(int i=0;i<8;i++){
                double x=5+i*14;
                R(d,x+.8,7.8,11.5,18,B("#071A11"),"#114B2E",1.4);
                R(d,x,7,11.5,17,Metal("#505A55","#26312C","#0C1511",100),"#657D6B",1.4);
                L(d,x+2,8.4,x+10,8.4,"#A4B8A4",.75);L(d,x+1,22.6,x+10,22.6,"#080F0C",1);
                for(int j=0;j<3;j++){L(d,x+2+j*3,24,x+2+j*3,27,"#B5BB82",.5);}
            }
            for(int i=0;i<6;i++)R(d,7+i*18,3,4,2,G("#F1D99D","#827542"),radius:.4);
            for(int i=0;i<15;i++){double x=6+i*7.4;L(d,x,27,x+2,29,"#94B38A",.35);R(d,x,25.4,1.2,.8,B("#CBB779"),radius:.15);}
            Rim(d,2,0,118,0,"#40C878","#B1F5C5");
            Rim(d,2,29,118,29,"#26984F","#73DB88");
        }
        else if(n==4)
        {
            // Black anodized heat spreader, not blue/silver.
            Shape(d,Metal("#58626B","#22272D","#080B0E",100),"#626C73",new(0,25),new(0,5),new(9,-4),new(45,-4),new(51,1),new(120,1),new(120,25),new(10,28));
            Shape(d,Metal("#343B42","#171C22","#080B0F",95),"#343D45",new(6,8),new(14,2),new(45,2),new(50,7),new(113,7),new(113,23),new(10,25));
            for(int i=0;i<6;i++){
                double x=16+i*16;
                L(d,x,7,x-5,24,"#68737B",.65);
                L(d,x+2,7,x-3,24,"#090C10",1);
            }
            L(d,10,-3,45,-3,"#D4DDE1",.85); L(d,52,1,118,1,"#87949D",.85);
            Rim(d,4,28,116,26,"#6098BD","#9AB2C2");
        }
        else
        {
            // Blue metallic DDR5 housing with distinct angular architecture.
            Shape(d,Metal("#4EABFF","#1769C9","#082B60",95),"#548AC4",new(0,25),new(0,0),new(10,-5),new(41,-5),new(51,0),new(80,-5),new(112,-5),new(120,1),new(120,25),new(90,29),new(31,27));
            Shape(d,Metal("#285F9A","#103B73","#091F3E",80),"#3978BB",new(5,21),new(15,6),new(53,6),new(69,19),new(103,7),new(114,7),new(114,24),new(7,26));
            Shape(d,Metal("#72BEFF","#2878C9","#173C72",75),"#5CA8E4",new(13,3),new(40,3),new(52,11),new(30,11));
            Shape(d,Metal("#6AC3F8","#317BC7","#183964",75),"#589BD7",new(78,9),new(96,2),new(111,2),new(100,9));
            Rim(d,11,-4,39,-4,"#178DFF","#87DEFF");
            Rim(d,82,-4,111,-4,"#178DFF","#87DEFF");
            Rim(d,5,27,115,26,"#006EFF","#42D9FF");
        }
    }
    // A macro-style board plane; the long DIMM slots recede diagonally, with
    // raised edges, shadows, contacts, trace bundles and heat sinks. The
    // memory view shares the hardware plane and seats the DIMMs into slots.
    static void Macro(DrawingContext d,int n,bool memory)
    {
        var m=new Matrix(.93,-.30,.29,.72,3,74);
        string pcb=n==3?"#204E37":n==4?"#252A30":"#174984";
        string traces=n==3?"#497A67":n==4?"#315E82":"#46677D";
        d.PushOpacity(.54);
        d.PushTransform(new MatrixTransform(m));
        R(d,-180,-180,510,510,G(pcb,"#081724",60),radius:0);
        // Copper traces run in bundles rather than a decorative screen grid.
        for(int i=0;i<21;i++){
            double t=4+i*6.3;
            L(d,t,-68,t,-9,traces,.85);
            L(d,t,-9,t+8,0,traces,.85);
            L(d,t+8,0,t+8,66,traces,.65);
            L(d,t+8,66,t+15,74,traces,.85);
            L(d,t+15,74,t+15,160,traces,.7);
            d.DrawEllipse(B("#8FA595"),null,new Point(t+15,85),.9,.9);
            L(d,-90,81+i*3.8,3,81+i*3.8,traces,.8);
        }
        // CPU socket and retention assembly to the side of the DIMM banks.
        R(d,7,90,72,75,B("#050E17"),"#577B86",2);
        R(d,4,86,72,72,G(n==3?"#B8BEAF":"#A7C5D6","#344958",125),"#C3D1D5",2);
        R(d,11,93,58,58,G("#152636","#09121D"),"#7B939D",1);
        for(int y=0;y<15;y++)for(int x=0;x<15;x++)
            d.DrawEllipse(B(n==4?"#97A0A0":"#B0AF86"),null,new Point(14+x*3.6,96+y*3.6),.72,.72);
        L(d,71,91,71,153,"#D0D8D7",2.2);
        // VRM caps and MOSFET package detail.
        for(int i=0;i<11;i++){
            double x=8+i*13.1;
            R(d,x,-27,7,12,G("#314658","#0D171E"),"#5B7888");
            d.DrawEllipse(G("#D4DDDD","#435B71"),P("#9DAAAD"),new Point(x+3.5,-37),3.6,4.1);
            L(d,x+1.6,-37,x+5.1,-37,"#D9E7EA",.7);
            R(d,x,78,5.5,8,G("#B4AE8B","#4C554C"),"#839295",.6);
            R(d,x+6.8,78,3.2,6,B("#0B141C"),"#58707D",.4);
        }
        // Heatsink cut into the foreground, more extensive on newer boards.
        double hx=n==3?93:86,hy=n==3?95:88,hw=n==3?39:62,hh=n==3?44:62;
        R(d,hx+2,hy+4,hw,hh,B("#06131D"),"#20394C",2);
        R(d,hx,hy,hw,hh,G(n==3?"#548C9B":n==4?"#6987A2":"#BECBD3","#1A2A40",120),"#9BB5C2",2);
        for(int i=0;i<8;i++){
            double x=hx+3+i*(hw-5)/8;
            R(d,x,hy+3,2.2,hh-6,G("#91B9D0","#142D40"),radius:.5);
        }
        L(d,hx+1,hy+1,hx+hw-1,hy+1,n==5?"#DEF4FC":"#66B2E8",1.4);
        d.Pop();d.Pop();
        for(int i=0;i<4;i++){
            double y=4+i*19;
            string rail=n==3?(i%2==0?"#668F78":"#B1C8B5"):n==4?(i%2==0?"#5A646E":"#111820"):"#2D78C0";
            string shadow=n==3?"#18526A":n==4?"#142C46":"#29435A";
            d.PushOpacity(i==1||i==3?.85:.35);
            d.PushTransform(new MatrixTransform(m));
            R(d,-9,y+4,145,13,B("#060F1B"),"#071B2A",2);
            R(d,-6,y+1,132,11,G(rail,shadow,95),"#A1BFCC",1.5);
            R(d,0,y+3,120,5.7,G("#040B14","#172A3D"),"#446275",.4);
            for(int j=0;j<37;j++){
                double x=2+j*3.15;
                if(Math.Abs(x-(n==3?49:n==4?59:64))>2.8)
                    L(d,x,y+4,x,y+7,"#B5A475",.36);
            }
            R(d,-7,y,8,12,G(rail,shadow),"#B4D0D9",1.7);
            R(d,120,y,9,12,G(rail,shadow),"#B4D0D9",1.7);
            L(d,2,y+1,119,y+1,n==3?"#7FC6D7":n==4?"#74B9EA":"#D0F2F6",1.25);
            d.Pop();d.Pop();
            // In the memory view explicitly mount two sticks on the raised slot.
            // A face shares the same x-axis as the slot; the edge is obscured by
            // the retaining rail. The plane remains visible around the modules.
            if(memory && (i==1||i==3)){
                var p=m.Transform(new Point(0,y+6));
                d.PushTransform(new MatrixTransform(new Matrix(m.M11,m.M12,0,1.18,p.X,p.Y-40.12)));
                d.PushClip(new RectangleGeometry(new Rect(-2,-7,124,41)));
                StickFace(d,n);
                d.Pop();
                // Slot lip in front of the inserted contacts and end retaining clips.
                R(d,-2,32,124,4,G(rail,shadow),"#7794A4",1);
                R(d,-6,27,8,11,G(rail,shadow),"#B4D0D9",1.8);
                R(d,120,27,7,11,G(rail,shadow),"#B4D0D9",1.8);
                d.Pop();
            }
        }
        // Subtle scene shading, keeping devices readable in the 117 px card.
        var vignette=new RadialGradientBrush();
        vignette.GradientStops.Add(new(Color.FromArgb(0,3,13,25),.36));
        vignette.GradientStops.Add(new(Color.FromArgb(60,2,12,22),1));
        d.DrawRectangle(vignette,null,new Rect(0,0,142,142));
    }
    static void FullBoard(DrawingContext d,int n)
    {
        // Straight top-down whole-board framing: all four corners remain within
        // the tile. Use separate board art, not a zoomed-out memory image.
        var m=new Matrix(.746,0,0,.746,3.86,3.5);
        var p0=m.Transform(new Point(0,0));var p1=m.Transform(new Point(180,0));
        var p2=m.Transform(new Point(180,180));var p3=m.Transform(new Point(0,180));
        d.DrawEllipse(new RadialGradientBrush(Color.FromArgb(200,0,4,9),Color.FromArgb(0,2,12,20)),null,new Point(71,76),68,58);
        Shape(d,B("#08131E"),"#1B3444",p0,p1,p2,new(p2.X+.8,p2.Y+2),new(p3.X+.8,p3.Y+2),p3);
        d.PushTransform(new MatrixTransform(m));
        var pcb=n==3?"#216342":n==4?"#292E34":"#18549C";
        var trace=n==3?"#4C8964":n==4?"#465361":"#387AB7";
        R(d,0,0,180,180,G(pcb,n==3?"#0A3621":n==4?"#090D13":"#06265E",115),n==3?"#90DAA4":n==4?"#A2ADB8":"#97D2FF",2);
        // Irregular routed bundles and vias replace the schematic-looking grid.
        // Staggered bends keep the solder mask visible instead of covering it.
        for(int i=0;i<24;i++){
            double x=6+i*6.9, y=15+(i%5)*8;
            L(d,x,3,x,y,trace,.48);
            L(d,x,y,x+5,y+5,trace,.48);
            L(d,x+5,y+5,x+5,y+22+(i%4)*8,trace,.48);
            double end=y+22+(i%4)*8;
            d.DrawEllipse(B("#A3A386"),P(trace,.45),new Point(x+5,end),.8,.8);
            double bottom=102+(i%7)*7;
            L(d,x,174,x,bottom+7,trace,.5);
            L(d,x,bottom+7,x+4,bottom+3,trace,.5);
            L(d,x+4,bottom+3,x+4,bottom,trace,.5);
        }
        for(int i=0;i<28;i++){
            double y=6+i*6.1, x=22+(i%5)*8;
            L(d,5,y,x,y,trace,.45);
            L(d,x,y,x+4,y+4,trace,.45);
            double right=135+(i%5)*4;
            L(d,175,y,right,y,trace,.48);
            L(d,right,y,right-4,y+4,trace,.48);
        }
        foreach(var p in new[]{new Point(5,5),new(175,5),new(5,175),new(175,175),new(175,92),new(5,92)})
            d.DrawEllipse(B("#162633"),P("#CFD6CF",1.8),p,2.7,2.7);
        // Rear I/O stack, power input and raised heatsinks.
        for(int i=0;i<5;i++){
            double y=16+i*16.3;
            R(d,3,y+2,15,13,B("#0B141D"),"#688498",1);
            R(d,2,y,15,12,Metal("#E4E8E6","#879AA4","#344A5A",90),"#B2C1C5",1);
            R(d,4,y+3,7,6,B("#172533"),"#64859B",.65);
        }
        R(d,111,5,39,8,G("#62717D","#25313C"),"#9EACB0");
        for(int i=0;i<12;i++)R(d,113+i*3,7,1.6,3.8,B("#111A23"),radius:.2);
        // Socket and its retention frame.
        R(d,26,22,61,58,B("#0B1823"),"#54798C",2);
        R(d,24,18,61,58,Metal("#D8E1E2","#849DA8","#344B5D",115),"#C4D1D3",2);
        R(d,29,23,51,48,Metal("#40505D","#182A39","#0B131C",85),"#728C99",1);
        for(int i=0;i<11;i++)for(int j=0;j<10;j++)
            d.DrawEllipse(B(n==4?"#91A7AF":"#C0B895"),null,new Point(31+i*4.5,25+j*4.6),.62,.62);
        L(d,83,22,83,72,"#C4D8D9",1.7);
        // Memory banks, including their distinct connectors and retention tabs.
        for(int i=0;i<4;i++){
            double x=99+i*12.5;
            string rail=n==3?(i%2==0?"#52AE73":"#C1D3C5"):n==4?(i%2==0?"#636D78":"#141A20"):"#3F9DF1";
            R(d,x+2,18,9,72,B("#0C1826"),"#0D1C2B",.8);
            R(d,x,15,8,72,G(rail,"#1C3A4B"),"#96B9C7",1.1);
            R(d,x+3,19,2,64,B("#08141D"),radius:.3);
            for(int j=0;j<19;j++)L(d,x+3,20+j*3.3,x+5,20+j*3.3,"#A19B79",.32);
            R(d,x-1,14,10,5,G(rail,"#354A59"),"#AFC1CD",1);
            R(d,x-1,83,10,5,G(rail,"#354A59"),"#AFC1CD",1);
        }
        for(int i=0;i<6;i++){
            d.DrawEllipse(G("#DCE3E0","#405D70"),P("#97B4BB"),new Point(25+i*11,10),3.8,3.8);
            R(d,21+i*11,82,7.8,6.5,G("#263945","#0E1920"),"#6B8392",.7);
        }
        // Physical expansion slots, chipset and M.2 surfaces; different
        // generations get differing metal coverage and slot coloration.
        for(int i=0;i<4;i++){
            double y=108+i*17;double len=i%2==0?94:50;
            string rail=n==3?(i%2==0?"#C0D5C5":"#429E68"):n==4?"#5E6670":"#48A5EE";
            R(d,18,y+3,len+3,7,B("#081722"),"#1B3446");
            R(d,16,y,len,7,G(rail,"#1B3449"),"#95AFBC",1);
            R(d,20,y+2,len-8,2.3,B("#0A131E"),radius:.2);
        }
        R(d,111,112,34,43,Metal(n==5?"#79B9E7":n==4?"#64717C":"#77A990",n==5?"#3477AF":n==4?"#303B45":"#3E6B54",n==5?"#123961":"#152528",120),"#829AA9",2);
        for(int i=0;i<7;i++){
            L(d,114+i*4.2,115,114+i*4.2,151,"#233C4A",1.8);
            L(d,115+i*4.2,115,115+i*4.2,151,"#ABC5D0",.65);
        }
        L(d,113,113,143,113,"#D0DFE2",.95);
        if(n>=4){
            R(d,25,95,78,9,G(n==5?"#5CA6ED":"#3D454E",n==5?"#193D79":"#171D25"),"#93B9CF",1.6);
            L(d,29,97,98,97,"#82C4ED",1.3);
        }
        for(int i=0;i<4;i++)R(d,112+i*10.3,164,8,10,G("#6A879B","#273B4C"),"#A3BCC4",.7);
        // Extra edge area of the square-format board: ATX power block, SATA
        // stack and small capacitors; no empty superfluous margins.
        R(d,157,16,17,66,G("#4E5962","#10171D"),"#A0ADB4",1.5);
        for(int i=0;i<12;i++){R(d,160,19+i*4.8,4.5,3.2,B("#10191E"),radius:.5);R(d,167,19+i*4.8,4.5,3.2,B("#10191E"),radius:.5);}
        for(int i=0;i<5;i++){R(d,154,105+i*10,20,7,G("#667D8A","#1C2C39"),"#A2B4BC",.8);R(d,159,107+i*10,14,3,B("#111D27"),radius:.3);}
        R(d,154,156,18,12,Metal("#85979E","#455969","#162431",85),"#7897A7",1.2);
        // Populate the exposed gaps with SMD components and a coin-cell battery.
        d.DrawEllipse(B("#0B1720"),P("#354955",.8),new Point(86,123),8.1,8.1);
        d.DrawEllipse(Metal("#F1F3E8","#ADB5AF","#54636A",120),P("#D6DCD7",.7),new Point(85,122),6.7,6.7);
        L(d,81,121.2,89,121.2,"#64747B",.6);
        L(d,85,117.5,85,125,"#64747B",.6);
        for(int i=0;i<9;i++){
            double x=21+i*9.3;
            R(d,x,91,3.4,2.1,B("#A59774"),"#10191D",.25);
            R(d,x+1,90.9,1.4,2.3,B("#443E32"),radius:.12);
        }
        for(int i=0;i<8;i++){
            double y=93+i*9.6;
            R(d,7,y,6,4,B("#1A2024"),"#5B6E72",.45);
            L(d,8,y+.8,12,y+.8,"#C1C5AA",.45);
        }
        // Restrained top illumination and lower edge shadow: still perfectly straight.
        var light=new LinearGradientBrush(Color.FromArgb(26,212,239,255),Color.FromArgb(0,0,0,0),110);
        d.DrawRoundedRectangle(light,null,new Rect(0,0,180,180),2,2);
        L(d,1,1,179,1,"#8FAEAC",.85);
        L(d,1,179,179,179,"#06121B",1.25);
        d.Pop();
    }
    static DrawingImage Create(int generation,bool board)
    {
        var g=new DrawingGroup();using(var d=g.Open()){
            var rect=new Rect(0,0,142,142);
            d.PushClip(new RectangleGeometry(rect,10,10));
            d.DrawRectangle(new RadialGradientBrush(Color.FromRgb(31,69,96),Color.FromRgb(5,20,33)),null,rect);

            if(board)FullBoard(d,generation);else Macro(d,generation,true);
            d.Pop();
        }g.Freeze();var img=new DrawingImage(g);img.Freeze();return img;
    }
    static readonly Dictionary<(string,bool),DrawingImage> Images=new();
    internal static DrawingImage? For(string? type,bool board)
    {
        int generation=type switch{"DDR3"=>3,"DDR4"=>4,"DDR5"=>5,_=>0};
        if(generation==0)return null;
        var key=(type!,board);
        if(!Images.TryGetValue(key,out var art))Images[key]=art=Create(generation,board);
        return art;
    }
}

