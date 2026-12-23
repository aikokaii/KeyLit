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
            Now=new Signal("Connecting…","Checking RGB controller");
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
            if(w!=null)return "Windows "+w.NativeErrorCode+"  ·  Close other RGB apps";
            if(e is InvalidOperationException) return e.Message;
            return "Error 0x"+e.HResult.ToString("X8");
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
                                    Now=new Signal("Effect stopped",scene==13?"NVIDIA GPU sensor unavailable":Hint(e));
                                    return;
                                }
                                if(opt.Scene==0&&hasOutput){lights.Paint(opt.Render(new Detector()));hasOutput=false;}
                                continue;
                            }
                            int src=opt.Source;
                            int pid=src==0?Audio.Spotify():0;
                            if(src==0 && pid==0) {
                                if(hasOutput) { lights.Paint(opt.Render(new Detector())); hasOutput=false; }
                                Now=new Signal("Waiting for Spotify","Open the Spotify desktop app");
                                stop.WaitOne(350);continue;
                            }
                            Audio audio=null;
                            try {
                                if(src!=2) audio=new Audio(pid);
                                var dsp=new Detector();
                                long begin=timer.ElapsedMilliseconds, testAt=begin+1200, next=begin, packet=begin;
                                int simulated=0;
                                Now=new Signal("Waiting for audio",src==0?"Play a song on this laptop":"Play audio on this device");
                                while(!stop.WaitOne(0)&&src==opt.Source&&opt.Scene==0) {
                                    dsp.Selection=opt.Selection;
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
                                    string route=src==0?"Spotify":src==2?"Demo 120 BPM":audio.DefaultOnly?"Default output":"All audio";
                                    string title=dsp.Active?(src==2?"Demo 120 BPM":"Syncing to music"):dsp.HasAudio?"Waiting for beats":"Waiting for audio";
                                    if(dsp.Active && dsp.Tempo>0 && src!=2)title+="  ·  "+dsp.Tempo+" BPM";
                                    string detail=BeatBands.Label(dsp.Selection)+"  ·  "+dsp.Beats+(dsp.Beats==1?" beat":" beats");
                                    if(!dsp.HasAudio&&!dsp.Active)
                                        detail=src==2?"Silent demo":src==0?"Play a song in the Spotify desktop app":"Play audio on your laptop";
                                    else if(src==1&&audio.DefaultOnly)detail=route+"  ·  "+BeatBands.Label(dsp.Selection);
                                    var signal=new Signal(title,detail);
                                    signal.RGB=rgb;signal.Bars=(double[])dsp.Bands.Clone();
                                    signal.Hits=dsp.Beats;signal.Sound=dsp.Active;
                                    if(stop.WaitOne(0)||opt.Scene!=0||src!=opt.Source)break;
                                    if(dsp.Selection!=opt.Selection)continue;
                                    try {
                                        lights.Paint(rgb);
                                        hasOutput=dsp.Active;
                                    }
                                    catch(Exception e) { Failed=true;Now=new Signal("RGB disconnected",Hint(e));return; }
                                    Writes=lights.Writes; Now=signal;
                                }
                            } catch(Exception e) {
                                if(hasOutput) { lights.Paint(opt.Render(new Detector())); hasOutput=false; }
                                Now=new Signal("Audio unavailable","Retrying  ·  0x"+e.HResult.ToString("X8"));
                                stop.WaitOne(650);
                            } finally {if(audio!=null)audio.Dispose();}
                        }
                    } finally {
                        bool touched=lights.Writes>0;
                        lights.Rest();
                        Writes=lights.Writes;
                        if(!Failed) Now=new Signal("Sync stopped",
                            !touched?"Lights unchanged":saved?"Original profile restored":"Dim white  ·  Press Fn + Space to change");
                    }
                }
            } catch(Exception e) {Failed=true;Now=new Signal("Check your keyboard",Hint(e));}
            finally {Running=false;}
        }
    }
}
