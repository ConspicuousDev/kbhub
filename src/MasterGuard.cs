using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace KBHub {
    [ComVisible(true),Guid("657804FA-D6AD-4496-8A60-352752AF4F89"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ILevelListener {
        [PreserveSig] int OnNotify(IntPtr data);
    }

    public static partial class Audio {
        [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEndpoint {
            void Register(ILevelListener callback);
            void Unregister(ILevelListener callback);
            void GetChannels(); void SetDb();
            void SetScalar(float value,ref Guid context);
            void GetDb(); void Read(out float value);
        }
        static readonly Guid ownChange=new Guid("a477b5e1-ee51-4dba-9a73-049ef38b064b");
        static readonly object guardLock=new object();
        static Listener current;
        static int generation;
        static bool requested;
        internal static bool Coincides(int age,int direction,float previous,float next) {
            float delta=(next-previous)*direction;
            return direction!=0 && age>=0 && age<=110 && delta>.0001f && delta<=.03001f;
        }
        public static void Protect(bool enable) {
            if(Environment.OSVersion.Platform!=PlatformID.Win32NT) return;
            int version;
            Listener old;
            lock(guardLock) {
                if(enable==requested) return;
                requested=enable;
                old=current; current=null;
                version=++generation;
            }
            ThreadPool.QueueUserWorkItem(delegate {
                if(old!=null) old.Stop();
                if(!enable) return;
                Listener listener=new Listener();
                try {
                    listener.Start();
                    lock(guardLock) {
                        if(generation==version) {current=listener;return;}
                    }
                } catch(Exception) {
                    lock(guardLock) { if(generation==version) requested=false; }
                    var report=Feedback;
                    if(report!=null) report("Master protection","Unavailable");
                }
                listener.Stop();
            });
        }
        public static void Turn(int direction) {
            lock(guardLock) {if(current!=null) current.Turn(direction);}
        }
        // Only repair a small same-direction step near an app-volume event.
        // Never call back into Core Audio from its notification thread.
        [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
        public sealed class Listener:ILevelListener {
            IEndpoint endpoint;
            readonly object work=new object();
            float last,previous;
            int changeTime,turnTime,direction;
            bool registered;
            string deviceId;
            static IDevice Device(out string id) {
                var devices=(IDevices)new Enumerator();
                try {
                    IDevice output;
                    devices.Default(0,1,out output);
                    output.Id(out id);
                    return output;
                } finally {Release(devices);}
            }
            public void Start() {
                var output=Device(out deviceId);
                try {
                    Guid iid=typeof(IEndpoint).GUID;
                    object obj;
                    output.Activate(ref iid,23,IntPtr.Zero,out obj);
                    endpoint=(IEndpoint)obj;
                    endpoint.Read(out last);
                    previous=last;
                    endpoint.Register(this);
                    registered=true;
                } finally {Release(output);}
            }
            public void Stop() {
                lock(work) {
                    try { if(registered) endpoint.Unregister(this); }
                    catch(COMException) {}
                    finally {Release(endpoint);endpoint=null;}
                }
            }
            public void Turn(int step) {
                turnTime=Environment.TickCount;
                direction=step;
                if(Coincides(unchecked(turnTime-changeTime),step,previous,last)) Repair();
            }
            public int OnNotify(IntPtr data) {
                if(data==IntPtr.Zero) return 0;
                var context=(Guid)Marshal.PtrToStructure(data,typeof(Guid));
                float value=(float)Marshal.PtrToStructure(IntPtr.Add(data,20),typeof(float));
                lock(guardLock) {
                    if(current!=this) return 0;
                    int now=Environment.TickCount;
                    previous=last; last=value; changeTime=now;
                    if(context==ownChange) {previous=last;return 0;}
                    if(Coincides(unchecked(now-turnTime),direction,previous,last)) Repair();
                }
                return 0;
            }
            void Repair() {
                float expected=last, restore=previous;
                int stamp=changeTime;
                direction=0;previous=last;
                ThreadPool.QueueUserWorkItem(delegate {
                    lock(work) {
                        try {
                            if(endpoint==null) return;
                            string id; Release(Device(out id));
                            if(id!=deviceId) return;
                            float actual;
                            endpoint.Read(out actual);
                            lock(guardLock) {
                                if(current!=this || changeTime!=stamp || Math.Abs(actual-expected)>.0001f ||
                                   unchecked((uint)(Environment.TickCount-stamp))>180) return;
                            }
                            Guid tag=ownChange;
                            endpoint.SetScalar(restore,ref tag);
                        } catch(COMException) {}
                    }
                });
            }
        }
    }
}
