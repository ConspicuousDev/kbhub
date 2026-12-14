using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading;

namespace KBHub {
    sealed class MainWindow : Form {
        public static readonly Color Mint=Color.FromArgb(103,235,194);
        static readonly Color Slate=Color.FromArgb(42,49,61);
        readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KBHub","Profiles");
        readonly ComboBox profiles=new ComboBox(), models=new ComboBox(), action=new ComboBox();
        readonly Board board=new Board();
        readonly Remapper engine=new Remapper();
        Label status,selection,summary;
        Button toggle;
        Profile Current { get { return (Profile)profiles.SelectedItem; } }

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
        T Put<T>(T c,int x,int y,int w,int h) where T:Control {
            c.SetBounds(x,y,w,h);
            c.ForeColor=ForeColor;
            Controls.Add(c);
            return c;
        }
        Label TextAt(string text,int x,int y,int w,float size) {
            return Put(new Label {Text=text,Font=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel),
                TextAlign=ContentAlignment.MiddleLeft},x,y,w,36);
        }
        Button Btn(string title,int x,int y,int w,Action click) {
            var b=Put(new Button {Text=title,FlatStyle=FlatStyle.Flat,BackColor=Slate,Cursor=Cursors.Hand},x,y,w,36);
            b.FlatAppearance.BorderSize=0;
            b.Click+=(s,e)=>Guard(click);
            return b;
        }
        void Guard(Action run) {
            try { run(); } catch(Exception ex) { MessageBox.Show(this,ex.Message,"KBHub"); }
        }
        void Drop(ComboBox c,int x,int y,int w) {
            c.DropDownStyle=ComboBoxStyle.DropDownList;
            c.BackColor=Slate; c.FlatStyle=FlatStyle.Flat;
            Put(c,x,y,w,32);
        }
        public MainWindow(Model detected) {
            Text="KBHub";
            BackColor=Color.FromArgb(20,24,31); ForeColor=Color.WhiteSmoke;
            Font=new Font("Segoe UI",15,GraphicsUnit.Pixel);
            ClientSize=new Size(1160,706); StartPosition=FormStartPosition.CenterScreen;
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
            TextAt("KBHub",32,20,135,28).ForeColor=Mint;
            TextAt("PROFILE",214,22,80,12).ForeColor=Color.Silver;
            Drop(profiles,294,28,207);
            Btn("Delete",772,22,84,DeleteProfile);
            Btn("New",512,22,68,NewProfile);
            Btn("Import",588,22,84,Import);
            Btn("Export",680,22,84,Export);
            toggle=Btn("Enable remaps",934,22,194,()=> {
                if(engine.Active) engine.Dispose(); else engine.Start();
                UpdateState();
            });
            Drop(models,34,91,318);
            models.Items.AddRange(new object[]{Logitech.Rapid,Model.Generic});
            status=TextAt("",372,84,756,14);
            Put(board,32,144,1096,438);
            board.Pick=SelectCap;
            board.Assign=k=>Guard(()=>Bind(k.Code));
            selection=TextAt("",34,594,190,20);
            Drop(action,230,601,215);
            action.Items.Add(new Cap(0,"Disabled",0,0,0,0));
            foreach(var cap in Layouts.Keys.Values.OrderBy(k=>k.Label)) action.Items.Add(cap);
            Btn("Assign",458,594,108,()=>Bind(((Cap)action.SelectedItem).Code));
            Btn("Reset key",576,594,110,()=>Bind(board.Selected.Code));
            summary=TextAt("",705,594,423,14);
            summary.TextAlign=ContentAlignment.MiddleRight;
            TextAt("Click a key, then right-click its destination or use Assign. Remaps affect all keyboards while enabled.",34,651,1096,14).ForeColor=Color.Silver;
            models.SelectedIndexChanged+=(s,e)=> {
                var m=(Model)models.SelectedItem;
                status.Text=m==detected ? (m.Rapid ? "Detected   /   ANSI layout   /   Analog editing unavailable" :
                  "Unsupported or unidentified keyboard   /   Standard mappings only") : "Manual layout preview   /   Standard mappings only";
                board.KeysShown=Layouts.Build(m);
                SelectCap(board.KeysShown.First(k=>k.Code==175));
            };
            profiles.SelectedIndexChanged+=(s,e)=> {
                if(Current==null) return;
                engine.Dispose();
                board.Profile=Current;
                UpdateState();
                SelectCap(board.Selected);
            };
            models.SelectedItem=detected;
            Directory.CreateDirectory(folder);
            int invalid=0;
            foreach(var file in Directory.GetFiles(folder,"*.json").OrderBy(f=>f)) {
                try { var p=Profile.Read(file); p.FilePath=file; profiles.Items.Add(p); }
                catch(Exception) { invalid++; }
            }
            if(profiles.Items.Count==0) Add(new Profile()); else profiles.SelectedIndex=0;
            if(invalid>0) Shown+=(s,e)=>MessageBox.Show(invalid+" unreadable profile(s) skipped in "+folder);
            FormClosed+=(s,e)=>engine.Dispose();
        }
        void SelectCap(Cap k) {
            board.Selected=k;
            selection.Text=k.Label;
            int dest;
            if(Current==null || !Current.Bindings.TryGetValue(k.Code,out dest)) dest=k.Code;
            action.SelectedItem=dest==0 ? action.Items[0] : Layouts.Keys[dest];
            board.Invalidate();
        }
        void UpdateState() {
            engine.Map=Current.Bindings;
            toggle.Text=engine.Active ? "Pause remaps" : "Enable remaps";
            toggle.BackColor=engine.Active ? Slate : Mint;
            toggle.ForeColor=engine.Active ? Color.White : BackColor;
            summary.Text=Current.Bindings.Count+" mapped   /   Saved   /   "+(engine.Active?"Active":"Paused");
            summary.ForeColor=Mint;
        }
        void Bind(int code) {
            Current.Assign(board.Selected.Code,code);
            UpdateState(); SelectCap(board.Selected);
        }
        void Add(Profile p) {
            string name=p.Name;
            int i=1;
            while(profiles.Items.Cast<Profile>().Any(x=>String.Equals(x.Name,p.Name,StringComparison.OrdinalIgnoreCase)))
                p.Name=name.Substring(0,Math.Min(38,name.Length))+" ("+(++i)+")";
            p.FilePath=Path.Combine(folder,Guid.NewGuid().ToString("N")+".json");
            p.Write(p.FilePath);
            profiles.Items.Add(p); profiles.SelectedItem=p;
        }
        void DeleteProfile() {
            if(profiles.Items.Count==1) throw new InvalidOperationException("Create another profile before deleting the last one.");
            var p=Current;
            if(MessageBox.Show(this,"Delete "+p.Name+" from this computer?","KBHub",
                MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            File.Delete(p.FilePath);
            profiles.SelectedIndex=profiles.SelectedIndex==0 ? 1 : 0;
            profiles.Items.Remove(p);
        }
        void NewProfile() {
            using(var f=new Form {Text="New profile",ClientSize=new Size(350,92),StartPosition=FormStartPosition.CenterParent,
                FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=Font,BackColor=BackColor}) {
                var name=new TextBox {Left=14,Top=14,Width=320,MaxLength=48};
                var ok=new Button {Text="Create",Top=49,Left=232,Width=102,Height=32,DialogResult=DialogResult.OK,BackColor=Mint,FlatStyle=FlatStyle.Flat};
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
