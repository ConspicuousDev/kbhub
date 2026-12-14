using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KBHub {
    // Palette, scale, type, vector icons and drawing helpers shared by every surface.
    static class UI {
        public static readonly Color Bg=Color.FromArgb(12,14,18), Panel=Color.FromArgb(22,25,31),
            Field=Color.FromArgb(34,38,46), Edge=Color.FromArgb(50,55,65), Text=Color.FromArgb(240,243,250),
            Sub=Color.FromArgb(160,170,188), Faint=Color.FromArgb(106,115,132), Blue=Color.FromArgb(92,194,255),
            On=Color.FromArgb(23,68,99), Green=Color.FromArgb(95,230,185), Red=Color.FromArgb(255,112,112),
            Ink=Color.FromArgb(8,22,33);
        // Controls lay out and paint in 96 DPI units. S converts them to device pixels.
        public static readonly float S=1;
        public static readonly bool Windows, Win11;
        public static bool Motion=true;

        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int action,int param,out bool value,int flags);
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct OsInfo {
            public int Size,Major,Minor,Build,Platform;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Pack;
        }
        [DllImport("ntdll.dll")] static extern int RtlGetVersion(ref OsInfo info);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);

        static UI() {
            Windows=Environment.OSVersion.Platform==PlatformID.Win32NT;
            if(Windows) {
                try {
                    SetProcessDPIAware();
                    var info=new OsInfo {Size=Marshal.SizeOf(typeof(OsInfo))};
                    if(RtlGetVersion(ref info)==0) Win11=info.Build>=22000;
                    bool animated;
                    if(SystemParametersInfo(0x1042,0,out animated,0)) Motion=animated;
                    using(var g=Graphics.FromHwnd(IntPtr.Zero)) S=g.DpiX/96f;
                } catch(Exception) { /* Older systems keep the 96 DPI defaults. */ }
            }
            float forced;
            string scale=Environment.GetEnvironmentVariable("KBHUB_SCALE");
            if(scale!=null && float.TryParse(scale,System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,out forced) && forced>=1 && forced<=4) S=forced;
        }
        public static int Px(float v) { return (int)Math.Round(v*S); }
        public static Rectangle Px(float x,float y,float w,float h) { return new Rectangle(Px(x),Px(y),Px(w),Px(h)); }

        static readonly Dictionary<int,Font> fonts=new Dictionary<int,Font>();
        // Cached face in logical pixels for painting under the scale transform.
        public static Font Font(float size,bool bold=false) {
            int key=(int)Math.Round(size*8)*2+(bold?1:0);
            Font f;
            if(!fonts.TryGetValue(key,out f))
                fonts[key]=f=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            return f;
        }
        // Face in device pixels for native text boxes.
        public static Font Native(float size,bool bold=false) { return Font(size*S,bold); }

        public static Color Mix(Color a,Color b,float t) {
            t=Math.Max(0,Math.Min(1,t));
            return Color.FromArgb((int)(a.A+(b.A-a.A)*t),(int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
        }
        public static Color Lift(Color c,int n) {
            return Color.FromArgb(Math.Min(255,c.R+n),Math.Min(255,c.G+n),Math.Min(255,c.B+n));
        }
        // Prepares a paint surface in logical units.
        public static Graphics Begin(Graphics g) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.ScaleTransform(S,S);
            return g;
        }
        public static GraphicsPath Box(float x,float y,float w,float h,float r) {
            var p=new GraphicsPath();
            float d=Math.Max(.1f,Math.Min(r*2,Math.Min(w,h)));
            p.AddArc(x,y,d,d,180,90); p.AddArc(x+w-d,y,d,d,270,90);
            p.AddArc(x+w-d,y+h-d,d,d,0,90); p.AddArc(x,y+h-d,d,d,90,90);
            p.CloseFigure();
            return p;
        }
        public static void Round(Graphics g,float x,float y,float w,float h,float r,Color color,Color border) {
            if(w<=0 || h<=0) return;
            using(var p=Box(x,y,w,h,r)) {
                if(color.A!=0) using(var b=new SolidBrush(color)) g.FillPath(b,p);
                if(!border.IsEmpty && border.A!=0) using(var pen=new Pen(border)) g.DrawPath(pen,p);
            }
        }
        static readonly StringFormat[] formats=new StringFormat[6];
        // align: 0 left, 1 centre, 2 right. Wrapped text is anchored to the top.
        public static void Write(Graphics g,string text,Font font,Color color,RectangleF area,int align=0,bool wrap=false) {
            if(String.IsNullOrEmpty(text) || area.Width<=0) return;
            int i=align+(wrap?3:0);
            if(formats[i]==null) formats[i]=new StringFormat(wrap?0:StringFormatFlags.NoWrap) {
                Trimming=StringTrimming.EllipsisCharacter,
                LineAlignment=wrap?StringAlignment.Near:StringAlignment.Center,
                Alignment=align==1?StringAlignment.Center:align==2?StringAlignment.Far:StringAlignment.Near};
            using(var b=new SolidBrush(color)) g.DrawString(text,font,b,area,formats[i]);
        }
        public static float Measure(Graphics g,string text,Font font) {
            return String.IsNullOrEmpty(text)?0:g.MeasureString(text,font,4000,StringFormat.GenericDefault).Width;
        }
        public static float Measure(string text,Font font) {
            using(var bmp=new Bitmap(1,1)) using(var g=Graphics.FromImage(bmp)) return Measure(g,text,font);
        }

        // Icons are drawn in a 20 unit box.
        public static void Glyph(Graphics g,string kind,float x,float y,Color color,float scale=1) {
            if(kind==null) return;
            var state=g.Save();
            g.TranslateTransform(x,y);
            if(scale!=1) g.ScaleTransform(scale,scale);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=new Pen(color,1.6f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
            using(var b=new SolidBrush(color)) {
                Action<float,float,float,float> l=(a,c,d,e)=>g.DrawLine(p,a,c,d,e);
                Action<float[]> poly=v=>{
                    var pts=new PointF[v.Length/2];
                    for(int i=0;i<pts.Length;i++) pts[i]=new PointF(v[i*2],v[i*2+1]);
                    g.DrawPolygon(p,pts);
                };
                switch(kind) {
                    case "more":for(int i=2;i<=16;i+=7)g.FillEllipse(b,i,8,3.5f,3.5f);break;
                    case "down": l(5,8,10,13);l(10,13,15,8);break;
                    case "up": l(5,12,10,7);l(10,7,15,12);break;
                    case "chevron": l(8,5,13,10);l(13,10,8,15);break;
                    case "back": l(12,5,7,10);l(7,10,12,15);break;
                    case "tick":l(4,10.5f,8,14.5f);l(8,14.5f,16,5.5f);break;
                    case "add":l(4,10,16,10);l(10,4,10,16);break;
                    case "close":l(5.5f,5.5f,14.5f,14.5f);l(5.5f,14.5f,14.5f,5.5f);break;
                    case "min":l(5,10,15,10);break;
                    case "max":g.DrawRectangle(p,5.5f,5.5f,9,9);break;
                    case "restore":g.DrawRectangle(p,5,7.5f,7.5f,7.5f);
                        g.DrawLines(p,new[]{new PointF(7.5f,7.5f),new PointF(7.5f,5),new PointF(15,5),new PointF(15,12.5f),new PointF(12.5f,12.5f)});break;
                    case "off":g.DrawEllipse(p,3,3,14,14);l(5.5f,14.5f,14.5f,5.5f);break;
                    case "search":g.DrawEllipse(p,3,3,10,10);l(12,12,17,17);break;
                    case "reset":g.DrawArc(p,3.5f,3.5f,13,13,210,290);l(2.5f,3,2.5f,8);l(2.5f,8,7.5f,8);break;
                    case "cw":g.ScaleTransform(-1,1);g.TranslateTransform(-20,0);
                        g.DrawArc(p,3.5f,3.5f,13,13,210,290);l(2.5f,3,2.5f,8);l(2.5f,8,7.5f,8);break;
                    case "macro":g.DrawEllipse(p,2,2,5,5);g.DrawEllipse(p,13,13,5,5);
                        g.DrawLines(p,new[]{new PointF(7,4.5f),new PointF(15.5f,4.5f),new PointF(4.5f,15.5f),new PointF(13,15.5f)});break;
                    case "profile":case "layers":poly(new float[]{2,7,10,3,18,7,10,11});
                        for(int i=10;i<=13;i+=3){l(2,i,10,i+4);l(10,i+4,18,i);}break;
                    case "scroll":l(10,3,10,17);l(6.5f,6.5f,10,3);l(10,3,13.5f,6.5f);l(6.5f,13.5f,10,17);l(10,17,13.5f,13.5f);break;
                    case "play":case "next":case "prev":
                        if(kind=="prev"){ g.TranslateTransform(20,0);g.ScaleTransform(-1,1); }
                        g.FillPolygon(b,new[]{new PointF(4,4),new PointF(13,10),new PointF(4,16)});
                        l(15.5f,4.5f,15.5f,15.5f); if(kind=="play")l(18.5f,4.5f,18.5f,15.5f);break;
                    case "vol":case "mute":g.FillPolygon(b,new[]{new PointF(2,7.5f),new PointF(5,7.5f),new PointF(9.5f,4),
                            new PointF(9.5f,16),new PointF(5,12.5f),new PointF(2,12.5f)});
                        if(kind=="mute"){l(13,7.5f,18,12.5f);l(13,12.5f,18,7.5f);}
                        else{g.DrawArc(p,8,6,6,8,-55,110);g.DrawArc(p,8,3,10,14,-55,110);}break;
                    case "clock":g.DrawEllipse(p,3,3,14,14);l(10,6,10,10);l(10,10,13,12);break;
                    case "delete":l(4,5.5f,16,5.5f);l(8,3,12,3);
                        g.DrawLines(p,new[]{new PointF(5.5f,6),new PointF(6.5f,17),new PointF(13.5f,17),new PointF(14.5f,6)});
                        l(8.5f,9,8.5f,14);l(11.5f,9,11.5f,14);break;
                    case "edit":poly(new float[]{3.5f,13.5f,13,4,16,7,6.5f,16.5f,3,17});l(11,6,14,9);break;
                    case "import":case "export":
                        g.DrawLines(p,new[]{new PointF(3,13),new PointF(3,17),new PointF(17,17),new PointF(17,13)});
                        l(10,3,10,13);float a=kind=="import"?13:3;l(6,kind=="import"?9:7,10,a);l(14,kind=="import"?9:7,10,a);break;
                    case "wheel":Round(g,2,5,16,10,3,Color.Empty,color);for(int i=6;i<=14;i+=4)l(i,8,i,12);break;
                    case "keyboard":Round(g,1.5f,4.5f,17,11,2.5f,Color.Empty,color);
                        for(int i=5;i<17;i+=3)for(int j=8;j<=10;j+=3)g.FillRectangle(b,i-.4f,j-.6f,1.6f,1.6f);l(7,13,13,13);break;
                    case "sliders":l(3,5.5f,17,5.5f);l(3,14.5f,17,14.5f);
                        g.FillEllipse(b,10.5f,3,5,5);g.FillEllipse(b,4.5f,12,5,5);break;
                    case "power":g.DrawArc(p,4,4.5f,12,12,-55,290);l(10,2.5f,10,9);break;
                    case "info":g.DrawEllipse(p,3,3,14,14);l(10,9.5f,10,13.5f);g.FillEllipse(b,9,5.8f,2,2);break;
                    case "warn":poly(new float[]{10,3,18,16.5f,2,16.5f});l(10,8,10,12);g.FillEllipse(b,9.1f,13.3f,1.8f,1.8f);break;
                    case "folder":poly(new float[]{2.5f,5,8,5,10,7.5f,17.5f,7.5f,17.5f,16,2.5f,16});break;
                    case "link":g.DrawLines(p,new[]{new PointF(8.5f,4.5f),new PointF(4,4.5f),new PointF(4,16),new PointF(15.5f,16),new PointF(15.5f,11.5f)});
                        l(11.5f,3.5f,16.5f,3.5f);l(16.5f,3.5f,16.5f,8.5f);l(16.5f,3.5f,9.5f,10.5f);break;
                    case "startup":g.FillPolygon(b,new[]{new PointF(11,2),new PointF(4.5f,11),new PointF(9,11),
                        new PointF(8,18),new PointF(15.5f,8.5f),new PointF(10.5f,8.5f)});break;
                    case "shield":poly(new float[]{10,2.5f,16.5f,5,16.5f,10,10,17.5f,3.5f,10,3.5f,5});l(7,10,9.3f,12.3f);l(9.3f,12.3f,13.2f,7.6f);break;
                    case "backspace":poly(new float[]{7,5,17.5f,5,17.5f,15,7,15,2.5f,10});l(10,8,14,12);l(14,8,10,12);break;
                    case "tab":l(3,10,13,10);l(9.5f,6.5f,13,10);l(9.5f,13.5f,13,10);l(16.5f,5.5f,16.5f,14.5f);break;
                    case "enter":g.DrawLines(p,new[]{new PointF(15.5f,4.5f),new PointF(15.5f,11),new PointF(4.5f,11)});
                        l(8,7.5f,4.5f,11);l(8,14.5f,4.5f,11);break;
                    case "shift":poly(new float[]{10,3.5f,16.5f,10,13,10,13,16,7,16,7,10,3.5f,10});break;
                    case "caps":poly(new float[]{10,2.5f,16,8.5f,13,8.5f,13,12,7,12,7,8.5f,4,8.5f});l(7,16,13,16);break;
                    case "left":l(4,10,16,10);l(8,6,4,10);l(8,14,4,10);break;
                    case "right":l(4,10,16,10);l(12,6,16,10);l(12,14,16,10);break;
                    case "upa":l(10,4,10,16);l(6,8,10,4);l(14,8,10,4);break;
                    case "downa":l(10,4,10,16);l(6,12,10,16);l(14,12,10,16);break;
                    case "space":g.DrawLines(p,new[]{new PointF(4,8.5f),new PointF(4,12.5f),new PointF(16,12.5f),new PointF(16,8.5f)});break;
                    case "menu":Round(g,3.5f,3.5f,13,13,2,Color.Empty,color);l(6.5f,7.5f,13.5f,7.5f);l(6.5f,10,13.5f,10);l(6.5f,12.5f,13.5f,12.5f);break;
                    case "record":g.FillEllipse(b,4.5f,4.5f,11,11);break;
                    case "stop":Round(g,5,5,10,10,2.5f,color,Color.Empty);break;
                    case "once":l(4,10,14,10);l(10.5f,6.5f,14,10);l(10.5f,13.5f,14,10);l(17,6,17,14);break;
                    case "plug":l(7,3,7,7);l(13,3,13,7);g.DrawLines(p,new[]{new PointF(4.5f,7),new PointF(15.5f,7),new PointF(15.5f,10),new PointF(12.5f,13.5f),new PointF(7.5f,13.5f),new PointF(4.5f,10),new PointF(4.5f,7)});l(10,13.5f,10,17.5f);break;
                    case "note":g.FillEllipse(b,3.5f,12,5.5f,4.5f);g.FillEllipse(b,11.5f,10,5.5f,4.5f);
                        g.DrawLines(p,new[]{new PointF(8.3f,14),new PointF(8.3f,5),new PointF(16.3f,3),new PointF(16.3f,12)});break;
                    case "copy":Round(g,7,7,10,10,2,Color.Empty,color);g.DrawLines(p,new[]{new PointF(4,12.5f),new PointF(4,4),new PointF(12.5f,4)});break;
                    case "mark":Round(g,2.5f,2.5f,4.5f,15,1.2f,color,Color.Empty);Round(g,9,2.5f,8.5f,6,1.2f,color,Color.Empty);
                        Round(g,9,10.5f,6,7,1.2f,color,Color.Empty);break;
                }
            }
            g.Restore(state);
        }
        public static string Icon(int key) {
            switch(key) {
                case Audio.Raise:case Audio.Lower:return "vol";case 0:return "off"; case 174:case 175:return "vol"; case 173:return "mute";
                case 179:return "play"; case 176:return "next"; case 177:return "prev";
                case 1001:case 1002:return "scroll"; default:return key<0?"macro":"keyboard";
            }
        }
        // Dark hover text shared by the board and icon buttons.
        public static ToolTip Tips() {
            var t=new ToolTip {InitialDelay=450,ReshowDelay=100,AutoPopDelay=6000,OwnerDraw=true,BackColor=Field,ForeColor=Text};
            t.Popup+=(s,e)=>{
                var size=TextRenderer.MeasureText(t.GetToolTip(e.AssociatedControl),Native(12.5f));
                e.ToolTipSize=new Size(size.Width+Px(14),size.Height+Px(10));
            };
            t.Draw+=(s,e)=>{
                using(var b=new SolidBrush(Field)) e.Graphics.FillRectangle(b,e.Bounds);
                using(var p=new Pen(Edge)) e.Graphics.DrawRectangle(p,0,0,e.Bounds.Width-1,e.Bounds.Height-1);
                TextRenderer.DrawText(e.Graphics,e.ToolTipText,Native(12.5f),e.Bounds,Text,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
            };
            return t;
        }
        // Rounded corners from the compositor on Windows 11, a clipped region elsewhere.
        // Popups paint their own edge, so the system one is turned off.
        public const float SystemRadius=8;
        public static void Corners(Form f,float radius) {
            if(Win11) {
                try {
                    int round=2, dark=1, none=unchecked((int)0xFFFFFFFE);
                    DwmSetWindowAttribute(f.Handle,33,ref round,4);
                    DwmSetWindowAttribute(f.Handle,20,ref dark,4);
                    DwmSetWindowAttribute(f.Handle,34,ref none,4);
                    return;
                } catch(Exception) { /* Fall back to a region. */ }
            }
            using(var shape=Box(0,0,f.Width,f.Height,radius*S)) {
                var old=f.Region;
                f.Region=new Region(shape);
                if(old!=null) old.Dispose();
            }
        }
        public static void Dark(Form f) {
            if(!Windows) return;
            try {
                int dark=1, edge=Edge.R|Edge.G<<8|Edge.B<<16;
                DwmSetWindowAttribute(f.Handle,20,ref dark,4);
                if(Win11) DwmSetWindowAttribute(f.Handle,34,ref edge,4);
            } catch(Exception) { /* Cosmetic only. */ }
        }
    }

    // One shared clock drives every transition. Each key owns at most one running tween.
    static class Anim {
        sealed class Run { public object Key; public long Start; public int Ms; public Action<float> Step; public Action Done; }
        static readonly List<Run> runs=new List<Run>();
        static readonly Stopwatch clock=Stopwatch.StartNew();
        static Timer timer;
        // Tests and reduced-motion systems finish every transition immediately.
        public static bool Instant;
        public static float Ease(float t) { t=1-t; return 1-t*t*t; }
        public static void Start(object key,int ms,Action<float> step,Action done=null) {
            Stop(key);
            if(Instant || !UI.Motion || ms<=0) { step(1); if(done!=null) done(); return; }
            runs.Add(new Run {Key=key,Start=clock.ElapsedMilliseconds,Ms=ms,Step=step,Done=done});
            step(0);
            if(timer==null) { timer=new Timer {Interval=10}; timer.Tick+=(s,e)=>Tick(); }
            timer.Start();
        }
        public static void Stop(object key) { runs.RemoveAll(r=>Object.Equals(r.Key,key)); }
        public static bool Running(object key) { return runs.Exists(r=>Object.Equals(r.Key,key)); }
        static void Tick() {
            long now=clock.ElapsedMilliseconds;
            foreach(var r in runs.ToArray()) {
                if(!runs.Contains(r)) continue;
                float t=Math.Min(1f,(now-r.Start)/(float)r.Ms);
                try { r.Step(Ease(t)); }
                catch(ObjectDisposedException) { runs.Remove(r); continue; }
                if(t>=1) {
                    runs.Remove(r);
                    if(r.Done!=null) try { r.Done(); } catch(ObjectDisposedException) {}
                }
            }
            if(runs.Count==0) timer.Stop();
        }
    }
}
