using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace KBHub {
    sealed class MacroDialog : Form {
        public Macro Result;
        readonly TextBox name,body;
        readonly Label error;
        static readonly Color Box=Color.FromArgb(46,47,52);
        Button ButtonAt(string title,int x,int y,int w,Action click) {
            var b=new Button {Text=title,Bounds=new Rectangle(x,y,w,36),BackColor=Box,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderSize=0;
            b.Click+=(s,e)=>click();
            Controls.Add(b);
            return b;
        }
        Label Caption(string text,int y) {
            var l=new Label {Text=text,Bounds=new Rectangle(24,y,480,32),ForeColor=Color.Silver};
            Controls.Add(l);
            return l;
        }
        void Insert(string text) {
            body.SelectedText=text;
            body.Focus();
        }
        public MacroDialog(Macro existing,string source) {
            Text="KBHub   /   "+source;
            ClientSize=new Size(526,524);
            StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MinimizeBox=MaximizeBox=false;
            BackColor=Color.FromArgb(28,29,32);
            ForeColor=Color.WhiteSmoke;
            Font=new Font("Segoe UI",14,GraphicsUnit.Pixel);
            Caption(existing==null ? "New macro   /   "+source : "Edit macro   /   Updates every assignment using it",18);
            name=new TextBox {Bounds=new Rectangle(24,50,476,30),MaxLength=36,
                Text=existing==null ? "New macro" : existing.Name,BackColor=Box,ForeColor=ForeColor,BorderStyle=BorderStyle.FixedSingle};
            Controls.Add(name);
            Caption("One step per line. Try Ctrl+C, Wait 200, then Ctrl+V.",93);
            body=new TextBox {Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Vertical,
                WordWrap=false,MaxLength=4096,Bounds=new Rectangle(24,170,476,210),
                BackColor=Color.FromArgb(14,15,17),ForeColor=Color.WhiteSmoke,BorderStyle=BorderStyle.FixedSingle,
                Font=new Font("Consolas",16,GraphicsUnit.Pixel),Text=existing==null ? "" : existing.Script};
            Controls.Add(body);
            for(int i=0;i<4;i++) {
                string key=Combo.Labels[i];
                ButtonAt(key+"+",24+i*62,122,57,()=>Insert(key+"+"));
            }
            var pick=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,BackColor=Box,ForeColor=ForeColor,
                FlatStyle=FlatStyle.Flat,Bounds=new Rectangle(276,127,117,30)};
            pick.Items.Add("Add key");
            foreach(var k in Layouts.Keys.Values.Where(k=>Combo.Bit(k.Code)==0).OrderBy(k=>k.Label)) pick.Items.Add(k);
            pick.SelectedIndex=0;
            pick.SelectionChangeCommitted+=(s,e)=>{
                var k=pick.SelectedItem as Cap;
                if(k!=null) Insert(k.Label+Environment.NewLine);
                pick.SelectedIndex=0;
            };
            Controls.Add(pick);
            ButtonAt("+ Wait",403,122,97,()=>Insert("Wait 100"+Environment.NewLine));
            error=Caption("Runs once per press. Esc stops pending steps.",393);
            error.Height=60;
            CancelButton=ButtonAt("Cancel",24,462,124,()=>Close());
            ButtonAt(existing==null ? "Save and assign" : "Save changes",294,462,206,()=>{
                try {
                    Result=new Macro {Name=name.Text.Trim(),Script=body.Text};
                    Result.Compile();
                    DialogResult=DialogResult.OK;
                } catch(FormatException ex) { error.Text=ex.Message; error.ForeColor=Color.Salmon; }
            }).BackColor=Color.FromArgb(0,120,210);
        }
    }
}
