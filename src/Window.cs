using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KBHub {
    // Main window frame. The system caption is removed while the native frame is kept,
    // so snapping, edge resizing, the shadow and minimise animations keep working.
    class ChromeForm : Form {
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        [StructLayout(LayoutKind.Sequential)] struct Edges { public int Left,Top,Right,Bottom; }
        const int ButtonWidth=46;
        int hot=-1,down=-1;
        protected int Bar { get { return UI.Px(52); } }
        protected int ButtonsWidth { get { return UI.Px(ButtonWidth*3); } }
        public ChromeForm() {
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            if(!UI.Windows) FormBorderStyle=FormBorderStyle.None;
            BackColor=UI.Bg;ForeColor=UI.Text;
            AutoScaleMode=AutoScaleMode.None;
        }
        // The client area covers the whole window. When a minimised or maximised window returns,
        // WinForms re-applies the remembered client size plus a frame that no longer exists,
        // so the real size from before is put back instead.
        Size normal;
        int restoring;
        protected override void SetBoundsCore(int x,int y,int width,int height,BoundsSpecified specified) {
            if(restoring>0 && !normal.IsEmpty && WindowState==FormWindowState.Normal && (specified&BoundsSpecified.Size)!=0) {
                width=normal.Width;height=normal.Height;
            }
            base.SetBoundsCore(x,y,width,height,specified);
        }
        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            UI.Dark(this);
        }
        bool Zoomed { get { return WindowState==FormWindowState.Maximized; } }
        Rectangle Button(int i) {
            int w=UI.Px(ButtonWidth);
            return new Rectangle(ClientSize.Width-w*(3-i),0,w,UI.Px(34));
        }
        int ButtonAt(Point p) {
            for(int i=0;i<3;i++) if(Button(i).Contains(p)) return i;
            return -1;
        }
        protected override void WndProc(ref Message m) {
            if(UI.Windows) {
                if(m.Msg==0x83) {
                    // WM_NCCALCSIZE. A maximised window overhangs the monitor by its frame.
                    if(m.WParam!=IntPtr.Zero && Zoomed) {
                        var r=(Edges)Marshal.PtrToStructure(m.LParam,typeof(Edges));
                        int pad=GetSystemMetrics(92);
                        int x=GetSystemMetrics(32)+pad,y=GetSystemMetrics(33)+pad;
                        r.Left+=x;r.Right-=x;r.Top+=y;r.Bottom-=y;
                        Marshal.StructureToPtr(r,m.LParam,false);
                    }
                    m.Result=IntPtr.Zero;
                    return;
                }
                if(m.Msg==0x84) {
                    long l=m.LParam.ToInt64();
                    var p=PointToClient(new Point((short)(l&0xffff),(short)((l>>16)&0xffff)));
                    m.Result=new IntPtr(Zone(p));
                    return;
                }
                if(m.Msg==0x47) {
                    // WM_WINDOWPOSCHANGED
                    restoring++;
                    try { base.WndProc(ref m); } finally { restoring--; }
                    if(restoring==0 && IsHandleCreated && WindowState==FormWindowState.Normal) normal=Size;
                    return;
                }
                if(m.Msg==0x86) {
                    // WM_NCACTIVATE. Skip the system repaint of the frame it no longer owns.
                    m.LParam=new IntPtr(-1);
                }
            }
            base.WndProc(ref m);
        }
        int Zone(Point p) {
            int w=ClientSize.Width,h=ClientSize.Height;
            if(!Zoomed) {
                int grip=UI.Px(6);
                bool left=p.X<grip,right=p.X>=w-grip,top=p.Y<grip,bottom=p.Y>=h-grip;
                if(top) return left?13:right?14:12;
                if(bottom) return left?16:right?17:15;
                if(left) return 10;
                if(right) return 11;
            }
            if(ButtonAt(p)>=0) return 1;
            return p.Y<Bar?2:1;
        }
        void Heat(int i) {
            if(i==hot) return;
            hot=i;
            Invalidate(new Rectangle(ClientSize.Width-ButtonsWidth,0,ButtonsWidth,UI.Px(34)));
        }
        protected override void OnMouseMove(MouseEventArgs e) { Heat(ButtonAt(e.Location));base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { Heat(-1);down=-1;base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) {
            if(e.Button==MouseButtons.Left) down=ButtonAt(e.Location);
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e) {
            int i=ButtonAt(e.Location);
            if(e.Button==MouseButtons.Left && i>=0 && i==down) {
                down=-1;Heat(-1);
                if(i==0) WindowState=FormWindowState.Minimized;
                else if(i==1) WindowState=Zoomed?FormWindowState.Normal:FormWindowState.Maximized;
                else Close();
            }
            down=-1;
            base.OnMouseUp(e);
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(BackColor);
            UI.Begin(g);
            Decorate(g,ClientSize.Width/UI.S,ClientSize.Height/UI.S);
            float x=ClientSize.Width/UI.S-ButtonWidth*3;
            string[] icons={"min",Zoomed?"restore":"max","close"};
            for(int i=0;i<3;i++) {
                bool danger=i==2;
                if(i==hot) using(var b=new SolidBrush(danger?Color.FromArgb(196,43,28):UI.Lift(UI.Bg,down==i?30:20)))
                    g.FillRectangle(b,x+i*ButtonWidth,0,ButtonWidth,34);
                UI.Glyph(g,icons[i],x+i*ButtonWidth+13,7,i==hot?Color.White:UI.Sub);
            }
            // Windows 11 draws the window edge itself. Older systems get one here.
            if(!UI.Win11 && !Zoomed) {
                g.ResetTransform();
                using(var p=new Pen(UI.Edge)) g.DrawRectangle(p,0,0,ClientSize.Width-1,ClientSize.Height-1);
            }
        }
        protected virtual void Decorate(Graphics g,float w,float h) { }
    }

    // Modal card shown over a dimmed owner. Replaces system dialogs and message boxes.
    class Sheet : Form, IHost {
        protected readonly Note Heading=new Note {TextSize=17,Heavy=true};
        protected Pill Notice;
        Form scrim;
        // Dims the owner. The modal loop disables it along with every other window.
        sealed class Scrim : Form {
            protected override bool ShowWithoutActivation { get { return true; } }
        }
        public Sheet(string title,int width,int height) {
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual;
            BackColor=UI.Panel;ForeColor=UI.Text;
            AutoScaleMode=AutoScaleMode.None;
            KeyPreview=true;DoubleBuffered=true;
            Text=title;
            ClientSize=new Size(UI.Px(width),UI.Px(height));
            Heading.Text=title;
            Heading.Bounds=UI.Px(24,18,width-84,30);
            Controls.Add(Heading);
            var close=new Tile {IconName="close",Ghost=true,Bounds=UI.Px(width-48,16,32,32),TabStop=false,AccessibleName="Close"};
            close.Click+=(s,e)=>{DialogResult=DialogResult.Cancel;Close();};
            Controls.Add(close);
        }
        public void Fail(string message) {
            if(Notice==null) {
                Notice=new Pill {Zone=()=>new Rectangle(0,0,ClientSize.Width,ClientSize.Height-UI.Px(58))};
                Controls.Add(Notice);
            }
            Notice.Say(message,"warn",UI.Red,5000);
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            var g=UI.Begin(e.Graphics);
            UI.Round(g,.5f,.5f,Width/UI.S-1,Height/UI.S-1,UI.Win11?UI.SystemRadius:12,Color.Empty,UI.Edge);
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key) {
            if(key==Keys.Escape) { DialogResult=DialogResult.Cancel; Close(); return true; }
            return base.ProcessCmdKey(ref msg,key);
        }
        // Dragging the heading moves the card.
        Point grab;
        protected override void OnLoad(EventArgs e) {
            base.OnLoad(e);
            Heading.MouseDown+=(s,m)=>grab=m.Location;
            Heading.MouseMove+=(s,m)=>{
                if(m.Button==MouseButtons.Left) Location=new Point(Left+m.X-grab.X,Top+m.Y-grab.Y);
            };
        }
        public DialogResult Ask(Form owner) {
            bool live=owner!=null && owner.Visible && owner.WindowState!=FormWindowState.Minimized;
            var area=live?owner.RectangleToScreen(owner.ClientRectangle):Screen.PrimaryScreen.WorkingArea;
            int x=area.Left+(area.Width-Width)/2,y=area.Top+(area.Height-Height)/2;
            Location=new Point(x,y);
            UI.Corners(this,12);
            bool fade=UI.Windows && UI.Motion && !Anim.Instant;
            if(UI.Windows && live && !Anim.Instant) {
                scrim=new Scrim {FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,
                    BackColor=Color.Black,Opacity=fade?0:.5,Bounds=area};
                if(UI.Win11 && owner.WindowState==FormWindowState.Normal) UI.Corners(scrim,8);
                scrim.Show(owner);
            }
            if(fade) {
                Opacity=0;
                int rise=UI.Px(12);
                Shown+=(s,e)=>Anim.Start(this,170,t=>{
                    if(IsDisposed) return;
                    Opacity=t;Location=new Point(x,y+(int)(rise*(1-t)));
                    if(scrim!=null) scrim.Opacity=.5*t;
                });
            }
            try { return ShowDialog(owner); }
            finally {
                Anim.Stop(this);
                if(scrim!=null) { scrim.Dispose();scrim=null; }
            }
        }
        protected Tile Action(string title,int x,int y,int w,DialogResult result,bool primary=false,bool danger=false) {
            var b=new Tile {Text=title,Primary=primary&&!danger,Danger=danger,Bounds=UI.Px(x,y,w,40),DialogResult=result};
            if(danger) b.Outline=UI.Mix(UI.Field,UI.Red,.45f);
            Controls.Add(b);
            return b;
        }

        // Yes or no question.
        public static bool Confirm(Form owner,string title,string body,string accept,bool danger=false) {
            using(var f=new Sheet(title,440,196)) {
                f.Controls.Add(new Note {Text=body,TextSize=14,Wrap=true,ForeColor=UI.Sub,Bounds=UI.Px(24,58,392,66)});
                f.CancelButton=f.Action("Cancel",24,134,110,DialogResult.Cancel);
                var ok=f.Action(accept,440-24-170,134,170,DialogResult.OK,true,danger);
                f.AcceptButton=ok;
                f.Shown+=(s,e)=>ok.Focus();
                return f.Ask(owner)==DialogResult.OK;
            }
        }
        // Single line of text. Returns null when dismissed.
        public static string Prompt(Form owner,string title,string label,string value,string accept,int limit,Func<string,bool> valid) {
            using(var f=new Sheet(title,420,196)) {
                var input=new Field(15) {Bounds=UI.Px(24,66,372,42),AccessibleName=label};
                input.Box.MaxLength=limit;input.Text=value;input.Box.AccessibleName=label;
                f.Controls.Add(input);
                f.CancelButton=f.Action("Cancel",24,134,110,DialogResult.Cancel);
                var ok=f.Action(accept,420-24-150,134,150,DialogResult.OK,true);
                f.AcceptButton=ok;
                EventHandler check=(s,e)=>ok.Enabled=valid(input.Text.Trim());
                input.Box.TextChanged+=check;check(null,null);
                f.Shown+=(s,e)=>{input.Box.Focus();input.Box.SelectAll();};
                return f.Ask(owner)==DialogResult.OK?input.Text.Trim():null;
            }
        }
    }
}
