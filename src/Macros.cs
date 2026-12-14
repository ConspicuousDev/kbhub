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
        // Dir: 0 taps the key with Mask, 1 presses and holds it, 2 releases it.
        public int Key,Mask,Wait,Dir;
    }
    [DataContract]
    sealed class Macro {
        public const int Once=0,Hold=1,Toggle=2;
        [DataMember] public string Name;
        [DataMember] public string Script;
        // Once runs per press. Hold repeats while the key is down. Toggle repeats until pressed again.
        [DataMember(EmitDefaultValue=false)] public int Mode;
        // Milliseconds between repeats.
        [DataMember(EmitDefaultValue=false)] public int Repeat;
        public Step[] Steps;
        // True when the macro needs a profile format newer than version 3.
        public bool Extended {
            get {
                return Mode!=0 || Repeat!=0 || (Script??"").Split(new[]{'\n'}).Any(l=>
                    l.TrimStart().StartsWith("Down ",StringComparison.OrdinalIgnoreCase) ||
                    l.TrimStart().StartsWith("Up ",StringComparison.OrdinalIgnoreCase));
            }
        }
        public static string Line(Step s) {
            if(s.Wait>0) return "Wait "+s.Wait;
            if(s.Dir!=0) return (s.Dir==1?"Down ":"Up ")+Layouts.Name(s.Key);
            return (s.Mask==0?"":Combo.Name(s.Mask)+" + ")+Layouts.Name(s.Key);
        }
        public static string Write(IEnumerable<Step> steps) { return String.Join(Environment.NewLine,steps.Select(Line)); }
        public void Compile() {
            if(String.IsNullOrWhiteSpace(Name) || Name.Length>36 || Name.Any(Char.IsControl) ||
                String.IsNullOrWhiteSpace(Script) || Script.Length>4096)
                throw new FormatException("Enter a name and at least one step.");
            if(Mode<Once || Mode>Toggle || Repeat<0 || Repeat>10000)
                throw new FormatException("Choose a trigger and a repeat delay up to 10000 milliseconds.");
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
                if(text.StartsWith("Down ",StringComparison.OrdinalIgnoreCase)) { step.Dir=1;text=text.Substring(5).Trim(); }
                else if(text.StartsWith("Up ",StringComparison.OrdinalIgnoreCase)) { step.Dir=2;text=text.Substring(3).Trim(); }
                while(step.Dir==0) {
                    int plus=text.IndexOf('+');
                    if(plus<1) break;
                    int i=Array.FindIndex(Combo.Labels,s=>s.Equals(text.Substring(0,plus).Trim(),StringComparison.OrdinalIgnoreCase));
                    if(i<0) break;
                    step.Mask|=1<<i;
                    text=text.Substring(plus+1).Trim();
                }
                var k=Layouts.Keys.Values.FirstOrDefault(c=>c.Label.Equals(text,StringComparison.OrdinalIgnoreCase));
                if(k==null || step.Dir==0 && Combo.Bit(k.Code)!=0)
                    throw new FormatException(error+"Choose a key from the list. Use modifiers with a key, such as Ctrl+C.");
                step.Key=k.Code;
                steps.Add(step);
            }
            if(steps.Count>100 || duration>30000 || !steps.Any(s=>s.Key!=0))
                throw new FormatException("Use 1–100 steps with at least one key and up to 30 seconds of waits.");
            Steps=steps.ToArray();
        }
    }

    // Turns captured key events into macro steps.
    sealed class Recorder {
        struct Event { public int Key; public bool Up; public long At; }
        readonly List<Event> events=new List<Event>();
        readonly HashSet<int> down=new HashSet<int>();
        public int Count { get { return events.Count; } }
        // Returns false for auto-repeat, unknown keys and releases of keys pressed before recording began.
        public bool Feed(int key,bool up,long ms) {
            if(!Layouts.Keys.ContainsKey(key) || up!=down.Contains(key)) return false;
            if(up) down.Remove(key); else down.Add(key);
            events.Add(new Event {Key=key,Up=up,At=ms});
            return true;
        }
        // With timing, every press, release and pause is kept. Without it, the events
        // collapse into taps that carry the modifiers held at the time.
        public List<Step> Build(bool timing) {
            var steps=new List<Step>();
            if(timing) {
                for(int i=0;i<events.Count;i++) {
                    if(i>0) {
                        long gap=Math.Min(10000,events[i].At-events[i-1].At);
                        if(gap>=5) steps.Add(new Step {Wait=(int)gap});
                    }
                    steps.Add(new Step {Key=events[i].Key,Dir=events[i].Up?2:1});
                }
                return steps;
            }
            int mask=0;
            var used=new HashSet<int>();
            foreach(var e in events) {
                int bit=Combo.Bit(e.Key);
                if(bit==0) {
                    if(e.Up) continue;
                    steps.Add(new Step {Key=e.Key,Mask=mask});
                    foreach(int side in Combo.Sides) if((Combo.Bit(side)&mask)!=0) used.Add(Combo.Bit(side));
                } else if(!e.Up) { mask|=bit;used.Remove(bit); }
                else {
                    mask&=~bit;
                    // A modifier pressed alone, such as Win, stays as its own press and release.
                    if(!used.Contains(bit)) {
                        steps.Add(new Step {Key=e.Key,Dir=1});
                        steps.Add(new Step {Key=e.Key,Dir=2});
                    }
                }
            }
            return steps;
        }
    }
}
