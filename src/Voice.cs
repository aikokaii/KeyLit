using System;

namespace KeyLit {
    // Read the existing packed stereo FFT. Estimate voiced energy without
    // storing audio or requiring a model, a microphone or another FFT.
    sealed class Voice {
        const int First=4, Last=162;
        readonly double[] power=new double[Last+3];
        readonly double[] notes=new double[Last+3];
        readonly double[] magnitude=new double[Last+3];
        readonly double[] bands=new double[4];
        public readonly double[] Glow=new double[4];
        double reference, envelope, slow, confidence;
        int held, cooldown;
        public double Level {get {return envelope;}}
        public bool Present {get {return held>0;}}
        public bool Accent {get;private set;}
        public void Clear() {
            reference=envelope=slow=confidence=0;
            held=cooldown=0;Accent=false;
            Array.Clear(Glow,0,4);
        }
        public void Update(double[] re,double[] im,double total,double sens) {
            Array.Clear(bands,0,4);
            double top=0,energy=0;
            for(int k=First;k<=Last+1;k++) {
                int j=re.Length-k;
                double lr=(re[k]+re[j])*.5, li=(im[k]-im[j])*.5;
                double rr=(im[k]+im[j])*.5, ri=(re[j]-re[k])*.5;
                double mid=(lr+rr)*(lr+rr)+(li+ri)*(li+ri);
                double side=(lr-rr)*(lr-rr)+(li-ri)*(li-ri);
                // Attenuate components panned far to either side. Mono stays intact.
                double p=.5*mid*Math.Max(.05,(mid-.80*side)/(mid+side+1e-18));
                power[k]=p;
                if(k>Last)break;
                if(k>=8) {
                    top=Math.Max(top,p);energy+=p;
                    bands[k<20?0:k<43?1:k<86?2:3]+=p;
                }
            }
            double rms=Math.Sqrt(energy),floor=Math.Max(.00012,total*(.066-.043*sens));
            bool plausible=rms>floor && bands[0]+bands[1]>.045*energy
                && bands[2]+bands[3]>(.012-.009*sens)*energy;
            double score=plausible?Harmonics(top,sens):0;
            bool voiced=score>=(.67-.22*sens);
            confidence+=((voiced?1:0)-confidence)*(voiced?.30:.19);
            bool lockOn=voiced && confidence>=(held>0?.28:.64);
            double target=0;
            if(lockOn) {
                held=10;
                reference=Math.Max(rms,reference*.994);
                target=Math.Min(1,Math.Pow(rms/Math.Max(reference,.0006),.70)*(.82+.29*sens));
            } else {
                if(held>0)held--;
                reference*=.994;
            }
            // Gentle release over gaps between phonemes, including unvoiced consonants.
            double before=envelope;
            envelope+=(target-envelope)*(target>envelope?.31:held>0?.036:.095);
            if(envelope<.002)envelope=0;
            if(cooldown>0)cooldown--;
            Accent=lockOn && cooldown==0 && envelope>.135 && (before<.13 || envelope>slow*1.21+.055)
                && envelope-before>.027;
            if(Accent)cooldown=21;
            slow+=(envelope-slow)*.055;
            for(int i=0;i<4;i++){
                double v=lockOn?Math.Min(1,target*(.24+1.08*Math.Pow(bands[i]/(energy+1e-18),.35))):0;
                Glow[i]+=(v-Glow[i])*(v>=Glow[i]?.29:.085);
            }
        }
        double Harmonics(double peak,double sens) {
            // Find stable, narrow spectral peaks and fit a common fundamental.
            // Require overtones on both sides of 1 kHz to reject isolated notes.
            int count=0;
            double weight=0, best=0;
            for(int i=First+1;i<=Last;i++) {
                double m=power[i];
                if(m<=power[i-1]||m<power[i+1]||m<peak*(.007-.005*sens))continue;
                double offset=.5*(power[i-1]-power[i+1])/(power[i-1]+power[i+1]-2*m);
                notes[count]=i+offset;
                magnitude[count]=Math.Sqrt(Math.Min(peak,m));
                weight+=magnitude[count++];
            }
            if(count<3 || count>33)return 0;
            // 23.4375 Hz per FFT bin. Search from 82 to 562 Hz.
            for(double baseBin=3.5;baseBin<=24;baseBin+=.125) {
                double covered=0,previous=0;
                bool hasResonance=false;
                int matched=0, first=100, prev=0;
                bool upper=false,lower=false,pair=false;
                for(int n=0;n<count;n++) {
                    int h=(int)(notes[n]/baseBin+.5);
                    if(h<1||h>25)continue;
                    double error=Math.Abs(notes[n]-h*baseBin);
                    double tolerance=Math.Min(baseBin*.187,.62+.003*notes[n]);
                    if(error>tolerance||prev==h)continue;
                    if(h==prev+1 && prev>0)pair=true;
                    // A vowel has resonant bands. A plain harmonic note tends to
                    // have progressively weaker overtones even at a changing pitch.
                    if(previous>0 && magnitude[n] > previous*(1.37-.18*sens))hasResonance=true;
                    previous=magnitude[n];
                    prev=h;first=Math.Min(h,first);
                    upper|=notes[n]>=43;lower|=notes[n]<39;
                    covered+=magnitude[n]*(1-.24*error/tolerance);
                    matched++;
                }
                if(matched<3||!upper||!lower||!pair||first>3||!hasResonance)continue;
                double fit=covered/weight;
                if(matched==3)fit*=.84;
                if(baseBin<5 && matched<4)fit*=.72;
                best=Math.Max(best,fit);
            }
            return best;
        }
    }
}
