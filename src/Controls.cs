using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

namespace KBHub {
    static class UI {
        public static readonly Color Bg=Color.FromArgb(12,14,18), Panel=Color.FromArgb(25,28,34),
            Field=Color.FromArgb(38,42,50), Edge=Color.FromArgb(57,62,72), Text=Color.FromArgb(240,243,250),
            Sub=Color.FromArgb(165,175,193), Blue=Color.FromArgb(92,194,255), On=Color.FromArgb(23,68,99);
        public static Font Font(float size,bool bold=false) {
            return new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
        }
        public static GraphicsPath Box(float x,float y,float w,float h,float r) {
            var p=new GraphicsPath();
            float d=r*2;
            p.AddArc(x,y,d,d,180,90); p.AddArc(x+w-d,y,d,d,270,90);
            p.AddArc(x+w-d,y+h-d,d,d,0,90); p.AddArc(x,y+h-d,d,d,90,90);
            p.CloseFigure();
            return p;
        }
        public static void Round(Graphics g,float x,float y,float w,float h,float r,Color color,Color border) {
            using(var p=Box(x,y,w,h,r))
            using(var b=new SolidBrush(color)) {
                g.FillPath(b,p);
                if(!border.IsEmpty) using(var pen=new Pen(border)) g.DrawPath(pen,p);
            }
        }
        public static void Glyph(Graphics g,string kind,float x,float y,Color color) {
            var state=g.Save();
            g.TranslateTransform(x,y);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=new Pen(color,1.65f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
            using(var b=new SolidBrush(color)) {
                Action<int,int,int,int> l=(a,c,d,e)=>g.DrawLine(p,a,c,d,e);
                switch(kind) {
                    case "more":for(int i=2;i<=16;i+=7)g.FillEllipse(b,i,8,3.5f,3.5f);break;
                    case "down": l(5,8,10,13);l(10,13,15,8);break;
                    case "up": l(5,12,10,7);l(10,7,15,12);break;
                    case "tick":l(3,10,8,15);l(8,15,17,5);break;
                    case "add":l(3,10,17,10);l(10,3,10,17);break;
                    case "close":l(5,5,15,15);l(5,15,15,5);break;
                    case "off":g.DrawEllipse(p,2,2,16,16);l(5,15,15,5);break;
                    case "search":g.DrawEllipse(p,2,2,12,12);l(13,13,18,18);break;
                    case "reset":g.DrawArc(p,3,3,14,14,205,295);l(2,2,2,8);l(2,8,8,8);break;
                    case "macro":g.DrawEllipse(p,1,1,6,6);g.DrawEllipse(p,13,13,6,6);l(7,4,16,4);l(16,4,4,16);l(4,16,13,16);break;
                    case "profile":case "layers":g.DrawPolygon(p,new[]{new Point(1,6),new Point(10,2),new Point(19,6),new Point(10,10)});
                        for(int i=10;i<=14;i+=4){l(2,i,10,i+4);l(10,i+4,18,i);}break;
                    case "scroll":l(10,2,10,18);l(6,6,10,2);l(10,2,14,6);l(6,14,10,18);l(10,18,14,14);break;
                    case "play":case "next":case "prev":
                        if(kind=="prev"){ g.TranslateTransform(20,0);g.ScaleTransform(-1,1); }
                        g.FillPolygon(b,new[]{new Point(3,3),new Point(13,10),new Point(3,17)});
                        l(16,4,16,16); if(kind=="play")l(19,4,19,16);break;
                    case "vol":case "mute":g.FillPolygon(b,new[]{new Point(1,7),new Point(5,7),new Point(10,3),new Point(10,17),new Point(5,13),new Point(1,13)});
                        if(kind=="mute"){l(13,8,18,13);l(13,13,18,8);}else{g.DrawArc(p,8,5,7,10,-60,120);g.DrawArc(p,8,2,11,16,-58,116);}break;
                    case "clock":g.DrawEllipse(p,2,2,16,16);l(10,5,10,10);l(10,10,14,12);break;
                    case "delete":l(3,5,17,5);l(7,2,13,2);l(5,6,6,18);l(6,18,14,18);l(14,18,15,6);l(10,9,10,14);break;
                    case "edit":l(3,13,14,2);l(14,2,18,6);l(18,6,7,17);l(7,17,2,18);l(2,18,3,13);l(12,5,15,8);break;
                    case "import":case "export":l(2,14,2,18);l(2,18,18,18);l(18,18,18,14);l(10,2,10,13);int a=kind=="import"?13:2;l(5,8,10,a);l(15,8,10,a);break;
                    case "wheel":Round(g,1,4,18,12,3,Color.Transparent,color);for(int i=5;i<=15;i+=3)l(i,7,i,13);break;
                    case "keyboard":Round(g,1,4,18,13,2,Color.Transparent,color);for(int i=4;i<18;i+=4)for(int j=7;j<=10;j+=3)g.FillRectangle(b,i,j,1.8f,1.6f);l(6,14,14,14);break;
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
    }

    sealed class Tile : Button {
        public string IconName;
        public bool Drop,Switch,Selected;
        public Color Outline;
        public bool MenuOpen;
        internal bool SuppressClick;
        bool hot,pressed;
        float hover;
        Timer fade;
        void Animate() {
            if(fade==null) {
                fade=new Timer {Interval=15};
                fade.Tick+=(sender,args)=>{
                    hover=Math.Max(0,Math.Min(1,hover+(hot?0.24f:-0.18f)));
                    if(hover==0 || hover==1) fade.Stop();
                    Invalidate();
                };
            }
            fade.Start();
        }
        protected override void Dispose(bool disposing) {
            if(disposing && fade!=null) fade.Dispose();
            base.Dispose(disposing);
        }
        public Tile() {
            FlatStyle=FlatStyle.Flat; UseMnemonic=false; DoubleBuffered=true;
            ForeColor=UI.Text; BackColor=UI.Field; Font=UI.Font(14,true); Cursor=Cursors.Hand;
        }
        protected override void OnMouseEnter(EventArgs e) {hot=true;Animate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e) {hot=false;pressed=false;Animate();base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e) {pressed=true;Invalidate();base.OnMouseDown(e);}
        protected override void OnMouseUp(MouseEventArgs e) {pressed=false;Invalidate();base.OnMouseUp(e);SuppressClick=false;}
        protected override void OnClick(EventArgs e) {if(!SuppressClick) base.OnClick(e); SuppressClick=false;}
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(Parent==null?UI.Panel:Parent.BackColor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            Color fg=Enabled?ForeColor:Color.FromArgb(102,110,124);
            Color fill=Selected&&!Switch?UI.On:BackColor;
            if(Enabled && (hover>0||MenuOpen)) {
                int light=MenuOpen ? 19 : (int)(hover*17);
                fill=Color.FromArgb(Math.Min(255,fill.R+light),Math.Min(255,fill.G+light),Math.Min(255,fill.B+light));
            }
            if(pressed) fill=ControlPaint.Dark(fill,0.05f);
            UI.Round(g,1,1,Width-3,Height-3,8,fill,MenuOpen||Focused&&ShowFocusCues?UI.Blue:Outline);
            int x=8,end=Width-8;
            if(Switch) {
                UI.Round(g,Width-54,Height/2-10,38,20,10,Selected?UI.Blue:UI.Edge,Color.Empty);
                g.FillEllipse(Selected?Brushes.Black:Brushes.White,Width-(Selected?33:51),Height/2-7,14,14);
                end-=50;
            }
            if(Drop) { UI.Glyph(g,MenuOpen?"up":"down",Width-31,(Height-20)/2,UI.Sub);end-=26; }
            if(!String.IsNullOrEmpty(IconName)) {
                UI.Glyph(g,IconName,Text==""?(Width-20)/2:12,(Height-20)/2,Selected&&!Switch?UI.Blue:fg);
                x=40;
            }
            if(Text!="") TextRenderer.DrawText(g,Text,Font,new Rectangle(x,0,end-x,Height),fg,
                TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|
                TextFormatFlags.NoPrefix|(Drop||IconName!=null?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter));
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
            if(Drop && (keyData==Keys.Down || keyData==(Keys.Alt|Keys.Down))) {PerformClick();return true;}
            return base.ProcessCmdKey(ref msg,keyData);
        }
    }

    // One selector for profiles, key actions, macro steps and saved combinations.
    sealed class Picker : Form {
        sealed class Option {
            public string Name,Icon,Group;
            public bool Folder;
            public Action Run;
            public bool Checked;
        }
        string group;
        readonly List<Option> groups=new List<Option>();
        public void Category(string label,string icon) {
            group=label;
            groups.Add(new Option {Name=label,Icon=icon,Folder=true});
        }
        string current;
        readonly List<Option> items=new List<Option>();
        List<Option> visible;
        readonly Tile anchor;
        readonly TextBox filter;
        readonly Canvas list=new Canvas();
        sealed class Canvas:Control { public Canvas(){DoubleBuffered=true;} }
        const int Row=36;
        int first,index,rows;
        bool closing,drag;
        void Seek(int y) {
            int thumb=Math.Max(8,rows*list.Height/visible.Count);
            int pos=(y-thumb/2)*(visible.Count-rows)/Math.Max(1,list.Height-thumb);
            ScrollRows(pos-first);
        }
        readonly int preferred;
        public void Reload() { RefreshItems(); }
        public Picker(Tile button,bool search=true,int preferredRows=0) {
            preferred=preferredRows;
            anchor=button;
            FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual; BackColor=UI.Field; Font=UI.Font(14);
            KeyPreview=true; DoubleBuffered=true;
            if(search) {
                filter=new TextBox {BorderStyle=BorderStyle.None,BackColor=BackColor,ForeColor=UI.Text,
                    Font=Font,Left=40,Top=14,AccessibleName="Search choices"};
                Controls.Add(filter);
                filter.TextChanged+=(s,e)=>RefreshItems();
            }
            Controls.Add(list);
            list.Cursor=Cursors.Hand;
            list.Paint+=(s,e)=>DrawRows(e.Graphics);
            list.MouseMove+=(s,e)=>{
                if(drag) {Seek(e.Y);return;}
                if(e.X>list.Width-12 && visible.Count>rows) return;
                int i=first+e.Y/Row;
                if(i<visible.Count && index!=i){index=i;list.Invalidate();}
            };
            list.MouseDown+=(s,e)=>{
                if(e.Button==MouseButtons.Left && visible.Count>rows && e.X>list.Width-12) {
                    drag=true;list.Capture=true;Seek(e.Y);
                }
            };
            list.MouseUp+=(s,e)=>{
                if(drag) {drag=false;list.Capture=false;return;}
                if(e.Button==MouseButtons.Left && list.ClientRectangle.Contains(e.Location)) Commit(first+e.Y/Row);
            };
            MouseWheel+=(s,e)=>ScrollRows(-Math.Sign(e.Delta)*3);
            Deactivate+=(s,e)=>{
                if(closing) return;
                if(Control.MouseButtons==MouseButtons.Left && anchor.RectangleToScreen(anchor.ClientRectangle).Contains(Cursor.Position))
                    anchor.SuppressClick=true;
                Dismiss();
            };
            FormClosed+=(s,e)=>{anchor.MenuOpen=false;anchor.Invalidate();};
        }
        public void Add(string name,Action run,string icon=null,bool check=false) {
            items.Add(new Option {Name=name,Run=run,Icon=icon,Checked=check,Group=group});
        }
        public void Open() {
            var point=anchor.PointToScreen(Point.Empty);
            var area=Screen.FromControl(anchor).WorkingArea;
            int above=point.Y-area.Top-12,below=area.Bottom-point.Y-anchor.Height-12;
            int header=filter==null?6:46;
            rows=Math.Min(Math.Max(Math.Max(1,preferred),items.Count),Math.Min(9,Math.Max(1,(Math.Max(above,below)-header-8)/Row)));
            ClientSize=new Size(Math.Max(284,anchor.Width),header+rows*Row+6);
            list.Bounds=new Rectangle(5,header,Width-10,rows*Row);
            if(filter!=null) filter.Width=Width-54;
            int x=Math.Max(area.Left+4,Math.Min(point.X,area.Right-Width-4));
            int y=Height<=below?point.Y+anchor.Height+4:point.Y-Height-4;
            Location=new Point(x,Math.Max(area.Top,y));
            using(var shape=UI.Box(0,0,Width,Height,9)) Region=new Region(shape);
            RefreshItems();
            anchor.MenuOpen=true;anchor.Invalidate();
            Show(anchor.FindForm());
            if(filter!=null) filter.Focus();
        }
        void RefreshItems() {
            string q=filter==null?"":filter.Text.Trim();
            if(groups.Count!=0 && q=="") {
                visible=items.Where(i=>i.Group==current).ToList();
                if(current==null) visible.AddRange(groups);
                else visible.Insert(0,new Option {Name=current,Icon="up",Folder=true});
            } else visible=items.Where(i=>i.Name.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0)
                .OrderBy(i=>i.Name.Equals(q,StringComparison.OrdinalIgnoreCase)?0:
                    i.Name.StartsWith(q,StringComparison.OrdinalIgnoreCase)?1:2).ToList();
            index=q==""?Math.Max(0,visible.FindIndex(i=>i.Checked)):0;
            first=Math.Max(0,index-rows+1);
            list.Invalidate();
        }
        void ScrollRows(int n) {
            first=Math.Max(0,Math.Min(first+n,visible.Count-rows));
            index=Math.Max(first,Math.Min(index,first+rows-1));list.Invalidate();
        }
        void Dismiss() {if(!closing) {closing=true; Close();}}
        void Commit(int i) {
            if(i<0 || i>=visible.Count || closing) return;
            if(visible[i].Folder) {
                current=current==null?visible[i].Name:null;
                RefreshItems();
                first=0; index=current==null?0:1;
                list.Invalidate();
                return;
            }
            var run=visible[i].Run;
            Dismiss();
            if(!anchor.IsDisposed) anchor.BeginInvoke((Action)(()=>{
                try {run();} catch(Exception ex) {MessageBox.Show(anchor.FindForm(),ex.Message,"KBHub");}
            }));
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key) {
            if(key==Keys.Left && current!=null && filter.Text=="") { Commit(0);return true; }
            if(key==Keys.Right && index<visible.Count && visible[index].Folder && current==null) {Commit(index);return true;}
            if(key==Keys.Enter) {Commit(index);return true;}
            if(key==Keys.Escape || key==Keys.Tab) {Dismiss();return true;}
            if(key==Keys.Up || key==Keys.Down || key==Keys.PageDown || key==Keys.PageUp) {
                int n=key==Keys.Down?1:key==Keys.Up?-1:key==Keys.PageDown?rows:-rows;
                index=Math.Max(0,Math.Min(visible.Count-1,index+n));
                first=Math.Max(0,Math.Min(index,Math.Max(first,index-rows+1)));list.Invalidate();return true;
            }
            return base.ProcessCmdKey(ref msg,key);
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            var g=e.Graphics;
            if(filter!=null) {
                UI.Glyph(g,"search",12,12,UI.Sub);
                using(var p=new Pen(UI.Edge)) g.DrawLine(p,10,42,Width-10,42);
            }
            using(var pen=new Pen(UI.Edge))
            using(var shape=UI.Box(0,0,Width-1,Height-1,9))g.DrawPath(pen,shape);
        }
        void DrawRows(Graphics g) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            if(visible.Count==0) TextRenderer.DrawText(g,"No matches",Font,new Point(12,9),UI.Sub);
            for(int i=first;i<Math.Min(first+rows,visible.Count);i++) {
                int y=(i-first)*Row;
                var item=visible[i];
                if(i==index) UI.Round(g,1,y+1,list.Width-5,Row-2,6,UI.On,Color.Empty);
                Color ink=item.Folder&&current!=null?UI.Blue:item.Checked?UI.Blue:UI.Text;
                int x=item.Icon==null?11:39;
                if(item.Icon!=null) UI.Glyph(g,item.Icon,9,y+8,ink);
                if(item.Folder && current==null) {
                    using(var pen=new Pen(UI.Sub,1.6f)) {
                        int right=list.Width-18;
                        g.DrawLine(pen,right-4,y+13,right+1,y+18);
                        g.DrawLine(pen,right+1,y+18,right-4,y+23);
                    }
                }
                if(item.Checked) UI.Glyph(g,"tick",list.Width-30,y+8,UI.Blue);
                TextRenderer.DrawText(g,item.Name,Font,new Rectangle(x,y,list.Width-x-32,Row),ink,
                    TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter);
            }
            if(visible.Count>rows) using(var b=new SolidBrush(UI.Sub)) {
                int thumb=Math.Max(8,rows*list.Height/visible.Count);
                g.FillRectangle(b,list.Width-4,first*(list.Height-thumb)/(visible.Count-rows),4,thumb);
            }
        }
    }
}
