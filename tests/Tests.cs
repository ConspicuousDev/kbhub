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
    public static void Main() {
        CheckUpdates();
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
