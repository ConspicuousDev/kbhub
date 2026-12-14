using System;
using System.IO;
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
    public static void Main() {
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
            Assert(r.Turns==2 && r.LastKey==174 && r.LastResult=="Mapped");
            Assert(events=="176+176-1002+1002-");
        }
        using(var r=new Remapper((key,up)=>false)) {
            r.Map[175]=176;
            Assert(!r.Process(175,0,0) && r.LastResult=="Send failed");
        }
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
            File.WriteAllText(backup,"{\"Name\":\"Invalid\",\"Version\":2,\"Bindings\":[]}");
            try { Profile.Read(backup); throw new Exception("Accepted unknown version"); }
            catch(InvalidDataException) {}
            Console.WriteLine("Input routing, layouts and profiles passed.");
        } finally { Directory.Delete(dir,true); }
    }
}
