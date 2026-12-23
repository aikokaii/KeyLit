using System;
using System.Diagnostics;
using System.Threading;
namespace KeyLit {
    class Checks {
        static void Assert(bool ok,string test) {if(!ok)throw new Exception(test);}
        static void CheckDevices() {
            ushort[] products={0xC983,0xC993,0xC955,0xC965,0xC975,0xC984,0xC994,0xC985,0xC995};
            string[] names={"LOQ","LOQ","Legion","Legion","Legion","Legion / Slim","Legion / Slim","Legion Pro","Legion Pro"};
            int[] years={2023,2024,2020,2021,2022,2023,2024,2023,2024};
            const string prefix=@"\\?\HID#VID_048D&PID_";
            for(int i=0;i<products.Length;i++) {
                ushort id=products[i];
                string path=prefix+id.ToString("X4")+"&MI_01&Col05#fixture";
                var target=Controller.Lookup(Controller.PathProduct(path.ToLowerInvariant()));
                Assert(target!=null && target.Product==id && target.Series==names[i] && target.Year==years[i],"catalog "+path);
                Assert(target.Matches(0x048d,id,0xff89,0xcc,33),target.Id);
                Assert(!target.Matches(0x048c,id,0xff89,0xcc,33),"wrong VID");
                Assert(!target.Matches(0x048d,products[(i+1)%products.Length],0xff89,0xcc,33),"changed device");
                Assert(!target.Matches(0x048d,id,0x01,0x06,33),"keyboard input");
                Assert(!target.Matches(0x048d,id,0xff88,0xcc,33),"wrong page");
                Assert(!target.Matches(0x048d,id,0xff89,0xcd,33),"wrong usage");
                Assert(!target.Matches(0x048d,id,0xff89,0xcc,32) && !target.Matches(0x048d,id,0xff89,0xcc,34),"wrong length");
                Assert(target.Label(i<2?"Legion ABC":"LOQ ABC")==target.Label(null),"mismatched BIOS");
                Assert(target.Label(i<2?"LOQ ABC":"LENOVO Legion ABC").EndsWith(" ABC"),"model");
                Console.WriteLine("HID fixture OK  "+target.Id+"  "+target.Series+" "+target.Year);
            }
            foreach(string suffix in new[]{"C9933#","C99#","C993","C99Z#","C993_","C993 #","C693#","C986#","C996#","C963#","C973#","0000#"}) {
                Assert(Controller.Lookup(Controller.PathProduct(prefix+suffix))==null,"reject "+suffix);
            }
            Assert(Controller.PathProduct(prefix+"C993#abc")==0xC993,"simple HID");
            Assert(Controller.PathProduct(prefix.Replace("048D","8086")+"C993#abc")==0,"other vendor");
            Assert(Controller.PathProduct("x"+prefix+"C993#abc")==0,"non-HID prefix");
            Assert(Controller.List().Split('\n').Length==products.Length,"list count");
            Console.WriteLine("Invalid HID fixtures rejected");
        }
        static void Tone(Detector d,double hz,int n,double amplitude,int sensitivity) {
            for(int j=0;j<n;j++){
                double sample=amplitude*Math.Sin(2*Math.PI*hz*j/48000);
                d.Add(sample,-sample,sensitivity);
            }
        }
        static void CheckMusicStyles() {
            var d=new Detector {Selection=1};
            var o=new Options {Selection=1,Brightness=100,Palette=4};
            const int interval=24000;
            int start=0;
            for(int beat=1;beat<=5;beat++) {
                int stop=(beat-1)*interval+5760;
                d.Demo(start,stop-start,interval,.72,55);
                start=stop;
                Assert(d.Beats==beat && d.Active && d.Power>0,"shared kick "+beat);
                o.Style=Options.Flow;o.Palette=4;
                var glow=o.Render(d);
                int head=(beat-1)%4;
                for(int j=0;j<3;j++)
                    Assert(glow[(head+4-j)%4]>glow[(head+3-j)%4],"Flow direction and wrap");
                o.Palette=0;
                var flow=o.Render(d);
                o.Style=Options.Pulse;
                var pulse=o.Render(d);
                o.Style=Options.ColorShift;
                var shift=o.Render(d);
                for(int i=0;i<4;i++) {
                    double strength=.092+.14*d.Level+(.76*d.Power+.16)*Math.Pow(.38,(beat+3-i)%4);
                    Assert(flow[i]==Options.Scale(o.Current[i],strength),"v2.1 Flow color");
                    Assert(pulse[i]==Options.Scale(o.Current[i],d.Level),"fixed Pulse colors");
                    Assert(shift[(i+beat)%4]==pulse[i],"Color Shift rotation");
                }
                double power=d.Power;
                d.Demo(start,480,interval,.72,55);start+=480;
                Assert(Math.Abs(d.Power-power*.934)<.000001,"v2.1 Flow decay");
            }
            d.Quiet(48000,55);
            Assert(!d.Active && d.Power==0,"Flow returns to rest");
            o.Style=Options.Flow;
            Assert(o.Render(d)[0]==Options.Scale(o.Current[0],.092),"dim Flow idle");
            for(int style=0;style<Options.StyleNames.Length;style++) {
                o.Style=style;
                var copy=Library.Parse(Library.Profile(o,"Style"));
                Assert(copy.Style==style && copy.Selection==1 && copy.Scene==0,"style round trip");
            }
            string old=Library.Profile(new Options{Style=Options.Flow},"Compatibility")
                .Replace("\"music_style\":\"Flow\",","").Replace("\"Music\"","\"Musik\"");
            Assert(Library.Parse(old).Style==Options.ColorShift,"previous combined-band profile");
            Assert(Library.Parse(old.Replace("\"band_mask\":15,","")).Style==Options.Flow,"v2.1 profile");
            Assert(Motion.SceneIndex("Kustom")==14 && Motion.SceneIndex("Suhu GPU")==13 &&
                Motion.SceneIndex("Temperature")==13 && Motion.SceneIndex("Music")==0,"legacy effect aliases");
            Console.WriteLine("Pulse, Flow, Color Shift, profile migration and style switching OK");
        }
        static void CheckCombinations() {
            int[] tones={80,520,2000,8000};
            int[] counts=new int[5];
            var opt=new Options{Palette=4,Brightness=100};
            var timer=Stopwatch.StartNew();
            for(int mask=1;mask<=BeatBands.All;mask++) {
                int count=0;
                opt.Selection=mask;
                var clone=Library.Parse(Library.Profile(opt,"Selection"));
                Assert(clone.Selection==mask,"mask round trip "+mask);
                for(int band=0;band<4;band++) {
                    bool on=(mask&(1<<band))!=0;
                    if(on)count++;
                    var d=new Detector {Selection=mask};
                    d.Quiet(9600,55);
                    for(int n=0;n<14400;n++){
                        double t=n/48000.0;
                        double v=.50*Math.Sin(2*Math.PI*tones[band]*t)*Math.Min(1,t*70)*Math.Exp(-18*t);
                        d.Add(v,-v,55);
                        if(n%480!=479)continue;
                        for(int style=0;style<Options.StyleNames.Length;style++){
                            opt.Style=style;
                            int[] frame=opt.Render(d);
                            if(style!=Options.Flow || !d.Active)
                                Assert(Array.TrueForAll(frame,c=>c==frame[0]),"uniform brightness");
                            else if(d.Beats==1)
                                Assert(frame[0]>frame[3] && frame[3]>frame[2] && frame[2]>frame[1],"Flow trail");
                            int resting=style==Options.Flow?Options.Scale(opt.Current[0],.092):0;
                            if(!on)Assert(frame[0]==resting,"rejected band triggered "+mask+" "+tones[band]);
                        }
                    }
                    Assert(d.Beats==(on?1:0),"isolated transient "+mask+" band "+band+" hits "+d.Beats);
                }
                counts[count]++;
                Console.WriteLine("Selection {0,2}  {1} OK",mask,BeatBands.Label(mask));
            }
            Assert(counts[1]==4 && counts[2]==6 && counts[3]==4 && counts[4]==1,"complete combinations");
            Console.WriteLine("15 masks x 4 frequencies, all three music styles verified in "+timer.ElapsedMilliseconds+" ms");
            var combo=new Detector {Selection=5};
            Tone(combo,520,12000,.6,55);
            Assert(!combo.Active&&combo.Beats==0&&combo.HasAudio,"unselected audio");
            combo.Quiet(24000,55);
            for(int n=0;n<24000;n++) {
                double t=n/48000.0;
                double e=Math.Min(1,t*70)*Math.Exp(-14*t);
                combo.Add(.4*Math.Sin(2*Math.PI*80*t)*e,.3*Math.Sin(2*Math.PI*2000*t)*e,55);
            }
            Assert(combo.Beats==1,"simultaneous attacks counted once");
            combo.Quiet(24000,55);
            Tone(combo,2000,9600,.4,55);
            Assert(combo.Active&&combo.Beats==2,"either band triggers");
            combo.Selection=2;
            Assert(!combo.Active&&combo.Beats==0&&combo.Tempo==0,"switch resets pulses");
            Tone(combo,2000,12000,.4,55);
            Assert(!combo.Active&&combo.Beats==0,"no stale hit");
            var treble=new Detector{Selection=8};
            for(int j=0;j<24000;j++){
                double t=j*2*Math.PI/48000;
                double v=.50*Math.Sin(80*t)+.015*Math.Sin(8000*t);
                treble.Add(v,v,55);
            }
            Assert(treble.Level>.08 && treble.Bands[0]==0 && treble.Bands[3]>.08,"weak treble under strong bass");
            foreach(int bpm in new[]{80,120,155}){
                int interval=(int)Math.Round(2880000.0/bpm);
                var d=new Detector();
                d.Demo(0,interval*14,interval,.72,55);
                Console.WriteLine("Demo {0} -> {1} BPM | {2} accents",bpm,d.Tempo,d.Beats);
                Assert(Math.Abs(d.Tempo-bpm)<=3,"tempo "+bpm);
                d.Quiet(96000,55);
                Assert(!d.Active&&!d.HasAudio&&d.Tempo==0,"silence");
            }
            var held=new Detector();
            Tone(held,80,48000*2,.4,55);
            Assert(held.Beats==1,"sustained tone");
            var profile=Library.Profile(new Options(),"Test");
            string legacy=profile.Replace("\"music_style\":\"Pulse\",","").Replace("\"band_mask\":15,","");
            foreach(int id in new[]{0,1,2,3,4,5,6}) {
                var restored=Library.Parse(legacy.Replace("\"filter\":0","\"filter\":"+id).Replace("\"style\":0","\"style\":2"));
                Assert(restored.Selection==(id==1?1:15) && restored.Style==0,"legacy profile "+id);
            }
            foreach(int invalid in new[]{-1,0,16,100}) {
                bool rejected=false;
                try{Library.Parse(profile.Replace("\"band_mask\":15","\"band_mask\":"+invalid));}catch(System.IO.InvalidDataException){rejected=true;}
                Assert(rejected,"invalid band_mask");
            }
            Assert(BeatBands.Toggle(15,1)==1 && BeatBands.Toggle(1,2)==3 && BeatBands.Toggle(3,1)==2 && BeatBands.Toggle(2,2)==15,"toggle band");
            Console.WriteLine("Live switches, simultaneous hits, quiet treble, tempo and profile migration OK");
        }
        [MTAThread] public static int Main(string[] args) {
            if(args.Length==1 && args[0]=="check-hid") {
                try {
                    using(var kb=new Lights()) {
                        Console.WriteLine("Verified control handle  "+kb.Detail+"  writes="+kb.Writes);
                        return kb.Writes==0?0:1;
                    }
                } catch(Exception e) {Console.WriteLine(e.Message);return 1;}
            }
            int fail=0;
            try {
                CheckDevices();CheckMusicStyles();CheckCombinations();
                var opt=new Options();
                var cmd=Command.Parse(new[]{"set","-e","Swipe","-s","8","-d","left","-b","low","-c","128,15,48,255,0,0,255,255,255,0,0,0"});
                Assert(cmd.Profile.Scene==8 && cmd.Profile.Speed==8 && cmd.Profile.Direction==0 && cmd.Profile.Current[0]==0x800f30 && cmd.Profile.Brightness==50,"CLI");
                var q=new Detector();
                q.Quiet(48000,55);Assert(!q.Active&&q.Beats==0,"silent");
                byte[] frame=Lights.Frame(new[]{0xf34e12,0,0,0x765432});
                Assert(frame.Length==33&&frame[0]==204&&frame[1]==22&&frame[2]==1&&frame[5]==243&&frame[6]==78&&frame[7]==18&&frame[16]==50,"HID format");
                foreach(int style in new[]{Options.Pulse,Options.Flow,Options.ColorShift}) {
                    opt.Style=style;
                    for(int i=0;i<6;i++) {opt.Palette=i;Assert(opt.Render(q).Length==4,"render");}
                }
                int[] rgb={0x10aaff,0xef4122,0x5712be,0xdc342b};
                for(int f=0;f<Motion.Names.Length;f++){
                    var o=new Options {Scene=f,Custom=rgb,Palette=5,Speed=4,Direction=0,Swipe=1,Clear=true,Boost=84,Rate=48,Brightness=62,Selection=13};
                    var saved=Library.Profile(o,"Example");
                    var restored=Library.Parse(saved);
                    Assert(restored.Scene==f && restored.Current[1]==rgb[1] && restored.Speed==4 && restored.Brightness==62 && restored.Selection==13 && restored.Rate==48 && restored.Clear,"profile "+f);
                    if(f==0)continue;
                    using(var m=new Motion()){
                        int[] first=m.Tick(o,f,0,true);bool changed=false;
                        for(int i=1;i<130;i++){
                            var now=m.Tick(o,f,i*83,true);var packet=Lights.Frame(now);
                            Assert(packet.Length==33 && packet[0]==204&&packet[1]==22&&packet[2]==1,"RGB report");
                            for(int z=0;z<4;z++)if(first[z]!=now[z])changed=true;
                        }
                        if(f!=1&&f!=6&&f!=13)Assert(changed,"dynamic "+Motion.Names[f]);
                    }
                }
                var fixture=Library.Parse(Library.Read("Borealis.json"));
                Assert(fixture.Scene==8&&fixture.Swipe==1&&fixture.Clear&&fixture.Current[0]==0x26f0d3,"4JX profile import");
                var example=Library.Parse(Library.Read("Sunset Glow.json"));
                Assert(example.Scene==14&&example.Track.effect_steps.Length==4,"4JX effect import");
                var clip=Library.ParseClip(Library.Text(Clip.Example()));
                bool end;clip.should_loop=false;var final=clip.At(clip.Length+500,out end);
                Assert(end && final[0]==clip.effect_steps[3].Colors()[0],"once");
                clip.should_loop=true;clip.At(clip.Length+30,out end);Assert(!end,"repeat");
                bool bad=false;try{Library.ParseClip("{\"effect_steps\":[{\"step_type\":\"Set\",\"rgb_array\":[234]}]}");}catch{bad=true;}Assert(bad,"reject malformed data");
                var left=new int[4];var right=new int[4];Motion.Sweep(left,rgb,1,false,false,false);Motion.Sweep(right,rgb,1,true,false,false);
                Assert(left[0]==rgb[1]&&right[1]==rgb[0],"direction");
                Motion.Sweep(right,rgb,8,true,true,true);Assert(right[0]==0&&right[3]==0,"black fill");
                using(var map=new System.Drawing.Bitmap(12,6)){
                    for(int x=0;x<12;x++)for(int y=0;y<6;y++)map.SetPixel(x,y,System.Drawing.Color.FromArgb(rgb[x/3]|unchecked((int)0xff000000)));
                    var actual=ScreenTones.Reduce(map,0);
                    for(int i=0;i<4;i++)Assert(actual[i]==rgb[i],"screen zone "+i);
                }
                Console.WriteLine("15 profile types, animated frames, sweep modes, ambient sampling and custom JSON OK");
                Console.WriteLine("DSP, RGB tests passed");
            } catch(Exception e){Console.WriteLine(e);fail++;}
            if(args.Length==0 || fail!=0) return fail;
            if(args[0]=="rgb-trial") {
                var test=new Options {Scene=1,Brightness=32,Speed=4};
                var runner=new Player(test);runner.Start();
                try {
                    foreach(int id in new[]{1,2,8,14}) {
                        test.Scene=id;
                        Thread.Sleep(920);
                        Console.WriteLine("{0} writes={1}",runner.Now.Title,runner.Writes);
                        if(runner.Failed || runner.Now.Title!=Motion.Names[id])fail++;
                    }
                }finally{runner.Close();}
                Console.WriteLine("Trial end "+runner.Now.Title+" | "+runner.Now.Note);
                return runner.Running||runner.Failed||runner.Writes<12?1:fail;
            }
            if(args[0]=="temperature") {
                using(var sensor=new Thermometer()) Console.WriteLine("NVML: "+sensor.Read()+" C");
                return 0;
            }
            if(args[0]=="system") {
                using(var a=new Audio(0)) {
                    var d=new Detector();
                    var w=Stopwatch.StartNew();
                    while(w.ElapsedMilliseconds<2400)a.Read(d,55);
                    Console.WriteLine("Windows audio: defaultOnly={0}, frames={1}, hits={2}",a.DefaultOnly,a.Frames,d.Beats);
                    Assert(a.Frames>0 && !a.DefaultOnly,"system mix via process loopback");
                }
                return 0;
            }
            if(args[0]=="format") {
                using(var a=new Audio(0,false)) {
                    Console.WriteLine("Output mix negotiation OK, device unchanged = "+(!a.OutputChanged()));
                }
                return 0;
            }
            if(args[0]=="live") {
                var test=new Options {Source=2,Brightness=53,Style=1};
                var player=new Player(test); player.Start();
                try {
                    Thread.Sleep(3400);
                    Console.WriteLine("Demo: {0}, hits {1}, frame writes {2}", player.Now.Title,player.Now.Hits,player.Writes);
                    Assert(player.Now.Hits>=5 && player.Writes>15 && !player.Failed,"HID live demo");
                    test.Source=0;test.Style=0;
                    Thread.Sleep(5000);
                    Console.WriteLine("Spotify: {0}, hits {1}, frame writes {2}",player.Now.Title,player.Now.Hits,player.Writes);
                } finally {
                    player.Close();
                    Console.WriteLine("Stop: {0} / {1} / writes {2}",player.Now.Title,player.Now.Note,player.Writes);
                }
                return player.Running||player.Failed?1:0;
            }
            try {
                using(var kb=new Lights()) {
                    Console.WriteLine("RGB opened: "+kb.Detail+" / valid prior state: "+kb.Snapshot()+" / writes: "+kb.Writes);
                }
            } catch(Exception e) {Console.WriteLine("HID: "+e);fail++;}
            int pid=Audio.Spotify();
            Console.WriteLine("Spotify pid "+pid);
            if(pid==0) return fail+1;
            try {
                using(var audio=new Audio(pid)) {
                    var d=new Detector();
                    var sw=Stopwatch.StartNew();
                    while(sw.ElapsedMilliseconds<3700) audio.Read(d,55);
                    Console.WriteLine("Spotify process loopback frames={0}, peak={1}, hits={2}",audio.Frames,audio.Peak,d.Beats);
                    Assert(audio.Frames>0,"packets");
                }
            } catch(Exception e){Console.WriteLine("audio: "+e);fail++;}
            return fail;
        }
    }
}
