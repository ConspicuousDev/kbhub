using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace KBHub {
    static class Combo {
        // Low nine bits store the virtual key, including our extended Enter.
        public static int Slot(int key,int mask) { return key | (mask<<9); }
        public static int Bit(int key) {
            switch(key) {
                case 162: case 163:return 1;
                case 160: case 161:return 2;
                case 164: case 165:return 4;
                case 91: case 92:return 8;
                default:return 0;
            }
        }
        public static readonly int[] Sides={162,163,160,161,164,165,91,92};
        public static readonly string[] Labels={"Ctrl","Shift","Alt","Win"};
        public static string Name(int mask) {
            return mask==0 ? "Base" : String.Join(" + ",Labels.Where((s,i)=>(mask&(1<<i))!=0));
        }
    }
    sealed class Step {
        public int Key,Mask,Wait;
    }
    [DataContract]
    sealed class Macro {
        [DataMember] public string Name;
        [DataMember] public string Script;
        public Step[] Steps;
        public void Compile() {
            if(String.IsNullOrWhiteSpace(Name) || Name.Length>36 || Name.Any(Char.IsControl) ||
                String.IsNullOrWhiteSpace(Script) || Script.Length>4096)
                throw new FormatException("Enter a name and at least one step.");
            var steps=new List<Step>();
            int line=0, duration=0;
            foreach(var raw in Script.Split(new[]{'\n'})) {
                line++;
                var text=raw.Trim();
                if(text=="") continue;
                string error="Check line "+line+". ";
                if(text.StartsWith("Wait ",StringComparison.OrdinalIgnoreCase)) {
                    int ms;
                    if(!int.TryParse(text.Substring(5),out ms) || ms<1 || ms>10000)
                        throw new FormatException(error+"Use Wait followed by 1–10000 milliseconds.");
                    duration+=ms;
                    steps.Add(new Step {Wait=ms});
                    continue;
                }
                var step=new Step();
                while(true) {
                    int plus=text.IndexOf('+');
                    if(plus<1) break;
                    int i=Array.FindIndex(Combo.Labels,s=>s.Equals(text.Substring(0,plus).Trim(),StringComparison.OrdinalIgnoreCase));
                    if(i<0) break;
                    step.Mask|=1<<i;
                    text=text.Substring(plus+1).Trim();
                }
                var k=Layouts.Keys.Values.FirstOrDefault(c=>c.Label.Equals(text,StringComparison.OrdinalIgnoreCase));
                if(k==null || Combo.Bit(k.Code)!=0)
                    throw new FormatException(error+"Choose a key from the list. Use modifiers with a key, such as Ctrl+C.");
                step.Key=k.Code;
                steps.Add(step);
            }
            if(steps.Count>100 || duration>30000 || !steps.Any(s=>s.Key!=0))
                throw new FormatException("Use 1–100 steps with at least one key and up to 30 seconds of waits.");
            Steps=steps.ToArray();
        }
    }
}
