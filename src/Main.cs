using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading;
using System.Collections.Generic;

namespace KBHub {
    sealed partial class MainWindow : Form {
        public static readonly Color Accent=UI.Blue, Green=Color.FromArgb(95,230,185);
        static readonly Color Surface=UI.Panel, Slate=UI.Field,
            Muted=Color.FromArgb(164,175,193), Deep=UI.Bg;
        readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KBHub","Profiles");
        readonly List<Profile> profiles=new List<Profile>();
        readonly Board board=new Board();
        readonly Remapper engine=new Remapper();
        readonly Panel side=new Panel {BackColor=Surface};
        bool failurePending;
        Label selection,detail,second,hint;
        readonly ToolTip tips=new ToolTip {InitialDelay=400,ReshowDelay=80};
        Model shown;
        Tile cancel,audio;
        bool protect;
        readonly System.Windows.Forms.Timer resultTimer=new System.Windows.Forms.Timer {Interval=2200};
        void AudioResult(string app,string level) {
            if(!IsHandleCreated || IsDisposed || Disposing) return;
            try {
                BeginInvoke((Action)(()=>{
                    if(!Visible || board.Choosing || WindowState==FormWindowState.Minimized) return;
                    hint.Text=app+"   "+level;
                    hint.Visible=true;
                    resultTimer.Stop();resultTimer.Start();
                }));
            } catch(InvalidOperationException) { /* Closed while a volume request completed. */ }
        }
        Tile toggle,devices,profileMenu,up,down,edit,reset,tracks,scroll;
        Profile Current;
        readonly Tile[] mods=new Tile[4];
        Tile layers,library;
        int mask;
        int Slot(int source) { return Combo.Slot(source,mask); }
        string Target(int id) { return id<0 ? Current.Macros[id].Name : NameOf(id); }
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
            var m=new Picker(library,Current.Macros.Count>4);
            m.Add("New for "+NameOf(source),()=>MacroEdit(0,source),"add");
            foreach(var entry in Current.Macros) {
                int id=entry.Key;
                string name=entry.Value.Name;
                m.Add("Edit "+name,()=>MacroEdit(id,source),"edit");
                m.Add("Delete "+name,()=>{
                    if(MessageBox.Show(this,"Remove "+name+" and all its assignments?","KBHub",MessageBoxButtons.YesNoCancel,
                        MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes) {
                        engine.Cancel(); Current.DeleteMacro(id); UpdateState(); SelectCap(board.Selected);
                    }
                },"delete");
            }
            m.Open();
        }
        Model detected;

        [STAThread]
        static void Main(string[] args) {
            using(var mutex=new Mutex(false,@"Local\KBHub.remapper")) {
                bool hidden=args.Contains("--tray");
                try { if(!mutex.WaitOne(0)) {if(!hidden) SignalExisting();return;} }
                catch(AbandonedMutexException) { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try {
                    var editor=new MainWindow(Devices.Detect());
                    editor.AttachTray(hidden);
                    Application.Run(editor);
                }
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
        Tile Btn(Control host,string title,int x,int y,int w,Action click,string icon=null,bool drop=false) {
            var b=new Tile {Text=title,IconName=icon,Drop=drop,Bounds=new Rectangle(x,y,w,42)};
            b.Click+=(s,e)=>Guard(click);
            host.Controls.Add(b);
            return b;
        }
        void Tip(Control c,string text) { tips.SetToolTip(c,text); c.AccessibleName=text; }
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
        void Profiles() {
            var m=new Picker(profileMenu,profiles.Count>5);
            foreach(var p in profiles) m.Add(p.Name,()=>{if(p!=Current)Use(p);},"profile",p==Current);
            m.Add("New profile",NewProfile,"add");
            m.Add("Rename profile",()=>ProfileName(true),"edit");
            m.Add("Import profile",Import,"import");
            m.Add("Export profile",Export,"export");
            if(profiles.Count>1) m.Add("Delete profile",DeleteProfile,"delete");
            m.Open();
        }
        static string Category(int code) {
            if(code>=173 && code<=179) return "Audio & media";
            if(code>=96 && code<=111 || code==144 || code==269) return "Number pad";
            if(code>=112 && code<=123) return "Function keys";
            if((code>=48 && code<=90) || code>=186 || code==32) return "Typing";
            if((code>=33 && code<=40) || code==Remapper.ScrollUp || code==Remapper.ScrollDown) return "Navigation & scrolling";
            return "Editing & modifiers";
        }
        void Actions(Tile anchor,int source) {
            SelectCap(board.KeysShown.First(k=>k.Code==source));
            var m=new Picker(anchor);
            int target;
            bool assigned=Current.Bindings.TryGetValue(Slot(source),out target);
            m.Add(mask==0 ? "Restore default" : "Use base action",()=>Reset(source),"reset",!assigned);
            m.Add("Choose on keyboard",Choose,"keyboard");
            m.Add("Disable",()=>Bind(0),"off",assigned&&target==0);
            var codes=Layouts.Keys.Keys.Concat(new[]{Remapper.ScrollUp,Remapper.ScrollDown});
            foreach(string category in new[]{"Audio & media","Navigation & scrolling","Typing",
                    "Editing & modifiers","Function keys","Number pad"}) {
                bool sound=category=="Audio & media";
                m.Category(category,sound?"vol":category.StartsWith("Nav")?"scroll":"keyboard");
                if(sound) {
                    m.Add("App volume up",()=>AudioPicker(anchor,source,Audio.Raise),"vol",assigned&&target==Audio.Raise);
                    m.Add("App volume down",()=>AudioPicker(anchor,source,Audio.Lower),"vol",assigned&&target==Audio.Lower);
                }
                foreach(int id in codes.Where(c=>Category(c)==category).OrderBy(c=>category=="Typing"?NameOf(c):c.ToString("D4"))) {
                    int code=id;
                    m.Add(NameOf(id),()=>Bind(code),UI.Icon(code),assigned&&code==target);
                }
            }
            m.Category("Macros","macro");
            m.Add("New macro",()=>MacroEdit(0,source),"add");
            foreach(var pair in Current.Macros) {
                int id=pair.Key;
                m.Add(pair.Value.Name,()=>Bind(id),"macro",assigned&&id==target);
            }
            m.Open();
        }
        internal Func<string[]> ListAudio=Audio.Applications;
        void AudioPicker(Tile anchor,int source=0,int action=0) {
            var m=new Picker(anchor,true,7);
            Action<string> apply=app=>{
                var changes=new Dictionary<int,int>();
                if(source==0) {changes[Slot(175)]=Audio.Raise;changes[Slot(174)]=Audio.Lower;}
                else changes[Slot(source)]=action;
                Current.AssignMany(changes,app);
                UpdateState(); SelectCap(board.Selected);
            };
            if(source==0) m.Add("System volume",()=>Pair(175,174),"vol");
            m.Add("Choose an .exe file…",()=>{
                using(var d=new OpenFileDialog {Title="Select audio app",Filter="Applications|*.exe",CheckFileExists=true})
                    if(d.ShowDialog(this)==DialogResult.OK) apply(Path.GetFileNameWithoutExtension(d.FileName));
            },"add");
            string selected;
            Current.AudioApps.TryGetValue(Slot(source==0?175:source),out selected);
            if(source==0 && Current.AudioApps.Count>0) {
                if(selected!=null) m.Add("Test "+selected+" −2%",()=>Audio.Queue(selected,-1),"vol");
                m.Add("Protect master volume",()=>{
                    if(!protect && MessageBox.Show(this,
                        "Restore small master-volume changes that coincide with app roller turns? A different volume control used at the same instant could also be affected. This lasts until you exit KBHub.",
                        "Master volume",MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK) return;
                    protect=!protect;UpdateState();
                },"layers",protect);
            }
            var saved=Current.AudioApps.Values.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            foreach(string app in saved) m.Add(app,()=>apply(app),"vol",Audio.Matches(app,selected));
            m.Open();
            LoadApps(m,saved,apply);
        }
        async void LoadApps(Picker menu,string[] saved,Action<string> apply) {
            try {
                var names=await System.Threading.Tasks.Task.Run(ListAudio);
                if(menu.IsDisposed || !menu.Visible) return;
                foreach(string app in names.Except(saved,StringComparer.OrdinalIgnoreCase))
                    menu.Add(app,()=>apply(app),"vol");
                menu.Reload();
            } catch(Exception) { /* Manual executable selection remains available. */ }
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key) {
            if(key==Keys.Escape && side.Visible) {
                side.Hide();
                hint.Visible=cancel.Visible=board.Choosing=false;
                board.Selected=null;
                mask=board.Layer=0;
                board.SetBounds(30,90,ClientSize.Width-60,ClientSize.Height-120);
                board.Invalidate();
                return true;
            }
            return base.ProcessCmdKey(ref msg,key);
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
        public MainWindow(Model device,string profileDir=null) {
            if(profileDir!=null) folder=profileDir;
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

            DoubleBuffered=true;
            Controls.Add(side);
            side.SetBounds(22,86,306,ClientSize.Height-108);
            side.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left;
            devices=Btn(this,"",18,18,360,()=>{
                var m=new Picker(devices,false);
                m.Add(Logitech.Rapid.Name,()=>ShowModel(Logitech.Rapid),"keyboard",shown==Logitech.Rapid);
                m.Add(Model.Generic.Name,()=>ShowModel(Model.Generic),"keyboard",shown==Model.Generic);
                m.Open();
            },"keyboard",true);
            devices.Height=48; devices.BackColor=Deep; devices.Font=Face(22,true);
            profileMenu=Btn(this,"",ClientSize.Width-475,21,214,Profiles,"profile",true);
            profileMenu.Anchor=AnchorStyles.Top|AnchorStyles.Right;
            profileMenu.BackColor=Surface;profileMenu.Outline=UI.Edge;
            toggle=Btn(this,"Remapping",ClientSize.Width-250,21,174,()=> {
                SwitchEngine();
            });
            toggle.Anchor=profileMenu.Anchor;
            options=Btn(this,"",ClientSize.Width-64,21,42,Options,"more");
            options.Anchor=toggle.Anchor;
            options.BackColor=Surface;
            Tip(options,"Settings and updates");
            toggle.Switch=true;
            toggle.BackColor=Surface;
            Tip(toggle,"Toggle remapping for all keyboards");
            side.Resize+=(s,e)=>RoundPanel();
            RoundPanel();
            selection=Title(side,"",20,19,212,21,ForeColor,true);
            reset=Btn(side,"",245,14,42,()=> {
                if(Board.Wheel(board.Selected)) Pair(Slot(175),Slot(174)); else Reset(board.Selected.Code);
            },"reset");
            reset.BackColor=Surface;
            Title(side,"Modifiers",20,72,100,14,Muted,true);
            layers=Btn(side,"",128,67,158,()=>{
                var m=new Picker(layers,false);
                foreach(int group in Current.Bindings.Keys.Select(k=>k>>9).Concat(new[]{0,mask}).Distinct().OrderBy(i=>i)) {
                    int value=group;
                    if((value&Combo.Bit(board.Selected.Code))==0)
                        m.Add(Combo.Name(value),()=>SetMask(value),"layers",value==mask);
                }
                m.Open();
            },null,true);
            layers.BackColor=Surface;layers.ForeColor=Accent;
            for(int i=0;i<4;i++) {
                int index=i;
                mods[i]=Btn(side,Combo.Labels[i],21+67*i,111,63,()=>SetMask(mask^(1<<index)));
                Tip(mods[i],"Toggle "+Combo.Labels[i]+" in the editing combination");
            }
            var line=Title(side,"",22,174,262,12,Muted);
            line.BackColor=UI.Edge; line.Height=1;
            detail=Title(side,"",20,187,264,14,Muted);
            up=Btn(side,"",20,221,266,()=>Actions(up,Board.Wheel(board.Selected)?175:board.Selected.Code),null,true);
            second=Title(side,"Turn down",20,275,264,14,Muted);
            down=Btn(side,"",20,308,266,()=>Actions(down,174),null,true);
            up.Height=down.Height=46;
            up.Outline=down.Outline=UI.Edge;
            edit=Btn(side,"Choose on keyboard",20,285,266,Choose,"keyboard");
            audio=Btn(side,"App volume",20,358,266,()=>AudioPicker(audio),"vol",true);
            audio.Outline=UI.Edge;
            tracks=Btn(side,"Skip tracks",20,402,143,()=>Pair(176,177),"next");
            scroll=Btn(side,"Scroll",168,402,118,()=>Pair(Remapper.ScrollUp,Remapper.ScrollDown),"scroll");
            tracks.BackColor=scroll.BackColor=edit.BackColor=Surface;
            tracks.Outline=scroll.Outline=edit.Outline=UI.Edge;
            library=Btn(side,"Macros",20,side.Height-65,266,Manage,"macro",true);
            library.Anchor=AnchorStyles.Left|AnchorStyles.Bottom;
            board.BackColor=Deep;
            board.Pick=SelectCap;
            board.Assign=k=>Guard(()=>{if(board.Selected==null) SelectCap(k); else Bind(k.Code);});
            Controls.Add(board);
            board.SetBounds(361,118,ClientSize.Width-397,ClientSize.Height-217);
            board.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom;
            hint=Title(this,"",364,ClientSize.Height-86,ClientSize.Width-532,14,Accent,true);
            hint.Anchor=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
            cancel=Btn(this,"Cancel",ClientSize.Width-145,ClientSize.Height-90,118,()=>SelectCap(board.Selected),"close");
            cancel.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
            ShowModel(device);
            Directory.CreateDirectory(folder);
            int invalid=0;
            foreach(var file in Directory.GetFiles(folder,"*.json").OrderBy(f=>f)) {
                try { var p=Profile.Read(file); p.FilePath=file; profiles.Add(p); }
                catch(Exception) { invalid++; }
            }
            if(profiles.Count==0) Add(new Profile()); else Use(profiles[0]);
            if(invalid>0) Shown+=(s,e)=>MessageBox.Show(invalid+" unreadable profile(s) skipped in "+folder);
            engine.Failed+=error=>{
                if(failurePending || !IsHandleCreated || Disposing) return;
                failurePending=true;
                BeginInvoke((Action)(()=>{
                    failurePending=false;
                    engine.Dispose(); UpdateState();
                    MessageBox.Show(this,error+". Remapping paused.","KBHub");
                }));
            };
            resultTimer.Tick+=(s,e)=>{resultTimer.Stop();if(!board.Choosing) hint.Hide();};
            Shown+=(s,e)=>Audio.Feedback+=AudioResult;
            FormClosed+=(s,e)=>{Audio.Feedback-=AudioResult;resultTimer.Dispose();engine.Dispose();tips.Dispose();};
        }
        void ShowModel(Model m) {
            shown=m;
            devices.Text=m.Rapid ? "PRO X TKL RAPID" : "Generic full size";
            if(m!=detected) devices.Text+="  (Preview)";
            else if(!m.Rapid) devices.Text="Generic · Unsupported";
            Tip(devices,m!=detected?"Manual layout preview":m.Rapid?"Logitech PRO X TKL RAPID":"Unsupported device. Standard keys only.");
            board.KeysShown=Layouts.Build(m);
            SelectCap(board.KeysShown.First(k=>k.Code==175));
        }
        void Use(Profile p) {
            engine.Dispose();
            Current=p; board.Profile=p;
            mask=board.Layer=0;
            profileMenu.Text=p.Name; Tip(profileMenu,"Profile · "+p.Name);
            UpdateState();
            SelectCap(board.Selected);
        }
        void Choose() {
            if(board.Choosing) { SelectCap(board.Selected); return; }
            board.Choosing=true;
            hint.Visible=cancel.Visible=true;
            hint.ForeColor=Accent;
            hint.Text="Click the destination for "+NameOf(board.Selected.Code)+".";
            edit.Text="Cancel";
        }
        void Destination(Tile button,int source) {
            int id;
            bool assigned=Current.Bindings.TryGetValue(Slot(source),out id);
            bool inherited=!assigned && mask!=0;
            if(!assigned && !Current.Bindings.TryGetValue(source,out id)) id=source;
            button.IconName=UI.Icon(id);
            button.Text=Audio.IsVolume(id)?Current.AudioApps[assigned?Slot(source):source]+(id==Audio.Raise?"  +":"  −"):Target(id);
            button.ForeColor=inherited?Muted:UI.Text;
            Tip(button,NameOf(source)+" · "+(inherited?"Inherited from Base · ":"")+button.Text);
            button.Invalidate();
        }
        void SelectCap(Cap k) {
            if(k==null) return;
            if(!side.Visible && Visible) {
                board.SetBounds(361,118,ClientSize.Width-397,ClientSize.Height-217);
                side.Show();
            }
            board.Selected=k;
            board.Choosing=false;
            board.Invalidate();
            if(Current==null) return;
            bool wheel=Board.Wheel(k);
            mask&=~Combo.Bit(k.Code);
            board.Layer=mask;
            for(int i=0;i<4;i++) {
                mods[i].Enabled=(Combo.Bit(k.Code)&(1<<i))==0;
                mods[i].Selected=(mask&(1<<i))!=0;
                mods[i].ForeColor=mods[i].Selected?Accent:UI.Text;
                mods[i].Outline=mods[i].Selected?Accent:Color.Empty;
                mods[i].Invalidate();
            }
            layers.Text=mask==0 ? "Base" : "Combinations";
            selection.Text=wheel ? "Volume roller" : NameOf(k.Code);
            int source=wheel ? 175:k.Code;
            detail.Text=wheel ? "Turn up" : "Assigned action";
            if(mask!=0 && !Current.Bindings.ContainsKey(Slot(source))) detail.Text+="   ·   Base";
            second.Text=mask!=0 && !Current.Bindings.ContainsKey(Slot(174))?"Turn down   ·   Base":"Turn down";
            Destination(up,source); Destination(down,174);
            second.Visible=down.Visible=tracks.Visible=scroll.Visible=audio.Visible=wheel;
            edit.Visible=!wheel;
            edit.Text="Choose on keyboard";
            Tip(reset,mask!=0 ? "Remove override" : wheel ? "Reset both directions" : "Reset key");
            reset.Enabled=Current.Bindings.ContainsKey(Slot(source)) || (wheel && Current.Bindings.ContainsKey(Slot(174)));
            hint.Visible=cancel.Visible=false;
            int rise=0,fall=0;
            bool pair=wheel && Current.Bindings.TryGetValue(Slot(175),out rise) && Current.Bindings.TryGetValue(Slot(174),out fall);
            audio.Selected=pair && rise==Audio.Raise && fall==Audio.Lower &&
                Audio.Matches(Current.AudioApps[Slot(175)],Current.AudioApps[Slot(174)]);
            audio.Text=audio.Selected?Current.AudioApps[Slot(175)]:"App volume";
            Tip(audio,"Set volume for both directions");
            audio.Invalidate();
            tracks.Selected=pair && rise==176 && fall==177;
            scroll.Selected=pair && rise==Remapper.ScrollUp && fall==Remapper.ScrollDown;
            tracks.Invalidate();scroll.Invalidate();
        }
        void UpdateState() {
            engine.AudioApps=Current.AudioApps; engine.Map=Current.Bindings; engine.Macros=Current.Macros;
            Audio.Protect(protect && engine.Active && Current.AudioApps.Count!=0);
            SyncTray();
            toggle.Selected=engine.Active;
            toggle.Invalidate();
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
                MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            File.Delete(p.FilePath);
            profiles.Remove(p); Use(profiles[0]);
        }
        void NewProfile() { ProfileName(false); }
        void ProfileName(bool rename) {
            using(var f=new Form {Text=rename?"Rename profile":"New profile",ClientSize=new Size(380,146),
                StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
                MaximizeBox=false,MinimizeBox=false,Font=Font,BackColor=Surface}) {
                var name=new TextBox {Left=22,Top=25,Width=336,MaxLength=48,BackColor=Slate,ForeColor=ForeColor,
                    Text=rename?Current.Name:"",BorderStyle=BorderStyle.FixedSingle,AccessibleName="Profile name"};
                f.Controls.Add(name);
                var ok=Btn(f,rename?"Rename":"Create",224,80,138,delegate{});
                ok.DialogResult=DialogResult.OK;ok.BackColor=UI.On;
                var back=Btn(f,"Cancel",18,80,110,delegate{});
                back.DialogResult=DialogResult.Cancel;
                f.AcceptButton=ok;f.CancelButton=back;
                Action valid=()=>ok.Enabled=!String.IsNullOrWhiteSpace(name.Text) &&
                    !profiles.Any(p=>p.Name.Equals(name.Text.Trim(),StringComparison.OrdinalIgnoreCase));
                name.TextChanged+=(s,e)=>valid();valid();
                if(f.ShowDialog(this)!=DialogResult.OK) return;
                if(!rename) Add(new Profile {Name=name.Text.Trim()});
                else {
                    string old=Current.Name;
                    Current.Name=name.Text.Trim();
                    try { Current.Write(Current.FilePath); }
                    catch { Current.Name=old; throw; }
                    profileMenu.Text=Current.Name;Tip(profileMenu,"Profile · "+Current.Name);
                }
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
