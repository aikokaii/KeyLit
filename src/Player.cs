using System;
using System.Threading;
using System.Diagnostics;
using System.ComponentModel;

namespace KeyLit {
    sealed class Signal {
        public string Title, Note;
        public int[] RGB;
        public double[] Bars;
        public int Hits;
        public bool Sound;
        public Signal(string title, string note) {Title=title; Note=note;}
    }
    sealed class Player {
        readonly Options opt;
        readonly ManualResetEvent stop=new ManualResetEvent(false);
        Thread thread;
        public volatile Signal Now;
        public volatile bool Running;
        public volatile bool Failed;
        public volatile Controller Device;
        public volatile int Writes;
        public Player(Options options) { opt=options; }
        public void Start() {
            if(Running)return;
            stop.Reset();Failed=false;Device=null;Writes=0;
            Now=new Signal("Menghubungkan…","Memeriksa kontroler RGB");
            Running=true;
            thread=new Thread(Run); thread.IsBackground=true;
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }
        public void Stop() {stop.Set();}
        public void Close() {
            Stop();
            if(thread==null || thread.Join(2100)) stop.Close();
        }
        static string Hint(Exception e) {
            var w=e as Win32Exception;
            if(w!=null)return "Windows "+w.NativeErrorCode+"  ·  Tutup aplikasi RGB lain";
            if(e is InvalidOperationException) return e.Message;
            return "Kode 0x"+e.HResult.ToString("X8");
        }
        void Run() {
            try {
                using(var lights=new Lights()) {
                    Device=lights.Device;
                    bool saved=lights.Snapshot();
                    Stopwatch timer=Stopwatch.StartNew();
                    bool hasOutput=false;
                    try {
                        while(!stop.WaitOne(0)) {
                            int scene=opt.Scene;
                            if(scene!=0) {
                                try {
                                    using(var fx=new Motion()) {
                                        var track=opt.Track;
                                        while(!stop.WaitOne(0)&&opt.Scene==scene&&(scene!=14||track==opt.Track)) {
                                            var rgb=fx.Tick(opt,scene,timer.ElapsedMilliseconds,false);
                                            if(stop.WaitOne(0)||opt.Scene!=scene)break;
                                            lights.Paint(rgb);Writes=lights.Writes;hasOutput=true;
                                            Now=new Signal(Motion.Names[scene],fx.Note){RGB=rgb,Sound=true};
                                            int wait=scene==1||scene==13||fx.Completed?100:scene==6?Math.Max(16,1000/opt.Rate):36;
                                            stop.WaitOne(wait);
                                        }
                                    }
                                } catch(Exception e) {
                                    Failed=true;
                                    Now=new Signal("Efek dihentikan",scene==13?"Sensor GPU NVIDIA tidak tersedia":Hint(e));
                                    return;
                                }
                                if(opt.Scene==0&&hasOutput){lights.Paint(opt.Render(new Detector()));hasOutput=false;}
                                continue;
                            }
                            int src=opt.Source;
                            int pid=src==0?Audio.Spotify():0;
                            if(src==0 && pid==0) {
                                if(hasOutput) { lights.Paint(opt.Render(new Detector())); hasOutput=false; }
                                Now=new Signal("Menunggu Spotify","Buka aplikasi Spotify di laptop");
                                stop.WaitOne(350);continue;
                            }
                            Audio audio=null;
                            try {
                                if(src!=2) audio=new Audio(pid);
                                var dsp=new Detector();
                                long begin=timer.ElapsedMilliseconds, testAt=begin+1200, next=begin, packet=begin;
                                int simulated=0;
                                Now=new Signal("Menunggu audio",src==0?"Putar lagu di laptop ini":"Putar suara di perangkat ini");
                                while(!stop.WaitOne(0)&&src==opt.Source&&opt.Scene==0) {
                                    dsp.Mode=opt.Filter;
                                    if(src==2) {
                                        if(stop.WaitOne(8)) break;
                                        int due=(int)((timer.ElapsedMilliseconds-begin)*48-simulated);
                                        if(due>4800) {begin=timer.ElapsedMilliseconds;simulated=0;due=0;}
                                        if(due>0) { dsp.Demo(simulated,due,24000,.72,opt.Sensitivity);simulated+=due; }
                                        if(simulated>=48000*180) { simulated-=48000*180;begin+=180000; }
                                    } else {
                                        int n=audio.Read(dsp,opt.Sensitivity);
                                        long current=timer.ElapsedMilliseconds;
                                        if(n>0) packet=current;
                                        else if(current-packet>35) {dsp.Quiet((int)Math.Min(current-packet,120)*48,opt.Sensitivity);packet=current;}
                                    }
                                    long ms=timer.ElapsedMilliseconds;
                                    if(ms>=testAt) {
                                        testAt=ms+1200;
                                        if((src==0 && Audio.Spotify()!=pid)||(src==1 && audio.OutputChanged())) break;
                                    }
                                    if(ms<next) continue;
                                    next=ms+36; // cap updates to <28 per second
                                    var rgb=opt.Render(dsp);
                                    string route=src==0?"Spotify":src==2?"Demo 120 BPM":audio.DefaultOnly?"Output utama":"Semua audio";
                                    string title=dsp.Active?(src==2?"Demo 120 BPM":"Mengikuti audio"):dsp.HasAudio?"Menunggu ketukan":"Menunggu audio";
                                    string detail=dsp.Active?(src==2?"Simulasi":"Ketukan")+"  ·  "+dsp.Beats+"  ·  "+Options.Filters[dsp.Mode]
                                       :dsp.HasAudio?"Filter aktif  ·  "+Options.Filters[dsp.Mode]
                                       :src==0?"Putar lagu di Spotify desktop":src==2?"Simulasi tanpa suara":"Putar suara di laptop";
                                    if(src==1&&audio.DefaultOnly) detail=route+"  ·  "+(dsp.Active?dsp.Beats+" ketukan":"Menunggu suara");
                                    if(dsp.Mode==2) {
                                        title=dsp.Active?"Mengikuti vokal":dsp.HasAudio?"Menunggu vokal":"Menunggu audio";
                                        detail=src==2?"Simulasi vokal tanpa suara":dsp.Active?route+"  ·  Vokal":dsp.HasAudio?"Mencari pola suara manusia":detail;
                                    }
                                    var signal=new Signal(title,detail);
                                    signal.RGB=rgb;signal.Bars=(double[])dsp.Bands.Clone();
                                    signal.Hits=dsp.Beats;signal.Sound=dsp.Active;
                                    if(stop.WaitOne(0)||opt.Scene!=0||src!=opt.Source)break;
                                    try {
                                        if(dsp.Active || lights.Writes>0) lights.Paint(rgb);
                                        hasOutput=dsp.Active;
                                    }
                                    catch(Exception e) { Failed=true;Now=new Signal("RGB terputus",Hint(e));return; }
                                    Writes=lights.Writes; Now=signal;
                                }
                            } catch(Exception e) {
                                if(hasOutput) { lights.Paint(opt.Render(new Detector())); hasOutput=false; }
                                Now=new Signal("Audio belum tersambung","Mencoba lagi  ·  0x"+e.HResult.ToString("X8"));
                                stop.WaitOne(650);
                            } finally {if(audio!=null)audio.Dispose();}
                        }
                    } finally {
                        bool touched=lights.Writes>0;
                        lights.Rest();
                        Writes=lights.Writes;
                        if(!Failed) Now=new Signal("Sinkronisasi berhenti",
                            !touched?"Lampu tidak diubah":saved?"Profil awal dipulihkan":"Putih redup  ·  Fn + Spasi untuk ganti");
                    }
                }
            } catch(Exception e) {Failed=true;Now=new Signal("Periksa keyboard",Hint(e));}
            finally {Running=false;}
        }
    }
}
