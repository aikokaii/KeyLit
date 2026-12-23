using System;
using System.Globalization;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Imaging;
using Forms=System.Windows.Forms;

namespace KeyLit {
    static class ColorMath {
        public static int RGB(int r,int g,int b){return (r<<16)|(g<<8)|b;}
        public static int Mix(int a,int b,double p){
            p=Math.Min(1,Math.Max(0,p));double q=1-p;
            return RGB((int)((a>>16)*q+(b>>16)*p+.5),(int)(((a>>8)&255)*q+((b>>8)&255)*p+.5),(int)((a&255)*q+(b&255)*p+.5));
        }
        public static int HSV(double hue,double s,double v) {
            double h=(hue%360+360)%360/60.0;
            int i=(int)h;double f=h-i;
            int a=(int)(255*v+.5),b=(int)(255*v*(1-s)+.5),c=(int)(255*v*(1-s*f)+.5),d=(int)(255*v*(1-s*(1-f))+.5);
            switch(i){case 0:return RGB(a,d,b);case 1:return RGB(c,a,b);case 2:return RGB(b,a,d);
                case 3:return RGB(b,c,a);case 4:return RGB(d,b,a);default:return RGB(a,b,c);}
        }
        public static void Split(int color,out double h,out double s,out double v) {
            var c=Color.FromArgb(color|unchecked((int)0xff000000));h=c.GetHue();
            int hi=Math.Max(c.R,Math.Max(c.G,c.B)),lo=Math.Min(c.R,Math.Min(c.G,c.B));
            v=hi/255.0;s=hi==0?0:1.0-lo/(double)hi;
        }
        public static int Boost(int c,int percent) {
            double h,s,v;Split(c,out h,out s,out v);
            return HSV(h,Math.Min(1,s*(1+percent*.018)),v);
        }
    }

    // Only a small local grid is retained while AmbientLight is active.
    sealed class ScreenTones : IDisposable {
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
        [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr h,int mode);
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr dst,int x,int y,int w,int h,IntPtr src,int sx,int sy,int sw,int sh,int rop);
        readonly Bitmap map=new Bitmap(48,18,PixelFormat.Format32bppRgb);
        readonly Graphics g;
        public ScreenTones(){g=Graphics.FromImage(map);}
        public int[] Sample(int boost) {
            Rectangle r=Forms.Screen.PrimaryScreen.Bounds;
            IntPtr source=GetDC(IntPtr.Zero);
            if(source==IntPtr.Zero)throw new InvalidOperationException("Display unavailable");
            try {
                IntPtr target=g.GetHdc();
                try{
                    SetStretchBltMode(target,4);
                    if(!StretchBlt(target,0,0,map.Width,map.Height,source,r.Left,r.Top,r.Width,r.Height,0x00CC0020))
                        throw new InvalidOperationException("Screen colors unavailable");
                }finally{g.ReleaseHdc(target);}
            }finally{ReleaseDC(IntPtr.Zero,source);}
            return Reduce(map,boost);
        }
        internal static int[] Reduce(Bitmap map,int boost) {
            var a=new int[4];
            for(int z=0;z<4;z++) {
                int red=0,green=0,blue=0,n=0;
                for(int y=0;y<map.Height;y++)for(int x=z*map.Width/4;x<(z+1)*map.Width/4;x++){
                    Color c=map.GetPixel(x,y);red+=c.R;green+=c.G;blue+=c.B;n++;
                }
                a[z]=ColorMath.Boost(ColorMath.RGB(red/n,green/n,blue/n),boost);
            }
            return a;
        }
        public void Dispose(){g.Dispose();map.Dispose();}
    }
    sealed class Thermometer : IDisposable {
        [DllImport("nvml.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlInit_v2();
        [DllImport("nvml.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlShutdown();
        [DllImport("nvml.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetHandleByIndex_v2(uint i,out IntPtr p);
        [DllImport("nvml.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetTemperature(IntPtr device,uint sensor,out uint temp);
        bool ready;IntPtr gpu;
        public int Read() {
            uint t;
            if(!ready)ready=nvmlInit_v2()==0;
            if(!ready || (gpu==IntPtr.Zero&&nvmlDeviceGetHandleByIndex_v2(0,out gpu)!=0)
                    ||nvmlDeviceGetTemperature(gpu,0,out t)!=0 || t<1 || t>125)
                throw new InvalidOperationException("NVIDIA sensor unavailable");
            return (int)t;
        }
        public void Dispose(){if(ready)nvmlShutdown();ready=false;}
    }
    static class Activity {
        [StructLayout(LayoutKind.Sequential)] struct Info {public uint size,stamp;}
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Info info);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
        public static Point Pointer(){Point p;GetCursorPos(out p);return p;}
        public static uint Last() {
            var i=new Info{size=8};return GetLastInputInfo(ref i)?i.stamp:0;
        }
        public static uint Idle(uint last){return unchecked((uint)Environment.TickCount-last);}
        public static volatile int Origin=1, ZoneAt;
        public static void Local(int zone){Origin=zone;ZoneAt=Environment.TickCount;}
    }

    sealed class Motion : IDisposable {
        public static readonly string[] Names={"Music","Static","Breath","Smooth","Wave","Lightning","AmbientLight","SmoothWave","Swipe","Disco","Christmas","Fade","Ripple","GPU Temperature","Custom"};
        public static int SceneIndex(string label) {
            // Accept both 4JX identifiers and names exported by older KeyLit versions.
            if(string.Equals(label,"Musik",StringComparison.OrdinalIgnoreCase))return 0;
            if(string.Equals(label,"Kustom",StringComparison.OrdinalIgnoreCase))return 14;
            if(string.Equals(label,"Temperature",StringComparison.OrdinalIgnoreCase)
                ||string.Equals(label,"Suhu GPU",StringComparison.OrdinalIgnoreCase))return 13;
            return Array.FindIndex(Names,n=>string.Equals(n,label,StringComparison.OrdinalIgnoreCase));
        }
        public static readonly string[] Tips={
            "Choose an audio source, frequency bands and a lighting style.",
            "Keep all four zones lit in your chosen colors.",
            "Slowly fade all four zones in and out.",
            "Cycle the entire keyboard through the color spectrum.",
            "Move a rainbow across the keyboard in either direction.",
            "Flash each zone at random in its own color.",
            "Match four areas of your main display. KeyLit processes colors locally and saves no images.",
            "Blend four rainbow colors as they move across the keyboard.",
            "Slide your colors across the keyboard or fill one zone at a time.",
            "Change one random zone to a new color at each step.",
            "Alternate patterns of red, green, gold and blue.",
            "Dim the keyboard after a period of inactivity. Resume on input.",
            "Send out a ripple as you type. Outside KeyLit, it starts in the middle.",
            "Show NVIDIA GPU temperature in color. The sensor runs only while the effect is active.",
            "Play a sequence of colors. Import a JSON effect or try the built-in example."};
        public static bool UsesColor(int f){return f==0||f==1||f==2||f==5||f==8||f==11||f==12;}
        public static bool Directional(int f){return f==4||f==7||f==8;}
        public static bool WithSpeed(int f){return f==2||f==3||f==4||f==5||f==7||f==8||f==9||f==10||f==11||f==12;}
        public static int MaxSpeed(int f){return f<=4?4:10;}
        static readonly int[] wave={0xff2046,0x23e581,0x2460ff,0xff35dc};
        static readonly int[] winter={0xf12f37,0x26ed77,0xffcd49,0x447bff};
        readonly int[] disco={0x00dfca,0xff2085,0x7559ff,0xffc732};
        readonly Random rng=new Random();
        readonly long[] pulse={-10000,-10000,-10000,-10000};
        long old=-1, origin, next, sparkStart=-5000;
        double phase;
        int spark,degree;
        int[] ambient;
        ScreenTones display;
        Thermometer sensor;
        uint last;
        Point pointer;
        public bool Completed;
        public string Note;
        public Motion(){ }
        static double Ease(double x){x=Math.Max(0,Math.Min(1,x));return x*x*(3-2*x);}
        public static int Thermal(int c){
            return c<60? ColorMath.Mix(0x34ddac,0xffc533,(c-32)/28.0):ColorMath.Mix(0xffc533,0xff2740,(c-60)/25.0);
        }
        public static void Sweep(int[] result,int[] colors,double progress,bool right,bool fill,bool erase){
            int step=(int)Math.Floor(progress);double t=Ease(progress-step);
            for(int i=0;i<4;i++){
                int p=right?i:3-i;
                if(!fill) {
                    int before=(i+(right?-1:1)*step)&3;
                    result[i]=ColorMath.Mix(colors[before],colors[(before+(right?-1:1))&3],t);
                } else {
                    int waveIndex=step/4;
                    int j=(erase?waveIndex/2:waveIndex)&3;
                    int col=colors[right?j:3-j];
                    int prev=colors[right?((j+3)&3):((4-j)&3)];
                    if(erase){if(waveIndex%2==0)prev=0;else{prev=col;col=0;}}
                    result[i]=ColorMath.Mix(prev,col,Ease(step%4+t-p));
                }
            }
        }
        public int[] Tick(Options opt,int fx,long now,bool preview) {
            int[] result=new int[4],pal=opt.Current;
            int speed=Math.Min(MaxSpeed(fx),Math.Max(1,opt.Speed));
            if(old<0){origin=old=now;next=now;if(!preview&&fx==12){last=Activity.Last();pointer=Activity.Pointer();}}
            double dt=Math.Max(0,now-old)/1000.0;
            double seconds=(now-origin)/1000.0;
            old=now;phase+=dt*(.34+.255*speed);
            bool right=opt.Direction==1;
            Note=Names[fx]+"  ·  4 zones";
            switch(fx) {
                case 1: Array.Copy(pal,result,4);break;
                case 2:
                    double breathe=.045+.955*(1+Math.Cos(phase*Math.PI*.55))*.5;
                    for(int i=0;i<4;i++)result[i]=Options.Scale(pal[i],breathe);
                    break;
                case 3:case 4:
                    for(int i=0;i<4;i++)result[i]=ColorMath.HSV(phase*73+(fx==4?(right?-1:1)*i*74:0),.88,1);
                    break;
                case 5:
                    if(now>=next){sparkStart=now;spark=rng.Next(4);next=now+rng.Next(460,1550)*10/(speed+7)+165;}
                    result[spark]=Options.Scale(pal[spark],Math.Exp(-(now-sparkStart)*(.0034+speed*.00069)));break;
                case 6:
                    if(preview){Array.Copy(pal,result,4);break;}
                    if(display==null)display=new ScreenTones();
                    if(now>=next||ambient==null){
                        int[] sample=display.Sample(opt.Boost);
                        if(ambient==null)ambient=sample;
                        else for(int i=0;i<4;i++)ambient[i]=ColorMath.Mix(ambient[i],sample[i],.66);
                        next=now+1000/Math.Max(1,opt.Rate);
                    }
                    Array.Copy(ambient,result,4);Note="Main display  ·  "+opt.Rate+" FPS";break;
                case 7:case 8:
                    Sweep(result,fx==7?wave:pal,phase*(opt.Swipe==1?2.4:1.1),right,opt.Swipe==1,opt.Clear);break;
                case 9:
                    if(now>=next){int i=rng.Next(4);disco[i]=ColorMath.HSV(rng.Next(12)*30,1,1);next=now+Math.Max(95,600/speed);}
                    Array.Copy(disco,result,4);break;
                case 10:
                    int scene=(int)(phase/5)%3,slot=(int)(phase*2);
                    for(int i=0;i<4;i++)result[i]=scene==0?winter[(slot+i)%4]:scene==1?winter[(i+slot)%2]:
                        Options.Scale(winter[i],.15+.85*(1+Math.Sin(i*1.58+phase*4))*.5);
                    break;
                case 11:
                    int delay=20/speed;
                    double idle=preview?seconds%4+delay-1.5:Activity.Idle(Activity.Last())/1000.0;
                    for(int i=0;i<4;i++)result[i]=Options.Scale(pal[i],1-Ease((idle-delay)/.86));
                    Note="Dim after "+delay+" s";break;
                case 12:
                    uint stamp=preview?0:Activity.Last();Point pos=preview?Point.Empty:Activity.Pointer();
                    if(preview?now>=next:stamp!=last&&pos==pointer) {
                        int z=preview?rng.Next(4):(Activity.Idle(unchecked((uint)Activity.ZoneAt))<135?Activity.Origin:1+(int)(stamp&1));
                        pulse[z]=now;next=now+1300;
                    }
                    last=stamp;pointer=pos;
                    for(int i=0;i<4;i++){
                        double strength=.026;
                        for(int j=0;j<4;j++){
                            double age=(now-pulse[j])*(.65+.14*speed)-Math.Abs(i-j)*124;
                            if(age>=0)strength=Math.Max(strength,Math.Exp(-age/244.0));
                        }
                        result[i]=Options.Scale(pal[i],strength);
                    }
                    Note="Type to create a ripple";break;
                case 13:
                    if(!preview&&now>=next){
                        if(sensor==null)sensor=new Thermometer();degree=sensor.Read();next=now+1800;
                    }
                    for(int i=0;i<4;i++)result[i]=Thermal(preview?34+16*i:degree);
                    Note=preview?"Temperature scale":"NVIDIA GPU  ·  "+degree+" °C";break;
                case 14:
                    var t=opt.Track;
                    result=t.At(now-origin,out Completed);
                    Note=t.name+(Completed?"  ·  Finished":"");break;
            }
            for(int i=0;i<4;i++)result[i]=Options.Scale(result[i],opt.Brightness*.01);
            return result;
        }
        public void Dispose(){if(display!=null)display.Dispose();if(sensor!=null)sensor.Dispose();}
    }
}
