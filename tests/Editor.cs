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
    static void Escape(Form form) {
        form.GetType().GetMethod("ProcessCmdKey",BindingFlags.Instance|BindingFlags.NonPublic)
            .Invoke(form,new object[]{new Message(),Keys.Escape});
        Application.DoEvents();
    }
    [STAThread]
    static void Main() {
        // Transitions finish immediately so each step can be checked as soon as it runs.
        Anim.Instant=true;
        var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")));
        try {
            foreach(var model in new[]{Logitech.Rapid,Model.Generic}) using(var f=new MainWindow(model,dir.FullName)) {
                f.Show(); Application.DoEvents();
                var board=f.board;
                var up=f.up;
                Require(board.Selected==null && !up.Visible);
                board.Pick(board.KeysShown.Single(k=>k.Code==175));
                Require(up.Visible && up.Text=="Volume up" && f.down.Visible && !f.edit.Visible);
                Pick(up,"a",Keys.Enter);
                Require(up.Text=="A");
                Pick(up,"track",Keys.Escape);
                Require(up.Text=="A");
                Pick(up,"track",Keys.Down,Keys.Enter);
                Require(up.Text=="Previous track");
                Require(f.reset.AccessibleName=="Reset both directions");
                f.reset.PerformClick();
                Require(up.Text=="Volume up");
                Pick(up,"",Keys.Down,Keys.Down,Keys.Down,Keys.Enter,Keys.Down,Keys.Down,Keys.Enter);
                Require(up.Text=="Mute");
                f.reset.PerformClick();
                f.ListAudio=()=>new[]{"Discord","Spotify","Game"};
                Require(f.audio.Text=="App volume");
                f.audio.PerformClick();Application.DoEvents();
                var picker=Application.OpenForms.OfType<Picker>().Single();
                var input=picker.Controls.OfType<TextBox>().Single();
                for(int i=0;i<30;i++){System.Threading.Thread.Sleep(10);Application.DoEvents();}
                input.Text="Spotify";
                typeof(Picker).GetMethod("ProcessCmdKey",BindingFlags.Instance|BindingFlags.NonPublic)
                    .Invoke(picker,new object[]{new Message(),Keys.Enter});
                Application.DoEvents();
                Require(up.Text=="Spotify  +" && f.down.Text=="Spotify  −" && f.audio.Selected);
                f.reset.PerformClick();
                Pick(up,"",Keys.Escape);
                Require(board.Selected!=null && up.Visible);
                Escape(f);
                Require(board.Selected==null && !up.Visible);
                board.Pick(board.KeysShown.Single(k=>k.Code==65));
                Require(up.Visible && board.Selected.Code==65 && f.edit.Visible && !f.down.Visible);
                f.edit.PerformClick();
                Require(board.Choosing);
                Escape(f);
                Require(!board.Choosing && up.Visible);
                f.Navigate(1);Application.DoEvents();
                Require(f.macroList.Visible && f.newMacro.Visible && !board.Visible && f.macroList.Count==0);
                f.Navigate(2);Application.DoEvents();
                Require(f.spotifyAction.Visible && f.spotifyAction.Text=="Connect" && !f.spotifyAction.Enabled && f.spotifyId.Visible && !f.macroList.Visible);
                f.spotifyId.Text="0123456789abcdef0123456789abcdef";
                Require(f.spotifyAction.Enabled);
                f.spotifyId.Text="";
                Require(!f.spotifyOwn.Visible);
                f.Navigate(3);Application.DoEvents();
                Require(f.updateButton.Visible && !f.macroList.Visible && !f.guardSwitch.Selected);
                f.guardSwitch.PerformClick();
                Require(f.guardSwitch.Selected);
                f.guardSwitch.PerformClick();
                Require(!f.guardSwitch.Selected);
                f.Navigate(0);Application.DoEvents();
                Require(board.Visible && board.Selected.Code==65);
                f.ShowVolume("Spotify","42%");Application.DoEvents();
                Require(f.overlay.Visible && Math.Abs(f.overlay.Level-.42f)<.001f && f.overlaySwitch.Selected);
                f.ShowVolume("Spotify","No audio session");Application.DoEvents();
                Require(f.overlay.Level<0);
                if(UI.Windows) {
                    // The frameless window must come back at the size it had.
                    var size=f.Size;
                    foreach(var state in new[]{FormWindowState.Maximized,FormWindowState.Minimized,FormWindowState.Maximized}) {
                        f.WindowState=state;Application.DoEvents();
                        f.WindowState=FormWindowState.Normal;Application.DoEvents();
                        Require(f.Size==size);
                    }
                }
                f.Close();
            }
            // With a built-in Spotify app, Connect needs nothing typed. Using your own app brings the Client ID back.
            Spotify.BuiltIn="0123456789abcdef0123456789abcdef";
            try {
                using(var f=new MainWindow(Model.Generic,dir.FullName)) {
                    f.Show();f.Navigate(2);Application.DoEvents();
                    Require(f.spotifyOwn.Visible && !f.spotifyOwn.Selected && f.spotifyAction.Enabled && !f.spotifyId.Visible);
                    f.spotifyOwn.PerformClick();
                    Require(f.spotifyOwn.Selected && f.spotifyId.Visible && !f.spotifyAction.Enabled);
                    f.spotifyId.Text="fedcba9876543210fedcba9876543210";
                    Require(f.spotifyAction.Enabled);
                    f.Close();
                }
            } finally { Spotify.BuiltIn=""; }
            using(var f=new MacroDialog(null,"F8",name=>name!="Taken")) {
                f.Show(); Application.DoEvents();
                var buttons=f.Controls.OfType<Tile>();
                var save=buttons.Single(t=>t.Text=="Save and assign");
                Require(!save.Enabled);
                Pick(buttons.Single(t=>t.Text=="Key"),"F8",Keys.Enter);
                buttons.Single(t=>t.Text=="Ctrl").PerformClick();
                buttons.Single(t=>t.Text=="Wait").PerformClick();
                buttons.Single(t=>t.AccessibleName=="Move earlier").PerformClick();
                Require(save.Enabled);
                var name=f.Controls.OfType<Field>().Single(c=>c.AccessibleName=="Macro name");
                name.Text="Taken";
                Require(!save.Enabled);
                name.Text="Refresh";
                // Recorded keys land after the selected step, with timing kept by default.
                f.StartRecording(false);
                Require(f.Recording && !save.Enabled && !buttons.Single(t=>t.Text=="Key").Enabled);
                f.Captured(162,false,0);f.Captured(67,false,40);f.Captured(67,false,60);f.Captured(67,true,90);f.Captured(162,true,130);
                f.StopRecording();
                Require(!f.Recording && save.Enabled);
                buttons.Single(t=>t.Text=="Toggle").PerformClick();
                var every=f.Controls.OfType<Field>().Single(c=>c.AccessibleName=="Repeat delay in milliseconds");
                Require(every.Visible && every.Text=="50");
                every.Text="5";
                Require(!save.Enabled);
                every.Text="75";
                save.PerformClick();
                var made=f.Result;
                Require(made.Name=="Refresh" && made.Mode==Macro.Toggle && made.Repeat==75 && made.Steps.Length==9);
                Require(made.Steps[0].Wait==100 && made.Steps[1].Dir==1 && made.Steps[1].Key==162 && made.Steps[2].Wait==40 &&
                    made.Steps[5].Dir==2 && made.Steps[5].Key==67 && made.Steps[8].Mask==1);
                f.Close();
            }
            using(var f=new MacroDialog(null,"F8")) {
                f.Show(); Application.DoEvents();
                var buttons=f.Controls.OfType<Tile>();
                buttons.Single(t=>t.Text=="Timing").PerformClick();
                if(UI.Windows) {
                    // The real keyboard capture installs and removes cleanly.
                    f.StartRecording();Application.DoEvents();
                    Require(f.Recording);
                    f.StopRecording();
                    Require(!f.Recording);
                }
                f.StartRecording(false);
                f.Captured(162,false,0);f.Captured(67,false,40);f.Captured(67,true,90);f.Captured(162,true,130);f.Captured(65,false,200);f.Captured(65,true,260);
                f.StopRecording();
                // A selected tap can become a hold. Modifiers cannot become taps.
                buttons.Single(t=>t.Text=="Hold").PerformClick();
                buttons.Single(t=>t.Text=="Save and assign").PerformClick();
                Require(f.Result.Mode==Macro.Once && f.Result.Repeat==0 && f.Result.Steps.Length==2 &&
                    f.Result.Steps[0].Mask==1 && f.Result.Steps[0].Key==67 && f.Result.Steps[1].Key==65 && f.Result.Steps[1].Dir==1);
                f.Close();
            }
            using(var dialog=new MacroDialog(null,null)) {
                dialog.Show();Application.DoEvents();
                Require(dialog.Controls.OfType<Tile>().Any(t=>t.Text=="Save macro"));
                Escape(dialog);
                Require(!dialog.Visible && dialog.Result==null);
            }
            Console.WriteLine("Editor, pages, category navigation, audio picker, macro editor, recording and Escape passed.");
        } finally { dir.Delete(true); }
    }
}
