using System;
using System.Runtime.InteropServices;

namespace KBHub {
    // Foreground-only diagnostics. Never inject a second action from a raw
    // report, which may already have generated a Windows volume key.
    static class Consumer {
        [StructLayout(LayoutKind.Sequential)]
        struct Device {
            public ushort Page, Usage;
            public uint Flags;
            public IntPtr Window;
        }
        [DllImport("user32.dll")]
        static extern bool RegisterRawInputDevices(Device[] devices,uint count,uint size);
        [DllImport("user32.dll")]
        static extern uint GetRawInputData(IntPtr handle,uint command,out Header data,ref uint size,uint headerSize);
        [StructLayout(LayoutKind.Sequential)]
        struct Header {
            public uint Type,Size;
            public IntPtr Source,Param;
        }
        public static bool Listen(IntPtr window) {
            var d=new Device { Page=12,Usage=1,Window=window };
            return RegisterRawInputDevices(new[]{d},1,(uint)Marshal.SizeOf(typeof(Device)));
        }
        public static bool IsHid(IntPtr handle) {
            Header data;
            uint size=(uint)Marshal.SizeOf(typeof(Header));
            return GetRawInputData(handle,0x10000005,out data,ref size,size)==size && data.Type==2;
        }
    }
}
