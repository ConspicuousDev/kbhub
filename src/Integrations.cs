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
        void BuildLinks() {
            linksPage=new Page();
            Words(linksPage,"Integrations",28,8,400,22,UI.Text,true,34);
            Words(linksPage,"Services KBHub can sign in to and control directly.",28,44,560,13,UI.Sub);
            spotifyCard=new IconCard {Icon="note"};
            linksPage.Controls.Add(spotifyCard);
            Words(spotifyCard,"Spotify",64,12,300,15,UI.Text,true,22);
            spotifyState=Words(spotifyCard,"",64,34,480,12.5f,UI.Sub,false,20);
            spotifyAction=Btn(spotifyCard,"Connect",0,14,136,SpotifyAction,null,false,38);
            spotifyHelp=new Note {TextSize=13,Wrap=true,ForeColor=UI.Sub,
                Text="Controls the volume of whatever your Spotify account is playing, including the web player in a browser tab. "+
                    "Spotify asks each person to use their own app: create one in the developer dashboard with the Web API, "+
                    "add the redirect URI below to it, then paste its Client ID here. Changing volume needs Spotify Premium."};
            spotifyCard.Controls.Add(spotifyHelp);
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
            if(Spotify.ClientId!=null) spotifyId.Text=Spotify.ClientId;
            RefreshLinks();
        }
        void ArrangeLinks() {
            if(linksPage==null) return;
            float w=Math.Min(linksPage.Width/UI.S-56,780);
            bool setup=!Spotify.Connected;
            spotifyCard.Bounds=UI.Px(28,88,w,setup?234:66);
            spotifyAction.Left=UI.Px(w-14)-spotifyAction.Width;
            spotifyState.Width=Math.Max(UI.Px(80),spotifyAction.Left-spotifyState.Left-UI.Px(12));
            spotifyHelp.Bounds=UI.Px(20,70,w-40,66);
            spotifyCopy.Left=UI.Px(w-20)-spotifyCopy.Width;
            spotifyDash.Left=spotifyCopy.Left-UI.Px(8)-spotifyDash.Width;
            spotifyId.Bounds=UI.Px(20,174,Math.Max(120,spotifyDash.Left/UI.S-28),40);
        }
        void RefreshLinks() {
            if(linksPage==null) return;
            bool busy=signIn!=null,on=Spotify.Connected;
            spotifyState.Text=busy?"Waiting for you to approve KBHub in your browser.":
                on?"Connected as "+Spotify.Account+". Choose Spotify account in the roller's App volume menu.":"Not connected";
            spotifyState.ForeColor=on&&!busy?UI.Green:UI.Sub;
            spotifyAction.Text=busy?"Cancel":on?"Disconnect":"Connect";
            spotifyAction.Primary=!busy&&!on;
            spotifyAction.Enabled=busy||on||spotifyId.Text.Trim().Length>=16;
            spotifyAction.Invalidate();
            spotifyHelp.Visible=spotifyLabel.Visible=spotifyId.Visible=spotifyDash.Visible=spotifyCopy.Visible=!on;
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
                await Spotify.Connect(spotifyId.Text,attempt.Token);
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
