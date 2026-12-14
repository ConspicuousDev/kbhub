using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Collections.Generic;

namespace KBHub {
    [DataContract]
    sealed class Profile {
        [DataMember] public int Version=1;
        [DataMember] public string Name="Default";
        [DataMember] public Dictionary<int,int> Bindings=new Dictionary<int,int>();
        [DataMember] public Dictionary<int,Macro> Macros=new Dictionary<int,Macro>();
        [DataMember] public Dictionary<int,string> AudioApps=new Dictionary<int,string>();
        public string FilePath;
        public string Target(int id) { return Audio.IsVolume(id)?(id==Audio.Raise?"App volume up":"App volume down"):id<0 ? Macros[id].Name : Layouts.Name(id); }
        // Slot 0 stores the macro without assigning it to a key.
        public void SaveMacro(int id,Macro macro,int slot) {
            var old=Macros;
            Macros=new Dictionary<int,Macro>(old);
            if(id==0) { id=-1; while(Macros.ContainsKey(id)) id--; }
            Macros[id]=macro;
            try { if(slot==0) Write(FilePath); else Assign(slot,id); }
            catch { Macros=old; throw; }
        }
        public void DeleteMacro(int id) {
            var old=Macros;
            Macros=new Dictionary<int,Macro>(old);
            Macros.Remove(id);
            try { AssignMany(Bindings.Where(p=>p.Value==id).ToDictionary(p=>p.Key,p=>p.Key)); }
            catch { Macros=old; throw; }
        }
        public override string ToString() { return Name; }

        public void Validate() {
            if(Version==1 && Macros==null) Macros=new Dictionary<int,Macro>();
            if(Version<3 && AudioApps==null) AudioApps=new Dictionary<int,string>();
            if((Version<1 || Version>4) || AudioApps==null || Macros==null || Macros.Count>64 ||
               Macros.Any(p=>p.Key>=0 || p.Value==null) || String.IsNullOrWhiteSpace(Name) || Name.Length>48 ||
               Name.Any(Char.IsControl) || Bindings==null ||
               Bindings.Any(p=> p.Key<0 || p.Key>=8192 || !Layouts.Keys.ContainsKey(p.Key&511) ||
                  (Audio.IsVolume(p.Value)?!AudioApps.ContainsKey(p.Key):p.Value!=0 && !Macros.ContainsKey(p.Value) && p.Value!=Remapper.ScrollUp && p.Value!=Remapper.ScrollDown && !Layouts.Keys.ContainsKey(p.Value))))
                throw new InvalidDataException("Invalid or unsupported KBHub profile.");
            foreach(var app in AudioApps) {
                int id;
                if(!Bindings.TryGetValue(app.Key,out id) || !Audio.IsVolume(id) ||
                   String.IsNullOrWhiteSpace(app.Value) || app.Value.Length>255 ||
                   app.Value.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || app.Value.Contains("/") || app.Value.IndexOf((char)92)>=0)
                    throw new InvalidDataException("Invalid audio application.");
            }
            foreach(var macro in Macros.Values) macro.Compile();
            if(Macros.Values.Select(m=>m.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=Macros.Count)
                throw new InvalidDataException("Choose a unique macro name.");
        }
        public static Profile Read(string file) {
            using(var f=File.OpenRead(file)) {
                if(f.Length>2097152) throw new InvalidDataException("Profile exceeds 2 MB.");
                var p=(Profile)new DataContractJsonSerializer(typeof(Profile)).ReadObject(f);
                if(p==null) throw new InvalidDataException("Empty profile.");
                p.Validate();
                return p;
            }
        }
        public void Write(string file) {
            if(Macros.Count!=0 || Bindings.Keys.Any(k=>k>=512)) Version=2;
            if(AudioApps.Count>0) Version=3;
            if(Macros.Values.Any(m=>m.Extended)) Version=4;
            Validate();
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))
                {
                    new DataContractJsonSerializer(typeof(Profile)).WriteObject(f,this);
                    if(f.Length>2097152) throw new InvalidDataException("Profile exceeds 2 MB.");
                }
                if(File.Exists(file)) File.Replace(temp,file,null);
                else File.Move(temp,file);
            } finally { if(File.Exists(temp)) File.Delete(temp); }
        }
        public void Assign(int source,int target) {
            AssignMany(new Dictionary<int,int> { {source,target} });
        }
        public void AssignMany(Dictionary<int,int> changes,string audioApp=null) {
            var oldApps=AudioApps;
            AudioApps=new Dictionary<int,string>(oldApps);
            var old=Bindings;
            Bindings=new Dictionary<int,int>(old);
            foreach(var change in changes) {
                AudioApps.Remove(change.Key);
                if(Audio.IsVolume(change.Value) && audioApp!=null) AudioApps[change.Key]=audioApp;
                if(change.Value==change.Key) Bindings.Remove(change.Key);
                else Bindings[change.Key]=change.Value;
            }
            try { Write(FilePath); }
            catch { Bindings=old; AudioApps=oldApps; throw; }
        }
    }
}
