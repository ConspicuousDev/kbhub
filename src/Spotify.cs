using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace KBHub {
    // Controls the volume of the signed-in Spotify account's active device through the Spotify Web API.
    // Used for players that have no audio session of their own, such as a browser tab.
    static class Spotify {
        // Stored as the audio app of a binding in place of an executable name.
        public const string Target="@spotify";
        public const string Label="Spotify";
        public const string Redirect="http://127.0.0.1:43917/callback";
        public const string Dashboard="https://developer.spotify.com/dashboard";
        // Client ID of the Spotify app that ships with KBHub. Spotify limits such an app to the
        // few accounts its owner has added, so everyone else connects with an app of their own.
        // Leave empty to always ask for a Client ID.
        internal static string BuiltIn="";
        const string Accounts="https://accounts.spotify.com";
        const string Api="https://api.spotify.com/v1";
        const int Port=43917;

        internal struct Reply { public int Status,RetryAfter; public string Body; }
        // method, url, bearer token or null, form body or null
        internal static Func<string,string,string,string,Reply> Send=Http;
        // Roller turns are merged until the roller has rested for Quiet ms, or MaxWait ms have passed.
        internal static int Quiet=180,MaxWait=600;
        const int Step=2;

        [DataContract] class Token {
            [DataMember(Name="access_token")] public string Access;
            [DataMember(Name="refresh_token")] public string Refresh;
            [DataMember(Name="expires_in")] public int Seconds;
        }
        [DataContract] class Device {
            [DataMember(Name="volume_percent")] public int? Volume;
            [DataMember(Name="supports_volume")] public bool Adjustable;
        }
        [DataContract] class Player { [DataMember(Name="device")] public Device Device; }
        [DataContract] class Me {
            [DataMember(Name="display_name")] public string Name;
            [DataMember(Name="id")] public string Id;
        }
        static T Parse<T>(string json) where T:class {
            if(String.IsNullOrWhiteSpace(json)) return null;
            try {
                using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(json)))
                    return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
            } catch(SerializationException) { return null; }
        }

        static readonly object gate=new object(),wire=new object();
        static string client,refresh,access;
        static DateTime expires;
        public static string Account { get; private set; }
        public static string ClientId { get { return client; } }
        public static bool Connected { get { return refresh!=null; } }
        public static event Action Changed;
        static void Notify() { var changed=Changed; if(changed!=null) changed(); }

        // Sign-in is kept in a file encrypted for the current Windows user.
        static string store;
        public static void Load() {
            store=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KBHub","spotify.dat");
            try {
                if(!File.Exists(store)) return;
                var parts=Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(store),null,DataProtectionScope.CurrentUser)).Split('\n');
                if(parts.Length<3 || parts[1]=="") return;
                client=parts[0];refresh=parts[1];Account=parts[2];
            } catch(Exception) { /* Unreadable sign-in. The user connects again. */ }
        }
        static void Save() {
            if(store==null) return;
            try {
                if(refresh==null) { File.Delete(store);return; }
                Directory.CreateDirectory(Path.GetDirectoryName(store));
                File.WriteAllBytes(store,ProtectedData.Protect(Encoding.UTF8.GetBytes(client+"\n"+refresh+"\n"+Account),null,DataProtectionScope.CurrentUser));
            } catch(Exception) { /* Stays connected until KBHub exits. */ }
        }
        // Tests sign in without a browser or a file.
        internal static void Seed(string id,string token) {
            lock(gate) { client=id;refresh=token;access=null;Account=token==null?null:"Test";level=-1;pending=0;blockedUntil=DateTime.MinValue; }
        }
        public static void Disconnect() {
            lock(gate) { refresh=access=null;Account=null;level=-1;pending=0; }
            Save();Notify();
        }

        static Reply Http(string method,string url,string bearer,string form) {
            ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
            var request=(HttpWebRequest)WebRequest.Create(url);
            request.Method=method;request.Timeout=8000;request.ReadWriteTimeout=8000;
            request.UserAgent="KBHub/"+Updates.VersionName;
            if(bearer!=null) request.Headers["Authorization"]="Bearer "+bearer;
            if(form!=null) {
                var bytes=Encoding.UTF8.GetBytes(form);
                request.ContentType="application/x-www-form-urlencoded";
                request.ContentLength=bytes.Length;
                using(var body=request.GetRequestStream()) body.Write(bytes,0,bytes.Length);
            } else if(method!="GET") request.ContentLength=0;
            HttpWebResponse response;
            try { response=(HttpWebResponse)request.GetResponse(); }
            catch(WebException ex) {
                response=ex.Response as HttpWebResponse;
                if(response==null) return new Reply {Status=0,Body=ex.Message};
            }
            using(response) using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)) {
                int wait;
                int.TryParse(response.Headers["Retry-After"],out wait);
                return new Reply {Status=(int)response.StatusCode,Body=reader.ReadToEnd(),RetryAfter=wait};
            }
        }
        static string Url64(byte[] bytes) { return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_'); }
        static string Random(int bytes) {
            var data=new byte[bytes];
            using(var rng=RandomNumberGenerator.Create()) rng.GetBytes(data);
            return Url64(data);
        }

        // Authorization code flow with PKCE. Opens the browser and waits for Spotify to call back on the loopback address.
        public static async Task Connect(string id,CancellationToken cancel) {
            id=(id??"").Trim();
            if(id.Length<16 || id.Length>64 || !id.All(Char.IsLetterOrDigit)) throw new InvalidOperationException("Paste the Client ID from your Spotify app.");
            string verifier=Random(48),state=Random(16),challenge;
            using(var sha=SHA256.Create()) challenge=Url64(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
            var listener=new TcpListener(IPAddress.Loopback,Port);
            try { listener.Start(); }
            catch(SocketException) { throw new InvalidOperationException("Port "+Port+" is in use. Close the program using it and try again."); }
            string code;
            try {
                Process.Start(new ProcessStartInfo(Accounts+"/authorize?response_type=code&client_id="+Uri.EscapeDataString(id)+
                    "&scope="+Uri.EscapeDataString("user-read-playback-state user-modify-playback-state")+
                    "&redirect_uri="+Uri.EscapeDataString(Redirect)+"&state="+state+
                    "&code_challenge_method=S256&code_challenge="+challenge) {UseShellExecute=true});
                code=await Task.Run(()=>Callback(listener,state,cancel));
            } finally { listener.Stop(); }
            var reply=await Task.Run(()=>Send("POST",Accounts+"/api/token",null,"grant_type=authorization_code&code="+Uri.EscapeDataString(code)+
                "&redirect_uri="+Uri.EscapeDataString(Redirect)+"&client_id="+Uri.EscapeDataString(id)+"&code_verifier="+verifier));
            var token=reply.Status==200?Parse<Token>(reply.Body):null;
            if(token==null || token.Access==null || token.Refresh==null) throw new InvalidOperationException("Spotify did not complete the sign-in.");
            var me=await Task.Run(()=>Send("GET",Api+"/me",token.Access,null));
            // Spotify lets anyone sign in to an app, then refuses every request from accounts its owner has not added.
            if(me.Status==403) throw new InvalidOperationException(id==BuiltIn
                ?"This Spotify account has not been added to KBHub's Spotify app. Turn on Use my own app to connect."
                :"Spotify refused this account. Add it under User Management in your Spotify app, then try again.");
            var who=me.Status==200?Parse<Me>(me.Body):null;
            lock(gate) {
                client=id;refresh=token.Refresh;access=token.Access;
                expires=DateTime.UtcNow.AddSeconds(Math.Max(60,token.Seconds)-30);
                Account=who==null?"Spotify account":String.IsNullOrWhiteSpace(who.Name)?who.Id??"Spotify account":who.Name.Replace('\n',' ');
                level=-1;
            }
            Save();Notify();
        }
        // Waits up to three minutes for the browser to return, and answers it with a short page.
        static string Callback(TcpListener listener,string state,CancellationToken cancel) {
            var deadline=DateTime.UtcNow.AddMinutes(3);
            while(true) {
                while(!listener.Pending()) {
                    cancel.ThrowIfCancellationRequested();
                    if(DateTime.UtcNow>deadline) throw new TimeoutException("Spotify sign-in was not finished in time.");
                    Thread.Sleep(100);
                }
                using(var peer=listener.AcceptTcpClient()) {
                    peer.ReceiveTimeout=peer.SendTimeout=3000;
                    var stream=peer.GetStream();
                    string line;
                    try { line=new StreamReader(stream,Encoding.ASCII).ReadLine()??""; } catch(IOException) { continue; }
                    var parts=line.Split(' ');
                    var query=new Dictionary<string,string>();
                    bool ours=parts.Length>1 && parts[0]=="GET" && parts[1].StartsWith("/callback?");
                    if(ours) foreach(string pair in parts[1].Substring(10).Split('&')) {
                        int eq=pair.IndexOf('=');
                        if(eq>0) query[pair.Substring(0,eq)]=Uri.UnescapeDataString(pair.Substring(eq+1));
                    }
                    string got,code=null,problem=null;
                    if(ours && query.TryGetValue("state",out got) && got==state) {
                        if(!query.TryGetValue("code",out code)) problem=query.TryGetValue("error",out got)?got:"no code";
                    } else ours=false;
                    string text=!ours?"This page is not part of a KBHub sign-in.":code!=null?"KBHub is connected to Spotify. You can close this tab.":
                        "Spotify sign-in was not approved. You can close this tab.";
                    var page=Encoding.UTF8.GetBytes("<!doctype html><meta charset=utf-8><title>KBHub</title>"+
                        "<body style='background:#0c0e12;color:#f0f3fa;font:16px Segoe UI,sans-serif;display:grid;place-items:center;height:100vh;margin:0'><p>"+text+"</p>");
                    var head=Encoding.ASCII.GetBytes("HTTP/1.1 "+(ours?"200 OK":"404 Not Found")+"\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: "+page.Length+"\r\nConnection: close\r\n\r\n");
                    try { stream.Write(head,0,head.Length);stream.Write(page,0,page.Length); } catch(IOException) { }
                    if(!ours) continue;
                    if(code==null) throw new InvalidOperationException(problem=="access_denied"?"Spotify sign-in was not approved.":"Spotify sign-in failed: "+problem+".");
                    return code;
                }
            }
        }

        static bool Renew() {
            string id,token;
            lock(gate) { id=client;token=refresh; }
            if(token==null) return false;
            var reply=Send("POST",Accounts+"/api/token",null,"grant_type=refresh_token&refresh_token="+Uri.EscapeDataString(token)+"&client_id="+Uri.EscapeDataString(id));
            var fresh=reply.Status==200?Parse<Token>(reply.Body):null;
            if(fresh==null || fresh.Access==null) {
                // Spotify revoked the sign-in. Anything else is a passing network problem.
                if(reply.Status==400 || reply.Status==401) Disconnect();
                return false;
            }
            bool rotated;
            lock(gate) {
                access=fresh.Access;
                expires=DateTime.UtcNow.AddSeconds(Math.Max(60,fresh.Seconds)-30);
                rotated=fresh.Refresh!=null && fresh.Refresh!=refresh;
                if(rotated) refresh=fresh.Refresh;
            }
            if(rotated) Save();
            return true;
        }
        static Reply Call(string method,string path) {
            string token;
            lock(gate) token=DateTime.UtcNow<expires?access:null;
            if(token==null) {
                if(!Renew()) return new Reply {Status=-1};
                lock(gate) token=access;
            }
            var reply=Send(method,Api+path,token,null);
            if(reply.Status!=401) return reply;
            if(!Renew()) return new Reply {Status=-1};
            lock(gate) token=access;
            return Send(method,Api+path,token,null);
        }

        // Volume
        static int pending,level=-1;
        static long first;
        static DateTime levelAt,blockedUntil;
        static Timer timer;
        static readonly Stopwatch clock=Stopwatch.StartNew();
        static int Clamp(int value) { return Math.Max(0,Math.Min(100,value)); }
        public static void Queue(int ticks) {
            string preview=null;
            lock(gate) {
                if(pending==0) first=clock.ElapsedMilliseconds;
                pending=Math.Max(-50,Math.Min(50,pending+ticks));
                long due=Math.Max(0,Math.Min(Quiet,MaxWait-(clock.ElapsedMilliseconds-first)));
                if(timer==null) timer=new Timer(Flush,null,due,Timeout.Infinite);
                else timer.Change(due,Timeout.Infinite);
                // The overlay follows the roller at once. The request goes out when it rests.
                if(level>=0 && DateTime.UtcNow-levelAt<TimeSpan.FromSeconds(10) && DateTime.UtcNow>=blockedUntil)
                    preview=Clamp(level+pending*Step)+"%";
            }
            if(preview!=null) Audio.Report(Label,preview);
        }
        static void Flush(object unused) {
            lock(wire) {
                int ticks;
                lock(gate) { ticks=pending;pending=0; }
                if(ticks==0) return;
                string result;
                try { result=Apply(ticks); }
                catch(Exception) { result="Spotify could not be reached"; }
                Audio.Report(Label,result);
            }
        }
        static string Apply(int ticks) {
            if(!Connected) return "Not connected. Open Integrations";
            if(DateTime.UtcNow<blockedUntil) return "Spotify is limiting requests. Try again shortly";
            int known;
            lock(gate) known=DateTime.UtcNow-levelAt<TimeSpan.FromSeconds(10)?level:-1;
            if(known<0) {
                var state=Call("GET","/me/player");
                string issue=Problem(state);
                if(issue!=null) return issue;
                var player=Parse<Player>(state.Body);
                if(state.Status==204 || player==null || player.Device==null) return "Nothing is playing";
                if(!player.Device.Adjustable || player.Device.Volume==null) return "This device has no volume control";
                known=player.Device.Volume.Value;
            }
            int target=Clamp(known+ticks*Step);
            var reply=Call("PUT","/me/player/volume?volume_percent="+target);
            string failed=Problem(reply);
            if(failed!=null) { lock(gate) level=-1; return failed; }
            lock(gate) { level=target;levelAt=DateTime.UtcNow; }
            return target+"%";
        }
        static string Problem(Reply reply) {
            if(reply.Status>=200 && reply.Status<300) return null;
            if(reply.Status==-1) return Connected?"Spotify sign-in could not be renewed":"Signed out. Open Integrations";
            if(reply.Status==429) {
                blockedUntil=DateTime.UtcNow.AddSeconds(Math.Max(1,Math.Min(120,reply.RetryAfter)));
                return "Spotify is limiting requests. Try again shortly";
            }
            if(reply.Status==403) return (reply.Body??"").Contains("PREMIUM_REQUIRED")?"Spotify Premium is required":"Spotify refused the volume change";
            if(reply.Status==404) return "No active Spotify device";
            return reply.Status==0?"Spotify could not be reached":"Spotify error "+reply.Status;
        }
    }
}
