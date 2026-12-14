using System;
using System.Drawing;
using System.Windows.Forms;

namespace KBHub {
    // On-screen volume indicator. Never takes focus and lets clicks pass through.
    sealed class Overlay : Form {
        string app="",note="";
        float shownLevel;
        bool muted;
        readonly object levelKey=new object();
        readonly Timer life=new Timer {Interval=1500};
        public float Level { get; private set; }
        public Overlay() {
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual;
            BackColor=UI.Field;
            AutoScaleMode=AutoScaleMode.None;
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
            Size=new Size(UI.Px(312),UI.Px(68));
            life.Tick+=(s,e)=>Leave();
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get {
                var cp=base.CreateParams;
                // Topmost, hidden from Alt+Tab, never activated, transparent to the mouse.
                if(UI.Windows) cp.ExStyle|=0x8|0x80|0x08000000|0x20;
                return cp;
            }
        }
        // level is the text reported by the audio worker, such as "42%" or a reason it failed.
        public void Say(string name,string level) {
            int percent;
            bool known=level.EndsWith("%") && int.TryParse(level.Substring(0,level.Length-1),out percent);
            percent=known?Math.Max(0,Math.Min(100,int.Parse(level.Substring(0,level.Length-1)))):0;
            app=name;note=known?percent+"%":level;
            muted=!known || percent==0;
            Level=known?percent/100f:-1;
            float from=shownLevel,to=Math.Max(0,Level);
            Anim.Start(levelKey,140,t=>{shownLevel=from+(to-from)*t;Invalidate();});
            life.Stop();life.Start();
            if(!Visible) {
                var area=Screen.FromPoint(Cursor.Position).WorkingArea;
                Location=new Point(area.Left+(area.Width-Width)/2,area.Bottom-Height-UI.Px(56));
                UI.Corners(this,12);
                if(UI.Windows) Opacity=0;
                Show();
            }
            if(UI.Windows) {
                double start=Opacity;
                Anim.Start(this,130,t=>{if(!IsDisposed) Opacity=start+(1-start)*t;});
            }
            Invalidate();
        }
        void Leave() {
            life.Stop();
            if(!UI.Windows) { Hide();return; }
            double start=Opacity;
            Anim.Start(this,240,t=>{if(!IsDisposed) Opacity=start*(1-t);},()=>{if(!IsDisposed && !life.Enabled) Hide();});
        }
        protected override void Dispose(bool disposing) {
            if(disposing) { Anim.Stop(this);Anim.Stop(levelKey);life.Dispose(); }
            base.Dispose(disposing);
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(BackColor);
            UI.Begin(g);
            float w=Width/UI.S,h=Height/UI.S;
            UI.Round(g,.5f,.5f,w-1,h-1,UI.Win11?UI.SystemRadius:12,Color.Empty,UI.Edge);
            UI.Round(g,14,14,40,40,10,UI.Lift(UI.Field,12),Color.Empty);
            UI.Glyph(g,muted?"mute":"vol",24,24,Level<0?UI.Sub:UI.Blue);
            float right=Level<0?0:48;
            UI.Write(g,app,UI.Font(14,true),UI.Text,new RectangleF(66,11,w-66-16-right,22));
            if(Level<0) { UI.Write(g,note,UI.Font(12.5f),UI.Sub,new RectangleF(66,34,w-82,20));return; }
            UI.Write(g,note,UI.Font(14,true),UI.Sub,new RectangleF(w-16-56,11,56,22),2);
            UI.Round(g,68,42,w-68-18,6,3,UI.Edge,Color.Empty);
            float fill=(w-68-18)*shownLevel;
            if(fill>=6) UI.Round(g,68,42,fill,6,3,UI.Blue,Color.Empty);
        }
    }
}
