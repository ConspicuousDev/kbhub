using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace KBHub {
    // Icon navigation with an indicator that glides between destinations.
    sealed class Rail : Control {
        static readonly string[] icons={"keyboard","macro","plug","sliders"};
        static readonly string[] names={"Keys  (Ctrl+1)","Macros  (Ctrl+2)","Integrations  (Ctrl+3)","Settings  (Ctrl+,)"};
        public Action<int> Pick;
        readonly ToolTip tips=UI.Tips();
        int index,from,hot=-1;
        float travel=1;
        public Rail() {
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            SetStyle(ControlStyles.Selectable,false);
            BackColor=UI.Bg;Cursor=Cursors.Hand;
            AccessibleName="Navigation";
        }
        RectangleF Item(int i) { return new RectangleF(8,i<3?4+i*50:Height/UI.S-58,44,44); }
        public int Index {
            get { return index; }
            set {
                if(value==index) return;
                from=index;index=value;
                Anim.Start(this,240,t=>{travel=t;Invalidate();});
            }
        }
        int At(Point p) {
            for(int i=0;i<icons.Length;i++) if(Item(i).Contains(p.X/UI.S,p.Y/UI.S)) return i;
            return -1;
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            int i=At(e.Location);
            if(i==hot) return;
            hot=i;
            tips.SetToolTip(this,i<0?"":names[i]);
            Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e) { hot=-1;Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) {
            int i=At(e.Location);
            if(e.Button==MouseButtons.Left && i>=0 && Pick!=null) Pick(i);
        }
        protected override void Dispose(bool disposing) { if(disposing) { Anim.Stop(this);tips.Dispose(); } base.Dispose(disposing); }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(BackColor);
            UI.Begin(g);
            float y=Item(from).Y+(Item(index).Y-Item(from).Y)*travel;
            UI.Round(g,8,y,44,44,10,UI.Field,Color.Empty);
            UI.Round(g,8,y+13,3,18,1.5f,UI.Blue,Color.Empty);
            for(int i=0;i<icons.Length;i++) {
                var r=Item(i);
                if(i==hot && i!=index) UI.Round(g,r.X,r.Y,r.Width,r.Height,10,UI.Lift(UI.Bg,12),Color.Empty);
                UI.Glyph(g,icons[i],r.X+12,r.Y+12,i==index?UI.Text:i==hot?UI.Text:UI.Sub);
            }
        }
    }

    // Cross-fades two page snapshots while the incoming one rises into place.
    sealed class Fader : Control {
        Bitmap from,to;
        float mix;
        public Fader() {
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
            SetStyle(ControlStyles.Selectable,false);
            BackColor=UI.Bg;Visible=false;
        }
        public static Bitmap Snap(Control c) {
            var b=new Bitmap(c.Width,c.Height,PixelFormat.Format32bppPArgb);
            c.DrawToBitmap(b,new Rectangle(0,0,c.Width,c.Height));
            // Windows prints child controls with their parent. Other runtimes need them composed.
            if(!UI.Windows) using(var g=Graphics.FromImage(b)) Children(g,c,0,0);
            return b;
        }
        static void Children(Graphics g,Control c,int x,int y) {
            for(int i=c.Controls.Count-1;i>=0;i--) {
                var child=c.Controls[i];
                if(!child.Visible || child.Width<=0 || child.Height<=0) continue;
                using(var part=new Bitmap(child.Width,child.Height,PixelFormat.Format32bppPArgb)) {
                    child.DrawToBitmap(part,new Rectangle(0,0,child.Width,child.Height));
                    g.DrawImage(part,x+child.Left,y+child.Top);
                }
                Children(g,child,x+child.Left,y+child.Top);
            }
        }
        public void Cover(Bitmap outgoing) {
            Clear();
            from=outgoing;mix=0;
            Visible=true;BringToFront();Update();
        }
        public void Reveal(Bitmap incoming) {
            to=incoming;
            Anim.Start(this,210,t=>{mix=t;Invalidate();},Clear);
        }
        public void Clear() {
            Anim.Stop(this);
            Visible=false;
            if(from!=null) from.Dispose();
            if(to!=null) to.Dispose();
            from=to=null;
        }
        static void Blend(Graphics g,Bitmap b,float alpha,int y) {
            if(b==null || alpha<=0) return;
            using(var a=new ImageAttributes()) {
                a.SetColorMatrix(new ColorMatrix {Matrix33=alpha});
                g.DrawImage(b,new Rectangle(0,y,b.Width,b.Height),0,0,b.Width,b.Height,GraphicsUnit.Pixel,a);
            }
        }
        protected override void Dispose(bool disposing) { if(disposing) Clear(); base.Dispose(disposing); }
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.Clear(BackColor);
            Blend(e.Graphics,from,1-Math.Min(1,mix*1.6f),0);
            Blend(e.Graphics,to,mix,UI.Px(14*(1-mix)));
        }
    }

    sealed partial class MainWindow {
        readonly Rail rail=new Rail();
        readonly Fader fader=new Fader();
        int page;
        Control PageAt(int i) { return i==0?(Control)keysPage:i==1?macrosPage:i==2?linksPage:settingsPage; }
        internal void Navigate(int next) {
            if(next==page) return;
            if(board.Choosing) SelectCap(board.Selected);
            Control old=PageAt(page),target=PageAt(next);
            bool animate=UI.Motion && !Anim.Instant && Visible && WindowState!=FormWindowState.Minimized && old.Width>0 && old.Height>0;
            if(animate) try { fader.Cover(Fader.Snap(old)); } catch(Exception) { animate=false;fader.Clear(); }
            page=next;
            rail.Index=next;
            ActiveControl=null;
            target.Visible=true;
            old.Visible=false;
            if(next==1) RefreshMacros();
            if(next==2) RefreshLinks();
            if(next==3) RefreshSettings();
            if(animate) try { fader.Reveal(Fader.Snap(target)); } catch(Exception) { fader.Clear(); }
            toast.BringToFront();
        }

        // Macros
        Panel macrosPage;
        internal Rows macroList;
        internal Tile newMacro;
        List<int> macroIds=new List<int>();
        void BuildMacros() {
            macrosPage=new Page();
            Words(macrosPage,"Macros",28,8,400,22,UI.Text,true,34);
            Words(macrosPage,"Key sequences you can assign to any key in this profile.",28,44,560,13,UI.Sub);
            newMacro=Btn(macrosPage,"New macro",0,16,150,()=>MacroEdit(0,0),"add",false,38);
            newMacro.Primary=true;
            macroList=new Rows {RowHeight=74,Selectable=false,Draw=DrawMacro,Empty=NoMacros,AccessibleName="Macros"};
            macroList.Hit=(row,point,twice)=>Guard(()=>{
                float w=macroList.Width/UI.S-(macroList.Count*74>macroList.Height/UI.S?12:0);
                int id=macroIds[row];
                if(point.X>=w-50 && point.X<w-10) RemoveMacro(id);
                else if(twice || point.X>=w-92 && point.X<w-52) MacroEdit(id,0);
            });
            macroList.HotChanged+=()=>macroList.Cursor=macroList.Hot<0?Cursors.Default:Cursors.Hand;
            macrosPage.Controls.Add(macroList);
        }
        void ArrangeMacros() {
            int w=macrosPage.Width,h=macrosPage.Height;
            newMacro.Left=w-UI.Px(28)-newMacro.Width;
            macroList.SetBounds(UI.Px(28),UI.Px(88),w-UI.Px(56),h-UI.Px(100));
        }
        void RefreshMacros() {
            if(macroList==null || Current==null) return;
            macroIds=Current.Macros.OrderBy(p=>p.Value.Name,StringComparer.OrdinalIgnoreCase).Select(p=>p.Key).ToList();
            macroList.Reload(macroIds.Count);
        }
        static void NoMacros(Graphics g,float w,float h) {
            float y=h/2-70;
            UI.Round(g,w/2-32,y,64,64,18,UI.Panel,UI.Mix(UI.Panel,UI.Edge,.6f));
            UI.Glyph(g,"macro",w/2-16,y+16,UI.Blue,1.6f);
            UI.Write(g,"No macros yet",UI.Font(17,true),UI.Text,new RectangleF(0,y+78,w,26),1);
            UI.Write(g,"Create one here, or pick New macro while assigning a key.",UI.Font(13.5f),UI.Sub,new RectangleF(0,y+106,w,22),1);
        }
        static float Chip(Graphics g,string text,float x,float y,bool quiet=false) {
            var font=UI.Font(11.5f,true);
            float w=(float)Math.Ceiling(UI.Measure(g,text,font))+10;
            if(!quiet) UI.Round(g,x,y,w,21,5,UI.Field,UI.Edge);
            UI.Write(g,text,font,quiet?UI.Faint:UI.Sub,new RectangleF(x,y,w+2,21),1);
            return x+w+(quiet?0:4);
        }
        void DrawMacro(Graphics g,int i,RectangleF row,bool selected,bool hot) {
            if(i>=macroIds.Count || !Current.Macros.ContainsKey(macroIds[i])) return;
            int id=macroIds[i];
            var macro=Current.Macros[id];
            var at=macroList.HotPoint;
            float w=row.Width,y=row.Y;
            UI.Round(g,.5f,y+.5f,w-1,65,10,hot?UI.Lift(UI.Panel,5):UI.Panel,UI.Mix(UI.Panel,UI.Edge,.55f));
            UI.Round(g,14,y+14,38,38,9,UI.Field,Color.Empty);
            UI.Glyph(g,"macro",23,y+23,UI.Blue);
            var slots=Current.Bindings.Where(p=>p.Value==id).Select(p=>p.Key).OrderBy(k=>k).ToList();
            string use=slots.Count==0?"Not assigned":slots.Count>1?slots.Count+" keys":
                ((slots[0]>>9)==0?"":Combo.Name(slots[0]>>9)+" + ")+NameOf(slots[0]&511);
            float usage=Math.Min(190,UI.Measure(g,use,UI.Font(12.5f))+6),limit=w-104-usage-16;
            UI.Write(g,macro.Name,UI.Font(15,true),UI.Text,new RectangleF(64,y+9,limit-64,24));
            if(macro.Mode!=Macro.Once) {
                // Badge for macros that repeat.
                string badge=macro.Mode==Macro.Hold?"While held":"Toggle";
                float bx=Math.Min(limit-90,66+UI.Measure(g,macro.Name,UI.Font(15,true))+8),bw=UI.Measure(g,badge,UI.Font(11,true))+30;
                UI.Round(g,bx,y+11,bw,20,10,UI.On,Color.Empty);
                UI.Glyph(g,macro.Mode==Macro.Hold?"cw":"power",bx+6,y+14,UI.Blue,.7f);
                UI.Write(g,badge,UI.Font(11,true),UI.Blue,new RectangleF(bx+22,y+11,bw-22,20));
            }
            UI.Write(g,use,UI.Font(12.5f),slots.Count==0?UI.Faint:UI.Sub,new RectangleF(w-104-usage,y,usage,66),2);
            float x=66;
            var steps=macro.Steps??new Step[0];
            for(int n=0;n<steps.Length;n++) {
                var step=steps[n];
                var parts=new List<string>();
                if(step.Wait>0) parts.Add(step.Wait+" ms");
                else {
                    for(int bit=0;bit<4;bit++) if((step.Mask&(1<<bit))!=0) parts.Add(Combo.Labels[bit]);
                    parts.Add(Layouts.Name(step.Key)+(step.Dir==1?" ↓":step.Dir==2?" ↑":""));
                }
                float need=parts.Sum(t=>UI.Measure(g,t,UI.Font(11.5f,true))+14)+16;
                if(x+need>limit-26) { Chip(g,"+"+(steps.Length-n)+" more",x,y+36,true);break; }
                if(n>0) { UI.Glyph(g,"chevron",x-2,y+39,UI.Faint,.72f);x+=12; }
                foreach(string part in parts) x=Chip(g,part,x,y+36);
                x+=2;
            }
            for(int b=0;b<2;b++) {
                float bx=w-92+b*42;
                float hx=at.X;
                bool over=hot && hx>=bx && hx<bx+40;
                if(over) UI.Round(g,bx+2,y+15,36,36,8,UI.Lift(UI.Field,8),Color.Empty);
                UI.Glyph(g,b==0?"edit":"delete",bx+10,y+23,over?(b==0?UI.Text:UI.Red):UI.Sub);
            }
        }

        // Settings
        sealed class Setting {
            public string Section,Icon,Title;
            public Func<string> About;
            public Control[] Tools;
        }
        sealed class SettingsView : Panel {
            public readonly List<Setting> Items=new List<Setting>();
            public Control Footer;
            public SettingsView() {
                SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
                BackColor=UI.Bg;
            }
            float Span { get { return Math.Min(Width/UI.S-56,780); } }
            protected override void OnLayout(LayoutEventArgs e) {
                float y=62,span=Span;
                foreach(var item in Items) {
                    if(item.Section!=null) y+=30;
                    float right=28+span-14;
                    foreach(var tool in item.Tools.Reverse()) {
                        tool.Location=new Point(UI.Px(right)-tool.Width,UI.Px(y+32)-tool.Height/2);
                        right-=tool.Width/UI.S+8;
                    }
                    y+=70;
                }
                if(Footer!=null) Footer.Location=new Point(UI.Px(28),UI.Px(y+6));
            }
            protected override void OnPaint(PaintEventArgs e) {
                var g=e.Graphics;
                g.Clear(BackColor);
                UI.Begin(g);
                float y=62,span=Span;
                UI.Write(g,"Settings",UI.Font(22,true),UI.Text,new RectangleF(28,8,400,34));
                foreach(var item in Items) {
                    if(item.Section!=null) {
                        UI.Write(g,item.Section,UI.Font(11,true),UI.Faint,new RectangleF(30,y+4,span,22));
                        y+=30;
                    }
                    UI.Round(g,28.5f,y+.5f,span-1,63,10,UI.Panel,UI.Mix(UI.Panel,UI.Edge,.55f));
                    UI.Round(g,42,y+14,36,36,9,UI.Field,Color.Empty);
                    UI.Glyph(g,item.Icon,50,y+22,UI.Blue);
                    float used=item.Tools.Sum(t=>t.Width/UI.S+8)+22;
                    UI.Write(g,item.Title,UI.Font(14.5f,true),UI.Text,new RectangleF(90,y+11,span-90-used,22));
                    UI.Write(g,item.About(),UI.Font(12.5f),UI.Sub,new RectangleF(90,y+33,span-90-used,20));
                    y+=70;
                }
            }
        }
        SettingsView settingsPage;
        internal Tile startSwitch,guardSwitch,overlaySwitch,updateButton;
        int updateStage;
        string updateNote="Contacts GitHub only when you check.",installer;
        Updates.Release offered;
        bool updating;
        Tile Toggle(Action flip,string name) {
            var t=Btn(settingsPage,"",0,0,60,flip,null,false,36);
            t.Switch=true;t.Canvas=t.BackColor=UI.Panel;
            t.AccessibleName=name;
            return t;
        }
        void BuildSettings() {
            settingsPage=new SettingsView {BackColor=UI.Bg};
            startSwitch=Toggle(()=>{AtLogin=!AtLogin;RefreshSettings();},"Start with Windows");
            guardSwitch=Toggle(()=>{protect=!protect;UpdateState();},"Protect master volume");
            overlaySwitch=Toggle(()=>{
                overlayOn=!overlayOn;
                using(var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(SettingsKey)) key.SetValue("Overlay",overlayOn?1:0);
                RefreshSettings();
            },"Volume overlay");
            var open=Btn(settingsPage,"Open folder",0,0,144,()=>Process.Start(new ProcessStartInfo(folder){UseShellExecute=true}),"folder",false,36);
            var site=Btn(settingsPage,"",0,0,36,()=>Process.Start(new ProcessStartInfo("https://github.com/ConspicuousDev/kbhub"){UseShellExecute=true}),"link",false,36);
            Tip(site,"Open the project page on GitHub");
            updateButton=Btn(settingsPage,"Check for updates",0,0,186,UpdateStep,"cw",false,36);
            foreach(var b in new[]{open,site,updateButton}) { b.Canvas=b.BackColor=UI.Panel;b.Outline=UI.Edge; }
            var quit=Btn(settingsPage,"Quit KBHub",0,0,140,Quit,"power",false,38);
            quit.Ghost=true;quit.Danger=true;
            Tip(quit,"Stop remapping and exit. Closing the window only hides it in the tray.");
            settingsPage.Footer=quit;
            settingsPage.Items.Add(new Setting {Section="GENERAL",Icon="startup",Title="Start with Windows",
                About=()=>"Opens hidden in the tray when you sign in.",Tools=new Control[]{startSwitch}});
            settingsPage.Items.Add(new Setting {Section="AUDIO",Icon="vol",Title="Volume overlay",
                About=()=>"Shows the app and its level on screen when a key or the roller changes an app's volume.",
                Tools=new Control[]{overlaySwitch}});
            settingsPage.Items.Add(new Setting {Icon="shield",Title="Protect master volume",
                About=()=>"Undoes small master-volume jumps while the roller controls an app. Off again after KBHub exits.",
                Tools=new Control[]{guardSwitch}});
            settingsPage.Items.Add(new Setting {Section="PROFILES",Icon="folder",Title="Profile files",
                About=()=>folder,Tools=new Control[]{open}});
            settingsPage.Items.Add(new Setting {Section="ABOUT",Icon="mark",Title="KBHub "+Updates.VersionName,
                About=()=>updateNote,Tools=new Control[]{site,updateButton}});
        }
        void RefreshSettings() {
            if(settingsPage==null) return;
            try { startSwitch.Selected=AtLogin; } catch(Exception) { startSwitch.Enabled=false; }
            guardSwitch.Selected=protect;
            overlaySwitch.Selected=overlayOn;
            bool busy=updateStage==1 || updateStage==4;
            updateButton.Busy=busy;updateButton.Enabled=!busy;
            updateButton.Primary=updateStage==3 || updateStage==5;
            updateButton.IconName=updateStage==3?"import":updateStage==5?"tick":"cw";
            updateButton.Text=updateStage==1?"Checking":updateStage==3?"Download "+offered.Tag:
                updateStage==4?"Downloading":updateStage==5?"Install and restart":"Check for updates";
            settingsPage.Invalidate();
        }
        void Stage(int stage,string note) { updateStage=stage;updateNote=note;RefreshSettings(); }
        void UpdateStep() {
            if(updateStage==3) DownloadUpdate();
            else if(updateStage==5) {
                Process.Start(new ProcessStartInfo(installer){UseShellExecute=true});
                Quit();
            } else CheckUpdates();
        }
        static string Explain(Exception ex) {
            var web=ex as WebException;
            var response=web==null?null:web.Response as HttpWebResponse;
            string message=response!=null && response.StatusCode==HttpStatusCode.NotFound
                ?"No public release was found.":web!=null && response==null?"GitHub could not be reached.":ex.Message;
            if(response!=null) response.Close();
            return message;
        }
        async void CheckUpdates() {
            if(updating) return;
            updating=true;
            Stage(1,"Checking GitHub for a newer release.");
            try {
                var release=await Task.Run(()=>Updates.Latest());
                if(IsDisposed || quitting) return;
                offered=release;
                if(release==null) Stage(2,"You have the latest version.");
                else Stage(3,release.Tag+" is available. The download is verified before it can run.");
            } catch(Exception ex) {
                if(IsDisposed || quitting) return;
                Stage(0,Explain(ex));
            } finally { updating=false; }
        }
        async void DownloadUpdate() {
            if(updating || offered==null) return;
            updating=true;
            var release=offered;
            Stage(4,"Downloading and verifying "+release.Tag+".");
            try {
                installer=await Task.Run(()=>Updates.Download(release));
                if(IsDisposed || quitting) return;
                Stage(5,release.Tag+" is verified. KBHub closes to run setup, and your profiles are kept.");
            } catch(Exception ex) {
                if(IsDisposed || quitting) return;
                Stage(0,Explain(ex));
            } finally { updating=false; }
        }
    }
}
