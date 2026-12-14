using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading;
using System.Collections.Generic;

namespace KBHub {
    sealed class MainWindow : Form {
        public static readonly Color Accent=Color.FromArgb(107,205,255), Green=Color.FromArgb(95,230,185);
        static readonly Color Surface=Color.FromArgb(27,30,37), Slate=Color.FromArgb(43,48,59),
            Muted=Color.FromArgb(164,175,193), Deep=Color.FromArgb(16,18,23);
        readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KBHub","Profiles");
        readonly List<Profile> profiles=new List<Profile>();
        readonly Board board=new Board();
        readonly Remapper engine=new Remapper();
        readonly Panel side=new Panel {BackColor=Surface};
        readonly System.Windows.Forms.Timer monitor=new System.Windows.Forms.Timer {Interval=120};
        Label status,selection,summary,detail,second,hint,feedback,legend,scope;
        Button toggle,devices,profileMenu,up,down,edit,reset,tracks,scroll;
        Profile Current;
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
                Font=Font,RenderMode=ToolStripRenderMode.System};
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
                Item(m,"Restore default",()=>Bind(source));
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
            side.SetBounds(0,74,286,ClientSize.Height-74);
            side.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left;
            Title(this,"KBHub",24,20,115,21,Accent,true);
            Title(this,"PROFILE",165,20,72,12,Muted,true);
            profileMenu=Btn(this,"",244,17,231,Profiles);
            toggle=Btn(this,"",ClientSize.Width-196,17,166,()=> {
                if(engine.Active) engine.Dispose(); else engine.Start();
                lastTurns=engine.Turns;
                feedback.Text=engine.Active ? "Turn the roller to test" : "Enable remaps to test";
                UpdateState();
            });
            toggle.Anchor=AnchorStyles.Top|AnchorStyles.Right;
            scope=Title(this,"All keyboards",ClientSize.Width-330,20,128,13,Muted);
            scope.Anchor=toggle.Anchor;
            Title(side,"ASSIGNMENTS",24,19,236,12,Muted,true);
            selection=Title(side,"",24,59,244,23,ForeColor,true);
            detail=Title(side,"",24,110,240,13,Muted,true);
            up=Btn(side,"",24,144,238,()=>Actions(up,Board.Wheel(board.Selected)?175:board.Selected.Code));
            second=Title(side,"Turn down",24,194,238,13,Muted,true);
            down=Btn(side,"",24,228,238,()=>Actions(down,174));
            edit=Btn(side,"Choose on keyboard",24,206,238,Choose);
            tracks=Btn(side,"Skip tracks",24,296,115,()=>Pair(176,177));
            scroll=Btn(side,"Scroll",147,296,115,()=>Pair(Remapper.ScrollUp,Remapper.ScrollDown));
            reset=Btn(side,"",24,353,238,()=> {
                if(Board.Wheel(board.Selected)) Pair(175,174); else Bind(board.Selected.Code);
            });
            reset.BackColor=Surface; reset.ForeColor=Accent;
            var line=Title(side,"",24,411,238,12,Muted);
            line.BackColor=Slate; line.Height=1;
            Title(side,"WHEEL INPUT",24,426,230,12,Muted,true);
            feedback=Title(side,"Enable remaps to test",24,457,246,13,Green);
            summary=Title(side,"",24,side.Height-55,248,13,Muted);
            summary.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;
            devices=Btn(this,"",319,95,410,()=>Popup(devices,m=>{
                Item(m,Logitech.Rapid.Name,()=>ShowModel(Logitech.Rapid));
                Item(m,Model.Generic.Name,()=>ShowModel(Model.Generic));
            }));
            devices.BackColor=Deep; devices.TextAlign=ContentAlignment.MiddleLeft; devices.Font=Face(21,true);
            status=Title(this,"",323,135,620,14,Muted);
            board.BackColor=Deep;
            board.Pick=SelectCap;
            board.Assign=k=>Guard(()=>Bind(k.Code));
            Controls.Add(board);
            board.SetBounds(319,175,ClientSize.Width-352,ClientSize.Height-285);
            board.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom;
            hint=Title(this,"",324,ClientSize.Height-91,ClientSize.Width-356,14,Muted);
            hint.Anchor=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
            legend=Title(this,"",324,ClientSize.Height-53,ClientSize.Width-356,13,Green,true);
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
            if(engine.Turns!=lastTurns) {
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
            profileMenu.Text=p.Name+"    ▾";
            feedback.Text="Enable remaps to test";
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
            return NameOf(Current.Bindings.TryGetValue(source,out target)?target:source)+"     ▾";
        }
        void SelectCap(Cap k) {
            board.Selected=k;
            board.Choosing=false;
            board.Invalidate();
            if(Current==null) return;
            bool wheel=Board.Wheel(k);
            selection.Text=wheel ? "Volume roller" : NameOf(k.Code);
            detail.Text=wheel ? "Turn up" : "Assigned action";
            up.Text=Destination(wheel ? 175 : k.Code);
            down.Text=Destination(174);
            second.Visible=down.Visible=tracks.Visible=scroll.Visible=wheel;
            edit.Visible=!wheel;
            edit.Text="Choose on keyboard";
            reset.Text=wheel ? "Reset both directions" : "Reset key";
            reset.Top=wheel ? 353 : 260;
            hint.ForeColor=Muted;
            hint.Text=wheel ? "Select a direction in the sidebar, or apply a preset to both directions." :
                "Click a key to edit it. Right-click another key to assign it as the destination.";
            legend.Text=(Current.Bindings.Count==0 ? "No custom assignments" :
                String.Join("     ",Current.Bindings.Take(5).Select(p=>NameOf(p.Key)+" → "+NameOf(p.Value)))+
                (Current.Bindings.Count>5 ? "    +"+(Current.Bindings.Count-5) : ""));
        }
        void UpdateState() {
            engine.Map=Current.Bindings;
            toggle.Text=engine.Active ? "Pause remaps" : "Enable remaps";
            toggle.BackColor=engine.Active ? Slate : Accent;
            toggle.ForeColor=engine.Active ? Color.White : Deep;
            toggle.FlatAppearance.MouseOverBackColor=engine.Active ? Color.DimGray : Color.LightSkyBlue;
            summary.Text=Current.Bindings.Count+" mapped    ·    Saved    ·    "+(engine.Active?"Active":"Paused");
            summary.ForeColor=engine.Active ? Green : Muted;
            monitor.Enabled=engine.Active;
        }
        void Bind(int code) {
            Current.Assign(board.Selected.Code,code);
            UpdateState(); SelectCap(board.Selected);
        }
        void Pair(int upCode,int downCode) {
            Current.AssignMany(new Dictionary<int,int>{{175,upCode},{174,downCode}});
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
