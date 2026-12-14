using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace KBHub {
    // Integrations page: services KBHub signs in to and controls directly.
    sealed partial class MainWindow {
        sealed class IconCard : Card {
            public string Icon;
            protected override void Decorate(Graphics g,float w,float h) {
                UI.Round(g,14,14,38,38,9,UI.Field,Color.Empty);
                UI.Glyph(g,Icon,23,23,UI.Blue);
            }
        }
        Panel linksPage;
        IconCard spotifyCard;
        Note spotifyState,spotifyHelp,spotifyLabel;
        internal Field spotifyId;
        internal Tile spotifyAction;
        Tile spotifyDash,spotifyCopy;
        CancellationTokenSource signIn;
        internal Tile spotifyOwn;
        const string SharedHelp="Controls the volume of whatever your Spotify account is playing, including the web player in a browser tab. "+
            "KBHub's own Spotify app only works for accounts its owner has added. Anyone else can connect with an app of their own. "+
            "Changing volume needs Spotify Premium.";
        const string OwnHelp="Controls the volume of whatever your Spotify account is playing, including the web player in a browser tab. "+
            "Create an app in the Spotify developer dashboard with the Web API, add the redirect URI below to it, "+
            "then paste its Client ID here. Changing volume needs Spotify Premium.";
        // True when the user connects through a Spotify app of their own instead of the built-in one.
        bool OwnApp { get { return Spotify.BuiltIn=="" || spotifyOwn.Selected; } }
        void BuildLinks() {
            linksPage=new Page();
            Words(linksPage,"Integrations",28,8,400,22,UI.Text,true,34);
            Words(linksPage,"Services KBHub can sign in to and control directly.",28,44,560,13,UI.Sub);
            spotifyCard=new IconCard {Icon="note"};
            linksPage.Controls.Add(spotifyCard);
            Words(spotifyCard,"Spotify",64,12,300,15,UI.Text,true,22);
            spotifyState=Words(spotifyCard,"",64,34,480,12.5f,UI.Sub,false,20);
            spotifyAction=Btn(spotifyCard,"Connect",0,14,136,SpotifyAction,null,false,38);
            spotifyHelp=new Note {TextSize=13,Wrap=true,ForeColor=UI.Sub};
            spotifyCard.Controls.Add(spotifyHelp);
            spotifyOwn=Btn(spotifyCard,"Use my own app",20,0,196,()=>{spotifyOwn.Selected=!spotifyOwn.Selected;RefreshLinks();},null,false,36);
            spotifyOwn.Switch=true;spotifyOwn.BackColor=UI.Panel;spotifyOwn.Outline=UI.Edge;spotifyOwn.TextSize=13.5f;
            Tip(spotifyOwn,"Connect through a Spotify app you created yourself");
            spotifyLabel=Words(spotifyCard,"CLIENT ID",20,150,200,11,UI.Faint,true);
            spotifyId=new Field(14) {AccessibleName="Spotify Client ID"};
            spotifyId.Box.MaxLength=64;spotifyId.Box.AccessibleName="Spotify Client ID";
            spotifyId.Box.TextChanged+=(s,e)=>RefreshLinks();
            spotifyCard.Controls.Add(spotifyId);
            spotifyDash=Btn(spotifyCard,"Open dashboard",0,174,178,()=>Process.Start(new ProcessStartInfo(Spotify.Dashboard){UseShellExecute=true}),"link",false,40);
            spotifyCopy=Btn(spotifyCard,"Copy redirect URI",0,174,180,()=>{Clipboard.SetText(Spotify.Redirect);Tell("Copied "+Spotify.Redirect);},"copy",false,40);
            spotifyDash.Outline=spotifyCopy.Outline=UI.Edge;
            spotifyDash.BackColor=spotifyCopy.BackColor=UI.Panel;
            Tip(spotifyCopy,Spotify.Redirect);
            Action changed=()=>{
                try { if(IsHandleCreated && !IsDisposed) BeginInvoke((Action)(()=>{RefreshLinks();SelectCap(board.Selected);})); }
                catch(InvalidOperationException) { }
            };
            Spotify.Changed+=changed;
            FormClosed+=(s,e)=>{Spotify.Changed-=changed;if(signIn!=null) signIn.Cancel();};
            // A saved sign-in through another app means the user brought their own.
            if(!String.IsNullOrEmpty(Spotify.ClientId) && Spotify.ClientId!=Spotify.BuiltIn) {
                spotifyId.Text=Spotify.ClientId;
                spotifyOwn.Selected=true;
            }
            RefreshLinks();
        }
        void ArrangeLinks() {
            if(linksPage==null) return;
            float w=Math.Min(linksPage.Width/UI.S-56,780),y=70;
            bool setup=!Spotify.Connected,shared=Spotify.BuiltIn!="";
            spotifyAction.Left=UI.Px(w-14)-spotifyAction.Width;
            spotifyState.Width=Math.Max(UI.Px(80),spotifyAction.Left-spotifyState.Left-UI.Px(12));
            if(setup) {
                spotifyHelp.Bounds=UI.Px(20,y,w-40,66);
                y+=74;
                if(shared) { spotifyOwn.Top=UI.Px(y);y+=50; }
                if(OwnApp) {
                    spotifyLabel.Top=UI.Px(y);
                    spotifyCopy.Left=UI.Px(w-20)-spotifyCopy.Width;
                    spotifyDash.Left=spotifyCopy.Left-UI.Px(8)-spotifyDash.Width;
                    spotifyCopy.Top=spotifyDash.Top=UI.Px(y+24);
                    spotifyId.Bounds=UI.Px(20,y+24,Math.Max(120,spotifyDash.Left/UI.S-28),40);
                    y+=78;
                }
                y+=4;
            } else y=66;
            spotifyCard.Bounds=UI.Px(28,88,w,y);
        }
        void RefreshLinks() {
            if(linksPage==null) return;
            bool busy=signIn!=null,on=Spotify.Connected,own=OwnApp;
            spotifyState.Text=busy?"Waiting for you to approve KBHub in your browser.":
                on?"Connected as "+Spotify.Account+". Choose Spotify account in the roller's App volume menu.":"Not connected";
            spotifyState.ForeColor=on&&!busy?UI.Green:UI.Sub;
            spotifyAction.Text=busy?"Cancel":on?"Disconnect":"Connect";
            spotifyAction.Primary=!busy&&!on;
            spotifyAction.Enabled=busy||on||!own||spotifyId.Text.Trim().Length>=16;
            spotifyAction.Invalidate();
            spotifyHelp.Text=own?OwnHelp:SharedHelp;
            spotifyHelp.Visible=!on;
            spotifyOwn.Visible=!on&&Spotify.BuiltIn!="";
            spotifyOwn.Enabled=!busy;
            spotifyLabel.Visible=spotifyId.Visible=spotifyDash.Visible=spotifyCopy.Visible=!on&&own;
            spotifyId.Enabled=!busy;
            ArrangeLinks();
        }
        async void SpotifyAction() {
            if(signIn!=null) { signIn.Cancel();return; }
            if(Spotify.Connected) {
                if(Sheet.Confirm(this,"Disconnect Spotify?","KBHub forgets this sign-in. Keys set to Spotify volume stay assigned and work again after you reconnect.","Disconnect",true))
                    Spotify.Disconnect();
                return;
            }
            var attempt=signIn=new CancellationTokenSource();
            RefreshLinks();
            try {
                await Spotify.Connect(OwnApp?spotifyId.Text:Spotify.BuiltIn,attempt.Token);
                if(!IsDisposed) Tell("Spotify connected as "+Spotify.Account+".");
            } catch(OperationCanceledException) {
            } catch(Exception ex) {
                if(!IsDisposed) Fail(ex.Message);
            } finally {
                attempt.Dispose();
                if(signIn==attempt) signIn=null;
                if(!IsDisposed) RefreshLinks();
            }
        }
    }
}
