using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

namespace KBHub {
    // Button, chip, dropdown anchor and switch. All states ease between values.
    sealed class Tile : Button {
        public string IconName;
        public bool Drop,Switch,Ghost,Primary,Danger;
        // Canvas overrides the surrounding colour when the tile sits on a painted card.
        public Color Outline,Canvas;
        public float TextSize=14;
        public bool Heavy=true;
        internal bool SuppressClick;
        bool hot,pressed,selected,menu,busy;
        float hover,sel,open;
        readonly object hoverKey=new object(),selKey=new object(),openKey=new object();
        Timer spin;
        public bool Selected {
            get { return selected; }
            set {
                if(selected==value) return;
                selected=value;
                float from=sel,to=value?1:0;
                Anim.Start(selKey,Switch?170:130,t=>{sel=from+(to-from)*t;Invalidate();});
            }
        }
        public bool MenuOpen {
            get { return menu; }
            set {
                if(menu==value) return;
                menu=value;
                float from=open,to=value?1:0;
                Anim.Start(openKey,150,t=>{open=from+(to-from)*t;Invalidate();});
            }
        }
        // Replaces the icon with a progress ring while background work runs.
        public bool Busy {
            get { return busy; }
            set {
                if(busy==value) return;
                busy=value;
                if(value) {
                    if(spin==null) { spin=new Timer {Interval=30}; spin.Tick+=(s,e)=>Invalidate(); }
                    spin.Start();
                } else if(spin!=null) spin.Stop();
                Invalidate();
            }
        }
        public Tile() {
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
            FlatStyle=FlatStyle.Flat; FlatAppearance.BorderSize=0; UseMnemonic=false;
            ForeColor=UI.Text; BackColor=UI.Field; Cursor=Cursors.Hand;
        }
        protected override void Dispose(bool disposing) {
            if(disposing) {
                Anim.Stop(hoverKey);Anim.Stop(selKey);Anim.Stop(openKey);
                if(spin!=null) spin.Dispose();
            }
            base.Dispose(disposing);
        }
        void Heat(bool on) {
            hot=on;
            float from=hover,to=on?1:0;
            Anim.Start(hoverKey,on?90:160,t=>{hover=from+(to-from)*t;Invalidate();});
        }
        protected override void OnMouseEnter(EventArgs e) {Heat(true);base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e) {pressed=false;Heat(false);base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e) {pressed=true;Invalidate();base.OnMouseDown(e);}
        protected override void OnMouseUp(MouseEventArgs e) {pressed=false;Invalidate();base.OnMouseUp(e);SuppressClick=false;}
        protected override void OnClick(EventArgs e) {if(!SuppressClick) base.OnClick(e); SuppressClick=false;}
        protected override void OnTextChanged(EventArgs e) {base.OnTextChanged(e);Invalidate();}
        protected override void OnEnabledChanged(EventArgs e) {base.OnEnabledChanged(e);Invalidate();}
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            Color back=!Canvas.IsEmpty?Canvas:Parent==null?UI.Panel:Parent.BackColor;
            g.Clear(back);
            UI.Begin(g);
            float w=Width/UI.S,h=Height/UI.S;
            bool chip=!Switch;
            Color fg=Primary?UI.Ink:Danger?UI.Red:ForeColor;
            Color fill=Primary?UI.Blue:Ghost?back:BackColor;
            if(chip && !Primary) { fill=UI.Mix(fill,UI.On,sel); fg=UI.Mix(fg,UI.Blue,sel); }
            if(Enabled) {
                float lift=Math.Max(hover,open);
                fill=Primary?UI.Mix(fill,Color.White,lift*.18f):UI.Lift(fill,(int)(lift*(Ghost?20:13)));
                if(pressed) fill=UI.Mix(fill,Color.Black,.14f);
            } else {
                fg=UI.Mix(fg,back,.62f);
                if(Primary) fill=UI.Mix(fill,back,.7f);
            }
            Color border=Focused&&ShowFocusCues?UI.Blue:UI.Mix(Outline.IsEmpty?fill:Outline,UI.Blue,Math.Max(open,chip&&!Primary?sel*.85f:0));
            UI.Round(g,.5f,.5f,w-1,h-1,8,fill,border);
            float x=10,end=w-10;
            if(Switch) {
                float tx=w-48,ty=h/2-10;
                UI.Round(g,tx,ty,36,20,10,UI.Mix(UI.Edge,UI.Blue,Enabled?sel:sel*.4f),Color.Empty);
                using(var b=new SolidBrush(UI.Mix(Color.FromArgb(226,231,240),UI.Ink,sel)))
                    g.FillEllipse(b,tx+3+16*sel,ty+3,14,14);
                end=tx-8;
            }
            if(Drop) {
                var state=g.Save();
                g.TranslateTransform(w-21,h/2);
                g.RotateTransform(180*open);
                UI.Glyph(g,"down",-10,-10.5f,UI.Mix(UI.Sub,back,Enabled?0:.5f));
                g.Restore(state);
                end=w-34;
            }
            bool bare=Text=="";
            var font=UI.Font(TextSize,Heavy);
            bool mark=busy || !String.IsNullOrEmpty(IconName);
            // Plain buttons centre their icon and label as one group. Menus and switches align left.
            bool centre=!Drop && !Switch;
            float lead=11;
            if(centre && mark && !bare) lead=Math.Max(11,(w-28-Math.Min(end-48,UI.Measure(g,Text,font)))/2);
            if(busy) {
                float cx=bare?w/2:lead+10,cy=h/2;
                using(var p=new Pen(fg,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round})
                    g.DrawArc(p,cx-7,cy-7,14,14,Environment.TickCount/2%360,270);
            } else if(mark)
                UI.Glyph(g,IconName,bare?(w-20)/2:lead,(h-20)/2,chip&&!Primary?UI.Mix(fg,UI.Blue,sel):fg);
            if(mark) x=lead+27;
            if(!bare) UI.Write(g,Text,font,fg,new RectangleF(x,0,end-x,h-1),centre&&!mark?1:0);
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
            if(Drop && (keyData==Keys.Down || keyData==(Keys.Alt|Keys.Down))) {PerformClick();return true;}
            return base.ProcessCmdKey(ref msg,keyData);
        }
    }

    // Static text with an optional leading icon.
    sealed class Note : Control {
        public float TextSize=14;
        public bool Heavy,Wrap;
        public string IconName;
        public int Align;
        public Note() {
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
            SetStyle(ControlStyles.Selectable,false);
            ForeColor=UI.Text;
        }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(Parent==null?UI.Bg:Parent.BackColor);
            UI.Begin(g);
            float x=0,w=Width/UI.S,h=Height/UI.S;
            if(IconName!=null) { UI.Glyph(g,IconName,0,(h-16)/2,ForeColor,.8f); x=22; }
            UI.Write(g,Text,UI.Font(TextSize,Heavy),ForeColor,new RectangleF(x,0,w-x,h),Align,Wrap);
        }
    }

    // Rounded container. Children read its BackColor for their own corners.
    class Card : Panel {
        public readonly List<float> Rules=new List<float>();
        public float Radius=12;
        public Card() {
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            BackColor=UI.Panel;
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(Parent==null?UI.Bg:Parent.BackColor);
            UI.Begin(g);
            float w=Width/UI.S,h=Height/UI.S;
            UI.Round(g,.5f,.5f,w-1,h-1,Radius,BackColor,UI.Mix(BackColor,UI.Edge,.55f));
            using(var p=new Pen(UI.Mix(BackColor,UI.Edge,.7f))) foreach(float y in Rules) g.DrawLine(p,20,y,w-20,y);
            Decorate(g,w,h);
        }
        protected virtual void Decorate(Graphics g,float w,float h) { }
    }

    // Rounded text input with an animated focus edge.
    sealed class Field : Control {
        public readonly TextBox Box;
        float focus;
        public Field(float size=14,bool heavy=false) {
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            BackColor=UI.Bg;
            Box=new TextBox {BorderStyle=BorderStyle.None,BackColor=UI.Bg,ForeColor=UI.Text,Font=UI.Native(size,heavy)};
            Controls.Add(Box);
            Cursor=Cursors.IBeam;
            EventHandler change=(s,e)=>{
                float from=focus,to=Box.Focused?1:0;
                Anim.Start(this,140,t=>{focus=from+(to-from)*t;Invalidate();});
            };
            Box.GotFocus+=change;Box.LostFocus+=change;
        }
        public override string Text { get { return Box.Text; } set { Box.Text=value; } }
        protected override void OnGotFocus(EventArgs e) { Box.Focus(); }
        protected override void OnMouseDown(MouseEventArgs e) { Box.Focus(); }
        protected override void OnLayout(LayoutEventArgs e) {
            Box.SetBounds(UI.Px(12),(Height-Box.Height)/2,Width-UI.Px(24),Box.Height);
        }
        protected override void Dispose(bool disposing) { if(disposing) Anim.Stop(this); base.Dispose(disposing); }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(Parent==null?UI.Panel:Parent.BackColor);
            UI.Begin(g);
            UI.Round(g,.5f,.5f,Width/UI.S-1,Height/UI.S-1,8,BackColor,UI.Mix(UI.Edge,UI.Blue,focus));
        }
    }

    // Floating message. Slides up and blends in from the surface behind it.
    sealed class Pill : Control {
        public Func<Rectangle> Zone;
        string icon;
        Color tint;
        Action cancel;
        float shown;
        bool hot;
        readonly Timer life=new Timer();
        public bool Open { get; private set; }
        public Pill() {
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
            SetStyle(ControlStyles.Selectable,false);
            Visible=false;
            life.Tick+=(s,e)=>Dismiss();
        }
        public void Say(string text,string glyph,Color color,int ms=0,Action onCancel=null) {
            Text=text;icon=glyph;tint=color;cancel=onCancel;
            Cursor=cancel==null?Cursors.Default:Cursors.Hand;
            AccessibleName=text;
            life.Stop();
            if(ms>0) { life.Interval=ms;life.Start(); }
            Open=true;
            Place();
            Visible=true;BringToFront();
            float from=shown;
            Anim.Start(this,180,t=>{shown=from+(1-from)*t;Place();Invalidate();});
        }
        public void Dismiss() {
            life.Stop();
            if(!Open) return;
            Open=false;
            float from=shown;
            Anim.Start(this,140,t=>{shown=from*(1-t);Place();Invalidate();},()=>{if(!Open) Visible=false;});
        }
        public void Place() {
            if(Zone==null || Parent==null) return;
            var zone=Zone();
            int w=Math.Min(zone.Width-UI.Px(24),UI.Px(UI.Measure(Text,UI.Font(13.5f,true))+(icon==null?34:58)+(cancel==null?0:34)));
            SetBounds(zone.Left+(zone.Width-w)/2,zone.Bottom-UI.Px(52)+UI.Px(10*(1-shown)),w,UI.Px(40));
        }
        protected override void OnMouseEnter(EventArgs e) { hot=true;Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hot=false;Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { if(cancel!=null && e.Button==MouseButtons.Left) cancel(); }
        protected override void Dispose(bool disposing) { if(disposing) { Anim.Stop(this);life.Dispose(); } base.Dispose(disposing); }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            Color back=Parent==null?UI.Bg:Parent.BackColor;
            g.Clear(back);
            UI.Begin(g);
            float w=Width/UI.S,h=Height/UI.S,x=16;
            UI.Round(g,.5f,.5f,w-1,h-1,h/2,UI.Mix(back,UI.Lift(UI.Field,hot&&cancel!=null?8:0),shown),UI.Mix(back,UI.Edge,shown));
            if(icon!=null) { UI.Glyph(g,icon,13,(h-20)/2,UI.Mix(back,tint,shown)); x=40; }
            float end=w-(cancel==null?16:38);
            UI.Write(g,Text,UI.Font(13.5f,true),UI.Mix(back,UI.Text,shown),new RectangleF(x,0,end-x,h-1));
            if(cancel!=null) UI.Glyph(g,"close",w-31,(h-20)/2,UI.Mix(back,UI.Sub,shown),.9f);
        }
    }

    // Owner-drawn list with eased scrolling, used for macros and macro steps.
    sealed class Rows : Control {
        public int Count,RowHeight=46,Hot=-1;
        public bool Selectable=true;
        public PointF HotPoint;
        public Action<Graphics,int,RectangleF,bool,bool> Draw;
        public Action<Graphics,float,float> Empty;
        public Action<int,PointF,bool> Hit;
        public event Action SelectedChanged,HotChanged;
        int selected=-1;
        float scroll;
        bool drag;
        public Rows() {
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            SetStyle(ControlStyles.Selectable,true);
            TabStop=true;BackColor=UI.Bg;
        }
        float View { get { return Height/UI.S; } }
        float Limit { get { return Math.Max(0,Count*RowHeight-View); } }
        public int Selected {
            get { return selected; }
            set {
                selected=Math.Max(-1,Math.Min(Count-1,value));
                if(selected>=0) {
                    float top=selected*RowHeight;
                    if(top<scroll) Glide(top); else if(top+RowHeight>scroll+View) Glide(top+RowHeight-View);
                }
                Invalidate();
                if(SelectedChanged!=null) SelectedChanged();
            }
        }
        public void Reload(int count) {
            Count=count;
            if(selected>=count) selected=count-1;
            Anim.Stop(this);
            scroll=Math.Min(scroll,Limit);
            Invalidate();
        }
        void Glide(float to) {
            to=Math.Max(0,Math.Min(Limit,to));
            float from=scroll;
            Anim.Start(this,150,t=>{scroll=from+(to-from)*t;Invalidate();});
        }
        float goal;
        protected override void OnMouseWheel(MouseEventArgs e) {
            if(!Anim.Running(this)) goal=scroll;
            goal=Math.Max(0,Math.Min(Limit,goal-e.Delta/120f*RowHeight*1.5f));
            Glide(goal);
        }
        void Track(MouseEventArgs e) {
            float y=e.Y/UI.S+scroll;
            int row=e.Y>=0 && y>=0 && y<Count*RowHeight?(int)(y/RowHeight):-1;
            var point=new PointF(e.X/UI.S,y-row*RowHeight);
            bool moved=row!=Hot;
            Hot=row;HotPoint=point;
            if(moved && HotChanged!=null) HotChanged();
            Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            if(drag) {
                float thumb=Math.Max(24,View*View/(Count*RowHeight));
                Anim.Stop(this);
                scroll=Math.Max(0,Math.Min(Limit,(e.Y/UI.S-thumb/2)/Math.Max(1,View-thumb)*Limit));
                Invalidate();return;
            }
            Track(e);
        }
        protected override void OnMouseLeave(EventArgs e) { Hot=-1;if(HotChanged!=null) HotChanged();Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) {
            Focus();
            if(e.Button!=MouseButtons.Left) return;
            if(Limit>0 && e.X>Width-UI.Px(12)) { drag=true;Capture=true;OnMouseMove(e);return; }
            Track(e);
            if(Hot<0) return;
            if(Selectable && Hot!=selected) Selected=Hot;
            if(Hit!=null) Hit(Hot,HotPoint,e.Clicks>1);
        }
        protected override void OnMouseUp(MouseEventArgs e) { if(drag) { drag=false;Capture=false; } }
        protected override bool IsInputKey(Keys key) {
            return key==Keys.Up || key==Keys.Down || key==Keys.Home || key==Keys.End || base.IsInputKey(key);
        }
        protected override void OnKeyDown(KeyEventArgs e) {
            base.OnKeyDown(e);
            if(!Selectable || Count==0) return;
            if(e.KeyCode==Keys.Up) Selected=Math.Max(0,selected-1);
            else if(e.KeyCode==Keys.Down) Selected=Math.Min(Count-1,selected+1);
            else if(e.KeyCode==Keys.Home) Selected=0;
            else if(e.KeyCode==Keys.End) Selected=Count-1;
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); }
        protected override void Dispose(bool disposing) { if(disposing) Anim.Stop(this); base.Dispose(disposing); }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(BackColor);
            UI.Begin(g);
            float w=Width/UI.S,h=View;
            if(Count==0) { if(Empty!=null) Empty(g,w,h); return; }
            scroll=Math.Min(scroll,Limit);
            float inner=w-(Limit>0?12:0);
            for(int i=Math.Max(0,(int)(scroll/RowHeight));i<Count && i*RowHeight-scroll<h;i++)
                Draw(g,i,new RectangleF(0,i*RowHeight-scroll,inner,RowHeight),i==selected,i==Hot);
            if(Limit>0) {
                float thumb=Math.Max(24,h*h/(Count*RowHeight));
                UI.Round(g,w-6,scroll/Limit*(h-thumb),4,thumb,2,drag?UI.Sub:UI.Edge,Color.Empty);
            }
        }
    }

    // One selector for profiles, key actions, macro steps and saved combinations.
    sealed class Picker : Form {
        sealed class Option {
            public string Name,Icon,Group;
            public bool Folder,Rule;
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
        sealed class Canvas:Control {
            public Canvas() {
                SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
            }
        }
        const int Row=36;
        int first,index,rows;
        bool closing,drag,rule;
        int RowPx { get { return UI.Px(Row); } }
        void Seek(int y) {
            int thumb=Math.Max(8,rows*list.Height/visible.Count);
            int pos=(y-thumb/2)*(visible.Count-rows)/Math.Max(1,list.Height-thumb);
            ScrollRows(pos-first);
        }
        readonly int preferred;
        public void Reload() { RefreshItems(); }
        protected override CreateParams CreateParams {
            get {
                var cp=base.CreateParams;
                if(UI.Windows && !UI.Win11) cp.ClassStyle|=0x20000;
                return cp;
            }
        }
        public Picker(Tile button,bool search=true,int preferredRows=0) {
            preferred=preferredRows;
            anchor=button;
            FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual; BackColor=UI.Field;
            KeyPreview=true; DoubleBuffered=true;
            if(search) {
                filter=new TextBox {BorderStyle=BorderStyle.None,BackColor=BackColor,ForeColor=UI.Text,
                    Font=UI.Native(14),Left=UI.Px(40),Top=UI.Px(13),AccessibleName="Search choices"};
                Controls.Add(filter);
                filter.TextChanged+=(s,e)=>RefreshItems();
            }
            list.BackColor=BackColor;
            Controls.Add(list);
            list.Cursor=Cursors.Hand;
            list.Paint+=(s,e)=>DrawRows(e.Graphics);
            list.MouseMove+=(s,e)=>{
                if(drag) {Seek(e.Y);return;}
                if(e.X>list.Width-UI.Px(12) && visible.Count>rows) return;
                int i=first+e.Y/RowPx;
                if(i<visible.Count && index!=i){index=i;list.Invalidate();}
            };
            list.MouseDown+=(s,e)=>{
                if(e.Button==MouseButtons.Left && visible.Count>rows && e.X>list.Width-UI.Px(12)) {
                    drag=true;list.Capture=true;Seek(e.Y);
                }
            };
            list.MouseUp+=(s,e)=>{
                if(drag) {drag=false;list.Capture=false;return;}
                if(e.Button==MouseButtons.Left && list.ClientRectangle.Contains(e.Location)) Commit(first+e.Y/RowPx);
            };
            MouseWheel+=(s,e)=>ScrollRows(-Math.Sign(e.Delta)*3);
            Deactivate+=(s,e)=>{
                if(closing) return;
                if(Control.MouseButtons==MouseButtons.Left && anchor.RectangleToScreen(anchor.ClientRectangle).Contains(Cursor.Position))
                    anchor.SuppressClick=true;
                Dismiss();
            };
            FormClosed+=(s,e)=>{Anim.Stop(this);anchor.MenuOpen=false;};
        }
        public void Add(string name,Action run,string icon=null,bool check=false) {
            items.Add(new Option {Name=name,Run=run,Icon=icon,Checked=check,Group=group,Rule=rule});
            rule=false;
        }
        // Draws a divider above the next option.
        public void Rule() { rule=items.Count>0; }
        public void Open() {
            var point=anchor.PointToScreen(Point.Empty);
            var area=Screen.FromControl(anchor).WorkingArea;
            int gap=UI.Px(6);
            int above=point.Y-area.Top-gap*2,below=area.Bottom-point.Y-anchor.Height-gap*2;
            int header=UI.Px(filter==null?6:46);
            rows=Math.Min(Math.Max(Math.Max(1,preferred),items.Count+groups.Count),
                Math.Min(9,Math.Max(1,(Math.Max(above,below)-header-UI.Px(8))/RowPx)));
            ClientSize=new Size(Math.Max(UI.Px(264),anchor.Width),header+rows*RowPx+UI.Px(6));
            list.Bounds=new Rectangle(UI.Px(5),header,Width-UI.Px(10),rows*RowPx);
            if(filter!=null) filter.Width=Width-UI.Px(54);
            int x=Math.Max(area.Left+4,Math.Min(point.X,area.Right-Width-4));
            bool under=Height<=below;
            int y=Math.Max(area.Top,under?point.Y+anchor.Height+gap:point.Y-Height-gap);
            Location=new Point(x,y);
            UI.Corners(this,9);
            RefreshItems();
            anchor.MenuOpen=true;
            bool fade=UI.Windows && UI.Motion && !Anim.Instant;
            if(fade) Opacity=0;
            Show(anchor.FindForm());
            if(filter!=null) filter.Focus();
            int slide=UI.Px(under?-8:8);
            if(fade) Anim.Start(this,130,t=>{
                if(IsDisposed || closing) return;
                Opacity=t;Location=new Point(x,y+(int)(slide*(1-t)));
            });
        }
        void RefreshItems() {
            string q=filter==null?"":filter.Text.Trim();
            if(groups.Count!=0 && q=="") {
                visible=items.Where(i=>i.Group==current).ToList();
                if(current==null) visible.AddRange(groups);
                else visible.Insert(0,new Option {Name=current,Icon="back",Folder=true});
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
        void Dismiss() {
            if(closing) return;
            closing=true;
            anchor.MenuOpen=false;
            if(!UI.Windows || !UI.Motion || Anim.Instant) { Close();return; }
            double from=Opacity;
            Anim.Start(this,90,t=>{if(!IsDisposed) Opacity=from*(1-t);},()=>{if(!IsDisposed) Close();});
        }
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
            var host=anchor.FindForm() as IHost;
            Dismiss();
            if(!anchor.IsDisposed) anchor.BeginInvoke((Action)(()=>{
                try {run();}
                catch(Exception ex) { if(host!=null) host.Fail(ex.Message); else throw; }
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
            var g=UI.Begin(e.Graphics);
            float w=Width/UI.S,h=Height/UI.S;
            if(filter!=null) {
                UI.Glyph(g,"search",12,12,UI.Sub);
                using(var p=new Pen(UI.Edge)) g.DrawLine(p,10,42.5f,w-10,42.5f);
            }
            UI.Round(g,.5f,.5f,w-1,h-1,UI.Win11?UI.SystemRadius:9,Color.Empty,UI.Edge);
        }
        void DrawRows(Graphics g) {
            g.Clear(BackColor);
            UI.Begin(g);
            float width=list.Width/UI.S;
            if(visible.Count==0) UI.Write(g,"No matches",UI.Font(14),UI.Sub,new RectangleF(10,0,width-20,Row));
            for(int i=first;i<Math.Min(first+rows,visible.Count);i++) {
                float y=(i-first)*Row;
                var item=visible[i];
                if(item.Rule && i>first) using(var p=new Pen(UI.Edge)) g.DrawLine(p,8,y,width-8,y);
                if(i==index) UI.Round(g,1,y+2,width-(visible.Count>rows?8:2),Row-4,6,UI.Lift(UI.Field,16),Color.Empty);
                bool back=item.Folder&&current!=null;
                Color ink=back?UI.Sub:item.Checked?UI.Blue:UI.Text;
                float x=item.Icon==null?12:40;
                if(item.Icon!=null) UI.Glyph(g,item.Icon,10,y+8,back?UI.Sub:item.Checked?UI.Blue:UI.Sub);
                if(item.Folder && current==null) UI.Glyph(g,"chevron",width-30,y+8,UI.Faint);
                if(item.Checked) UI.Glyph(g,"tick",width-32,y+8,UI.Blue);
                UI.Write(g,item.Name,UI.Font(14,back),ink,new RectangleF(x,y,width-x-34,Row-1));
            }
            if(visible.Count>rows) {
                float h=list.Height/UI.S,thumb=Math.Max(8,rows*h/visible.Count);
                UI.Round(g,width-5,first*(h-thumb)/(visible.Count-rows),4,thumb,2,UI.Edge,Color.Empty);
            }
        }
    }
    // Windows that can surface an error without a system message box.
    interface IHost { void Fail(string message); }
}
