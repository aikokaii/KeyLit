using System;
namespace KeyLit {
    static class PhraseTests {
        static int Main() {
            int fail=0;
            foreach(bool singer in new[]{false,true}) {
                var d=new Detector {Mode=2};int lit=0;double max=0;
                double[] freq={110,146.8,220,293.7,329.6,392,493.9,523.25};
                for(int j=0;j<freq.Length;j++) {
                    double phase=0;
                    for(int n=0;n<48000;n++) {
                        double t=n/48000.0;
                        phase+=freq[j]*(singer?1+.014*Math.Sin(2*Math.PI*5*t):1)*2*Math.PI/48000;
                        double amp=Math.Min(1,t*36)*Math.Min(1,Math.Max(0,(.78-t)*25));
                        double s=0;
                        for(int k=1;k<=22;k++){
                            double f=k*freq[j];
                            double formant=1+6*Math.Exp(-Math.Pow((f-720)/170,2))+7*Math.Exp(-Math.Pow((f-1340)/185,2))+3*Math.Exp(-Math.Pow((f-2480)/210,2));
                            s+=Math.Sin(k*phase)*amp*(singer?formant*.05:.32*Math.Exp(-t*(1.5+k*.085)))/k;
                        }
                        d.Add(s,s,55);
                        if(n%480==479&&d.Level>.15)lit++;
                        max=Math.Max(d.Level,max);
                    }
                }
                Console.WriteLine("{0}: lit={1} of 800, triggers={2}, peak={3:0.000}",singer?"Sung vowel with vibrato":"Plucked harmonics",lit,d.Beats,max);
                if(singer?lit<380:lit>100)fail++;
            }
            return fail;
        }
    }
}
