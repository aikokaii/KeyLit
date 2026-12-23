using System;

namespace KeyLit {
    // A sparse onset train at 100 Hz. Correlate recent peaks with earlier
    // peaks at candidate periods, allowing 20 ms of timing jitter.
    sealed class BeatClock {
        const int Size=512, Mask=Size-1;
        readonly double[] pulses=new double[Size];
        readonly double[] scores=new double[101];
        int tick, last, anchor, period;
        public int Bpm {get {return period==0?0:(int)Math.Round(6000.0/period);}}
        public bool Expected {
            get {
                if(period==0)return false;
                int phase=(tick+1-anchor)%period;
                return phase<=4 || period-phase<=4;
            }
        }
        public void Reset(){
            Array.Clear(pulses,0,Size);tick=period=anchor=0;last=-1000;
        }
        public void Push(double pulse) {
            tick++;
            pulses[tick&Mask]=0;
            if(tick-last>150) {
                if(last>0)Array.Clear(pulses,0,Size);
                last=-1000;period=0;
            }
            if(pulse<=0)return;
            // Merge simultaneous sub-band hits for tempo estimation only.
            if(tick-last<6) {
                pulses[last&Mask]=Math.Max(pulses[last&Mask],pulse);
                return;
            }
            pulses[tick&Mask]=pulse;
            last=tick;
            if(tick<100)return;
            Array.Clear(scores,0,scores.Length);
            double weight=0,peak=0;
            for(int age=0;age<400;age++) {
                int pos=tick-age;
                double value=pulses[pos&Mask];
                if(value<=0)continue;
                peak=Math.Max(value,peak);
                double weighted=value*(1-.0015*age);
                weight+=weighted*value;
                for(int lag=31;lag<=100;lag++) {
                    int j=pos-lag;
                    double match=Math.Max(pulses[j&Mask],
                        Math.Max(.85*Math.Max(pulses[(j-1)&Mask],pulses[(j+1)&Mask]),
                                 .55*Math.Max(pulses[(j-2)&Mask],pulses[(j+2)&Mask])));
                    scores[lag]+=weighted*match;
                }
            }
            int best=0;
            double highest=0;
            for(int lag=31;lag<=100;lag++) {
                // Prefer continuity and avoid locking to a multiple of the pulse.
                double score=scores[lag]*(1-.0016*(lag-31));
                if(period!=0&&Math.Abs(period-lag)<=1)score*=1.08;
                if(score>highest) {highest=score;best=lag;}
            }
            if(best==0 || scores[best]<1.35*peak*peak || highest<weight*.36) {period=0;return;}
            if(Math.Abs(period-best)>2)anchor=tick;
            else {
                int error=(tick-anchor+best/2)%best-best/2;
                if(Math.Abs(error)<=4)anchor+=error;
            }
            period=best;
        }
    }

    // Four input bands with independent gain and one common keyboard pulse.
    // Ignore unselected bands for both triggering and tempo estimation.
    sealed class AutoBeat {
        const int N=4096;
        const double Floor=.00014;
        public readonly StereoTransform Spectrum=new StereoTransform(N);
        readonly BeatClock rhythm=new BeatClock();
        readonly double[] previous=new double[N/2],energy=new double[4],rise=new double[4],peaks=new double[4];
        readonly double[] average=new double[4],mean=new double[4],deviation=new double[4];
        readonly double[] pulse=new double[4],recent=new double[4];
        readonly int[] blocked=new int[4];
        public int Bpm {get{return rhythm.Bpm;}}
        int warmup;
        public bool Audible {get;private set;}
        public bool Hit {get;private set;}
        public void ChangeSelection() {
            // Retain the spectrum and noise estimates, but never replay old hits.
            rhythm.Reset();Hit=false;
            Array.Clear(pulse,0,4);Array.Clear(blocked,0,4);
        }
        public double Update(int selection,int sensitivity,double[] bands) {
            // A partially filled FFT window introduces a sharp cut across the
            // waveform. Prime the first window once, not at every beat.
            if(warmup<8){warmup++;return 0;}
            Spectrum.Transform();
            Array.Clear(energy,0,4);Array.Clear(rise,0,4);
            int z=0;
            for(int k=2;k<N/2;k++){
                double hz=k*(48000.0/N);
                if(hz>=20000)break;
                if(z<3 && hz>=BeatBands.Edges[z+1])z++;
                double power=Spectrum.Energy(k),mag=Math.Sqrt(power);
                double change=Math.Max(0,mag-previous[k]);
                previous[k]=mag;
                energy[z]+=power;
                rise[z]+=change*change;
            }
            // A sharp attack can spread a monotone spectral tail into the
            // next band. Require local maxima in the band before amplifying it.
            Array.Clear(peaks,0,4);
            z=0;
            for(int k=2;k<N/2-1;k++) {
                double hz=k*(48000.0/N);
                if(hz>=20000)break;
                if(z<3 && hz>=BeatBands.Edges[z+1])z++;
                double m=previous[k];
                if(m>previous[k-1] && m>=previous[k+1])peaks[z]+=m*m;
            }
            bool predicted=rhythm.Expected;
            double strongest=0,accent=0;
            double thresholdScale=Math.Exp((55-sensitivity)*.018);
            Audible=false;
            for(int i=0;i<4;i++) {
                double v=Math.Sqrt(energy[i]);
                // PCEN on the local RMS amplitude, with a 400 ms smoother,
                // power-law gain, bias and square-root compression.
                average[i]+=.02469*(v-average[i]);
                recent[i]=Math.Max(v,recent[i]*.985);
                double gain=Floor+Math.Pow(average[i],.90);
                double normalized=Math.Sqrt(1+v/gain)-1;
                double flux=Math.Sqrt(1+Math.Sqrt(rise[i])/gain)-1;
                double threshold=Math.Max(.060,mean[i]+2.4*deviation[i])*thresholdScale;
                if(predicted)threshold*=.88;
                double delta=Math.Min(1.0,flux)-mean[i];
                mean[i]+=.026*delta;
                deviation[i]+=.026*(Math.Abs(delta)-deviation[i]);
                // A small absolute gate prevents amplifying digital silence.
                // No other band's loudness enters the gain or trigger.
                bool present=v>Math.Max(Floor,recent[i]*.028) && peaks[i]>Math.Max(Floor*Floor*2,energy[i]*.10);
                if(present)Audible=true;
                if((selection & (1<<i))==0){bands[i]=0;continue;}
                if(blocked[i]>0)blocked[i]--;
                bool hit=present && blocked[i]==0 && flux>threshold && v>average[i]*.60;
                if(hit) {
                    blocked[i]=9;
                    pulse[i]=Math.Min(1.0,(predicted?.85:.74)+.25*flux);
                    // Treble hits often subdivide the main pulse. Weight their
                    // timing votes less while preserving full light intensity.
                    double vote=i==3?.42:i==2?.86:1;
                    accent=Math.Max(accent,vote*(.89+.11*Math.Min(1,flux)));
                } else pulse[i]*=.887;
                double glow=present?Math.Min(.32,normalized*.63):0;
                double value=Math.Max(glow,pulse[i]);
                bands[i]=value<.012?0:value;
                strongest=Math.Max(strongest,bands[i]);
            }
            Hit=accent>0;
            rhythm.Push(accent);
            return strongest;
        }
    }
}
