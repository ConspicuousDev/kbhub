using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

namespace KBHub {
    sealed class Board : Control {
        public List<Cap> KeysShown;
        public Cap Selected;
        public Profile Profile;
        public Action<Cap> Pick,Assign;
        public bool Choosing;
        public int Layer;
        Cap hover,pressed;
        readonly ToolTip tips=new ToolTip {InitialDelay=400,ReshowDelay=80};
        protected override void Dispose(bool disposing) {
            if(disposing) tips.Dispose();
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
        public Board() { DoubleBuffered=true; ResizeRedraw=true; }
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
            hover=next;
            tips.SetToolTip(this,Describe(next));
            Cursor=hover!=null && hover.Code>0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e) { hover=null; Invalidate(); }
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
            if(KeysShown==null || Unit<5) return;
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.TranslateTransform(Origin.X,Origin.Y);
            g.ScaleTransform(Unit/50,Unit/50);
            Render(g,Units*50,KeysShown,Profile,Selected,hover,Layer);
        }
        static Color C(int rgb) { return Color.FromArgb(unchecked((int)0xff000000)|rgb); }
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
            using(var f=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel))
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
        static void Render(Graphics g,float width,List<Cap> keys,Profile profile,Cap selected,Cap hover,int layer) {
            Shape(g,-10,-12,width+20,392,12,0x14161a,0x050609);
            Shape(g,-10,-14,width+20,388,11,0x686c74,0x30313a);
            Shape(g,-9,-13,width+18,385,10,0x373a41,0x1e2026);
            Shape(g,-6,45,width+12,323,7,0x121418,0x0c0d11);
            Shape(g,7,7,6,23,2,0x9de6ff,0x40adfa);
            Shape(g,16,7,14,9,2,0x9de6ff,0x40adfa);
            Shape(g,16,20,9,10,2,0x9de6ff,0x40adfa);
            Label(g,"CAPS",492,25,8,C(0x9398a3));
            g.FillEllipse(Brushes.Gray,490,9,4,4);
            foreach(var k in keys) {
                var a=k.Box;
                float x=a.X*50,y=a.Y*50,w=a.Width*50,h=a.Height*50;
                bool mapped=profile!=null && profile.Bindings.ContainsKey(Combo.Slot(k.Code,layer));
                bool focus=k==selected, hot=k==hover;
                Color ink=Color.FromArgb(109+(int)(x/width*78),222-(int)(x/width*60),255);
                if(mapped) ink=MainWindow.Green;
                if(focus || hot) ink=Color.White;
                if(k.Code==174 || k.Code==175) {
                    if(k.Code==175) continue;
                    bool active=Wheel(selected)||Wheel(hover);
                    bool bound=mapped || (profile!=null && profile.Bindings.ContainsKey(Combo.Slot(175,layer)));
                    int rim=active ? 0x65cfff : bound ? 0x50e1b0 : 0x141619;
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
                        focus ? MainWindow.Accent : C(hot ? 0x606675 : 0x454950),C(0x17191e)))
                        g.FillEllipse(b,cx-16,2,32,32);
                    Media(g,k.Code,cx,18,k.Code<0 ? Color.DarkGray : ink);
                    if(focus) g.DrawEllipse(Pens.LightBlue,cx-17,1,34,34);
                    continue;
                }
                Shape(g,x+1,y+2,w-2,h-2,6,0x07090c,0x030407);
                Shape(g,x+2,y+1,w-4,h-4,5,focus ? 0xacebff : hot ? 0x8198ae : 0x4c4e55,focus ? 0x287acc : 0x111317);
                Shape(g,x+5,y+2,w-10,h-10,4,focus ? 0x53bffa : hot ? 0x4c586c : 0x30333a,
                    focus ? 0x1575c9 : hot ? 0x343f52 : 0x212329);
                string label=k.Label;
                switch(k.Code) {
                    case 8: label="←"; break;
                    case 32: label="—"; break;
                    case 145: label="Scr"; break;
                    case 44: label="Prt"; break;
                    case 160: case 161: label="Shift"; break;
                    case 162: case 163: label="Ctrl"; break;
                    case 164: case 165: label="Alt"; break;
                }
                float size=label.Length==1 ? 15 : label.Length>4 && w<=50 ? 9 : 11;
                Label(g,label,x+w/2,y+(h-6)/2,size,ink);
                if(mapped) Shape(g,x+w/2-8,y+h-10,16,3,1,0x6ff5c7,0x6ff5c7);
            }
        }
        public static bool Wheel(Cap k) { return k!=null && (k.Code==174 || k.Code==175); }
    }
}
