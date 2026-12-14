using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using KBHub;

// Optional interactive desktop smoke tests. No hook and no live profiles.
static class Editor {
    static void Require(bool value) { if(!value) throw new Exception("Editor assertion failed"); }
    static void Pick(Tile button,string query,params Keys[] commands) {
        button.PerformClick();
        Application.DoEvents();
        var menu=Application.OpenForms.OfType<Picker>().Single();
        menu.Controls.OfType<TextBox>().Single().Text=query;
        var method=typeof(Picker).GetMethod("ProcessCmdKey",BindingFlags.Instance|BindingFlags.NonPublic);
        foreach(var key in commands) method.Invoke(menu,new object[]{new Message(),key});
        Application.DoEvents();
        Require(!button.MenuOpen);
    }
    [STAThread]
    static void Main() {
        var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")));
        try {
            foreach(var model in new[]{Logitech.Rapid,Model.Generic}) using(var f=new MainWindow(model,dir.FullName)) {
                f.Show(); Application.DoEvents();
                var tools=f.Controls.OfType<Panel>().Single().Controls.OfType<Tile>();
                var up=tools.Single(t=>t.Text=="Volume up");
                Pick(up,"a",Keys.Enter);
                Require(up.Text=="A");
                Pick(up,"track",Keys.Escape);
                Require(up.Text=="A");
                Pick(up,"track",Keys.Down,Keys.Enter);
                Require(up.Text=="Previous track");
                tools.Single(t=>t.AccessibleName=="Reset both directions").PerformClick();
                Require(up.Text=="Volume up");
                f.Close();
            }
            using(var f=new MacroDialog(null,"F8")) {
                f.Show(); Application.DoEvents();
                var buttons=f.Controls.OfType<Tile>();
                Pick(buttons.Single(t=>t.Text=="Key"),"F8",Keys.Enter);
                buttons.Single(t=>t.Text=="Ctrl").PerformClick();
                buttons.Single(t=>t.Text=="Wait").PerformClick();
                buttons.Single(t=>t.AccessibleName=="Move earlier").PerformClick();
                buttons.Single(t=>t.Text=="Save and assign").PerformClick();
                Require(f.Result.Steps[0].Wait==100 && f.Result.Steps[1].Mask==1);
                f.Close();
            }
            Console.WriteLine("Editor smoke tests passed.");
        } finally { dir.Delete(true); }
    }
}
