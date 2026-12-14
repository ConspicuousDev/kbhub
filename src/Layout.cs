using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;

namespace KBHub {
    sealed class Model {
        public string Name, Short, Id;
        public bool Rapid;
        public override string ToString() { return Name; }
        public static readonly Model Generic = new Model { Name="Standard full-size keyboard", Short="Standard keyboard" };
    }

    // Match physical models here. Never infer configuration support from keyboard class.
    static class Logitech {
        public static readonly Model Rapid = new Model {
            Id="VID_046D&PID_C35B", Name="Logitech PRO X TKL RAPID", Short="PRO X TKL RAPID", Rapid=true
        };
    }

    sealed class Cap {
        public int Code;
        public string Label;
        public RectangleF Box;
        public Cap(int code, string label, float x, float y, float w, float h) {
            Code=code; Label=label; Box=new RectangleF(x,y,w,h);
        }
        public override string ToString() { return Label; }
    }

    static class Layouts {
        public static List<Cap> Build(Model model) {
            var caps = new List<Cap>();
            // Force the char[] overload available on Windows .NET Framework 4.8.
            Action<float,float,string> row = (x,y,s) => {
                foreach(string token in s.Split(new[] { ' ' })) {
                    var a=token.Split(new[] { '/' });
                    float w=a.Length>2 ? int.Parse(a[2])/4f : 1;
                    float h=a.Length>3 ? int.Parse(a[3])/4f : 1;
                    caps.Add(new Cap(int.Parse(a[0]), a[1].Replace('_',' '), x,y,w,h));
                    x+=w;
                }
            };
            if(model.Rapid) row(4.05f,0,"-1/Game/4/3 -2/Light/4/3");
            row(11.05f,0,"177/Prev/4/3 179/Play/4/3 176/Next/4/3 173/Mute/4/3");
            row(15.5f,0,"174/Vol_−/5/3 175/Vol_+/5/3");
            row(0,1,"27/Esc");
            for(int i=0;i<12;i++) row(2+i+i/4*.5f,1,(112+i)+"/F"+(i+1));
            row(15.25f,1,"44/PrtSc 145/Scroll 19/Pause");
            row(0,2.25f,"192/` 49/1 50/2 51/3 52/4 53/5 54/6 55/7 56/8 57/9 48/0 189/- 187/= 8/Backspace/8");
            row(0,3.25f,"9/Tab/6 81/Q 87/W 69/E 82/R 84/T 89/Y 85/U 73/I 79/O 80/P 219/[ 221/] 220/\\/6");
            row(0,4.25f,"20/Caps/7 65/A 83/S 68/D 70/F 71/G 72/H 74/J 75/K 76/L 186/; 222/' 13/Enter/9");
            row(0,5.25f,"160/L_Shift/9 90/Z 88/X 67/C 86/V 66/B 78/N 77/M 188/, 190/. 191/÷ 161/R_Shift/11");
            row(0,6.25f,"162/L_Ctrl/5 91/Win/5 164/L_Alt/5 32/Space/25 165/R_Alt/5 "+
                (model.Rapid ? "-3/Fn/5" : "92/R_Win/5")+" 93/Menu/5 163/R_Ctrl/5");
            row(15.25f,2.25f,"45/Ins 36/Home 33/PgUp");
            row(15.25f,3.25f,"46/Del 35/End 34/PgDn");
            row(16.25f,5.25f,"38/↑");
            row(15.25f,6.25f,"37/← 40/↓ 39/→");
            if(!model.Rapid) {
                row(18.5f,2.25f,"144/Num 111/N÷ 106/N* 109/N−");
                row(18.5f,3.25f,"103/N7 104/N8 105/N9 107/N+/4/8");
                row(18.5f,4.25f,"100/N4 101/N5 102/N6");
                row(18.5f,5.25f,"97/N1 98/N2 99/N3 269/N_Ent/4/8");
                row(18.5f,6.25f,"96/N0/8 110/N.");
            }
            foreach(var k in caps) if(k.Code==191) k.Label="/";
            return caps;
        }
        public static readonly Dictionary<int,Cap> Keys = Build(Model.Generic)
            .ToDictionary(k=>k.Code);
        public static string Name(int code) { return code==0 ? "Disabled" : code==Remapper.ScrollUp ? "Scroll up" :
            code==Remapper.ScrollDown ? "Scroll down" : Keys[code].Label; }
    }
}
