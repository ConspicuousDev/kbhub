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
        public string FilePath;
        public override string ToString() { return Name; }

        public void Validate() {
            if(Version!=1 || String.IsNullOrWhiteSpace(Name) || Name.Length>48 ||
               Name.Any(Char.IsControl) || Bindings==null ||
               Bindings.Any(p=> !Layouts.Keys.ContainsKey(p.Key) ||
                  (p.Value!=0 && p.Value!=Remapper.ScrollUp && p.Value!=Remapper.ScrollDown && !Layouts.Keys.ContainsKey(p.Value))))
                throw new InvalidDataException("Invalid or unsupported KBHub profile.");
        }
        public static Profile Read(string file) {
            using(var f=File.OpenRead(file)) {
                if(f.Length>65536) throw new InvalidDataException("Profile exceeds 64 KB.");
                var p=(Profile)new DataContractJsonSerializer(typeof(Profile)).ReadObject(f);
                if(p==null) throw new InvalidDataException("Empty profile.");
                p.Validate();
                return p;
            }
        }
        public void Write(string file) {
            Validate();
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))
                    new DataContractJsonSerializer(typeof(Profile)).WriteObject(f,this);
                if(File.Exists(file)) File.Replace(temp,file,null);
                else File.Move(temp,file);
            } finally { if(File.Exists(temp)) File.Delete(temp); }
        }
        public void Assign(int source,int target) {
            AssignMany(new Dictionary<int,int> { {source,target} });
        }
        public void AssignMany(Dictionary<int,int> changes) {
            var old=Bindings;
            Bindings=new Dictionary<int,int>(old);
            foreach(var change in changes) {
                if(change.Value==change.Key) Bindings.Remove(change.Key);
                else Bindings[change.Key]=change.Value;
            }
            try { Write(FilePath); }
            catch { Bindings=old; throw; }
        }
    }
}
