using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace KBHub {
    // The worker owns the COM objects. Only executable names and increments
    // cross the keyboard hook, never an audio endpoint or session reference.
    public static partial class Audio {
        internal const int Raise=1003,Lower=1004;
        public static bool IsVolume(int id) {return id==Raise || id==Lower;}
        public static float Adjust(float level,int ticks) {return Math.Max(0f,Math.Min(1f,level+ticks*.02f));}
        public static bool Matches(string app,string process) {
            return !String.IsNullOrEmpty(app) && app.Equals(process,StringComparison.OrdinalIgnoreCase);
        }
        static readonly object gate=new object();
        static readonly Dictionary<string,int> pending=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        static bool running;
        public static event Action<string,string> Feedback;
        internal static string Normalize(string name) {
            return name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?name.Substring(0,name.Length-4):name;
        }
        internal static void Report(string app,string level) { var notify=Feedback; if(notify!=null) notify(app,level); }
        public static void Queue(string app,int ticks) {
            if(app==Spotify.Target) { Spotify.Queue(ticks);return; }
            lock(gate) {
                int previous;
                pending.TryGetValue(app,out previous);
                pending[app]=Math.Max(-50,Math.Min(50,previous+ticks));
                if(running) return;
                running=true;
                ThreadPool.QueueUserWorkItem(Drain);
            }
        }
        internal static void Apply(Dictionary<string,int> batch,string name,Func<float> read,Action<float> write) {
            int delta;
            if(batch.TryGetValue(name,out delta) && delta!=0) write(Adjust(read(),delta));
        }
        static void Drain(object unused) {
            while(true) {
                Dictionary<string,int> batch;
                lock(gate) {
                    if(pending.Count==0) {running=false;return;}
                    batch=new Dictionary<string,int>(pending,StringComparer.OrdinalIgnoreCase);
                    pending.Clear();
                }
                var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                foreach(var pair in batch) if(pair.Value!=0) result[pair.Key]="No audio session";
                Visit((name,volume)=> {
                    if(!result.ContainsKey(name)) return;
                    try {
                        Apply(batch,name,()=>Read(volume),value=>{
                            Marshal.ThrowExceptionForHR(volume.Set(value,IntPtr.Zero));
                            result[name]=Math.Round(Read(volume)*100)+"%";
                        });
                    } catch(COMException) {result[name]="Volume unavailable";}
                });
                var notify=Feedback;
                if(notify!=null) foreach(var item in result) notify(item.Key,item.Value);
            }
        }
        static float Read(IVolume volume) {
            float level;
            Marshal.ThrowExceptionForHR(volume.Get(out level));
            return level;
        }
        public static string[] Applications() {
            var apps=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            Visit((name,volume)=>apps.Add(name));
            var result=new string[apps.Count];
            apps.CopyTo(result);
            return result;
        }
        static void Release(object obj) {
            if(obj!=null && Marshal.IsComObject(obj)) Marshal.ReleaseComObject(obj);
        }
        static readonly object sessionsGate=new object();
        static void Visit(Action<string,IVolume> visit) {
            lock(sessionsGate) Enumerate(visit);
        }
        static void Enumerate(Action<string,IVolume> visit) {
            if(Environment.OSVersion.Platform!=PlatformID.Win32NT) return;
            IDevices devices=null;
            ICollection outputs=null;
            try {
                devices=(IDevices)new Enumerator();
                devices.EnumAudioEndpoints(0,1,out outputs);
                uint count; outputs.Count(out count);
                for(uint i=0;i<count;i++) {
                    IDevice device=null;
                    object manager=null;
                    ISessions sessions=null;
                    try {
                        outputs.Item(i,out device);
                        Guid iid=typeof(IManager).GUID;
                        device.Activate(ref iid,23,IntPtr.Zero,out manager);
                        ((IManager)manager).Enumerate(out sessions);
                        int n; sessions.Count(out n);
                        for(int j=0;j<n;j++) {
                            IControl control=null;
                            try {
                                sessions.Get(j,out control);
                                var info=(IControl2)control;
                                int pid,state;
                                // Skip expired sessions, system sounds and sessions without a single owner.
                                if(info.State(out state)!=0 || state==2 || info.ProcessId(out pid)!=0 || pid<=0) continue;
                                using(var proc=Process.GetProcessById(pid))
                                    visit(Normalize(proc.ProcessName),(IVolume)control);
                            } catch(Exception) { /* A session or process can disappear during enumeration. */ }
                            finally {Release(control);}
                        }
                    } catch(COMException) { /* Output was removed or is unavailable. */ }
                    finally {Release(sessions);Release(manager);Release(device);}
                }
            } catch(Exception) { /* No Windows Audio service. Never substitute master volume. */ }
            finally {Release(outputs);Release(devices);}
        }

        // Vtable order follows mmdeviceapi.h, audiopolicy.h and audioclient.h.
        [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
        [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevices {void EnumAudioEndpoints(int flow,uint mask,out ICollection outputs);void Default(int flow,int role,out IDevice output);}
        [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ICollection {void Count(out uint count);void Item(uint i,out IDevice output);}
        [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice {void Activate(ref Guid iid,uint context,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)]out object obj);void OpenStore();void Id([MarshalAs(UnmanagedType.LPWStr)]out string id);}
        [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IManager {void SessionControl();void SimpleVolume();void Enumerate(out ISessions list);}
        [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISessions {void Count(out int count);void Get(int i,out IControl control);}
        [ComImport,Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IControl {}
        [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IControl2 {
            [PreserveSig]int State(out int state);
            void GetName();void SetName();void GetIcon();void SetIcon();void GetGroup();void SetGroup();
            void Register();void Unregister();void SessionId();void InstanceId();
            [PreserveSig]int ProcessId(out int pid);
        }
        [ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVolume {
            [PreserveSig]int Set(float value,IntPtr context);
            [PreserveSig]int Get(out float value);
        }
    }
}
