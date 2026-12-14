using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using KBHub;

// Optional screenshot tour for reviewing the interface: build.cmd shots writes bin\shots\*.png.
// Uses a temporary profile folder and never installs the keyboard hook.
static class Shots {
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window,IntPtr dc);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr target,int x,int y,int w,int h,IntPtr source,int sx,int sy,int op);
    static string output;
    static int count;
    static void Pump(int ms) {
        var end=DateTime.UtcNow.AddMilliseconds(ms);
        while(DateTime.UtcNow<end) { Application.DoEvents();System.Threading.Thread.Sleep(8); }
    }
    static void Save(Form f,string name) {
        Save(f,name,f.WindowState==FormWindowState.Maximized?Screen.FromControl(f).WorkingArea:f.Bounds);
    }
    static void Save(Form f,string name,Rectangle area) {
        using(var b=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppArgb)) {
            using(var g=Graphics.FromImage(b)) {
                if(UI.Windows) {
                    // CAPTUREBLT includes translucent windows such as a fading menu.
                    IntPtr screen=GetDC(IntPtr.Zero),target=g.GetHdc();
                    BitBlt(target,0,0,area.Width,area.Height,screen,area.X,area.Y,0x40CC0020);
                    g.ReleaseHdc(target);ReleaseDC(IntPtr.Zero,screen);
                } else g.CopyFromScreen(area.Location,Point.Empty,area.Size);
            }
            b.Save(Path.Combine(output,(++count).ToString("D2")+"-"+name+".png"),ImageFormat.Png);
        }
        Console.WriteLine(name+"  "+f.Size.Width+"x"+f.Size.Height);
    }
    // Captures while a modal sheet is open, then dismisses it.
    static void Modal(Form f,string name,Action open) {
        var t=new Timer {Interval=700};
        t.Tick+=(s,e)=>{
            t.Stop();
            Save(f,name);
            foreach(var sheet in Application.OpenForms.OfType<Sheet>().ToArray()) sheet.Close();
        };
        t.Start();
        open();
        t.Dispose();
        Pump(200);
    }
    [STAThread]
    static void Main() {
        output=Directory.CreateDirectory(Path.Combine("bin","shots")).FullName;
        var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")));
        try {
            var p=new Profile {Name="Work",FilePath=Path.Combine(dir.FullName,"work.json")};
            var copy=new Macro {Name="Copy line",Script="Home\nShift + End\nCtrl + C"};
            var paste=new Macro {Name="Screenshot and paste",Script="Shift + Win + S\nWait 800\nCtrl + V\nWait 100\nEnter"};
            var spare=new Macro {Name="Sprint jump",Script="Down L Shift\nDown W\nWait 120\nSpace\nWait 300\nUp W\nUp L Shift",Mode=Macro.Hold,Repeat=80};
            foreach(var m in new[]{copy,paste,spare}) m.Compile();
            p.Macros[-1]=copy;p.Macros[-2]=paste;p.Macros[-3]=spare;
            p.Bindings[65]=66;p.Bindings[112]=-1;p.Bindings[Combo.Slot(113,1)]=-2;p.Bindings[20]=0;
            p.Write(p.FilePath);
            Application.EnableVisualStyles();
            // Show transitions even where the system setting turns them off, as on servers.
            UI.Motion=true;
            using(var f=new MainWindow(Logitech.Rapid,dir.FullName)) {
                f.StartPosition=FormStartPosition.Manual;
                f.Location=Screen.PrimaryScreen.WorkingArea.Location+new Size(UI.Px(20),UI.Px(20));
                f.Show();f.Activate();Pump(600);
                Save(f,"keys");
                f.board.Pick(f.board.KeysShown.First(k=>k.Code==65));
                Pump(110);Save(f,"panel-opening");
                Pump(500);Save(f,"key");
                f.up.PerformClick();Pump(60);Save(f,"menu-opening");
                Pump(400);Save(f,"action-menu");
                SendKeys.SendWait("{ESC}");Pump(300);
                f.edit.PerformClick();Pump(400);Save(f,"choose-on-keyboard");
                f.edit.PerformClick();
                f.board.Pick(f.board.KeysShown.First(k=>k.Code==175));Pump(500);Save(f,"roller");
                f.profileMenu.PerformClick();Pump(400);Save(f,"profiles");
                SendKeys.SendWait("{ESC}");Pump(300);
                f.Navigate(1);Pump(90);Save(f,"page-changing");
                Pump(500);Save(f,"macros");
                f.BeginInvoke((Action)(()=>{Pump(80);Save(f,"sheet-opening");}));
                Modal(f,"macro-editor",()=>{using(var d=new MacroDialog(spare,null)) d.Ask(f);});
                Modal(f,"macro-recording",()=>{using(var d=new MacroDialog(null,"F8")) {
                    d.Shown+=(s,e)=>{
                        d.StartRecording(false);
                        long at=0;
                        foreach(int code in new[]{162,67,-67,-162,162,86,-86,-162,13,-13}) d.Captured(Math.Abs(code),code<0,at+=70);
                    };
                    d.Ask(f);
                }});
                Modal(f,"confirm",()=>Sheet.Confirm(f,"Delete Work?","The profile and its assignments are removed from this computer. Export it first to keep a copy.","Delete profile",true));
                f.Navigate(2);Pump(600);Save(f,"integrations");
                Spotify.BuiltIn="0123456789abcdef0123456789abcdef";
                f.Navigate(0);f.Navigate(2);Pump(600);Save(f,"integrations-built-in");
                f.spotifyOwn.PerformClick();Pump(400);Save(f,"integrations-own-app");
                f.spotifyOwn.PerformClick();
                Spotify.BuiltIn="";
                f.Navigate(3);Pump(600);Save(f,"settings");
                f.Fail("This is how an error is reported.");Pump(500);Save(f,"notice");
                f.ShowVolume("Spotify","30%");Pump(500);
                f.ShowVolume("Spotify","42%");Pump(60);
                var around=Rectangle.Inflate(f.overlay.Bounds,UI.Px(60),UI.Px(40));
                Save(f,"overlay-moving",around);
                Pump(400);Save(f,"overlay",around);
                f.ShowVolume("Spotify","No audio session");Pump(400);Save(f,"overlay-missing",around);
                if(UI.Windows && Form.ActiveForm==f.overlay) throw new Exception("The overlay took focus.");
                var size=f.Size;
                f.WindowState=FormWindowState.Maximized;Pump(700);
                f.Navigate(0);Pump(600);Save(f,"maximized");
                f.WindowState=FormWindowState.Normal;Pump(600);
                Console.WriteLine("restored "+f.Size.Width+"x"+f.Size.Height+" from "+size.Width+"x"+size.Height);
                f.WindowState=FormWindowState.Minimized;Pump(600);
                f.WindowState=FormWindowState.Normal;Pump(600);
                Console.WriteLine("after minimise "+f.Size.Width+"x"+f.Size.Height);
                if(UI.Windows && f.Size!=size) throw new Exception("Window size drifted after restore.");
                Save(f,"restored");
                f.Close();
            }
        } finally { dir.Delete(true); }
    }
}
