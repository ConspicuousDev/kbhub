using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

namespace KBHub {
    sealed class MacroDialog : Sheet {
        public Macro Result;
        readonly Field name,wait,repeat;
        readonly Note error,type,about,every,unit;
        readonly Rows timeline;
        readonly List<Step> steps=new List<Step>();
        readonly Tile[] mods=new Tile[4],modes=new Tile[3],kinds=new Tile[3];
        readonly Tile key,add,delay,remove,earlier,later,save,record,timing;
        readonly ToolTip tips=UI.Tips();
        readonly Func<string,bool> unique;
        bool refreshing;
        int mode;
        static readonly string[] modeNames={"Once","While held","Toggle"};
        static readonly string[] modeHelp={
            "Runs once each time the key is pressed.",
            "Repeats while the key is held, then finishes the run in progress.",
            "Repeats until the key is pressed again. Esc also stops it."};

        // Recording
        readonly Recorder recorder=new Recorder();
        readonly Stopwatch clock=new Stopwatch();
        List<Step> before,after;
        KeyWatch watch;
        public bool Recording { get; private set; }

        Tile Tool(string title,float x,float y,float w,Action click,string icon=null,string tip=null,float h=40) {
            var b=new Tile {Text=title,IconName=icon,Bounds=UI.Px(x,y,w,h)};
            if(tip!=null) {tips.SetToolTip(b,tip); b.AccessibleName=tip;}
            b.Click+=(s,e)=>click();
            Controls.Add(b);
            return b;
        }
        Note Caption(string text,float x,float y,float width,float size=11,bool heavy=true) {
            var l=new Note {Text=text,Bounds=UI.Px(x,y,width,22),ForeColor=heavy?UI.Faint:UI.Sub,TextSize=size,Heavy=heavy};
            Controls.Add(l);return l;
        }
        Step Selected { get {return timeline.Selected<0 ? null : steps[timeline.Selected];} }
        void Fill(int index) {
            refreshing=true;
            timeline.Reload(steps.Count);
            timeline.Selected=index;
            refreshing=false;
            RefreshEditor();
        }
        static string Description(Step s) {
            if(s.Wait>0) return s.Wait+" ms";
            if(s.Dir!=0) return (s.Dir==1?"Hold ":"Release ")+Layouts.Name(s.Key);
            return (s.Mask==0?"":Combo.Name(s.Mask)+" + ")+Layouts.Name(s.Key);
        }
        void RefreshEditor() {
            if(refreshing) return;
            refreshing=true;
            var step=Selected;
            bool idle=!Recording;
            bool pause=step!=null&&step.Wait>0,keyed=step!=null&&!pause;
            key.Visible=keyed;
            if(keyed) { key.Text=Layouts.Name(step.Key);key.IconName=UI.Icon(step.Key); }
            for(int i=0;i<3;i++) {
                kinds[i].Visible=keyed;
                kinds[i].Selected=keyed&&step.Dir==i;
                kinds[i].Enabled=idle;
            }
            for(int i=0;i<4;i++) {
                mods[i].Visible=keyed&&step.Dir==0;
                mods[i].Selected=keyed&&(step.Mask&(1<<i))!=0;
                mods[i].Enabled=idle;
            }
            key.Top=UI.Px(keyed&&step.Dir!=0?428:472);
            key.Enabled=idle;
            wait.Visible=pause;
            wait.Text=pause?step.Wait.ToString():"";
            wait.Enabled=idle;
            type.Visible=step!=null;
            type.Text=pause?"WAIT IN MILLISECONDS":"SELECTED STEP";
            for(int i=0;i<3;i++) { modes[i].Selected=mode==i;modes[i].Enabled=idle; }
            every.Visible=repeat.Visible=unit.Visible=mode!=Macro.Once;
            about.Text=modeHelp[mode];
            earlier.Enabled=idle&&timeline.Selected>0;
            later.Enabled=idle&&step!=null&&timeline.Selected<steps.Count-1;
            remove.Enabled=idle&&step!=null;
            add.Enabled=delay.Enabled=idle&&steps.Count<100;
            timing.Enabled=idle;
            record.Text=Recording?"Stop":"Record";
            record.IconName=Recording?"stop":"record";
            record.Enabled=Recording||steps.Count<100;
            refreshing=false;
            ValidateEditor();
        }
        void ValidateEditor() {
            if(refreshing) return;
            string issue="";
            int ms;
            if(Recording) {
                error.ForeColor=UI.Blue;
                error.Text="Recording. Press the keys, then click Stop.";
                save.Enabled=false;
                return;
            }
            error.ForeColor=UI.Red;
            if(Selected!=null && Selected.Wait!=0 &&
               (!int.TryParse(wait.Text,out ms)||ms<1||ms>10000)) issue="Use 1 to 10,000 milliseconds.";
            else if(mode!=Macro.Once && (!int.TryParse(repeat.Text,out ms)||ms<20||ms>10000)) issue="Repeat every 20 to 10,000 milliseconds.";
            else if(steps.Sum(s=>s.Wait)>30000) issue="Keep the total wait under 30 seconds.";
            else if(!steps.Any(s=>s.Key>0)) issue=steps.Count==0?"":"Add at least one key.";
            else if(String.IsNullOrWhiteSpace(name.Text)) issue="Give the macro a name.";
            else if(unique!=null && !unique(name.Text.Trim())) issue="Another macro already uses this name.";
            error.Text=issue;
            save.Enabled=issue=="" && steps.Any(s=>s.Key>0);
        }
        void Insert(Step step) {
            if(steps.Count>=100) return;
            int i=timeline.Selected+1;
            steps.Insert(i,step);Fill(i);
            if(step.Wait>0) {wait.Box.Focus();wait.Box.SelectAll();}
        }
        void ChangeKey(bool insert) {
            var menu=new Picker(insert?add:key);
            bool any=!insert && Selected!=null && Selected.Dir!=0;
            foreach(var cap in Layouts.Keys.Values.Where(c=>any || Combo.Bit(c.Code)==0).OrderBy(c=>c.Label)) {
                int code=cap.Code;
                menu.Add(cap.Label,()=>{
                    if(insert) Insert(new Step {Key=code});
                    else {Selected.Key=code;Fill(timeline.Selected);}
                },UI.Icon(code),!insert && Selected!=null && Selected.Key==code);
            }
            menu.Open();
        }
        void SetKind(int dir) {
            var step=Selected;
            if(step==null || step.Wait>0) return;
            // A plain tap cannot target a modifier on its own.
            if(dir==0 && Combo.Bit(step.Key)!=0) { Fail("Modifiers can only be held or released. Add them to a key instead.");return; }
            step.Dir=dir;
            if(dir!=0) step.Mask=0;
            Fill(timeline.Selected);
        }
        void MoveStep(int n) {
            int index=timeline.Selected;
            var step=Selected;
            steps.RemoveAt(index);steps.Insert(index+n,step);Fill(index+n);
        }
        void Remove() {
            int i=timeline.Selected;
            if(i<0 || Recording) return;
            steps.RemoveAt(i);Fill(Math.Min(i,steps.Count-1));
        }
        void Save() {
            if(Recording) return;
            try {
                int every=0;
                if(mode!=Macro.Once) int.TryParse(repeat.Text,out every);
                Result=new Macro {Name=name.Text.Trim(),Script=Macro.Write(steps),Mode=mode,Repeat=every};
                Result.Compile();
                DialogResult=DialogResult.OK;
            } catch(FormatException ex) {error.ForeColor=UI.Red;error.Text=ex.Message;}
        }

        // New steps go after the selected one. hook is false when a test feeds the events itself.
        internal void StartRecording(bool hook=true) {
            if(Recording) return;
            int at=timeline.Selected+1;
            before=steps.Take(at).ToList();
            after=steps.Skip(at).ToList();
            if(hook) watch=new KeyWatch((code,up)=>Captured(code,up,clock.ElapsedMilliseconds));
            clock.Restart();
            Recording=true;
            RefreshEditor();
        }
        internal void Captured(int code,bool up,long ms) {
            if(!Recording || !recorder.Feed(code,up,ms)) return;
            var fresh=recorder.Build(timing.Selected);
            int room=100-before.Count-after.Count;
            bool full=fresh.Count>=room;
            if(full) fresh=fresh.Take(room).ToList();
            steps.Clear();
            steps.AddRange(before);steps.AddRange(fresh);steps.AddRange(after);
            Fill(before.Count+fresh.Count-1);
            if(full) StopRecording();
        }
        internal void StopRecording() {
            if(!Recording) return;
            Recording=false;
            clock.Stop();
            if(watch!=null) { watch.Dispose();watch=null; }
            RefreshEditor();
        }
        void DrawStep(Graphics g,int i,RectangleF row,bool selected,bool hot) {
            var step=steps[i];
            if(selected) UI.Round(g,2,row.Y+2,row.Width-4,row.Height-4,8,UI.On,Color.Empty);
            else if(hot) UI.Round(g,2,row.Y+2,row.Width-4,row.Height-4,8,UI.Lift(UI.Bg,10),Color.Empty);
            UI.Write(g,(i+1).ToString(),UI.Font(12,true),selected?UI.Sub:UI.Faint,new RectangleF(6,row.Y,28,row.Height),1);
            string icon=step.Wait>0?"clock":step.Dir==1?"downa":step.Dir==2?"upa":UI.Icon(step.Key);
            UI.Glyph(g,icon,40,row.Y+(row.Height-20)/2,step.Wait>0?UI.Sub:step.Dir==2?UI.Green:UI.Blue);
            UI.Write(g,Description(step),UI.Font(14,step.Wait==0),step.Wait>0?UI.Sub:UI.Text,new RectangleF(70,row.Y,row.Width-78,row.Height));
        }
        // source is the key a new macro will be assigned to, or null to leave it unassigned.
        public MacroDialog(Macro existing,string source,Func<string,bool> uniqueName=null)
            : base(existing==null?"New macro":"Edit macro",700,650) {
            unique=uniqueName;
            Caption(existing!=null?"Changes apply to every key that uses this macro.":
                source==null?"Assign it to a key afterwards from the Keys page.":"Will be assigned to "+source+".",24,48,560,13,false);
            name=new Field(16,true) {Bounds=UI.Px(24,82,652,42),AccessibleName="Macro name"};
            name.Box.MaxLength=36;name.Box.AccessibleName="Macro name";
            name.Text=existing==null?"New macro":existing.Name;
            Controls.Add(name);

            Caption("TRIGGER",24,138,200);
            string[] icons={"once","cw","power"};
            for(int i=0;i<3;i++) {
                int choice=i;
                modes[i]=Tool(modeNames[i],24+136*i,162,132,()=>{mode=choice;RefreshEditor();},icons[i],null,38);
                modes[i].TextSize=13.5f;
            }
            every=Caption("REPEAT EVERY",452,138,224);
            repeat=new Field(15) {Bounds=UI.Px(452,162,180,38),AccessibleName="Repeat delay in milliseconds"};
            repeat.Box.MaxLength=5;repeat.Box.AccessibleName="Repeat delay in milliseconds";
            Controls.Add(repeat);
            unit=Caption("ms",640,170,36,13,false);
            about=Caption("",24,206,652,12.5f,false);

            Caption("STEPS",24,238,200);
            var frame=new Card {BackColor=UI.Bg,Radius=10,Bounds=UI.Px(24,262,340,304)};
            timeline=new Rows {RowHeight=42,Bounds=UI.Px(6,6,328,292),Draw=DrawStep,AccessibleName="Macro steps"};
            timeline.Empty=(g,w,h)=>{
                UI.Glyph(g,"record",w/2-10,h/2-36,UI.Faint);
                UI.Write(g,"Record your keys, or add them one by one",UI.Font(13.5f),UI.Faint,new RectangleF(0,h/2-8,w,22),1);
            };
            timeline.SelectedChanged+=RefreshEditor;
            timeline.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Delete) Remove();};
            frame.Controls.Add(timeline);
            Controls.Add(frame);

            record=Tool("Record",384,262,144,()=>{
                if(Recording) StopRecording();
                else try { StartRecording(); } catch(Exception ex) { Fail("Recording could not start. "+ex.Message); }
            },"record",null);
            record.Danger=true;record.Outline=UI.Mix(UI.Field,UI.Red,.45f);
            timing=Tool("Timing",532,262,144,()=>{timing.Selected=!timing.Selected;},null,
                "Keep how long each key is held and the pauses between keys");
            timing.Switch=true;timing.Selected=true;
            add=Tool("Key",384,310,144,()=>ChangeKey(true),"add");
            delay=Tool("Wait",532,310,144,()=>Insert(new Step{Wait=100}),"clock");
            type=Caption("SELECTED STEP",384,362,292);
            string[] kindNames={"Tap","Hold","Release"},kindTips={"Press and release","Press and keep down until a Release step","Release a key that a Hold step pressed"};
            for(int i=0;i<3;i++) {
                int dir=i;
                kinds[i]=Tool(kindNames[i],384+98.5f*i,386,95,()=>SetKind(dir),null,kindTips[i],34);
                kinds[i].TextSize=13;
            }
            for(int i=0;i<4;i++) {
                int bit=1<<i;
                mods[i]=Tool(Combo.Labels[i],384+74*i,428,70,()=>{Selected.Mask^=bit;Fill(timeline.Selected);},null,null,36);
                mods[i].TextSize=13.5f;
            }
            key=Tool("",384,472,292,()=>ChangeKey(false),"keyboard",null,42);
            key.Drop=true;key.Outline=UI.Edge;
            wait=new Field(16) {Bounds=UI.Px(384,386,292,42),AccessibleName="Wait in milliseconds"};
            wait.Box.MaxLength=5;wait.Box.AccessibleName="Wait in milliseconds";
            Controls.Add(wait);
            KeyPressEventHandler digits=(s,e)=>{if(!Char.IsControl(e.KeyChar) && !Char.IsDigit(e.KeyChar)) e.Handled=true;};
            wait.Box.KeyPress+=digits;repeat.Box.KeyPress+=digits;
            wait.Box.TextChanged+=(s,e)=>{
                if(refreshing || Selected==null || Selected.Wait==0) return;
                int ms;
                if(int.TryParse(wait.Text,out ms)&&ms>0&&ms<=10000) {
                    Selected.Wait=ms;
                    timeline.Invalidate();
                }
                ValidateEditor();
            };
            repeat.Box.TextChanged+=(s,e)=>ValidateEditor();
            earlier=Tool("",384,528,44,()=>MoveStep(-1),"up","Move earlier",38);
            later=Tool("",432,528,44,()=>MoveStep(1),"down","Move later",38);
            remove=Tool("",632,528,44,Remove,"delete","Delete step",38);
            error=new Note {Bounds=UI.Px(146,588,318,40),ForeColor=UI.Red,TextSize=13,Wrap=true};
            Controls.Add(error);
            var cancel=Tool("Cancel",24,588,110,Close);
            cancel.DialogResult=DialogResult.Cancel;
            CancelButton=cancel;
            save=Tool(existing!=null?"Save changes":source==null?"Save macro":"Save and assign",476,588,200,Save,"tick");
            save.Primary=true;
            name.Box.TextChanged+=(s,e)=>ValidateEditor();
            if(existing!=null) {
                steps.AddRange(existing.Steps.Select(s=>new Step {Key=s.Key,Wait=s.Wait,Mask=s.Mask,Dir=s.Dir}));
                mode=existing.Mode;
            }
            repeat.Text=(existing!=null && existing.Repeat>0?existing.Repeat:50).ToString();
            Fill(steps.Count-1);
            Shown+=(s,e)=>{name.Box.Focus();name.Box.SelectAll();RefreshEditor();};
            Deactivate+=(s,e)=>StopRecording();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
            // Injected keys still reach the window while recording. They must not close it.
            if(Recording) return true;
            return base.ProcessCmdKey(ref msg,keyData);
        }
        protected override void OnFormClosing(FormClosingEventArgs e) { StopRecording();base.OnFormClosing(e); }
        protected override void Dispose(bool disposing) {
            if(disposing) { if(watch!=null) watch.Dispose();tips.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
