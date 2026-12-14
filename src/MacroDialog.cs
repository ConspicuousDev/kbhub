using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

namespace KBHub {
    sealed class MacroDialog : Sheet {
        public Macro Result;
        readonly Field name,wait;
        readonly Note error,type;
        readonly Rows timeline;
        readonly List<Step> steps=new List<Step>();
        readonly Tile[] mods=new Tile[4];
        readonly Tile key,add,delay,remove,earlier,later,save;
        readonly ToolTip tips=UI.Tips();
        readonly Func<string,bool> unique;
        bool refreshing;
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
            return s.Wait>0?s.Wait+" ms":(s.Mask==0?"":Combo.Name(s.Mask)+" + ")+Layouts.Name(s.Key);
        }
        void RefreshEditor() {
            if(refreshing) return;
            refreshing=true;
            var step=Selected;
            bool pause=step!=null&&step.Wait>0;
            key.Visible=step!=null&&!pause;
            if(key.Visible) { key.Text=Layouts.Name(step.Key);key.IconName=UI.Icon(step.Key); }
            for(int i=0;i<4;i++) {
                mods[i].Visible=key.Visible;
                mods[i].Selected=step!=null&&(step.Mask&(1<<i))!=0;
            }
            wait.Visible=pause;
            wait.Text=pause?step.Wait.ToString():"";
            type.Visible=step!=null;
            type.Text=pause?"WAIT IN MILLISECONDS":"SELECTED STEP";
            earlier.Enabled=timeline.Selected>0;
            later.Enabled=step!=null&&timeline.Selected<steps.Count-1;
            remove.Enabled=step!=null;
            add.Enabled=delay.Enabled=steps.Count<100;
            refreshing=false;
            ValidateEditor();
        }
        void ValidateEditor() {
            if(refreshing) return;
            string issue="";
            int ms;
            if(Selected!=null && Selected.Wait!=0 &&
               (!int.TryParse(wait.Text,out ms)||ms<1||ms>10000)) issue="Use 1 to 10,000 milliseconds.";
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
            foreach(var cap in Layouts.Keys.Values.Where(c=>Combo.Bit(c.Code)==0).OrderBy(c=>c.Label)) {
                int code=cap.Code;
                menu.Add(cap.Label,()=>{
                    if(insert) Insert(new Step {Key=code});
                    else {Selected.Key=code;Fill(timeline.Selected);}
                },UI.Icon(code),!insert && Selected!=null && Selected.Key==code);
            }
            menu.Open();
        }
        void MoveStep(int n) {
            int index=timeline.Selected;
            var step=Selected;
            steps.RemoveAt(index);steps.Insert(index+n,step);Fill(index+n);
        }
        void Remove() {
            int i=timeline.Selected;
            if(i<0) return;
            steps.RemoveAt(i);Fill(Math.Min(i,steps.Count-1));
        }
        void Save() {
            try {
                Result=new Macro {Name=name.Text.Trim(),Script=String.Join(Environment.NewLine,
                    steps.Select(s=>s.Wait>0?"Wait "+s.Wait:Description(s)))};
                Result.Compile();
                DialogResult=DialogResult.OK;
            } catch(FormatException ex) {error.Text=ex.Message;}
        }
        void DrawStep(Graphics g,int i,RectangleF row,bool selected,bool hot) {
            var step=steps[i];
            if(selected) UI.Round(g,2,row.Y+2,row.Width-4,row.Height-4,8,UI.On,Color.Empty);
            else if(hot) UI.Round(g,2,row.Y+2,row.Width-4,row.Height-4,8,UI.Lift(UI.Bg,10),Color.Empty);
            UI.Write(g,(i+1).ToString(),UI.Font(12,true),selected?UI.Sub:UI.Faint,new RectangleF(6,row.Y,28,row.Height),1);
            UI.Glyph(g,step.Wait>0?"clock":UI.Icon(step.Key),40,row.Y+(row.Height-20)/2,UI.Blue);
            UI.Write(g,Description(step),UI.Font(14,true),UI.Text,new RectangleF(70,row.Y,row.Width-78,row.Height));
        }
        // source is the key a new macro will be assigned to, or null to leave it unassigned.
        public MacroDialog(Macro existing,string source,Func<string,bool> uniqueName=null)
            : base(existing==null?"New macro":"Edit macro",660,522) {
            unique=uniqueName;
            Caption(existing!=null?"Changes apply to every key that uses this macro.":
                source==null?"Assign it to a key afterwards from the Keys page.":"Will be assigned to "+source+".",24,48,560,13,false);
            name=new Field(16,true) {Bounds=UI.Px(24,82,612,42),AccessibleName="Macro name"};
            name.Box.MaxLength=36;name.Box.AccessibleName="Macro name";
            name.Text=existing==null?"New macro":existing.Name;
            Controls.Add(name);
            var frame=new Card {BackColor=UI.Bg,Radius=10,Bounds=UI.Px(24,140,330,300)};
            timeline=new Rows {RowHeight=44,Bounds=UI.Px(6,6,318,288),Draw=DrawStep,AccessibleName="Macro steps"};
            timeline.Empty=(g,w,h)=>{
                UI.Glyph(g,"macro",w/2-10,h/2-34,UI.Faint);
                UI.Write(g,"Add a key or a wait to begin",UI.Font(13.5f),UI.Faint,new RectangleF(0,h/2-6,w,22),1);
            };
            timeline.SelectedChanged+=RefreshEditor;
            timeline.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Delete) Remove();};
            frame.Controls.Add(timeline);
            Controls.Add(frame);
            add=Tool("Key",374,140,127,()=>ChangeKey(true),"add");
            delay=Tool("Wait",509,140,127,()=>Insert(new Step{Wait=100}),"clock");
            type=Caption("SELECTED STEP",374,198,262);
            for(int i=0;i<4;i++) {
                int bit=1<<i;
                mods[i]=Tool(Combo.Labels[i],374+67*i,224,61,()=>{Selected.Mask^=bit;Fill(timeline.Selected);},null,null,36);
                mods[i].TextSize=13.5f;
            }
            key=Tool("",374,268,262,()=>ChangeKey(false),"keyboard",null,42);
            key.Drop=true;key.Outline=UI.Edge;
            wait=new Field(16) {Bounds=UI.Px(374,224,262,42),AccessibleName="Wait in milliseconds"};
            wait.Box.MaxLength=5;wait.Box.AccessibleName="Wait in milliseconds";
            Controls.Add(wait);
            wait.Box.KeyPress+=(s,e)=>{if(!Char.IsControl(e.KeyChar) && !Char.IsDigit(e.KeyChar)) e.Handled=true;};
            wait.Box.TextChanged+=(s,e)=>{
                if(refreshing || Selected==null || Selected.Wait==0) return;
                int ms;
                if(int.TryParse(wait.Text,out ms)&&ms>0&&ms<=10000) {
                    Selected.Wait=ms;
                    timeline.Invalidate();
                }
                ValidateEditor();
            };
            earlier=Tool("",374,326,44,()=>MoveStep(-1),"up","Move earlier",38);
            later=Tool("",422,326,44,()=>MoveStep(1),"down","Move later",38);
            remove=Tool("",592,326,44,Remove,"delete","Delete step",38);
            error=new Note {Bounds=UI.Px(374,380,262,56),ForeColor=UI.Red,TextSize=13,Wrap=true};
            Controls.Add(error);
            var cancel=Tool("Cancel",24,460,110,Close);
            cancel.DialogResult=DialogResult.Cancel;
            CancelButton=cancel;
            save=Tool(existing!=null?"Save changes":source==null?"Save macro":"Save and assign",436,460,200,Save,"tick");
            save.Primary=true;
            name.Box.TextChanged+=(s,e)=>ValidateEditor();
            if(existing!=null) steps.AddRange(existing.Steps.Select(s=>new Step {Key=s.Key,Wait=s.Wait,Mask=s.Mask}));
            Fill(steps.Count-1);
            Shown+=(s,e)=>{name.Box.Focus();name.Box.SelectAll();RefreshEditor();};
        }
        protected override void Dispose(bool disposing) {
            if(disposing) tips.Dispose();
            base.Dispose(disposing);
        }
    }
}
