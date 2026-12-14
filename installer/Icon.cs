using System;
using System.IO;

// Multi-resolution, uncompressed Windows icon for the executable, tray and setup.
class BuildIcon {
    static bool Rect(double x,double y,double l,double t,double w,double h,double radius) {
        double dx=Math.Max(0,Math.Abs(x-l-w/2)-w/2+radius);
        double dy=Math.Max(0,Math.Abs(y-t-h/2)-h/2+radius);
        return dx*dx+dy*dy<=radius*radius;
    }
    static void Main() {
        int[] sizes={16,24,32,48,64};
        using(var f=new BinaryWriter(File.Create("bin/KBHub.ico"))) {
            f.Write((short)0);f.Write((short)1);f.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            foreach(int n in sizes) {
                int size=40+n*(4*n+(n+31)/32*4);
                f.Write((byte)n);f.Write((byte)n);f.Write((short)0);f.Write((short)1);f.Write((short)32);
                f.Write(size);f.Write(offset);offset+=size;
            }
            foreach(int n in sizes) {
                f.Write(40);f.Write(n);f.Write(2*n);f.Write((short)1);f.Write((short)32);
                f.Write(new byte[24]);
                for(int j=n-1;j>=0;j--) for(int i=0;i<n;i++) {
                    double x=(i+.5)*32/n,y=(j+.5)*32/n;
                    bool mark=Rect(x,y,6,6,6,20,1.5)||Rect(x,y,15,6,11,8,1.5)||Rect(x,y,15,17,8,9,1.5);
                    f.Write(!Rect(x,y,0,0,32,32,7)?0u:mark?0xff101b29u:0xff59c4ffu);
                }
                f.Write(new byte[n*((n+31)/32)*4]);
            }
        }
    }
}
