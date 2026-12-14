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
        public Action<Cap> Pick, Assign;
        Cap hover;
        public Board() { DoubleBuffered=true; ResizeRedraw=true; }
        public static RectangleF BoundsFor(Cap k,float unit) {
            var b=k.Box;
            return new RectangleF(b.X*unit+3,b.Y*unit+3,b.Width*unit-6,b.Height*unit-6);
        }
        float Unit { get { return Width/KeysShown.Max(k=>k.Box.Right); } }
        Cap At(Point p) {
            float u=Unit;
            return KeysShown.FirstOrDefault(k=>BoundsFor(k,u).Contains(p));
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            Cap next=At(e.Location);
            if(next==hover) return;
            hover=next;
            Cursor=hover!=null && hover.Code>0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e) { hover=null; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) {
            var k=At(e.Location);
            if(k==null || k.Code<1) return;
            if(e.Button==MouseButtons.Right) Assign(k);
            if(e.Button==MouseButtons.Left) Pick(k);
        }
        protected override void OnPaint(PaintEventArgs e) {
            Render(e.Graphics,Unit,KeysShown,Profile,Selected,hover);
        }
        public static void Render(Graphics g,float unit,List<Cap> keys,Profile profile,Cap selected,Cap hover) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using(var font=new Font("Segoe UI",unit*.24f,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var tiny=new Font("Segoe UI",unit*.18f,GraphicsUnit.Pixel))
            using(var center=new StringFormat { Alignment=StringAlignment.Center, LineAlignment=StringAlignment.Center })
            using(var fill=new SolidBrush(Color.Black))
            using(var ink=new SolidBrush(Color.White)) {
                foreach(var key in keys) {
                    var r=BoundsFor(key,unit);
                    int target;
                    bool mapped=profile!=null && profile.Bindings.TryGetValue(key.Code,out target);
                    bool focus=key==selected;
                    fill.Color=focus ? MainWindow.Mint : key==hover ? Color.FromArgb(73,82,96) :
                        mapped ? Color.FromArgb(29,79,72) : key.Box.Y==0 ? Color.FromArgb(43,49,60) : Color.FromArgb(53,60,73);
                    using(var path=new GraphicsPath()) {
                        float d=Math.Min(r.Height/2,unit*.19f);
                        path.AddArc(r.X,r.Y,d,d,180,90);
                        path.AddArc(r.Right-d,r.Y,d,d,270,90);
                        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
                        path.AddArc(r.X,r.Bottom-d,d,d,90,90);
                        path.CloseFigure();
                        g.FillPath(fill,path);
                    }
                    ink.Color=focus ? Color.FromArgb(12,34,33) : key.Code<0 ? Color.Gray : Color.WhiteSmoke;
                    if(mapped) {
                        var half=new RectangleF(r.X,r.Y,r.Width,r.Height*.47f);
                        g.DrawString(key.Label,tiny,ink,half,center);
                        r.Y+=half.Height; r.Height-=half.Height;
                        if(!focus) ink.Color=MainWindow.Mint;
                    }
                    string label=mapped ? Layouts.Name(profile.Bindings[key.Code]) : key.Label;
                    if(mapped && label.Length>5 && key.Box.Width<1.5f)
                        label=label=="Disabled" ? "Off" : label=="Backspace" ? "Bksp" : label.Substring(0,5);
                    g.DrawString(label,label.Length>3 && key.Box.Width<1.5f ? tiny : font,ink,r,center);
                }
            }
        }
    }
}
