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
                CheckDevices();
                var opt=new Options();
                var cmd=Command.Parse(new[]{"set","-e","Swipe","-s","8","-d","left","-b","low","-c","128,15,48,255,0,0,255,255,255,0,0,0"});
                Assert(cmd.Profile.Scene==8 && cmd.Profile.Speed==8 && cmd.Profile.Direction==0 && cmd.Profile.Current[0]==0x800f30 && cmd.Profile.Brightness==50,"CLI");
                Assert(Options.ReadFilter("2")==0 && Options.ReadFilter("3")==0,"retired filters");
                for(int i=0;i<3;i++)Assert(Options.ReadFilter(Options.FilterId(i).ToString())==i,"filter round trip");
                var q=new Detector();
                q.Quiet(48000*3,55);Assert(!q.Active && q.Beats==0,"silent");
                int[] targets={8,2,2};
                int[][] expected={ new[]{6,6,6,6}, new[]{6,0,0,0}, new[]{0,0,0,0} };
                for(int f=0;f<3;f++){
                    opt.Filter=f;
                    for(int freq=0;freq<4;freq++){
                        var d=new Detector {Mode=opt.Filter};
                        int hz=new[]{70,520,1800,7200}[freq];
                        for(int n=0;n<6*16800;n++) {
                            double t=(n%16800)/48000.0;
                            double sample=Math.Sin(2*Math.PI*hz*t)*Math.Min(1,t*125)*Math.Exp(-22*t)*.45;
                            d.Add(sample,f==2?sample:-sample,55);
                        }
                        Console.WriteLine("{0} {1}Hz = {2} expected {3}",Options.Filters[f],hz,d.Beats,expected[f][freq]);
                        if(d.Beats!=expected[f][freq]) fail++;
                        if(expected[f][freq]==0 && (d.Level>0||d.Power>0))fail++;
                    }
                    foreach(int bpm in new[]{80,120,155}) {
                        foreach(double gain in new[]{.006,.72}) {
                            var d=new Detector {Mode=f};
                            int interval=2*(int)Math.Round(48000.0*30/bpm);
                            d.Demo(0,interval*4,interval,gain,55);
                            Console.WriteLine("Demo {0} {1} BPM at {2} = {3}/{4}",Options.Filters[f],bpm,gain,d.Beats,targets[f]);
                            if(d.Beats!=targets[f])fail++;
                            d.Quiet(48000,55);Assert(!d.Active && d.Level==0&&d.Power==0,"pause");
                        }
                    }
                }
                var flip=new Detector {Mode=1};
                flip.Demo(0,24000*4,24000,.64,55);
                Assert(flip.Beats==2,"initial bass");
                flip.Mode=2;
                Assert(flip.Beats==0&&flip.Power==0,"reset switch");
                flip.Demo(24000*4,24000*4,24000,.64,55);
                Assert(flip.Beats==2,"switch to vocal");
                for(int i=0;i<48000*5;i++) q.Add(.6*Math.Sin(i*Math.PI*120/48000),.6*Math.Sin(i*Math.PI*120/48000),55);
                Console.WriteLine("Steady tone onsets "+q.Beats);Assert(q.Beats<=2,"false positives");
                var mix=new Detector();var reject=new Detector{Mode=2};
                for(int i=0;i<16*24000;i++) {
                    double t=i/48000.0, a=t%.5;
                    double kick=.48*Math.Exp(-21*a)*Math.Sin((60*a+.55*(1-Math.Exp(-30*a)))*Math.PI*2);
                    double h=.11*Math.Exp(-75*(t%.25))*Math.Sin(2*Math.PI*5800*t);
                    double part=.115*Math.Sin(2*Math.PI*262*t)+.09*Math.Sin(2*Math.PI*330*t)+.03*Math.Sin(2*Math.PI*147*t);
                    mix.Add(part+kick+h,part-kick+h,55);
                    reject.Add(part+kick+h,part+kick+h,55);
                }
                Console.WriteLine("Stereo kick with chords and syncopated hats: {0} / 32",mix.Beats);
                Assert(mix.Beats>=31 && mix.Beats<=33,"polyphonic beat detection");
                Console.WriteLine("Instrumental triggers in voice mode: "+reject.Beats);
                Assert(reject.Beats==0,"instrumental false positives");
                byte[] frame=Lights.Frame(new[]{0xf34e12,0,0,0x765432});
                Assert(frame.Length==33&&frame[0]==204&&frame[1]==22&&frame[2]==1&&frame[5]==243&&frame[6]==78&&frame[7]==18&&frame[16]==50,"HID format");
                foreach(int style in new[]{0,1,2}) {
                    opt.Style=style;
                    for(int i=0;i<6;i++) {opt.Palette=i;Assert(opt.Render(q).Length==4,"render");}
                }
                int[] rgb={0x10aaff,0xef4122,0x5712be,0xdc342b};
                for(int f=0;f<Motion.Names.Length;f++){
                    var o=new Options {Scene=f,Custom=rgb,Palette=5,Speed=4,Direction=0,Swipe=1,Clear=true,Boost=84,Rate=48,Brightness=62,Filter=2};
                    var saved=Library.Profile(o,"Contoh");
                    var restored=Library.Parse(saved);
                    Assert(restored.Scene==f && restored.Current[1]==rgb[1] && restored.Speed==4 && restored.Brightness==62 && restored.Filter==2 && restored.Rate==48 && restored.Clear,"profil "+f);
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
                var example=Library.Parse(Library.Read("Pendar Senja.json"));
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
