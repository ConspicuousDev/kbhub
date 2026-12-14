using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

namespace KBHub {
    sealed class MacroDialog : Form {
        public Macro Result;
        readonly TextBox name;
        readonly Label error;
        readonly ListBox timeline;
        readonly List<Step> steps=new List<Step>();
        readonly Tile[] mods=new Tile[4];
        readonly Tile key,add,remove,earlier,later,save;
        readonly TextBox wait;
        readonly ToolTip tips=new ToolTip();
        bool refreshing;
        Tile Tool(string title,int x,int y,int w,Action click,string icon=null,string tip=null) {
            var b=new Tile {Text=title,IconName=icon,Bounds=new Rectangle(x,y,w,40)};
            if(tip!=null) {tips.SetToolTip(b,tip); b.AccessibleName=tip;}
            b.Click+=(s,e)=>click();
            Controls.Add(b);
            return b;
        }
        Label Caption(string text,int x,int y,int width) {
            var l=new Label {Text=text,Bounds=new Rectangle(x,y,width,28),ForeColor=UI.Sub,AutoEllipsis=true};
            Controls.Add(l);return l;
        }
        Step Selected { get {return timeline.SelectedIndex<0 ? null : steps[timeline.SelectedIndex];} }
        void Fill(int index) {
            refreshing=true;
            timeline.BeginUpdate();
            timeline.Items.Clear();
            for(int i=0;i<steps.Count;i++) timeline.Items.Add(Description(steps[i]));
            timeline.SelectedIndex=index;
            timeline.EndUpdate();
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
            bool delay=step!=null&&step.Wait>0;
            key.Visible=step!=null&&!delay;
            if(key.Visible) key.Text=Layouts.Name(step.Key);
            for(int i=0;i<4;i++) {
                mods[i].Visible=key.Visible;
                mods[i].Selected=step!=null&&(step.Mask&(1<<i))!=0;
                mods[i].Invalidate();
            }
            wait.Visible=delay;
            wait.Text=delay?step.Wait.ToString():"";
            earlier.Enabled=timeline.SelectedIndex>0;
            later.Enabled=step!=null&&timeline.SelectedIndex<steps.Count-1;
            remove.Enabled=step!=null;
            add.Enabled=steps.Count<100;
            refreshing=false;
            ValidateEditor();
        }
        void ValidateEditor() {
            if(refreshing) return;
            string issue="";
            int ms;
            if(Selected!=null && Selected.Wait!=0 &&
               (!int.TryParse(wait.Text,out ms)||ms<1||ms>10000)) issue="Use 1–10,000 milliseconds.";
            else if(steps.Sum(s=>s.Wait)>30000) issue="Limit total waits to 30 seconds.";
            else if(!steps.Any(s=>s.Key>0)) issue="Add a keystroke to start.";
            else if(String.IsNullOrWhiteSpace(name.Text)) issue="Name your macro.";
            error.Text=issue;
            save.Enabled=issue=="";
        }
        void Insert(Step step) {
            if(steps.Count>=100) return;
            int i=timeline.SelectedIndex+1;
            steps.Insert(i,step);Fill(i);
            if(step.Wait>0) {wait.Focus();wait.SelectAll();}
        }
        void ChangeKey(bool insert) {
            var menu=new Picker(insert?add:key);
            foreach(var cap in Layouts.Keys.Values.Where(c=>Combo.Bit(c.Code)==0).OrderBy(c=>c.Label)) {
                int code=cap.Code;
                menu.Add(cap.Label,()=>{
                    if(insert) Insert(new Step {Key=code});
                    else {Selected.Key=code;Fill(timeline.SelectedIndex);}
                },UI.Icon(code),!insert && Selected!=null && Selected.Key==code);
            }
            menu.Open();
        }
        void MoveStep(int n) {
            int index=timeline.SelectedIndex;
            var step=Selected;
            steps.RemoveAt(index);steps.Insert(index+n,step);Fill(index+n);
        }
        void Save() {
            try {
                Result=new Macro {Name=name.Text.Trim(),Script=String.Join(Environment.NewLine,
                    steps.Select(s=>s.Wait>0?"Wait "+s.Wait:Description(s)))};
                Result.Compile();
                DialogResult=DialogResult.OK;
            } catch(FormatException ex) {error.Text=ex.Message;}
        }
        public MacroDialog(Macro existing,string source) {
            Text=existing==null?"New macro":"Edit macro";
            ClientSize=new Size(636,510);
            StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MinimizeBox=MaximizeBox=false;
            BackColor=UI.Panel; ForeColor=UI.Text;Font=UI.Font(14);
            Caption(existing==null?"Assign to "+source:"Changes apply to every use of this macro",22,16,594);
            name=new TextBox {Bounds=new Rectangle(24,46,588,30),MaxLength=36,AccessibleName="Macro name",
                Text=existing==null?"New macro":existing.Name,BackColor=UI.Field,ForeColor=UI.Text,Font=UI.Font(18,true),
                BorderStyle=BorderStyle.FixedSingle};
            Controls.Add(name);
            timeline=new ListBox {Bounds=new Rectangle(24,102,306,325),BackColor=UI.Bg,ForeColor=UI.Text,
                DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=46,BorderStyle=BorderStyle.None,IntegralHeight=false,
                AccessibleName="Macro steps"};
            Controls.Add(timeline);
            timeline.DrawItem+=(s,e)=>{
                if(e.Index<0 || e.Index>=steps.Count) return;
                var g=e.Graphics;
                var area=e.Bounds;
                var step=steps[e.Index];
                bool selected=(e.State&DrawItemState.Selected)!=0;
                using(var b=new SolidBrush(selected?UI.On:UI.Bg))g.FillRectangle(b,area);
                TextRenderer.DrawText(g,(e.Index+1).ToString(),Font,new Point(8,area.Top+13),UI.Sub);
                UI.Glyph(g,step.Wait>0?"clock":UI.Icon(step.Key),43,area.Top+12,UI.Blue);
                TextRenderer.DrawText(g,Description(step),Font,new Rectangle(72,area.Top,area.Width-75,46),
                    UI.Text,TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            };
            timeline.SelectedIndexChanged+=(s,e)=>RefreshEditor();
            add=Tool("Key",352,100,124,()=>ChangeKey(true),"add");
            var delay=Tool("Wait",484,100,128,()=>Insert(new Step{Wait=100}),"clock");
            add.EnabledChanged+=(s,e)=>delay.Enabled=add.Enabled;
            var type=Caption("Selected step",354,170,246);
            for(int i=0;i<4;i++) {
                int bit=1<<i;
                mods[i]=Tool(Combo.Labels[i],351+66*i,198,63,()=>{Selected.Mask^=bit;Fill(timeline.SelectedIndex);});
            }
            key=Tool("",352,247,260,()=>ChangeKey(false),"keyboard");
            key.Drop=true;
            wait=new TextBox {Bounds=new Rectangle(355,208,246,30),BackColor=UI.Field,ForeColor=UI.Text,
                Font=UI.Font(18),MaxLength=5,BorderStyle=BorderStyle.FixedSingle,AccessibleName="Wait in milliseconds"};
            Controls.Add(wait);
            wait.VisibleChanged+=(s,e)=>type.Text=wait.Visible?"Wait in milliseconds":"Selected step";
            wait.TextChanged+=(s,e)=>{
                if(refreshing || Selected==null || Selected.Wait==0) return;
                int ms;
                if(int.TryParse(wait.Text,out ms)&&ms>0&&ms<=10000) {
                    Selected.Wait=ms;
                    timeline.Invalidate();
                }
                ValidateEditor();
            };
            earlier=Tool("",352,309,52,()=>MoveStep(-1),"up","Move earlier");
            later=Tool("",410,309,52,()=>MoveStep(1),"down","Move later");
            remove=Tool("",560,309,52,()=>{
                int i=timeline.SelectedIndex;steps.RemoveAt(i);Fill(Math.Min(i,steps.Count-1));
            },"delete","Delete step");
            error=Caption("",352,370,260);error.Height=60;
            CancelButton=Tool("Cancel",22,448,106,Close);
            save=Tool(existing==null?"Save and assign":"Save changes",406,448,206,Save,"tick");
            save.BackColor=UI.On;
            name.TextChanged+=(s,e)=>ValidateEditor();
            if(existing!=null) steps.AddRange(existing.Steps.Select(s=>new Step {Key=s.Key,Wait=s.Wait,Mask=s.Mask}));
            Fill(steps.Count-1);
            Shown+=(s,e)=>{name.Focus();name.SelectAll();RefreshEditor();};
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key) {
            if(key==Keys.Escape) { DialogResult=DialogResult.Cancel; Close(); return true; }
            return base.ProcessCmdKey(ref msg,key);
        }
        protected override void Dispose(bool disposing) {
            if(disposing) tips.Dispose();
            base.Dispose(disposing);
        }
    }
}
