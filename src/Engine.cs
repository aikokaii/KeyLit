using System;

namespace KeyLit {
    // These bits select audio inputs, never keyboard zones.
    static class BeatBands {
        public const int All=15;
        public static readonly string[] Names={"Bass","Low mids","High mids","Treble"};
        public static readonly int[] Edges={20,180,1000,4000,20000};
        static readonly string[] Labels=new string[All+1];
        static BeatBands() {
            for(int mask=1;mask<All;mask++) {
                var selected=new System.Collections.Generic.List<string>();
                for(int i=0;i<4;i++)if((mask&(1<<i))!=0)selected.Add(Names[i]);
                Labels[mask]=string.Join(" + ",selected);
            }
            Labels[All]="All beats";
        }
        public static string Label(int mask){return Labels[mask];}
        public static int Toggle(int mask,int bit){
            // All is the neutral shortcut. A click isolates the first band.
            int next=(mask==All?0:mask)^bit;
            return next==0?All:next;
        }
    }

    sealed class Detector {
        readonly AutoBeat analyzer=new AutoBeat();
        public readonly double[] Bands=new double[4];
        int mask=BeatBands.All,hop,clock,lastBeat=-100,lastInput=-100;
        public int Beats {get;private set;}
        public double Level {get;private set;}
        public double Power {get;private set;}
        public bool Active {get {return Level>0;}}
        public bool HasAudio {get {return clock-lastInput<32;}}
        public int Tempo {get{return analyzer.Bpm;}}
        public int Selection {
            get{return mask;}
            set {
                if(value<1||value>BeatBands.All)throw new ArgumentOutOfRangeException("Selection");
                if(mask==value)return;
                mask=value;
                analyzer.ChangeSelection();
                Beats=0;Level=Power=0;lastBeat=clock-100;
                Array.Clear(Bands,0,Bands.Length);
            }
        }
        public void Add(double l,double r,int sensitivity) {
            analyzer.Spectrum.Add(l,r);
            if(++hop<480)return;
            hop=0;clock++;
            Level=analyzer.Update(mask,sensitivity,Bands);
            if(analyzer.Audible)lastInput=clock;
            // The original Flow accent decays every 10 ms, independently of the band meters.
            if(analyzer.Hit && clock-lastBeat>=6){lastBeat=clock;Beats++;Power=1;}
            else Power=Active?Power*.934:0;
        }
        public void Quiet(int frames,int sensitivity) {
            for(int i=0;i<frames;i++)Add(0,0,sensitivity);
        }
        public void Demo(int begin,int frames,int interval,double amplitude,int sensitivity) {
            // One main kick, alternating mid accents and two soft hats per beat.
            for(int i=begin;i<begin+frames;i++) {
                int beat=i/interval;
                double t=(i%interval)/48000.0;
                double hatTime=(i%(interval/2))/48000.0;
                double kick=Math.Sin(2*Math.PI*80*t)*Math.Exp(-17*t)*Math.Min(1,65*t);
                double mid=.34*Math.Sin(2*Math.PI*(beat%2==0?510:2150)*t)*Math.Exp(-14*t)*Math.Min(1,60*t);
                double hat=.050*Math.Sin(2*Math.PI*8000*hatTime)*Math.Exp(-32*hatTime)*Math.Min(1,120*hatTime);
                double mix=amplitude*(kick+mid+hat);
                Add(mix,mix,sensitivity);
            }
        }
    }

    sealed class Options {
        public volatile int Scene, Speed=3, Direction=1, Swipe, Rate=12, Boost=20;
        public volatile bool Clear;
        public volatile Clip Track=Clip.Example();
        public volatile int Source=1, Style, Palette, Selection=BeatBands.All, Brightness=75, Sensitivity=55;
        public static int LegacyFilter(string value) {return value=="1"?1:BeatBands.All;}
        public const int Pulse=0, Flow=1, ColorShift=2;
        public static readonly string[] StyleNames={"Pulse","Flow","Color Shift"};
        // Before named styles, 1 meant Flow, then Color Shift in the band-mask build.
        // The retired per-zone style (2) must never select Color Shift.
        public static int ReadStyle(int value,bool hasBandMask=false) {
            return value==1?(hasBandMask?ColorShift:Flow):Pulse;
        }
        public static readonly string[] Names={"Aurora","Sunset","Lagoon","Lava","Monochrome","Custom"};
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
            int[] frame=new int[4],palette=Current;
            int style=Style;
            double brightness=Brightness*.01;
            if(style==Flow) {
                // v2.1.0: fixed zone colors, a moving highlight and a dim resting glow.
                int head=(Math.Max(1,dsp.Beats)-1)%4;
                for(int i=0;i<4;i++) {
                    int distance=(head+4-i)%4;
                    double power=.092;
                    if(dsp.Active)
                        power+=.14*dsp.Level+(.76*dsp.Power+.16)*Math.Pow(.38,distance);
                    frame[i]=Scale(palette[i],brightness*power);
                }
            } else {
                int offset=style==ColorShift?dsp.Beats%4:0;
                for(int i=0;i<4;i++)frame[i]=Scale(palette[(i+4-offset)%4],brightness*dsp.Level);
            }
            return frame;
        }
    }
}
