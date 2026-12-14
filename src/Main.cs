using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading;
using System.Collections.Generic;

namespace KBHub {
    sealed class MainWindow : Form {
        public static readonly Color Accent=Color.FromArgb(41,171,255), Green=Color.FromArgb(95,230,185);
        static readonly Color Surface=Color.FromArgb(26,27,30), Slate=Color.FromArgb(43,44,48),
            Muted=Color.FromArgb(164,175,193), Deep=Color.FromArgb(7,8,10);
        readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KBHub","Profiles");
        readonly List<Profile> profiles=new List<Profile>();
        readonly Board board=new Board();
        readonly Remapper engine=new Remapper();
        readonly Panel side=new Panel {BackColor=Surface};
        readonly System.Windows.Forms.Timer monitor=new System.Windows.Forms.Timer {Interval=120};
        Label status,selection,summary,detail,second,hint,feedback,legend;
        Button toggle,devices,profileMenu,up,down,edit,reset,tracks,scroll;
        Profile Current;
        readonly Button[] mods=new Button[4];
        Button layers,library;
        int mask;
        int Slot(int source) { return Combo.Slot(source,mask); }
        string Target(int id) { return id<0 ? "◆  "+Current.Macros[id].Name : NameOf(id); }
        void SetMask(int value) {
            mask=value;
            board.Layer=value;
            SelectCap(board.Selected);
        }
        void MacroEdit(int id,int key) {
            bool resume=engine.Active;
            if(resume) engine.Dispose();
            try {
                using(var dialog=new MacroDialog(id==0 ? null : Current.Macros[id],Combo.Name(mask)+"  /  "+NameOf(key))) {
                    while(dialog.ShowDialog(this)==DialogResult.OK) {
                        if(Current.Macros.Any(p=>p.Key!=id && p.Value.Name.Equals(dialog.Result.Name,StringComparison.OrdinalIgnoreCase))) {
                            MessageBox.Show("Choose a unique macro name.");
                            dialog.DialogResult=DialogResult.None;
                            continue;
                        }
                        if(id==0) Current.SaveMacro(id,dialog.Result,Slot(key));
                        else {
                            var previous=Current.Macros[id];
                            Current.Macros[id]=dialog.Result;
                            try { Current.Write(Current.FilePath); }
                            catch { Current.Macros[id]=previous; throw; }
                        }
                        break;
                    }
                }
            } finally {
                if(resume) engine.Start();
                UpdateState(); SelectCap(board.Selected);
            }
        }
        void Manage() {
            int source=board.Selected.Code;
            Popup(library,m=>{
                Item(m,"New macro for "+NameOf(source)+"…",()=>MacroEdit(0,source));
                foreach(var entry in Current.Macros) {
                    int id=entry.Key;
                    string name=entry.Value.Name;
                    m.Items.Add(new ToolStripSeparator());
                    Item(m,"Edit   "+name,()=>MacroEdit(id,source));
                    Item(m,"Delete   "+name,()=>{
                        if(MessageBox.Show(this,"Remove "+name+" and all its assignments?","KBHub",MessageBoxButtons.YesNo)==DialogResult.Yes) {
                            engine.Cancel(); Current.DeleteMacro(id); UpdateState(); SelectCap(board.Selected);
                        }
                    });
                }
            });
        }
        Model detected;
        int raw,commands,lastRaw,lastTurns,lastCommands;
        int lastKeyTick;
        bool listening;
        ContextMenuStrip menu;

        [STAThread]
        static void Main() {
            using(var mutex=new Mutex(false,@"Local\KBHub.remapper")) {
                if(!mutex.WaitOne(0)) { MessageBox.Show("KBHub is already running."); return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try { Application.Run(new MainWindow(Devices.Detect())); }
                catch(Exception ex) {
                    MessageBox.Show(ex.ToString(),"KBHub startup error",MessageBoxButtons.OK,MessageBoxIcon.Error);
                }
                finally { mutex.ReleaseMutex(); }
            }
        }
        static Font Face(float px,bool heavy) {
            return new Font("Segoe UI",px,heavy ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel);
        }
        Label Title(Control host,string text,int x,int y,int w,float size,Color color,bool heavy=false) {
            var l=new Label {Text=text,Font=Face(size,heavy),ForeColor=color,AutoEllipsis=true,
                TextAlign=ContentAlignment.MiddleLeft,BackColor=host.BackColor,Bounds=new Rectangle(x,y,w,32)};
            host.Controls.Add(l);
            return l;
        }
        Button Btn(Control host,string title,int x,int y,int w,Action click) {
            var b=new Button {Text=title,Font=Face(14,true),FlatStyle=FlatStyle.Flat,BackColor=Slate,
                ForeColor=ForeColor,Cursor=Cursors.Hand,Bounds=new Rectangle(x,y,w,39),AutoEllipsis=true,UseMnemonic=false};
            b.FlatAppearance.BorderSize=0;
            b.FlatAppearance.MouseOverBackColor=Color.FromArgb(67,84,106);
            b.Click+=(s,e)=>Guard(click);
            host.Controls.Add(b);
            return b;
        }
        void RoundPanel() {
            int w=side.Width,h=side.Height;
            if(w<24 || h<24) return;
            using(var path=new System.Drawing.Drawing2D.GraphicsPath()) {
                path.AddArc(0,0,22,22,180,90);
                path.AddArc(w-22,0,22,22,270,90);
                path.AddArc(w-22,h-22,22,22,0,90);
                path.AddArc(0,h-22,22,22,90,90);
                path.CloseFigure();
                var old=side.Region;
                side.Region=new Region(path);
                if(old!=null) old.Dispose();
            }
        }
        void Guard(Action run) {
            try { run(); } catch(Exception ex) { MessageBox.Show(this,ex.Message,"KBHub"); }
        }
        sealed class DarkMenu : ToolStripProfessionalRenderer {
            public DarkMenu() { RoundedEdges=false; }
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) {
                e.Graphics.Clear(Slate);
            }
            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
                if(e.Item.Selected) using(var b=new SolidBrush(Color.FromArgb(56,86,111)))
                    e.Graphics.FillRectangle(b,new Rectangle(Point.Empty,e.Item.Size));
            }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
                e.TextColor=Color.WhiteSmoke;
                base.OnRenderItemText(e);
            }
        }
        void Popup(Button anchor,Action<ContextMenuStrip> fill) {
            if(menu!=null) menu.Dispose();
            menu=new ContextMenuStrip {BackColor=Slate,ForeColor=ForeColor,ShowImageMargin=false,
                Font=Font,Renderer=new DarkMenu()};
            fill(menu);
            menu.Show(anchor,0,anchor.Height);
        }
        void Item(ContextMenuStrip m,string label,Action run) {
            var item=m.Items.Add(label.Replace("&","&&"));
            item.ForeColor=Color.WhiteSmoke;
            item.BackColor=Slate;
            item.Padding=new Padding(8,6,12,6);
            item.Click+=(s,e)=>Guard(run);
        }
        void Profiles() {
            Popup(profileMenu,m=>{
                foreach(var p in profiles) Item(m,(p==Current ? "•  " : "    ")+p.Name,()=>Use(p));
                m.Items.Add(new ToolStripSeparator());
                Item(m,"New profile",NewProfile);
                Item(m,"Import…",Import);
                Item(m,"Export…",Export);
                Item(m,"Delete current profile",DeleteProfile);
            });
        }
        void Actions(Button anchor,int source) {
            SelectCap(board.KeysShown.First(k=>k.Code==source));
            Popup(anchor,m=>{
                Item(m,"Choose on keyboard…",Choose);
                Item(m,mask==0 ? "Restore default" : "Use base action",()=>Reset(source));
                Item(m,"New macro…",()=>MacroEdit(0,source));
                foreach(var pair in Current.Macros) {
                    int id=pair.Key;
                    Item(m,"◆  "+pair.Value.Name,()=>Bind(id));
                }
                Item(m,"Disable",()=>Bind(0));
                m.Items.Add(new ToolStripSeparator());
                foreach(int id in new[]{175,174,173,179,176,177,Remapper.ScrollUp,Remapper.ScrollDown,33,34}) {
                    int code=id;
                    Item(m,NameOf(id),()=>Bind(code));
                }
            });
        }
        static string NameOf(int id) {
            switch(id) {
                case 174:return "Volume down";
                case 175:return "Volume up";
                case 176:return "Next track";
                case 177:return "Previous track";
                case 179:return "Play / pause";
                case 33:return "Page up";
                case 34:return "Page down";
                default:return Layouts.Name(id);
            }
        }
        public MainWindow(Model device) {
            detected=device;
            Text="KBHub";
            BackColor=Deep; ForeColor=Color.FromArgb(239,243,250);
            Font=Face(15,false);
            AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.CenterScreen;
            MinimumSize=new Size(980,656);
            ClientSize=new Size(Math.Min(1330,Screen.PrimaryScreen.WorkingArea.Width-36),
                Math.Min(744,Screen.PrimaryScreen.WorkingArea.Height-60));
            KeyPreview=true;
            KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape && board.Choosing) SelectCap(board.Selected);};
            DoubleBuffered=true;
            Controls.Add(side);
            side.SetBounds(22,86,306,ClientSize.Height-108);
            side.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left;
            devices=Btn(this,"",22,20,400,()=>Popup(devices,m=>{
                Item(m,Logitech.Rapid.Name,()=>ShowModel(Logitech.Rapid));
                Item(m,Model.Generic.Name,()=>ShowModel(Model.Generic));
            }));
            devices.Height=48;
            devices.BackColor=Deep; devices.TextAlign=ContentAlignment.MiddleLeft; devices.Font=Face(26,true);
            profileMenu=Btn(this,"",ClientSize.Width-478,24,276,Profiles);
            profileMenu.Anchor=AnchorStyles.Top|AnchorStyles.Right;
            profileMenu.BackColor=Surface;
            toggle=Btn(this,"",ClientSize.Width-186,24,164,()=> {
                if(engine.Active) engine.Dispose(); else engine.Start();
                lastTurns=engine.Turns;
                feedback.Text=engine.Active ? "Turn the roller to test" : "";
                UpdateState();
            });
            toggle.Anchor=AnchorStyles.Top|AnchorStyles.Right;
            side.Resize+=(s,e)=>RoundPanel();
            RoundPanel();
            Title(side,"Assignments",20,16,175,21,ForeColor,true);
            library=Btn(side,"Macros",202,13,87,Manage);
            library.BackColor=Surface; library.ForeColor=Accent;
            Title(side,"Modifiers",20,66,116,14,Muted,true);
            layers=Btn(side,"",135,62,154,()=>{
                Popup(layers,m=>{
                    Item(m,"Base",()=>SetMask(0));
                    foreach(int group in Current.Bindings.Keys.Select(k=>k>>9).Distinct().Where(k=>k!=0).OrderBy(i=>i)) {
                        int value=group;
                        Item(m,Combo.Name(value),()=>SetMask(value));
                    }
                });
            });
            layers.BackColor=Surface; layers.ForeColor=Accent;
            for(int i=0;i<4;i++) {
                int index=i;
                mods[i]=Btn(side,Combo.Labels[i],22+66*i,104,64,()=>SetMask(mask^(1<<index)));
            }
            var line=Title(side,"",22,168,262,12,Muted);
            line.BackColor=Slate; line.Height=1;
            selection=Title(side,"",20,181,270,19,ForeColor,true);
            detail=Title(side,"",20,220,264,13,Muted);
            up=Btn(side,"",22,251,262,()=>Actions(up,Board.Wheel(board.Selected)?175:board.Selected.Code));
            second=Title(side,"Turn down",20,296,264,13,Muted);
            down=Btn(side,"",22,327,262,()=>Actions(down,174));
            edit=Btn(side,"Choose on keyboard",22,308,262,Choose);
            tracks=Btn(side,"Skip tracks",22,385,128,()=>Pair(176,177));
            scroll=Btn(side,"Scroll",156,385,128,()=>Pair(Remapper.ScrollUp,Remapper.ScrollDown));
            reset=Btn(side,"",22,434,262,()=> {
                if(Board.Wheel(board.Selected)) Pair(Slot(175),Slot(174)); else Reset(board.Selected.Code);
            });
            reset.BackColor=Surface; reset.ForeColor=Accent;
            summary=Title(side,"",20,side.Height-44,270,13,Muted);
            summary.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;
            status=Title(this,"",365,89,304,14,Muted);
            feedback=Title(this,"",ClientSize.Width-285,89,260,13,Green);
            feedback.TextAlign=ContentAlignment.MiddleRight;
            feedback.Anchor=toggle.Anchor;
            board.BackColor=Deep;
            board.Pick=SelectCap;
            board.Assign=k=>Guard(()=>Bind(k.Code));
            Controls.Add(board);
            board.SetBounds(361,136,ClientSize.Width-397,ClientSize.Height-253);
            board.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom;
            hint=Title(this,"",364,ClientSize.Height-92,ClientSize.Width-400,14,Muted);
            hint.Anchor=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
            legend=Title(this,"",364,ClientSize.Height-59,ClientSize.Width-400,14,ForeColor,true);
            legend.Anchor=hint.Anchor;
            ShowModel(device);
            Directory.CreateDirectory(folder);
            int invalid=0;
            foreach(var file in Directory.GetFiles(folder,"*.json").OrderBy(f=>f)) {
                try { var p=Profile.Read(file); p.FilePath=file; profiles.Add(p); }
                catch(Exception) { invalid++; }
            }
            if(profiles.Count==0) Add(new Profile()); else Use(profiles[0]);
            if(invalid>0) Shown+=(s,e)=>MessageBox.Show(invalid+" unreadable profile(s) skipped in "+folder);
            Shown+=(s,e)=>{
                if(Environment.OSVersion.Platform==PlatformID.Win32NT) listening=Consumer.Listen(Handle);
            };
            monitor.Tick+=(s,e)=>ReadFeedback();
            FormClosed+=(s,e)=>{monitor.Dispose(); engine.Dispose(); if(menu!=null) menu.Dispose();};
        }
        protected override void WndProc(ref Message m) {
            if(m.Msg==0x00ff && listening && Consumer.IsHid(m.LParam)) raw++;
            if(m.Msg==0x0319) {
                long command=(m.LParam.ToInt64()>>16)&0xfff;
                if(command==9 || command==10) commands++;
            }
            base.WndProc(ref m);
        }
        void ReadFeedback() {
            if(engine.Failure!=null) { feedback.Text=engine.Failure; engine.Failure=null; }
            else if(engine.Turns!=lastTurns) {
                lastKeyTick=Environment.TickCount;
                feedback.Text=(engine.LastKey==175 ? "Up" : "Down")+"  ·  "+engine.LastResult+"  ·  "+engine.Turns;
            } else if(unchecked((uint)(Environment.TickCount-lastKeyTick))>400) {
                if(commands!=lastCommands) feedback.Text="Volume command only";
                else if(raw!=lastRaw) feedback.Text="Media report only";
            }
            lastRaw=raw; lastTurns=engine.Turns; lastCommands=commands;
        }
        void ShowModel(Model m) {

            devices.Text=(m.Rapid ? "PRO X TKL RAPID" : "Generic full size")+"    ▾";
            status.Text=m!=detected ? "Manual preview   /   ANSI" :
                m.Rapid ? "Logitech   /   Detected   /   ANSI" : "Unsupported or unidentified device   /   Standard keys";
            board.KeysShown=Layouts.Build(m);
            SelectCap(board.KeysShown.First(k=>k.Code==175));
        }
        void Use(Profile p) {
            engine.Dispose();
            Current=p; board.Profile=p;
            mask=board.Layer=0;
            profileMenu.Text="Profile    /    "+p.Name+"    ▾";
            feedback.Text="";
            UpdateState();
            SelectCap(board.Selected);
        }
        void Choose() {
            if(board.Choosing) { SelectCap(board.Selected); return; }
            board.Choosing=true;
            hint.ForeColor=Accent;
            hint.Text="Click the destination for "+NameOf(board.Selected.Code)+". Press Esc to cancel.";
            edit.Text="Cancel";
        }
        string Destination(int source) {
            int target;
            if(Current.Bindings.TryGetValue(Slot(source),out target)) return Target(target)+"    ▾";
            if(!Current.Bindings.TryGetValue(source,out target)) target=source;
            return (mask==0 ? "" : "Base   /   ")+Target(target)+"    ▾";
        }
        void SelectCap(Cap k) {
            board.Selected=k;
            board.Choosing=false;
            board.Invalidate();
            if(Current==null) return;
            bool wheel=Board.Wheel(k);
            mask&=~Combo.Bit(k.Code);
            board.Layer=mask;
            for(int i=0;i<4;i++) {
                mods[i].Enabled=(Combo.Bit(k.Code)&(1<<i))==0;
                mods[i].BackColor=(mask&(1<<i))!=0 ? Color.FromArgb(0,118,205) : Slate;
            }
            layers.Text=(mask==0 ? "Base" : "Combinations")+"   ▾";
            selection.Text=wheel ? "Volume roller" : NameOf(k.Code);
            detail.Text=wheel ? "Turn up" : "Assigned action";
            up.Text=Destination(wheel ? 175 : k.Code);
            down.Text=Destination(174);
            second.Visible=down.Visible=tracks.Visible=scroll.Visible=wheel;
            edit.Visible=!wheel;
            edit.Text="Choose on keyboard";
            reset.Text=mask!=0 ? "Remove override" : wheel ? "Reset both directions" : "Reset key";
            reset.Top=wheel ? 434 : 365;
            hint.ForeColor=board.Choosing ? Accent : Muted;
            hint.Text=mask==0 ? "Select modifiers to add a combination. Right-click a destination to assign it." :
                "Editing "+Combo.Name(mask)+". Other combinations keep their own assignments.";
            var sources=wheel ? new[]{175,174} : new[]{k.Code};
            legend.Text=String.Join("     ",Current.Bindings.Where(p=>sources.Contains(p.Key&511))
                .OrderBy(p=>p.Key).Select(p=>Combo.Name(p.Key>>9)+(wheel ? ((p.Key&511)==175 ? " ↑" : " ↓") : "")+" → "+Target(p.Value)));
            if(legend.Text=="") legend.Text="Default assignments";
            feedback.Visible=wheel;
        }
        void UpdateState() {
            engine.Map=Current.Bindings; engine.Macros=Current.Macros;
            toggle.Text=engine.Active ? "Pause remaps" : "Enable remaps";
            toggle.BackColor=engine.Active ? Slate : Color.FromArgb(0,121,210);
            toggle.ForeColor=Color.White;
            toggle.FlatAppearance.MouseOverBackColor=engine.Active ? Color.DimGray : Color.SteelBlue;
            summary.Text=Current.Bindings.Count+" mapped   ·   Saved   ·   "+(engine.Active?"All keyboards":"Paused");
            summary.ForeColor=engine.Active ? Green : Muted;
            monitor.Enabled=engine.Active;
        }
        void Reset(int key) {
            Current.Assign(Slot(key),Slot(key));
            UpdateState(); SelectCap(board.Selected);
        }
        void Bind(int code) {
            Current.Assign(Slot(board.Selected.Code),code);
            UpdateState(); SelectCap(board.Selected);
        }
        void Pair(int upCode,int downCode) {
            Current.AssignMany(new Dictionary<int,int>{{Slot(175),upCode},{Slot(174),downCode}});
            UpdateState(); SelectCap(board.Selected);
        }
        void Add(Profile p) {
            string name=p.Name;
            int i=1;
            while(profiles.Any(x=>String.Equals(x.Name,p.Name,StringComparison.OrdinalIgnoreCase)))
                p.Name=name.Substring(0,Math.Min(38,name.Length))+" ("+(++i)+")";
            p.FilePath=Path.Combine(folder,Guid.NewGuid().ToString("N")+".json");
            p.Write(p.FilePath);
            profiles.Add(p); Use(p);
        }
        void DeleteProfile() {
            if(profiles.Count==1) throw new InvalidOperationException("Create another profile before deleting the last one.");
            var p=Current;
            if(MessageBox.Show(this,"Delete "+p.Name+" from this computer?","KBHub",
                MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            File.Delete(p.FilePath);
            profiles.Remove(p); Use(profiles[0]);
        }
        void NewProfile() {
            using(var f=new Form {Text="New profile",ClientSize=new Size(350,92),StartPosition=FormStartPosition.CenterParent,
                FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=Font,BackColor=BackColor}) {
                var name=new TextBox {Left=14,Top=14,Width=320,MaxLength=48};
                var ok=new Button {Text="Create",Top=49,Left=232,Width=102,Height=32,DialogResult=DialogResult.OK,BackColor=Accent,FlatStyle=FlatStyle.Flat};
                f.Controls.Add(name); f.Controls.Add(ok); f.AcceptButton=ok;
                if(f.ShowDialog(this)==DialogResult.OK) Add(new Profile {Name=name.Text.Trim()});
            }
        }
        void Import() {
            using(var d=new OpenFileDialog {Filter="KBHub profile|*.json"})
                if(d.ShowDialog(this)==DialogResult.OK) Add(Profile.Read(d.FileName));
        }
        void Export() {
            using(var d=new SaveFileDialog {Filter="KBHub profile|*.json",FileName="KBHub.json"})
                if(d.ShowDialog(this)==DialogResult.OK) {
                    if(String.Equals(Path.GetDirectoryName(d.FileName),folder,StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Choose a location outside the live profiles folder.");
                    Current.Write(d.FileName);
                }
        }
    }
}
