using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Text;

namespace KBHub {
    sealed class Remapper : IDisposable {
        delegate IntPtr Callback(int n,IntPtr message,IntPtr data);
        [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int id,Callback cb,IntPtr module,uint thread);
        [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr handle);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr handle,int n,IntPtr msg,IntPtr data);
        [DllImport("user32.dll")] static extern uint SendInput(uint count,ref Input input,int size);
        [DllImport("user32.dll",EntryPoint="SendInput")] static extern uint Batch(uint count,Input[] inputs,int size);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        // x64 INPUT union includes the larger MOUSEINPUT member.
        [StructLayout(LayoutKind.Explicit,Size=40)]
        struct Input {
            [FieldOffset(0)] public int Type;
            [FieldOffset(8)] public ushort Key;
            [FieldOffset(12)] public int Flags;
            [FieldOffset(16)] public int MouseData;
            [FieldOffset(20)] public int MouseFlags;
            [FieldOffset(24)] public long Tag;
        }
        internal const long OwnTag=0x4B424855;
        internal const int ScrollUp=1001, ScrollDown=1002;
        public Dictionary<int,string> AudioApps=new Dictionary<int,string>();
        internal Action<string,int> SendAudio=Audio.Queue;
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        static bool EditorFocused() {
            uint pid; GetWindowThreadProcessId(GetForegroundWindow(),out pid);
            return pid==GetCurrentProcessId();
        }
        readonly Callback callback;
        IntPtr handle;
        readonly Dictionary<int,int> held=new Dictionary<int,int>();
        public Dictionary<int,int> Map=new Dictionary<int,int>();
        public Dictionary<int,Macro> Macros=new Dictionary<int,Macro>();
        readonly Func<int,bool,bool> send;
        readonly HashSet<int> physical=new HashSet<int>();
        readonly HashSet<int> tapped=new HashSet<int>();
        readonly Queue<Step> pending=new Queue<Step>();
        System.Windows.Forms.Timer timer;
        public bool Playing { get { return timer!=null && timer.Enabled; } }
        public event Action<string> Failed;
        void Report(string error) { if(Failed!=null) Failed(error); }
        int Mask {
            get { int mask=0; foreach(int key in physical) mask|=Combo.Bit(key); return mask; }
        }
        // Keys held down by macro steps, and the macro that is repeating, if any.
        readonly HashSet<int> pressed=new HashSet<int>();
        static readonly Step Again=new Step();
        Macro loop;
        int loopKey;
        public bool Looping { get { return loop!=null; } }
        void Lift() {
            foreach(int key in new List<int>(pressed)) send(key,true);
            pressed.Clear();
        }
        public void Cancel() {
            if(timer!=null) timer.Stop();
            pending.Clear();
            loop=null;
            Lift();
        }
        bool Press(int key,bool up) {
            if(!send(key,up)) return false;
            if(up) pressed.Remove(key); else pressed.Add(key);
            return true;
        }
        void Play() {
            if(timer!=null) timer.Stop();
            while(true) {
                if(pending.Count==0) {
                    // Nothing stays held between runs.
                    Lift();
                    if(loop==null) return;
                    pending.Enqueue(new Step {Wait=Math.Max(20,loop.Repeat)});
                    pending.Enqueue(Again);
                }
                var step=pending.Dequeue();
                if(step==Again) {
                    if(loop!=null) foreach(var next in loop.Steps) pending.Enqueue(next);
                    continue;
                }
                if(step.Wait!=0) {
                    if(timer==null) {
                        timer=new System.Windows.Forms.Timer();
                        timer.Tick+=(s,e)=>Play();
                    }
                    timer.Interval=step.Wait;
                    timer.Start();
                    return;
                }
                if(!(step.Dir==0?Tap(step.Key,step.Mask):Press(step.Key,step.Dir==2))) { Report("Macro output failed"); Cancel(); return; }
            }
        }
        bool Trigger(int id,int key) {
            Macro m;
            if(!Macros.TryGetValue(id,out m)) return false;
            if(loop==m) {
                // A second press ends a toggled macro at once. A held one is already running.
                if(m.Mode==Macro.Toggle) Cancel();
                else loopKey=key;
                return true;
            }
            if(pending.Count+m.Steps.Length>400) { Report("Macro queue full"); return true; }
            if(m.Mode!=Macro.Once) {
                if(loop!=null) Cancel();
                loop=m;loopKey=key;
            }
            foreach(var step in m.Steps) pending.Enqueue(step);
            if(!Playing) Play();
            return true;
        }
        // A held macro finishes the run in progress, then stops.
        void Released(int key) {
            if(loop!=null && loop.Mode==Macro.Hold && loopKey==key) loop=null;
        }
        // Temporarily lift the trigger modifiers so Ctrl + roller mapped to
        // scrolling cannot accidentally zoom. Keep the whole tap in one batch.
        bool Tap(int target,int desired) {
            if(target==0) return true;
            var events=new List<KeyValuePair<int,bool>>();
            Action<int,bool> add=(k,up)=>events.Add(new KeyValuePair<int,bool>(k,up));
            int active=Mask;
            if((active&~desired&12)!=0) { add(232,false); add(232,true); }
            foreach(int k in physical) if((Combo.Bit(k)&desired)==0) add(k,true);
            for(int i=0;i<4;i++) if((desired&~active&(1<<i))!=0) add(Combo.Sides[i*2],false);
            add(target,false);
            if(target!=ScrollUp && target!=ScrollDown) add(target,true);
            for(int i=3;i>=0;i--) if((desired&~active&(1<<i))!=0) add(Combo.Sides[i*2],true);
            foreach(int k in physical) if((Combo.Bit(k)&desired)==0) add(k,false);
            if(!Active) {
                foreach(var e in events) if(!send(e.Key,e.Value)) return false;
                return true;
            }
            var inputs=events.ConvertAll(e=>Packet(e.Key,e.Value)).ToArray();
            return Batch((uint)inputs.Length,inputs,40)==inputs.Length;
        }
        public Remapper() : this(Emit) {}
        internal Remapper(Func<int,bool,bool> output) { callback=Hook; send=output; }
        public bool Active { get { return handle!=IntPtr.Zero; } }
        public void Start() {
            if(Active) return;
            physical.Clear();
            foreach(int k in Combo.Sides) if(GetAsyncKeyState(k)<0) physical.Add(k);
            handle=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
            if(!Active) throw new Win32Exception();
        }
        static bool Emit(int target,bool up) {
            if(target==0) return true;
            if(up && (target==ScrollUp || target==ScrollDown)) return true;
            var input=Packet(target,up);
            return SendInput(1,ref input,40)==1;
        }
        static Input Packet(int target,bool up) {
            if(target==ScrollUp || target==ScrollDown)
                return new Input {MouseData=target==ScrollUp ? 120 : -120,MouseFlags=0x0800};
            bool ext=(target>=33 && target<=46) || (target>=91 && target<=93) ||
                target==111 || target==144 || target==163 || target==165 || target>=173 && target<=179 || target==269;
            return new Input {Type=1,Tag=OwnTag,Key=(ushort)(target&255),Flags=(ext?1:0)|(up?2:0)};
        }
        IntPtr Hook(int n,IntPtr msg,IntPtr data) {
            if(n>=0) {
                int flags=Marshal.ReadInt32(data,8);
                if(Process(Marshal.ReadInt32(data),flags,Marshal.ReadInt64(data,16)))
                    return new IntPtr(1);
            }
            return CallNextHookEx(handle,n,msg,data);
        }
        internal bool Process(int key,int flags,long tag) {
            bool wheel=key==174 || key==175;
            // Some media drivers synthesize volume keys. Ignore our own output and
            // keep other injected keyboard input out of the remapping path.
            if(tag==OwnTag || (!wheel && (flags&16)!=0)) return false;
            if(key==13 && (flags&1)!=0) key=269;
            bool up=(flags&128)!=0;
            if(up) physical.Remove(key);
            if(key==27 && Active && EditorFocused() && !held.ContainsKey(key)) {
                if(!up && Playing) Cancel();
                tapped.Remove(key);
                return false;
            }
            if(key==27 && !up && Playing) { Cancel(); tapped.Add(key); return true; }
            bool handled=Route(key,up);
            if(!handled && !up && Combo.Bit(key)!=0) physical.Add(key);
            return handled;
        }
        // Keep the original destination until release, even when the user edits a held key.
        internal bool Route(int key,bool up) {
            int target;
            if(tapped.Contains(key)) {
                if(up) { tapped.Remove(key);Released(key); }
                else if(key==174 || key==175) tapped.Remove(key);
                else return true;
                if(up) return true;
            }
            // Rollers can deliver another down before the previous up. Resolve
            // each detent against the current modifiers, not the prior action.
            if(!up && (key==174 || key==175) && held.TryGetValue(key,out target)) {
                held.Remove(key);
                if(!held.ContainsValue(target)) send(target,true);
            }
            if(!held.TryGetValue(key,out target)) {
                if(up) return false;
                int mask=Mask&~Combo.Bit(key);
                bool exact=mask!=0 && Map.TryGetValue(Combo.Slot(key,mask),out target);
                if(!exact && !Map.TryGetValue(key,out target)) return false;
                if(Active && (key==174 || key==175))
                    Audio.Turn(Audio.IsVolume(target)?(target==Audio.Raise?1:-1):0);
                if(Audio.IsVolume(target)) {
                    string app;
                    if(AudioApps.TryGetValue(exact?Combo.Slot(key,mask):key,out app))
                        SendAudio(app,target==Audio.Raise?1:-1);
                    tapped.Add(key);
                    return true;
                }
                if(target<0 || exact) {
                    if(!(target<0 ? Trigger(target,key) : Tap(target,0))) { Report("The combination could not run"); return false; }
                    tapped.Add(key);
                    return true;
                }
            }
            if(up) held.Remove(key);
            if(up && held.ContainsValue(target)) return true;
            if(!send(target,up)) { Report("Windows rejected the assignment"); return false; }
            if(!up) held[key]=target;
            return true;
        }
        public void Dispose() {
            if(Active) Audio.Protect(false);
            Cancel();
            if(timer!=null) { timer.Dispose(); timer=null; }
            tapped.Clear();
            physical.Clear();
            if(Active) UnhookWindowsHookEx(handle);
            handle=IntPtr.Zero;
            foreach(int target in held.Values) send(target,true);
            held.Clear();
        }
    }

    // Captures every physical key while a macro is being recorded and keeps it from the rest of the system.
    sealed class KeyWatch : IDisposable {
        delegate IntPtr Callback(int n,IntPtr message,IntPtr data);
        [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int id,Callback cb,IntPtr module,uint thread);
        [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr handle);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr handle,int n,IntPtr msg,IntPtr data);
        readonly Callback callback;
        readonly Action<int,bool> seen;
        IntPtr handle;
        public KeyWatch(Action<int,bool> onKey) {
            seen=onKey;callback=Hook;
            handle=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
            if(handle==IntPtr.Zero) throw new Win32Exception();
        }
        IntPtr Hook(int n,IntPtr msg,IntPtr data) {
            if(n>=0) {
                int key=Marshal.ReadInt32(data),flags=Marshal.ReadInt32(data,8);
                if((flags&16)==0) {
                    if(key==13 && (flags&1)!=0) key=269;
                    seen(key,(flags&128)!=0);
                    return new IntPtr(1);
                }
            }
            return CallNextHookEx(handle,n,msg,data);
        }
        public void Dispose() {
            if(handle!=IntPtr.Zero) UnhookWindowsHookEx(handle);
            handle=IntPtr.Zero;
        }
    }

    static class Devices {
        [StructLayout(LayoutKind.Sequential)]
        struct Entry { public IntPtr Handle; public uint Kind; }
        [DllImport("user32.dll")] static extern int GetRawInputDeviceList([Out] Entry[] entries,ref uint count,int size);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetRawInputDeviceInfo(IntPtr device,uint command,StringBuilder name,ref uint length);
        public static Model Detect() {
            uint count=0;
            int size=Marshal.SizeOf(typeof(Entry));
            if(GetRawInputDeviceList(null,ref count,size)<0) return Model.Generic;
            var list=new Entry[count];
            int total=GetRawInputDeviceList(list,ref count,size);
            for(int i=0;i<total;i++) {
                if(list[i].Kind!=1) continue;
                uint length=1024;
                var path=new StringBuilder((int)length);
                if(GetRawInputDeviceInfo(list[i].Handle,0x20000007,path,ref length)>0 &&
                   path.ToString().IndexOf(Logitech.Rapid.Id,StringComparison.OrdinalIgnoreCase)>=0)
                    return Logitech.Rapid;
            }
            return Model.Generic;
        }
    }
}
