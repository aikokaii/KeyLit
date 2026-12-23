using System;

namespace KeyLit {
    // Real and imaginary channels contain left and right audio. Summing mirrored
    // bin energies preserves stereo signals even when their polarities differ.
    sealed class StereoTransform {
        readonly int N, Mask;
        readonly double[] ringL,ringR,win,cosine,sine;
        readonly int[] reverse;
        public readonly double[] real,imag;
        int cursor;
        public StereoTransform(int size) {
            N=size;Mask=N-1;
            ringL=new double[N];ringR=new double[N];real=new double[N];imag=new double[N];
            win=new double[N];cosine=new double[N/2];sine=new double[N/2];reverse=new int[N];
            for(int i=0;i<N;i++) {
                double a=i*2*Math.PI/N;
                win[i]=(.42-.50*Math.Cos(a)+.08*Math.Cos(2*a))/(N*Math.Sqrt(.3046));
                int x=i, r=0;
                for(int j=1;j<N;j*=2) { r=(r<<1)|(x&1);x>>=1; }
                reverse[i]=r;
                if(i<N/2) {
                    cosine[i]=Math.Cos(a);sine[i]=-Math.Sin(a);
                }
            }
        }
        public void Add(double l,double r) {
            ringL[cursor]=l;ringR[cursor]=r;cursor=(cursor+1)&Mask;
        }
        public void Transform() {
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
        }
        public double Energy(int i) {
            int j=N-i;
            return (real[i]*real[i]+imag[i]*imag[i]+real[j]*real[j]+imag[j]*imag[j])*.5;
        }
    }

}
