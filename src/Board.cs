using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

namespace KBHub {
    sealed class Board : Control {
        public List<Cap> KeysShown;
        public Profile Profile;
        public Action<Cap> Pick,Assign;
        public bool Choosing;
        public int Layer;
        Cap hover,pressed,selected;
        // Eased hover and selection levels per key.
        readonly Dictionary<Cap,float> heat=new Dictionary<Cap,float>(),glow=new Dictionary<Cap,float>();
        readonly ToolTip tips=UI.Tips();
        static float Level(Dictionary<Cap,float> map,Cap k) { float v; return k!=null && map.TryGetValue(k,out v)?v:0; }
        void Ease(Dictionary<Cap,float> map,Cap k,bool on,int kind) {
            if(k==null) return;
            float from=Level(map,k),to=on?1:0;
            Anim.Start(Tuple.Create(this,k,kind),on?110:200,t=>{map[k]=from+(to-from)*t;Invalidate();});
        }
        public Cap Selected {
            get { return selected; }
            set {
                if(selected==value) return;
                Ease(glow,selected,false,1);
                selected=value;
                Ease(glow,value,true,1);
            }
        }
        void Hover(Cap next) {
            if(next==hover) return;
            Ease(heat,hover,false,0);
            hover=next;
            Ease(heat,next,true,0);
        }
        protected override void Dispose(bool disposing) {
            if(disposing) {
                tips.Dispose();
                if(KeysShown!=null) foreach(var k in KeysShown) { Anim.Stop(Tuple.Create(this,k,0));Anim.Stop(Tuple.Create(this,k,1)); }
            }
            base.Dispose(disposing);
        }
        string Describe(Cap k) {
            if(k==null) return "";
            if(k.Code<0) return k.Label+" is controlled by the keyboard";
            if(Wheel(k)) return "Volume roller";
            int target;
            return Profile!=null && (Profile.Bindings.TryGetValue(Combo.Slot(k.Code,Layer),out target) ||
                Profile.Bindings.TryGetValue(k.Code,out target))?k.Label+" → "+Profile.Target(target):k.Label;
        }
        public Board() {
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        }
        float Units { get { return KeysShown.Max(k=>k.Box.Right); } }
        float Unit { get { return Math.Min((Width-12)/(Units+.42f),(Height-18)/7.85f); } }
        PointF Origin { get { return new PointF((Width-Unit*Units)/2,(Height-Unit*7.25f)/2); } }
        public Cap At(Point p) {
            var o=Origin;
            float u=Unit;
            return KeysShown.FirstOrDefault(k=>k.Box.Contains((p.X-o.X)/u,(p.Y-o.Y)/u));
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            Cap next=At(e.Location);
            if(next==hover) return;
            Hover(next);
            tips.SetToolTip(this,Describe(next));
            Cursor=hover!=null && hover.Code>0 ? Cursors.Hand : Cursors.Default;
        }
        protected override void OnMouseLeave(EventArgs e) { Hover(null); }
        protected override void OnMouseDown(MouseEventArgs e) {
            pressed=At(e.Location);
        }
        protected override void OnMouseUp(MouseEventArgs e) {
            var k=At(e.Location);
            if(k==null || k!=pressed || k.Code<1 || e.Button==MouseButtons.Middle) return;
            pressed=null;
            if(e.Button==MouseButtons.Right || Choosing) Assign(k);
            else if(e.Button==MouseButtons.Left) Pick(k);
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(BackColor);
            if(KeysShown==null || Unit<5) return;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.TranslateTransform(Origin.X,Origin.Y);
            g.ScaleTransform(Unit/50,Unit/50);
            Render(g,Units*50,KeysShown,Profile,Layer);
        }
        static Color C(int rgb) { return Color.FromArgb(unchecked((int)0xff000000)|rgb); }
        static int Blend(int a,int b,float t) { return UI.Mix(C(a),C(b),t).ToArgb()&0xffffff; }
        static string Legend(int code) {
            switch(code) {
                case 8:return "backspace"; case 9:return "tab"; case 13:return "enter"; case 20:return "caps";
                case 160:case 161:return "shift"; case 32:return "space"; case 93:return "menu";
                case 37:return "left"; case 38:return "upa"; case 39:return "right"; case 40:return "downa";
                default:return null;
            }
        }
        static void Shape(Graphics g,float x,float y,float w,float h,float r,int top,int bottom) {
            using(var path=new GraphicsPath()) {
                float d=r*2;
                path.AddArc(x,y,d,d,180,90); path.AddArc(x+w-d,y,d,d,270,90);
                path.AddArc(x+w-d,y+h-d,d,d,0,90); path.AddArc(x,y+h-d,d,d,90,90);
                path.CloseFigure();
                using(var b=new LinearGradientBrush(new RectangleF(x,y-1,w,h+2),C(top),C(bottom),90f)) g.FillPath(b,path);
            }
        }
        static void Label(Graphics g,string text,float x,float y,float size,Color color) {
            var f=UI.Font(size,true);
            using(var brush=new SolidBrush(color))
            using(var format=new StringFormat { Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center })
                g.DrawString(text,f,brush,x,y,format);
        }
        static void Media(Graphics g,int code,float x,float y,Color color) {
            using(var pen=new Pen(color,2))
            using(var b=new SolidBrush(color)) {
                if(code==-2) {
                    g.DrawEllipse(pen,x-4,y-4,8,8);
                    for(int i=0;i<8;i++) {
                        float a=(float)Math.Cos(i*Math.PI/4),d=(float)Math.Sin(i*Math.PI/4);
                        g.DrawLine(pen,x+a*6,y+d*6,x+a*9,y+d*9);
                    }
                } else if(code==-1) {
                    g.DrawRectangle(pen,x-7,y-5,14,10);
                    g.DrawLine(pen,x-5,y,x-1,y); g.DrawLine(pen,x-3,y-2,x-3,y+2);
                    g.FillEllipse(b,x+2,y-1,3,3);
                } else if(code==173) {
                    g.FillPolygon(b,new[]{new PointF(x-8,y-3),new PointF(x-5,y-3),new PointF(x-1,y-7),
                        new PointF(x-1,y+7),new PointF(x-5,y+3),new PointF(x-8,y+3)});
                    g.DrawLine(pen,x+2,y-3,x+8,y+3); g.DrawLine(pen,x+2,y+3,x+8,y-3);
                } else {
                    int s=code==177 ? -1 : 1;
                    g.FillPolygon(b,new[]{new PointF(x-6*s,y-7),new PointF(x-6*s,y+7),new PointF(x+3*s,y)});
                    g.DrawLine(pen,x+6*s,y-7,x+6*s,y+7);
                    if(code==179) g.DrawLine(pen,x+10,y-7,x+10,y+7);
                }
            }
        }
        void Render(Graphics g,float width,List<Cap> keys,Profile profile,int layer) {
            Shape(g,-10,-12,width+20,392,12,0x14161a,0x050609);
            Shape(g,-10,-14,width+20,388,11,0x686c74,0x30313a);
            Shape(g,-9,-13,width+18,385,10,0x373a41,0x1e2026);
            Shape(g,-6,45,width+12,323,7,0x121418,0x0c0d11);
            Shape(g,7,7,6,23,2,0x9de6ff,0x40adfa);
            Shape(g,16,7,14,9,2,0x9de6ff,0x40adfa);
            Shape(g,16,20,9,10,2,0x9de6ff,0x40adfa);
            foreach(var k in keys) {
                var a=k.Box;
                float x=a.X*50,y=a.Y*50,w=a.Width*50,h=a.Height*50;
                bool mapped=profile!=null && profile.Bindings.ContainsKey(Combo.Slot(k.Code,layer));
                float hot=Level(heat,k),focus=Level(glow,k);
                Color ink=Color.FromArgb(109+(int)(x/width*78),222-(int)(x/width*60),255);
                if(mapped) ink=UI.Green;
                if(k.Code<0) ink=C(0x7d828d);
                else ink=UI.Mix(ink,Color.White,Math.Max(hot,focus));
                if(k.Code==174 || k.Code==175) {
                    if(k.Code==175) continue;
                    var twin=keys.FirstOrDefault(c=>c.Code==175);
                    float active=Math.Max(Math.Max(hot,focus),Math.Max(Level(heat,twin),Level(glow,twin)));
                    bool bound=mapped || (profile!=null && profile.Bindings.ContainsKey(Combo.Slot(175,layer)));
                    int rim=Blend(bound ? 0x50e1b0 : 0x141619,0x65cfff,active);
                    Shape(g,x,0,125,37,6,rim,rim);
                    Shape(g,x+2,2,121,33,5,0x080a0c,0x181a1f);
                    Shape(g,x+6,4,113,27,4,0x858890,0x101216);
                    Shape(g,x+17,4,91,27,3,0x52565f,0x101115);
                    for(int i=6;i<30;i+=3)
                        g.DrawLine(i==9 ? Pens.Gray : Pens.Black,x+19,i,x+106,i);
                    continue;
                }
                if(y==0) {
                    float cx=x+25;
                    g.FillEllipse(Brushes.Black,cx-18,2,36,36);
                    using(var b=new LinearGradientBrush(new PointF(cx,0),new PointF(cx,36),
                        UI.Mix(C(Blend(0x454950,0x606675,hot)),UI.Blue,focus),C(0x17191e)))
                        g.FillEllipse(b,cx-16,2,32,32);
                    Media(g,k.Code,cx,18,ink);
                    if(focus>0) using(var ring=new Pen(Color.FromArgb((int)(focus*255),173,216,230))) g.DrawEllipse(ring,cx-17,1,34,34);
                    continue;
                }
                Shape(g,x+1,y+2,w-2,h-2,6,0x07090c,0x030407);
                Shape(g,x+2,y+1,w-4,h-4,5,Blend(Blend(0x4c4e55,0x8198ae,hot),0xacebff,focus),Blend(0x111317,0x287acc,focus));
                Shape(g,x+5,y+2,w-10,h-10,4,Blend(Blend(0x30333a,0x4c586c,hot),0x53bffa,focus),
                    Blend(Blend(0x212329,0x343f52,hot),0x1575c9,focus));
                string legend=Legend(k.Code);
                if(legend!=null) UI.Glyph(g,legend,x+w/2-9,y+(h-6)/2-9,ink,.9f);
                else {
                    string label=k.Label;
                    switch(k.Code) {
                        case 145: label="Scr"; break;
                        case 44: label="Prt"; break;
                        case 162: case 163: label="Ctrl"; break;
                        case 164: case 165: label="Alt"; break;
                    }
                    float size=label.Length==1 ? 15 : label.Length>4 && w<=50 ? 9 : 11;
                    Label(g,label,x+w/2,y+(h-6)/2,size,ink);
                }
                if(mapped) Shape(g,x+w/2-8,y+h-10,16,3,1,0x6ff5c7,0x6ff5c7);
            }
        }
        public static bool Wheel(Cap k) { return k!=null && (k.Code==174 || k.Code==175); }
    }
}
