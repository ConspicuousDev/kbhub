using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using KBHub;

static class Tests {
    static void Assert(bool condition) {
        if(!condition) throw new Exception("Assertion failed.");
    }
    static void CheckLayout(Model model,int expected) {
        var caps=Layouts.Build(model);
        Assert(caps.Count==expected && caps.Select(c=>c.Code).Distinct().Count()==expected);
        foreach(var a in caps) {
            Assert(a.Code<0 || Layouts.Keys.ContainsKey(a.Code));
            foreach(var b in caps) if(a!=b) Assert(!a.Box.IntersectsWith(b.Box));
        }
    }
    static void CheckUpdates() {
        const string digest="sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
        Func<string,Stream> bytes=s=>new MemoryStream(System.Text.Encoding.UTF8.GetBytes(s));
        Func<string,string> release=tag=>"{'tag_name':'"+tag+"','assets':[{'name':'KBHub-Setup-x64.exe','size':3,'digest':'"+digest+"'}]}";
        Func<string,Updates.Release> parse=json=>Updates.Parse(bytes(json.Replace((char)39,(char)34)));
        Assert(parse(release("v"+Updates.VersionName))==null);
        Assert(parse(release("v0.1.0"))==null);
        Assert(parse("{'prerelease':true}")==null && parse("{'draft':true}")==null);
        var info=parse(release("v99.0.0"));
        Assert(info.Setup.Size==3);
        using(var output=new MemoryStream()) Updates.CopyVerified(bytes("abc"),output,info.Setup);
        foreach(string bad in new[]{"abd","ab","abcd"}) {
            try { Updates.CopyVerified(bytes(bad),new MemoryStream(),info.Setup); throw new Exception("Invalid installer accepted"); }
            catch(InvalidDataException) {}
        }
        foreach(string bad in new[]{release("v99.0.0").Replace(digest,""),release("v99.0.0").Replace("KBHub-Setup","Other"),release("v99.0.0/other")}) {
            try { parse(bad); throw new Exception("Invalid release accepted"); }
            catch(InvalidDataException) {}
        }
        Console.WriteLine("Stable release selection and installer verification passed.");
    }
    static void Pump(int ms) {
        var end=DateTime.UtcNow.AddMilliseconds(ms);
        while(DateTime.UtcNow<end) { System.Windows.Forms.Application.DoEvents();System.Threading.Thread.Sleep(2); }
    }
    // Timing checks wait for the outcome instead of assuming how fast the machine is.
    static bool Until(Func<bool> done,int ms=4000) {
        var end=DateTime.UtcNow.AddMilliseconds(ms);
        while(!done() && DateTime.UtcNow<end) { System.Windows.Forms.Application.DoEvents();System.Threading.Thread.Sleep(2); }
        return done();
    }
    static Macro Build(string script,int mode=0,int repeat=0) {
        var m=new Macro {Name="Test",Script=script,Mode=mode,Repeat=repeat};
        m.Compile();
        return m;
    }
    static void CheckMacros() {
        var parsed=Build("Down L_Shift\nA\nWait 20\nUp L_Shift".Replace('_',' '));
        Assert(parsed.Steps.Length==4 && parsed.Steps[0].Dir==1 && parsed.Steps[0].Key==160 && parsed.Steps[3].Dir==2 && parsed.Extended);
        Assert(!Build("Ctrl+C").Extended && Build("Ctrl+C",Macro.Toggle).Extended);
        Assert(Macro.Write(parsed.Steps).Replace("\r","")=="Down L Shift\nA\nWait 20\nUp L Shift");
        foreach(string bad in new[]{"L Shift","Down Nothing","Up"}) {
            try { Build(bad); throw new Exception("Bad step accepted"); } catch(FormatException) {}
        }
        try { Build("A",3); throw new Exception("Bad trigger accepted"); } catch(FormatException) {}

        var rec=new Recorder();
        Assert(!rec.Feed(65,true,0) && !rec.Feed(7,false,0));
        Assert(rec.Feed(162,false,0) && rec.Feed(67,false,50) && !rec.Feed(67,false,80) && rec.Feed(67,true,120) && rec.Feed(162,true,200));
        Assert(rec.Feed(91,false,300) && rec.Feed(91,true,350));
        var taps=rec.Build(false);
        Assert(taps.Count==3 && taps[0].Key==67 && taps[0].Mask==1 && taps[0].Dir==0 && taps[1].Key==91 && taps[1].Dir==1 && taps[2].Dir==2);
        var timed=rec.Build(true);
        Assert(timed.Count==11 && timed[0].Dir==1 && timed[1].Wait==50 && timed[4].Dir==2 && timed[4].Key==67 && timed[7].Wait==100);
        Build(Macro.Write(taps));Build(Macro.Write(timed));

        string events="";
        using(var r=new Remapper((key,up)=>{events+=key+(up?"-":"+");return true;})) {
            // Keys a macro leaves held are released when it ends or is cancelled.
            r.Macros[-1]=Build("Down A\nB");
            r.Macros[-2]=Build("Down A\nWait 5000\nUp A");
            r.Map[112]=-1;r.Map[113]=-2;
            Assert(r.Process(112,0,0) && r.Process(112,128,0) && events=="65+66+66-65-");
            events="";
            Assert(r.Process(113,0,0) && events=="65+" && r.Playing);
            r.Cancel();
            Assert(events=="65+65-" && !r.Playing);
            r.Process(113,128,0);

            // Toggle repeats until the next press.
            r.Macros[-3]=Build("C",Macro.Toggle,20);
            r.Map[114]=-3;
            events="";
            Assert(r.Process(114,0,0) && r.Process(114,128,0) && events=="67+67-" && r.Looping);
            Assert(Until(()=>events.Length>=18) && r.Looping);
            Assert(r.Process(114,0,0) && !r.Looping && r.Process(114,128,0));
            string stopped=events;
            Pump(120);
            Assert(events==stopped);

            // Hold repeats while the key is down and finishes the run in progress.
            r.Macros[-4]=Build("Down D\nWait 40\nUp D",Macro.Hold,20);
            r.Map[115]=-4;
            events="";
            Assert(r.Process(115,0,0) && r.Process(115,0,0) && events=="68+" && r.Looping);
            Assert(Until(()=>events.Length>=18) && r.Looping);
            Assert(r.Process(115,128,0) && !r.Looping);
            Assert(Until(()=>!r.Playing) && events.EndsWith("68-") && events.Length%6==0);
            stopped=events;
            Pump(120);
            Assert(events==stopped);

            // Esc stops a repeating macro.
            events="";
            r.Process(114,0,0);r.Process(114,128,0);
            Assert(r.Looping && r.Process(27,0,0) && !r.Looping);
            r.Process(27,128,0);
        }
        Console.WriteLine("Macro steps, recording and trigger modes passed.");
    }
    // Roller turns reach Spotify as one request per burst, built on the level it last reported.
    static void CheckSpotify() {
        var calls=new List<string>();
        var shown=new List<string>();
        int limit=0;
        Action<string,string> watch=(app,level)=>{ lock(shown) shown.Add(app+" "+level); };
        var transport=Spotify.Send;
        Spotify.Send=(method,url,bearer,form)=>{
            lock(calls) calls.Add(method+" "+url.Substring(url.LastIndexOf('/')+1));
            if(url.EndsWith("/api/token")) return new Spotify.Reply {Status=200,Body="{\"access_token\":\"a\",\"expires_in\":3600}"};
            if(bearer!="a") return new Spotify.Reply {Status=401};
            if(method=="GET") return new Spotify.Reply {Status=200,Body="{\"device\":{\"volume_percent\":50,\"supports_volume\":true}}"};
            if(limit>0) return new Spotify.Reply {Status=429,RetryAfter=limit};
            return new Spotify.Reply {Status=204};
        };
        Audio.Feedback+=watch;
        try {
            Func<int> sent=()=>{ lock(calls) return calls.Count; };
            Func<int> told=()=>{ lock(shown) return shown.Count; };
            Spotify.Quiet=250;Spotify.MaxWait=1000;
            Spotify.Seed("client","refresh");
            for(int i=0;i<10;i++) Audio.Queue(Spotify.Target,1);
            Assert(Until(()=>told()==1));
            lock(calls) Assert(String.Join(",",calls)=="POST token,GET player,PUT volume?volume_percent=70");
            lock(shown) Assert(shown[0]=="Spotify 70%");
            // The next burst reuses the known level and previews it at once.
            Audio.Queue(Spotify.Target,-1);
            lock(shown) Assert(shown.Count==2 && shown[1]=="Spotify 68%");
            for(int i=0;i<4;i++) Audio.Queue(Spotify.Target,-1);
            Assert(Until(()=>sent()==4));
            System.Threading.Thread.Sleep(400);
            lock(calls) Assert(calls.Count==4 && calls[3]=="PUT volume?volume_percent=60");
            // A steady spin still sends within the maximum wait, and never more than one request per window.
            lock(calls) calls.Clear();
            Spotify.Quiet=150;Spotify.MaxWait=300;
            for(int i=0;i<60;i++) { Audio.Queue(Spotify.Target,1);System.Threading.Thread.Sleep(20); }
            Assert(Until(()=>{ lock(calls) return calls.Count>0 && calls[calls.Count-1]=="PUT volume?volume_percent=100"; }));
            System.Threading.Thread.Sleep(400);
            lock(calls) Assert(calls.Count>=2 && calls.Count<=12);
            // After a rate limit nothing is sent until Spotify's wait has passed.
            limit=30;
            lock(shown) shown.Clear();
            Audio.Queue(Spotify.Target,-1);
            Assert(Until(()=>{ lock(shown) return shown.Exists(t=>t.Contains("limiting")); }));
            lock(calls) calls.Clear();
            lock(shown) shown.Clear();
            Audio.Queue(Spotify.Target,-1);
            Assert(Until(()=>told()==1));
            lock(calls) Assert(calls.Count==0);
            lock(shown) Assert(shown[0].Contains("limiting"));
            Spotify.Seed(null,null);
            Audio.Queue(Spotify.Target,1);
            Assert(Until(()=>{ lock(shown) return shown[shown.Count-1].Contains("Not connected"); }));
            lock(calls) Assert(calls.Count==0);
        } finally { Audio.Feedback-=watch;Spotify.Send=transport;Spotify.Seed(null,null); }
        Console.WriteLine("Spotify volume batching and rate limits passed.");
    }
    public static void Main() {
        CheckUpdates();
        CheckSpotify();
        string events="";
        using(var r=new Remapper((key,up)=>{ events+=key+(up?"-":"+"); return true; })) {
            r.Map[175]=176;
            Assert(!r.Route(175,true) && !r.Route(65,false));
            Assert(r.Route(175,false));
            r.Map[175]=177;
            Assert(r.Route(175,true));
            Assert(r.Route(175,false));
        }
        Assert(events=="176+176-177+177-");
        events="";
        using(var r=new Remapper((key,up)=>{ events+=key+(up?"-":"+"); return true; })) {
            r.Map[175]=176;
            r.Map[174]=Remapper.ScrollDown;
            Assert(!r.Process(175,16,Remapper.OwnTag));
            Assert(!r.Process(65,16,0));
            Assert(r.Process(175,16,0) && r.Process(175,144,0));
            Assert(r.Process(174,1,0) && r.Process(174,129,0));
            Assert(!r.Process(174,16,Remapper.OwnTag));
            Assert(events=="176+176-1002+1002-");
        }
        using(var r=new Remapper((key,up)=>false)) {
            r.Map[175]=176;
            bool failed=false; r.Failed+=error=>failed=true;
            Assert(!r.Process(175,0,0) && failed);
        }
        events="";
        using(var r=new Remapper((key,up)=>{events+=key+(up?"-":"+"); return true;})) {
            r.Map[175]=176;
            r.Map[Combo.Slot(175,1)]=Remapper.ScrollUp;
            r.Map[Combo.Slot(175,3)]=179;
            Assert(!r.Process(162,0,0));
            Assert(r.Process(175,16,0) && r.Process(175,144,0));
            Assert(events=="162-1001+162+");
            events="";
            Assert(!r.Process(161,0,0));
            Assert(r.Process(175,0,0));
            Assert(events.Contains("179+179-") && events.Contains("161-") && events.Contains("162-"));
            r.Process(162,128,0);
            Assert(r.Process(175,128,0));
            events="";
            Assert(r.Process(175,0,0) && r.Process(175,128,0));
            Assert(events=="176+176-");
            r.Process(161,128,0);
            var m=new Macro {Name="Select",Script="Ctrl+A\r\nCtrl+C"};
            m.Compile();
            r.Macros[-1]=m;
            r.Map[65]=-1;
            events="";
            Assert(r.Process(65,0,0) && r.Process(65,0,0) && r.Process(65,128,0));
            Assert(events=="162+65+65-162-162+67+67-162-");
            Assert(!r.Process(65,16,Remapper.OwnTag));
        }
        CheckMacros();
        var sessions=new Dictionary<string,float>{{"Spotify",.50f},{"Discord",.70f},{"Game",.80f}};
        var changes=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        using(var r=new Remapper((key,up)=>{throw new Exception("Unexpected global volume key");})) {
            r.SendAudio=(app,ticks)=>changes[app]=ticks;
            r.Map[175]=Audio.Raise;
            r.AudioApps[175]="spotify";
            r.Map[Combo.Slot(175,1)]=Audio.Lower;
            r.AudioApps[Combo.Slot(175,1)]="Other";
            Assert(r.Process(175,16,0) && r.Process(175,144,0));
            r.Process(162,0,0);
            Assert(r.Process(175,0,0) && r.Process(175,128,0));
            Assert(changes["Other"]==-1 && changes["Spotify"]==1);
            foreach(string key in sessions.Keys.ToArray())
                Audio.Apply(changes,key,()=>sessions[key],value=>sessions[key]=value);
            Assert(Math.Abs(sessions["Spotify"]-.52f)<.00001f && sessions["Discord"]==.70f && sessions["Game"]==.80f);
            Assert(Audio.Adjust(.99f,2)==1f && Audio.Adjust(.01f,-2)==0f);
        }
        events="";
        using(var r=new Remapper((key,up)=>{events+=key+(up?"-":"+");return true;})) {
            r.Map[174]=Remapper.ScrollDown;
            r.Map[Combo.Slot(174,1)]=Audio.Lower;
            r.AudioApps[Combo.Slot(174,1)]="chrome";
            r.SendAudio=(app,delta)=>events+=app+delta;
            Assert(r.Process(174,16,0));
            r.Process(162,0,0);
            Assert(r.Process(174,16,0) && r.Process(174,144,0));
            Assert(events=="1002+1002-chrome-1");
            Assert(Audio.Normalize("chrome.exe")=="chrome");
        }
        Assert(Audio.Coincides(50,-1,.5f,.48f));
        Assert(!Audio.Coincides(120,-1,.5f,.48f));
        Assert(!Audio.Coincides(20,1,.5f,.48f));
        Assert(!Audio.Coincides(20,-1,.5f,.40f));
        Assert(!Audio.Coincides(20,0,.5f,.48f));
        CheckLayout(Logitech.Rapid,95);
        CheckLayout(Model.Generic,110);
        string dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString())).FullName;
        try {
            var p=new Profile {Name="Edição",FilePath=Path.Combine(dir,"main.json")};
            p.Write(p.FilePath);
            p.Assign(175,176);
            p.Assign(20,0);
            string backup=Path.Combine(dir,"backup.json");
            p.Write(backup);
            p.Assign(175,175);
            Assert(!Profile.Read(p.FilePath).Bindings.ContainsKey(175));
            var copy=Profile.Read(backup);
            Assert(copy.Name==p.Name && copy.Bindings[175]==176 && copy.Bindings[20]==0 && copy.FilePath==null);
            p.AssignMany(new System.Collections.Generic.Dictionary<int,int> {
                {174,Remapper.ScrollDown},{175,Remapper.ScrollUp}
            });
            var scroll=Profile.Read(p.FilePath);
            Assert(scroll.Bindings[174]==Remapper.ScrollDown && scroll.Bindings[175]==Remapper.ScrollUp);
            try { p.Assign(99,999); throw new Exception("Accepted invalid binding"); }
            catch(InvalidDataException) { Assert(!p.Bindings.ContainsKey(99)); }
            p.AssignMany(new Dictionary<int,int>{{175,Audio.Raise},{174,Audio.Lower}},"Spotify");
            var music=Profile.Read(p.FilePath);
            Assert(music.Version==3 && music.AudioApps[175]=="Spotify" && music.AudioApps[174]=="Spotify");
            p.Assign(175,175);
            Assert(!p.AudioApps.ContainsKey(175) && p.AudioApps.ContainsKey(174));
            p.Assign(174,174);
            var macro=new Macro { Name="Copy",Script="Ctrl+C\nWait 100\nCtrl+V" };
            int slot=Combo.Slot(174,15);
            p.SaveMacro(0,macro,slot);
            var loaded=Profile.Read(p.FilePath);
            Assert(loaded.Version==2 && loaded.Macros[loaded.Bindings[slot]].Steps[1].Wait==100);
            loaded.FilePath=p.FilePath;
            loaded.DeleteMacro(loaded.Bindings[slot]);
            Assert(!Profile.Read(p.FilePath).Bindings.ContainsKey(slot));
            p.SaveMacro(0,new Macro {Name="Spam",Script="Down A\nWait 30\nUp A",Mode=Macro.Hold,Repeat=80},Combo.Slot(65,1));
            var modern=Profile.Read(p.FilePath);
            var spam=modern.Macros.Values.Single(m=>m.Name=="Spam");
            Assert(modern.Version==4 && spam.Mode==Macro.Hold && spam.Repeat==80 && spam.Steps[0].Dir==1);
            p.DeleteMacro(p.Bindings[Combo.Slot(65,1)]);
            try { p.SaveMacro(0,new Macro {Name="Invalid",Script="Wait -1"},slot); throw new Exception("Bad macro accepted"); }
            catch(FormatException) { Assert(p.Macros.Count==1 && p.Bindings[slot]==-1); }
            File.WriteAllText(backup,"{\"Name\":\"Legacy\",\"Version\":1,\"Bindings\":[{\"Key\":175,\"Value\":176}]}");
            Assert(Profile.Read(backup).Bindings[175]==176);
            File.WriteAllText(backup,"{\"Name\":\"Invalid\",\"Version\":2,\"Bindings\":[]}");
            try { Profile.Read(backup); throw new Exception("Accepted unknown version"); }
            catch(InvalidDataException) {}
            Console.WriteLine("Audio isolation, input routing, combinations, macros, layouts and profiles passed.");
        } finally { Directory.Delete(dir,true); }
    }
}
