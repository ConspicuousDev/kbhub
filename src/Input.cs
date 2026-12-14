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
        public int Turns, LastKey;
        public string LastResult;
        readonly Callback callback;
        IntPtr handle;
        readonly Dictionary<int,int> held=new Dictionary<int,int>();
        public Dictionary<int,int> Map=new Dictionary<int,int>();
        readonly Func<int,bool,bool> send;
        public Remapper() : this(Emit) {}
        internal Remapper(Func<int,bool,bool> output) { callback=Hook; send=output; }
        public bool Active { get { return handle!=IntPtr.Zero; } }
        public void Start() {
            if(Active) return;
            handle=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
            if(!Active) throw new Win32Exception();
        }
        static bool Emit(int target,bool up) {
            if(target==0) return true;
            if(target==ScrollUp || target==ScrollDown) {
                if(up) return true;
                var wheel=new Input {MouseData=target==ScrollUp ? 120 : -120,MouseFlags=0x0800};
                return SendInput(1,ref wheel,40)==1;
            }
            bool ext=(target>=33 && target<=46) || (target>=91 && target<=93) ||
                target==111 || target==144 || target==163 || target==165 || target>=173 && target<=179 || target==269;
            var input=new Input {Type=1,Tag=OwnTag,Key=(ushort)(target&255),Flags=(ext?1:0)|(up?2:0)};
            return SendInput(1,ref input,40)==1;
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
            bool handled=Route(key,up);
            if(wheel && !up) {
                LastKey=key;
                Turns++;
                LastResult=handled ? "Mapped" : Map.ContainsKey(key) ? "Send failed" : "Default";
                if((flags&16)!=0) LastResult+=" (driver)";
            }
            return handled;
        }
        // Keep the original destination until release, even when the user edits a held key.
        internal bool Route(int key,bool up) {
            int target;
            if(!held.TryGetValue(key,out target) && (up || !Map.TryGetValue(key,out target)))
                return false;
            if(up) held.Remove(key);
            if(up && held.ContainsValue(target)) return true;
            if(!send(target,up)) return false;
            if(!up) held[key]=target;
            return true;
        }
        public void Dispose() {
            if(Active) UnhookWindowsHookEx(handle);
            handle=IntPtr.Zero;
            foreach(int target in held.Values) send(target,true);
            held.Clear();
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
