using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading;
using System.Collections.Generic;

namespace KBHub {
    sealed partial class MainWindow : ChromeForm, IHost {
        readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KBHub","Profiles");
        readonly List<Profile> profiles=new List<Profile>();
        internal readonly Board board=new Board();
        readonly Remapper engine=new Remapper();
        readonly ToolTip tips=UI.Tips();
        readonly Card side=new Card();
        readonly Panel keysPage=new Page();
        readonly Pill hint=new Pill(),toast=new Pill();
        sealed class Page : Panel {
            public Page() {
                SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
                BackColor=UI.Bg;
            }
        }
        bool failurePending,sideOpen;
        float slide,tall=332;
        readonly object tallKey=new object();
        Note selection,layerNote,detail,second,presets;
        Model shown,detected;
        bool protect;
        internal Tile toggle,devices,profileMenu,up,down,edit,reset,hide,tracks,scroll,audio,layers;
        Profile Current;
        readonly Tile[] mods=new Tile[4];
        int mask;
        int Slot(int source) { return Combo.Slot(source,mask); }
        string Target(int id) { return id<0 ? Current.Macros[id].Name : NameOf(id); }

        [STAThread]
        static void Main(string[] args) {
            using(var mutex=new Mutex(false,@"Local\KBHub.remapper")) {
                bool hidden=args.Contains("--tray");
                try { if(!mutex.WaitOne(0)) {if(!hidden) SignalExisting();return;} }
                catch(AbandonedMutexException) { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try {
                    Spotify.Load();
                    var editor=new MainWindow(Devices.Detect());
                    editor.AttachTray(hidden);
                    Application.Run(editor);
                }
                catch(Exception ex) {
                    MessageBox.Show(ex.ToString(),"KBHub could not start",MessageBoxButtons.OK,MessageBoxIcon.Error);
                }
                finally { mutex.ReleaseMutex(); }
            }
        }

        Note Words(Control host,string text,float x,float y,float w,float size,Color color,bool heavy=false,float h=24) {
            var l=new Note {Text=text,TextSize=size,Heavy=heavy,ForeColor=color,Bounds=UI.Px(x,y,w,h)};
            host.Controls.Add(l);
            return l;
        }
        Tile Btn(Control host,string title,float x,float y,float w,Action click,string icon=null,bool drop=false,float h=42) {
            var b=new Tile {Text=title,IconName=icon,Drop=drop,Bounds=UI.Px(x,y,w,h)};
            b.Click+=(s,e)=>Guard(click);
            host.Controls.Add(b);
            return b;
        }
        void Tip(Control c,string text) { tips.SetToolTip(c,text); c.AccessibleName=text; }
        void Guard(Action run) {
            try { run(); } catch(Exception ex) { Fail(ex.Message); }
        }
        public void Fail(string message) { toast.Say(message,"warn",UI.Red,5200); }
        void Tell(string message,string icon="tick") { toast.Say(message,icon,UI.Green,2600); }

        void SetMask(int value) {
            mask=value;
            board.Layer=value;
            SelectCap(board.Selected);
        }
        // key 0 keeps a new macro unassigned.
        void MacroEdit(int id,int key) {
            bool resume=engine.Active;
            if(resume) engine.Dispose();
            try {
                string source=key==0?null:(mask==0?"":Combo.Name(mask)+" + ")+NameOf(key);
                using(var dialog=new MacroDialog(id==0 ? null : Current.Macros[id],source,
                    name=>!Current.Macros.Any(p=>p.Key!=id && p.Value.Name.Equals(name,StringComparison.OrdinalIgnoreCase)))) {
                    if(dialog.Ask(this)==DialogResult.OK) {
                        if(id==0) Current.SaveMacro(id,dialog.Result,key==0?0:Slot(key));
                        else {
                            var previous=Current.Macros[id];
                            Current.Macros[id]=dialog.Result;
                            try { Current.Write(Current.FilePath); }
                            catch { Current.Macros[id]=previous; throw; }
                        }
                    }
                }
            } finally {
                if(resume) engine.Start();
                UpdateState(); SelectCap(board.Selected);
            }
        }
        void RemoveMacro(int id) {
            string name=Current.Macros[id].Name;
            int uses=Current.Bindings.Count(p=>p.Value==id);
            if(!Sheet.Confirm(this,"Delete "+name+"?",uses==0?"This macro is not assigned to any key."
                :"It is assigned to "+uses+(uses==1?" key, which returns":" keys, which return")+" to the default action.","Delete macro",true)) return;
            engine.Cancel(); Current.DeleteMacro(id); UpdateState(); SelectCap(board.Selected);
        }
        void Profiles() {
            var m=new Picker(profileMenu,profiles.Count>5);
            foreach(var p in profiles) m.Add(p.Name,()=>{if(p!=Current)Use(p);},"profile",p==Current);
            m.Rule();
            m.Add("New profile",()=>ProfileName(false),"add");
            m.Add("Rename",()=>ProfileName(true),"edit");
            m.Add("Import",Import,"import");
            m.Add("Export",Export,"export");
            if(profiles.Count>1) m.Add("Delete",DeleteProfile,"delete");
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
        static string AppName(string app) { return app==Spotify.Target?Spotify.Label:app; }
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
            m.Add("Browse for an app",()=>{
                using(var d=new OpenFileDialog {Title="Choose the app to control",Filter="Applications|*.exe",CheckFileExists=true})
                    if(d.ShowDialog(this)==DialogResult.OK) apply(Path.GetFileNameWithoutExtension(d.FileName));
            },"folder");
            string selected;
            Current.AudioApps.TryGetValue(Slot(source==0?175:source),out selected);
            // Spotify by account reaches players without their own audio session, such as a browser tab.
            if(Spotify.Connected) m.Add("Spotify account",()=>apply(Spotify.Target),"note",selected==Spotify.Target);
            else m.Add("Spotify account  ·  Set up",()=>Navigate(2),"note");
            if(source==0 && selected!=null) m.Add("Test one step down on "+AppName(selected),()=>Audio.Queue(selected,-1),"play");
            m.Rule();
            var saved=Current.AudioApps.Values.Where(a=>a!=Spotify.Target).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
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
        internal readonly Overlay overlay=new Overlay();
        bool overlayOn=true;
        // Volume changes show on screen wherever the user is. With the overlay off, only the open editor reports them.
        internal void ShowVolume(string app,string level) {
            if(overlayOn) overlay.Say(app,level);
            else if(Visible && WindowState!=FormWindowState.Minimized) toast.Say(app+"  ·  "+level,"vol",UI.Blue,2000);
        }
        void AudioResult(string app,string level) {
            if(!IsHandleCreated || IsDisposed || Disposing) return;
            try { BeginInvoke((Action)(()=>ShowVolume(app,level))); }
            catch(InvalidOperationException) { /* Closed while a volume request completed. */ }
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key) {
            if(key==Keys.Escape && page==0 && sideOpen) {
                if(board.Choosing) SelectCap(board.Selected); else CloseSide();
                return true;
            }
            if(key==(Keys.Control|Keys.D1)) { Navigate(0);return true; }
            if(key==(Keys.Control|Keys.D2)) { Navigate(1);return true; }
            if(key==(Keys.Control|Keys.D3)) { Navigate(2);return true; }
            if(key==(Keys.Control|Keys.Oemcomma)) { Navigate(3);return true; }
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
            StartPosition=FormStartPosition.CenterScreen;
            var area=Screen.PrimaryScreen.WorkingArea;
            MinimumSize=new Size(Math.Min(UI.Px(1040),area.Width),Math.Min(UI.Px(664),area.Height));
            Size=new Size(Math.Min(UI.Px(1300),area.Width-UI.Px(40)),Math.Min(UI.Px(780),area.Height-UI.Px(40)));
            KeyPreview=true;

            devices=Btn(this,"",62,8,300,()=>{
                var m=new Picker(devices,false);
                foreach(var model in new[]{Logitech.Rapid,Model.Generic}) {
                    var choice=model;
                    m.Add(model.Name+(model==detected?"  ·  Connected":""),()=>ShowModel(choice),"keyboard",shown==model);
                }
                m.Open();
            },"keyboard",true,36);
            devices.Ghost=true; devices.TextSize=15;
            profileMenu=Btn(this,"",0,8,210,Profiles,"profile",true,36);
            profileMenu.BackColor=UI.Panel;profileMenu.Outline=UI.Edge;
            toggle=Btn(this,"Remapping",0,8,178,SwitchEngine,"power",false,36);
            toggle.Switch=true;toggle.BackColor=UI.Panel;toggle.Outline=UI.Edge;
            Tip(toggle,"Turn remapping on or off for every keyboard");

            rail.Pick=Navigate;
            Controls.Add(rail);
            BuildKeys();
            BuildMacros();
            BuildLinks();
            BuildSettings();
            foreach(var p in new Control[]{keysPage,macrosPage,linksPage,settingsPage}) { p.Visible=p==keysPage;Controls.Add(p); }
            Controls.Add(fader);
            toast.Zone=()=>new Rectangle(rail.Right,Bar,ClientSize.Width-rail.Right,UI.Px(58));
            Controls.Add(toast);

            ShowModel(device);
            Directory.CreateDirectory(folder);
            int invalid=0;
            foreach(var file in Directory.GetFiles(folder,"*.json").OrderBy(f=>f)) {
                try { var p=Profile.Read(file); p.FilePath=file; profiles.Add(p); }
                catch(Exception) { invalid++; }
            }
            if(profiles.Count==0) Add(new Profile()); else Use(profiles[0]);
            if(invalid>0) Shown+=(s,e)=>Fail(invalid+(invalid==1?" profile file is":" profile files are")+" unreadable and "+(invalid==1?"was":"were")+" skipped.");
            engine.Failed+=error=>{
                if(failurePending || !IsHandleCreated || Disposing) return;
                failurePending=true;
                BeginInvoke((Action)(()=>{
                    failurePending=false;
                    engine.Dispose(); UpdateState();
                    Fail(error+". Remapping is paused.");
                }));
            };
            Shown+=(s,e)=>{Audio.Feedback+=AudioResult;Idle();};
            FormClosed+=(s,e)=>{Audio.Feedback-=AudioResult;engine.Dispose();tips.Dispose();overlay.Dispose();};
            try {
                using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(SettingsKey))
                    overlayOn=key==null || !Object.Equals(key.GetValue("Overlay"),0);
            } catch(Exception) { /* Keep the default. */ }
            Arrange();
        }
        void BuildKeys() {
            board.BackColor=UI.Bg;
            board.Pick=SelectCap;
            board.Assign=k=>Guard(()=>{if(board.Selected==null) SelectCap(k); else Bind(k.Code);});
            keysPage.Controls.Add(board);
            side.Visible=false;
            keysPage.Controls.Add(side);
            hint.Zone=()=>new Rectangle(board.Left,0,board.Width,keysPage.Height-UI.Px(6));
            keysPage.Controls.Add(hint);

            selection=Words(side,"",20,15,204,19,UI.Text,true,28);
            layerNote=Words(side,"",20,43,280,12.5f,UI.Sub,false,20);
            reset=Btn(side,"",232,13,32,()=> {
                if(Board.Wheel(board.Selected)) Pair(Slot(175),Slot(174)); else Reset(board.Selected.Code);
            },"reset",false,32);
            hide=Btn(side,"",268,13,32,CloseSide,"close",false,32);
            reset.Ghost=hide.Ghost=true;
            Tip(hide,"Close panel (Esc)");
            Words(side,"MODIFIERS",20,84,120,11,UI.Faint,true);
            layers=Btn(side,"Layers",184,80,116,()=>{
                var m=new Picker(layers,false);
                foreach(int group in Current.Bindings.Keys.Select(k=>k>>9).Concat(new[]{0,mask}).Distinct().OrderBy(i=>i)) {
                    int value=group;
                    if((value&Combo.Bit(board.Selected.Code))==0)
                        m.Add(Combo.Name(value),()=>SetMask(value),"layers",value==mask);
                }
                m.Open();
            },"layers",true,32);
            layers.Ghost=true;layers.TextSize=13;layers.ForeColor=UI.Sub;
            Tip(layers,"Jump to a combination that has assignments");
            for(int i=0;i<4;i++) {
                int index=i;
                mods[i]=Btn(side,Combo.Labels[i],20+71*i,120,67,()=>SetMask(mask^(1<<index)),null,false,36);
                mods[i].TextSize=13.5f;
                Tip(mods[i],"Edit what this key does while "+Combo.Labels[i]+" is held");
            }
            detail=Words(side,"",20,190,280,11,UI.Faint,true);
            up=Btn(side,"",20,216,280,()=>Actions(up,Board.Wheel(board.Selected)?175:board.Selected.Code),null,true,44);
            second=Words(side,"TURN DOWN",20,272,280,11,UI.Faint,true);
            second.IconName="reset";
            down=Btn(side,"",20,298,280,()=>Actions(down,174),null,true,44);
            up.Outline=down.Outline=UI.Edge;
            edit=Btn(side,"Choose on keyboard",20,270,280,Choose,"keyboard",false,42);
            presets=Words(side,"PRESETS",20,372,280,11,UI.Faint,true);
            audio=Btn(side,"App volume",20,398,280,()=>AudioPicker(audio),"vol",true);
            tracks=Btn(side,"Skip tracks",20,446,138,()=>Pair(176,177),"next");
            scroll=Btn(side,"Scroll",162,446,138,()=>Pair(Remapper.ScrollUp,Remapper.ScrollDown),"scroll");
            foreach(var b in new[]{edit,audio,tracks,scroll}) { b.BackColor=UI.Panel;b.Outline=UI.Edge; }
            Tip(audio,"Make the roller control one app's volume");
            Tip(tracks,"Turn to skip tracks");
            Tip(scroll,"Turn to scroll");
        }
        // Positions the shell. Called on resize and on every frame of the panel slide.
        void Arrange() {
            int w=ClientSize.Width,h=ClientSize.Height;
            if(w<UI.Px(200) || h<UI.Px(200) || rail==null || settingsPage==null) return;
            int right=w-ButtonsWidth-UI.Px(14);
            toggle.Left=right-toggle.Width;
            profileMenu.Left=toggle.Left-UI.Px(8)-profileMenu.Width;
            devices.Width=Math.Min(profileMenu.Left-devices.Left-UI.Px(24),UI.Px(UI.Measure(devices.Text,UI.Font(15,true))+82));
            rail.SetBounds(0,Bar,UI.Px(60),h-Bar);
            var area=new Rectangle(rail.Right,Bar,w-rail.Right,h-Bar);
            foreach(var p in new Control[]{keysPage,macrosPage,linksPage,settingsPage,fader}) p.Bounds=area;
            ArrangeKeys();
            ArrangeMacros();
            ArrangeLinks();
            settingsPage.Invalidate();
            toast.Place();
        }
        void ArrangeKeys() {
            int w=keysPage.Width,h=keysPage.Height,pad=UI.Px(12),panel=UI.Px(320);
            int taken=(int)((panel+pad)*slide);
            side.SetBounds(w-taken,0,panel,Math.Min(h-pad,UI.Px(tall)));
            board.SetBounds(UI.Px(8),0,w-UI.Px(16)-taken,h-UI.Px(64));
            hint.Place();
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Arrange(); }
        protected override void Decorate(Graphics g,float w,float h) { UI.Glyph(g,"mark",20,16,UI.Blue); }
        void OpenSide() {
            if(sideOpen) return;
            sideOpen=true;
            side.Visible=true;
            float from=slide;
            Anim.Start(side,230,t=>{slide=from+(1-from)*t;ArrangeKeys();});
        }
        void CloseSide() {
            if(!sideOpen) return;
            sideOpen=false;
            if(side.ContainsFocus) ActiveControl=null;
            board.Choosing=false;
            board.Selected=null;
            mask=board.Layer=0;
            float from=slide;
            Anim.Start(side,190,t=>{slide=from*(1-t);ArrangeKeys();},()=>{if(!sideOpen) side.Visible=false;});
            Idle();
        }
        void Idle() {
            if(!sideOpen) hint.Say("Select a key to customize it","keyboard",UI.Sub);
        }
        void ShowModel(Model m) {
            shown=m;
            devices.Text=m.Short+(m!=detected?"  ·  Preview":"");
            Tip(devices,m!=detected?"Layout preview. The connected keyboard is "+detected.Name+".":
                m.Rapid?m.Name:"No supported model was detected. Standard keys can still be remapped.");
            board.KeysShown=Layouts.Build(m);
            CloseSide();
            board.Selected=null;
            board.Invalidate();
            Arrange();
        }
        void Use(Profile p) {
            engine.Dispose();
            Current=p; board.Profile=p;
            mask=board.Layer=0;
            profileMenu.Text=p.Name; Tip(profileMenu,"Profile");
            UpdateState();
            SelectCap(board.Selected);
            board.Invalidate();
        }
        void Choose() {
            if(board.Choosing) { SelectCap(board.Selected); return; }
            board.Choosing=true;
            hint.Say("Click the key that "+NameOf(board.Selected.Code)+" should send","keyboard",UI.Blue,0,()=>SelectCap(board.Selected));
            edit.Text="Cancel";edit.IconName="close";
        }
        void Destination(Tile button,int source) {
            int id;
            bool assigned=Current.Bindings.TryGetValue(Slot(source),out id);
            bool inherited=!assigned && mask!=0;
            if(!assigned && !Current.Bindings.TryGetValue(source,out id)) id=source;
            button.IconName=UI.Icon(id);
            button.Text=Audio.IsVolume(id)?AppName(Current.AudioApps[assigned?Slot(source):source])+(id==Audio.Raise?"  +":"  −"):Target(id);
            button.ForeColor=inherited?UI.Sub:UI.Text;
            Tip(button,NameOf(source)+" · "+(inherited?"Inherited from Base · ":"")+button.Text);
            button.Invalidate();
        }
        void SelectCap(Cap k) {
            if(k==null) return;
            board.Selected=k;
            board.Choosing=false;
            board.Invalidate();
            if(Current==null) return;
            OpenSide();
            hint.Dismiss();
            bool wheel=Board.Wheel(k);
            mask&=~Combo.Bit(k.Code);
            board.Layer=mask;
            for(int i=0;i<4;i++) {
                mods[i].Enabled=(Combo.Bit(k.Code)&(1<<i))==0;
                mods[i].Selected=(mask&(1<<i))!=0;
            }
            selection.Text=wheel ? "Volume roller" : NameOf(k.Code);
            layerNote.Text=mask==0 ? "Base layer" : "While holding "+Combo.Name(mask);
            layerNote.ForeColor=mask==0?UI.Sub:UI.Blue;
            int source=wheel ? 175:k.Code;
            bool own=mask==0 || Current.Bindings.ContainsKey(Slot(source));
            detail.Text=(wheel ? "TURN UP" : "ACTION")+(own?"":"  ·  FROM BASE");
            detail.IconName=wheel?"cw":null;
            second.Text=mask!=0 && !Current.Bindings.ContainsKey(Slot(174))?"TURN DOWN  ·  FROM BASE":"TURN DOWN";
            Destination(up,source); Destination(down,174);
            second.Visible=down.Visible=presets.Visible=tracks.Visible=scroll.Visible=audio.Visible=wheel;
            edit.Visible=!wheel;
            edit.Text="Choose on keyboard";edit.IconName="keyboard";
            float fit=wheel?510:332,before=tall;
            if(fit!=tall && !Anim.Running(tallKey)) Anim.Start(tallKey,180,t=>{tall=before+(fit-before)*t;ArrangeKeys();});
            side.Rules.Clear();
            side.Rules.Add(174);
            if(wheel) side.Rules.Add(358);
            side.Invalidate();
            Tip(reset,mask!=0 ? "Remove this override" : wheel ? "Reset both directions" : "Reset key");
            reset.Enabled=Current.Bindings.ContainsKey(Slot(source)) || (wheel && Current.Bindings.ContainsKey(Slot(174)));
            int rise=0,fall=0;
            bool pair=wheel && Current.Bindings.TryGetValue(Slot(175),out rise) && Current.Bindings.TryGetValue(Slot(174),out fall);
            audio.Selected=pair && rise==Audio.Raise && fall==Audio.Lower &&
                Audio.Matches(Current.AudioApps[Slot(175)],Current.AudioApps[Slot(174)]);
            audio.Text=audio.Selected?AppName(Current.AudioApps[Slot(175)]):"App volume";
            tracks.Selected=pair && rise==176 && fall==177;
            scroll.Selected=pair && rise==Remapper.ScrollUp && fall==Remapper.ScrollDown;
        }
        void UpdateState() {
            engine.AudioApps=Current.AudioApps; engine.Map=Current.Bindings; engine.Macros=Current.Macros;
            Audio.Protect(protect && engine.Active && Current.AudioApps.Count!=0);
            SyncTray();
            toggle.Selected=engine.Active;
            RefreshMacros();
            RefreshSettings();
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
            if(!Sheet.Confirm(this,"Delete "+p.Name+"?","The profile and its assignments are removed from this computer. Export it first to keep a copy.",
                "Delete profile",true)) return;
            File.Delete(p.FilePath);
            profiles.Remove(p); Use(profiles[0]);
        }
        void ProfileName(bool rename) {
            string name=Sheet.Prompt(this,rename?"Rename profile":"New profile","Profile name",rename?Current.Name:"",
                rename?"Rename":"Create",48,text=>text!="" && !profiles.Any(p=>p!=(rename?Current:null) &&
                    p.Name.Equals(text,StringComparison.OrdinalIgnoreCase)));
            if(name==null || rename && name==Current.Name) return;
            if(!rename) { Add(new Profile {Name=name});return; }
            string old=Current.Name;
            Current.Name=name;
            try { Current.Write(Current.FilePath); }
            catch { Current.Name=old; throw; }
            profileMenu.Text=Current.Name;
            SyncTray();
        }
        void Import() {
            using(var d=new OpenFileDialog {Title="Import a profile",Filter="KBHub profile|*.json"})
                if(d.ShowDialog(this)==DialogResult.OK) {
                    Add(Profile.Read(d.FileName));
                    Tell("Imported as "+Current.Name+". Review it before turning remapping on.");
                }
        }
        void Export() {
            using(var d=new SaveFileDialog {Title="Export "+Current.Name,Filter="KBHub profile|*.json",
                FileName=String.Concat(Current.Name.Split(Path.GetInvalidFileNameChars()))+".json"})
                if(d.ShowDialog(this)==DialogResult.OK) {
                    if(String.Equals(Path.GetDirectoryName(d.FileName),folder,StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Choose a location outside the live profiles folder.");
                    Current.Write(d.FileName);
                    Tell("Exported "+Current.Name+".");
                }
        }
    }
}
