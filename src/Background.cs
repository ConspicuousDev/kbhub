using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace KBHub {
    sealed partial class MainWindow {
        const string SettingsKey=@"Software\ConspicuousDev\KBHub";
        const string StartupKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ShowEvent=@"Local\KBHub.Show";
        const string StopEvent=@"Local\KBHub.Stop";
        NotifyIcon tray;
        Tile options;
        bool quitting,hiddenOnce;
        RegisteredWaitHandle showWait,stopWait;
        EventWaitHandle showSignal,stopSignal;
        FormWindowState restoreState=FormWindowState.Normal;
        static string StartupCommand { get { return "\""+Application.ExecutablePath+"\" --tray"; } }
        static bool AtLogin {
            get {using(var key=Registry.CurrentUser.OpenSubKey(StartupKey))
                return key!=null && String.Equals(key.GetValue("KBHub") as string,StartupCommand,StringComparison.OrdinalIgnoreCase);}
            set {using(var key=Registry.CurrentUser.CreateSubKey(StartupKey)) {
                if(value) key.SetValue("KBHub",StartupCommand);
                else key.DeleteValue("KBHub",false);
            }}
        }
        static void SignalExisting() {
            try { using(var signal=EventWaitHandle.OpenExisting(ShowEvent)) signal.Set(); }
            catch(WaitHandleCannotBeOpenedException) { MessageBox.Show("Exit the previous KBHub version before starting this one.","KBHub"); }
        }
        void ShowEditor() {
            if(quitting || IsDisposed) return;
            ShowInTaskbar=true;
            WindowState=restoreState;
            Show();Activate();
        }
        void HideEditor() {
            if(quitting || tray==null) return;
            if(WindowState!=FormWindowState.Minimized) restoreState=WindowState;
            Hide();
            if(!hiddenOnce) {
                hiddenOnce=true;
                tray.ShowBalloonTip(2500,"KBHub","Running in the tray. Right-click the icon to pause or quit.",ToolTipIcon.Info);
            }
        }
        void Quit() {
            if(!Enabled) { System.Media.SystemSounds.Beep.Play();return; }
            quitting=true;Close();
        }
        void SwitchEngine() {
            if(engine.Active) engine.Dispose(); else engine.Start();
            UpdateState();
        }
        void SyncTray() {
            if(tray==null || Current==null) return;
            string text="KBHub · "+(engine.Active?"On":"Paused")+" · "+Current.Name;
            tray.Text=text.Substring(0,Math.Min(text.Length,63));
            try {
                using(var settings=Registry.CurrentUser.CreateSubKey(SettingsKey)) {
                    settings.SetValue("Profile",Path.GetFileName(Current.FilePath));
                    settings.SetValue("Enabled",engine.Active?1:0);
                }
            } catch(UnauthorizedAccessException) {} catch(IOException) {}
        }
        void Options() {
            var picker=new Picker(options,false);
            if(tray!=null) {
                picker.Add("Start with Windows",()=>AtLogin=!AtLogin,"profile",AtLogin);
                picker.Add("Hide to tray",HideEditor,"down");
            }
            picker.Add("Check for updates",CheckUpdates,"import");
            picker.Add("About KBHub "+Updates.VersionName,()=>MessageBox.Show(this,
                "KBHub "+Updates.VersionName+Environment.NewLine+"ConspicuousDev / kbhub","KBHub"),"keyboard");
            if(tray!=null) picker.Add("Quit KBHub",Quit,"close");
            picker.Open();
        }
        void AttachTray(bool startHidden) {
            var menu=new ContextMenuStrip();
            var open=menu.Items.Add("Open KBHub",null,(s,e)=>ShowEditor());
            open.Font=new Font(menu.Font,FontStyle.Bold);
            var pause=menu.Items.Add("Pause remapping",null,(s,e)=>Guard(SwitchEngine));
            var login=new ToolStripMenuItem("Start with Windows",null,(s,e)=>Guard(()=>AtLogin=!AtLogin));
            menu.Items.Add(login);
            var update=menu.Items.Add("Check for updates",null,(s,e)=>{ShowEditor();CheckUpdates();});
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit KBHub",null,(s,e)=>Quit());
            menu.Opening+=(s,e)=>{
                pause.Text=engine.Active?"Pause remapping":"Enable remapping";
                login.Checked=AtLogin;
                pause.Enabled=Enabled;update.Enabled=Enabled && !updating;
            };
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath)??SystemIcons.Application;
            tray=new NotifyIcon {Icon=Icon,Text="KBHub",ContextMenuStrip=menu,Visible=true};
            tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)ShowEditor();};
            showSignal=new EventWaitHandle(false,EventResetMode.AutoReset,ShowEvent);
            stopSignal=new EventWaitHandle(false,EventResetMode.AutoReset,StopEvent);
            Action<Action> post=action=>{
                try { if(IsHandleCreated && !Disposing) BeginInvoke(action); } catch(InvalidOperationException) {}
            };
            showWait=ThreadPool.RegisterWaitForSingleObject(showSignal,(s,t)=>post(ShowEditor),null,-1,false);
            stopWait=ThreadPool.RegisterWaitForSingleObject(stopSignal,(s,t)=>post(Quit),null,-1,false);
            if(startHidden) {hiddenOnce=true;ShowInTaskbar=false;WindowState=FormWindowState.Minimized;}
            bool ready=false;
            Shown+=(s,e)=>{
                ready=true;
                bool resume=false;
                Profile previous=null;
                using(var key=Registry.CurrentUser.OpenSubKey(SettingsKey)) {
                    if(key!=null) {
                        previous=profiles.Find(p=>Path.GetFileName(p.FilePath)==(key.GetValue("Profile") as string));
                        resume=previous!=null && Object.Equals(key.GetValue("Enabled"),1);
                    }
                }
                if(previous!=null) Use(previous);
                if(resume) Guard(SwitchEngine);
                SyncTray();
                if(startHidden) BeginInvoke((Action)HideEditor);
            };
            Resize+=(s,e)=>{
                if(!ready) return;
                if(WindowState==FormWindowState.Minimized && Visible) HideEditor();
                else if(WindowState!=FormWindowState.Minimized && Visible) restoreState=WindowState;
            };
            FormClosing+=(s,e)=>{
                if(e.CloseReason==CloseReason.UserClosing && !quitting) { e.Cancel=true;HideEditor(); }
            };
            FormClosed+=(s,e)=>{
                quitting=true;
                showWait.Unregister(null);stopWait.Unregister(null);
                showSignal.Dispose();stopSignal.Dispose();
                tray.Visible=false;tray.Dispose();menu.Dispose();
            };
        }
    }
}
