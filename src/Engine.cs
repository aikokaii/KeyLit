using System;

namespace KeyLit {
    // 48 kHz. One stereo FFT every 10 ms. A Blackman window reduces leakage
    // between bins. Packing L + iR preserves the energy of anti-phase stereo.
    sealed class Detector {
        const int N=2048, Mask=N-1;
        readonly double[] ringL=new double[N], ringR=new double[N], real=new double[N], imag=new double[N];
        static readonly int[] reverse=new int[N], region=new int[N/2];
        static readonly double[] win=new double[N], cosine=new double[N/2], sine=new double[N/2];
        static readonly int[] masks={15,1};
        readonly Voice voice=new Voice();
        static Detector() {
            for(int i=0;i<N;i++) {
                double a=i*2*Math.PI/N;
                win[i]=(.42-.50*Math.Cos(a)+.08*Math.Cos(2*a))/(N*Math.Sqrt(.3046));
                int x=i, r=0;
                for(int j=1;j<N;j*=2) { r=(r<<1)|(x&1);x>>=1; }
                reverse[i]=r;
                if(i<N/2) {
                    cosine[i]=Math.Cos(a);sine[i]=-Math.Sin(a);
                    double hz=i*48000.0/N;
                    region[i]=hz<180?0:hz<1000?1:hz<4000?2:3;
                }
            }
        }
        readonly double[] rms=new double[4], avg=new double[4], env=new double[4], peak=new double[4];
        readonly double[] mean=new double[4], dev=new double[4];
        public readonly double[] Bands=new double[4];
        int cursor, hop, clock, lastBeat=-100, lastSound=-100,lastInput=-100,mode;
        public int Beats {get;private set;}
        public double Power, Level;
        public bool Active {get {return clock-lastSound<32;}}
        public bool HasAudio {get {return clock-lastInput<32;}}
        public int Mode {
            get {return mode;}
            set {
                if(value<0||value>=3)throw new ArgumentOutOfRangeException("Mode");
                if(mode==value)return;
                if(mode==2) {
                    Array.Clear(avg,0,4); Array.Clear(peak,0,4);Array.Clear(env,0,4);
                    Array.Clear(mean,0,4);Array.Clear(dev,0,4);
                }
                voice.Clear();
                mode=value; Beats=0;Power=Level=0;lastSound=lastBeat=clock-100;
                Array.Clear(Bands,0,4); // keep the rolling noise/level estimates warm
            }
        }
        public void Add(double l,double r,int sensitivity) {
            ringL[cursor]=l;ringR[cursor]=r;cursor=(cursor+1)&Mask;
            if(++hop<480)return;
            hop=0;clock++;
            Transform();
            double loud=0;
            for(int b=0;b<4;b++) loud=Math.Max(loud,rms[b]);
            if(loud>.00012)lastInput=clock;
            double gate=Math.Max(.00012,loud*.035);
            double sens=sensitivity*.01, intensity=0;
            if(mode==2) {
                voice.Update(real,imag,loud,sens);
                if(voice.Present)lastSound=clock;
                if(voice.Accent)Beats++;
                Level=Power=Active?voice.Level:0;
                if(Active)Array.Copy(voice.Glow,Bands,4);else Array.Clear(Bands,0,4);
                return;
            }
            bool hit=false;
            for(int i=0;i<4;i++) {
                double v=rms[i], prev=env[i], slow=avg[i];
                env[i]=prev+(v-prev)*(v>prev?.78:.27);
                avg[i]=slow+.030*(v-slow);
                peak[i]=Math.Max(v,peak[i]*.994);
                double norm=Math.Max(.00023,Math.Max(slow,peak[i]*.145));
                double flux=Math.Min(3,Math.Max(0,env[i]-prev)/norm);
                double limit=Math.Max(.115,mean[i]+(2.7-1.25*sens)*dev[i])*(1.59-sens*1.13);
                double delta=flux-mean[i];
                dev[i]+=.026*(Math.Abs(delta)-dev[i]);
                mean[i]+=.026*delta;
                if((masks[mode]&(1<<i))==0) {Bands[i]=0;continue;}
                if(v>=gate) {
                    lastSound=clock;
                    if(flux>limit && v>norm*(1.18-.45*sens))hit=true;
                }
                double value=v>=gate?Math.Min(1,env[i]/Math.Max(.00038,peak[i])*(.74+sens*.65)):0;
                Bands[i]=Math.Max(value,Bands[i]*.82);
                intensity=Math.Max(intensity,Bands[i]);
            }
            // Merge simultaneous attacks and suppress ringing on the same note.
            if(hit && clock-lastBeat>=16) {lastBeat=clock;Beats++;Power=1;}
            else Power*=.934;
            Level=Active?intensity:0;
            if(!Active){Power=0;Array.Clear(Bands,0,4);}
        }
        void Transform() {
            for(int i=0;i<N;i++){
                int p=(cursor+i)&Mask,r=reverse[i];
                real[r]=ringL[p]*win[i];imag[r]=ringR[p]*win[i];
            }
            for(int size=2;size<=N;size*=2) {
                int half=size/2, step=N/size;
                for(int j=0;j<N;j+=size) {
                    for(int k=0,tw=0;k<half;k++,tw+=step) {
                        int a=j+k,b=a+half;
                        double u=cosine[tw]*real[b]-sine[tw]*imag[b];
                        double v=cosine[tw]*imag[b]+sine[tw]*real[b];
                        real[b]=real[a]-u;imag[b]=imag[a]-v;real[a]+=u;imag[a]+=v;
                    }
                }
            }
            Array.Clear(rms,0,4);
            for(int i=1;i<N/2;i++){
                int j=N-i;
                rms[region[i]]+=real[i]*real[i]+imag[i]*imag[i]+real[j]*real[j]+imag[j]*imag[j];
            }
            for(int i=0;i<4;i++)rms[i]=Math.Sqrt(rms[i]*.5);
        }
        public void Quiet(int frames,int sensitivity) {for(int i=0;i<frames;i++)Add(0,0,sensitivity);}
        // Alternating kicks and midrange hits, with high notes on the offbeat.
        // These samples are fed straight into Add and never played through the speakers.
        public void Demo(int begin,int frames,int interval,double amplitude,int sensitivity) {
            for(int i=begin;i<begin+frames;i++) {
                int step=(i/(interval/2))%4;
                double t=(i%(interval/2))/48000.0;
                double hz=step==0?70:6900;
                double a=Math.Min(1,t*160)*Math.Exp(-t*(step==0?23:47));
                double v=amplitude*a*Math.Sin(2*Math.PI*hz*t);
                if(step==2) {
                    // Synthesized vowel with a moving fundamental and two formant regions.
                    double phase=2*Math.PI*(224*t+16*t*t);
                    double vowel=.19*Math.Sin(phase)+.26*Math.Sin(phase*2)+.24*Math.Sin(phase*3)
                        +.057*Math.Sin(phase*4)+.12*Math.Sin(phase*6)+.11*Math.Sin(phase*7)+.064*Math.Sin(phase*10);
                    double gateV=Math.Min(1,t*55)*Math.Max(0,Math.Min(1,(interval/96000.0-t)*24));
                    v=amplitude*gateV*vowel;
                }
                Add(v,v,sensitivity);
            }
        }
    }

    sealed class Options {
        public volatile int Scene, Speed=3, Direction=1, Swipe, Rate=12, Boost=20;
        public volatile bool Clear;
        public volatile Clip Track=Clip.Example();
        public volatile int Source=1, Style, Palette, Filter, Brightness=75, Sensitivity=55;
        public static readonly string[] Filters={"Semua ketukan","Bass","Vokal"};
        // Preference IDs 2 and 3 are retired. Never reinterpret them as voice.
        public static int ReadFilter(string value) {return value=="4"?2:value=="1"?1:0;}
        public static int FilterId(int value) {return value==2?4:value;}
        public static readonly string[] Ranges={"Seluruh frekuensi","Di bawah 180 Hz","Mengikuti suara vokal"};
        public static readonly string[] Names={"Aurora","Senja","Laguna","Lava","Monokrom","Kustom"};
        public static readonly int[][] Colors={
            new[]{0x22EBE1,0x5491FF,0xA46BFF,0xFF54AF},
            new[]{0xFF564A,0xFF9246,0xFFD278,0xFF5999},
            new[]{0x456DFF,0x20CAFF,0x25F1D3,0xA7FC78},
            new[]{0xFF244E,0xFF6232,0xFFBB37,0xFF3830},
            new[]{0xEEF5FF,0xEEF5FF,0xEEF5FF,0xEEF5FF}};
        public volatile int[] Custom=(int[])Colors[0].Clone();
        public int[] Current { get { int p=Palette;return p==5?Custom:Colors[p]; } }
        public static int Scale(int color,double v) {
            v=Math.Min(1,Math.Max(0,v));
            return ((int)(((color>>16)&255)*v+.5)<<16)|((int)(((color>>8)&255)*v+.5)<<8)|(int)((color&255)*v+.5);
        }
        public int[] Render(Detector dsp) {
            int[] frame=new int[4], palette=Current; int mode=Style;
            double brightness=Brightness*.01;
            for(int i=0;i<4;i++) {
                double power=.092;
                if(dsp.Active) {
                    switch(mode) {
                        case 1:
                            int offset=(Math.Max(1,dsp.Beats)+3-i)%4;
                            power+=.14*dsp.Level+(.76*dsp.Power+(dsp.Mode==2?0:.16))*Math.Pow(.38,offset);
                            break;
                        case 2:
                            power+=.72*dsp.Bands[i]+.21*dsp.Power;
                            break;
                        default:
                            power+=.12*dsp.Level+.80*dsp.Power;
                            break;
                    }
                }
                frame[i]=Scale(palette[i],brightness*power);
            }
            return frame;
        }
    }
}
