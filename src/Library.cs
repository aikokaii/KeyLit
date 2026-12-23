using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace KeyLit {
    public sealed class FrameStep {
        public int[] rgb_array {get;set;}
        public string step_type {get;set;}
        public int brightness {get;set;}
        public int steps {get;set;}
        public int delay_between_steps {get;set;}
        public int sleep {get;set;}
        internal int[] Colors(){
            var v=new int[4];
            for(int i=0;i<4;i++)v[i]=Options.Scale(ColorMath.RGB(rgb_array[3*i],rgb_array[3*i+1],rgb_array[3*i+2]),brightness==1?.5:1);
            return v;
        }
        internal long Span {get{return step_type=="Transition"?(long)steps*delay_between_steps:0;}}
    }
    public sealed class Clip {
        public string name {get;set;}
        public bool should_loop {get;set;}
        public FrameStep[] effect_steps {get;set;}
        internal long Length;
        internal Clip Checked() {
            name=string.IsNullOrWhiteSpace(name)?"Custom effect":name.Trim();
            if(effect_steps==null||effect_steps.Length<1||effect_steps.Length>512||name.Length>80)throw new InvalidDataException("Check the effect name and step count.");
            Length=0;
            foreach(var s in effect_steps) {
                if(s==null||s.rgb_array==null||s.rgb_array.Length!=12||s.rgb_array.Any(x=>x<0||x>255)||
                    (s.step_type!="Set"&&s.step_type!="Transition")||
                    s.brightness<1||s.brightness>2||s.steps<0||s.steps>255||
                    s.delay_between_steps<0||s.delay_between_steps>3600000||s.sleep<0||s.sleep>86400000)
                    throw new InvalidDataException("The JSON effect contains an invalid step or color.");
                Length+=Math.Max(1,s.Span+s.sleep);
            }
            return this;
        }
        internal int[] At(long time,out bool finished) {
            finished=!should_loop && time>=Length;
            if(finished)return effect_steps.Last().Colors();
            var start=time>=Length?effect_steps.Last().Colors():new int[4];
            long t=time%Length;
            foreach(var s in effect_steps){
                long duration=Math.Max(1,s.Span+s.sleep);
                var c=s.Colors();
                if(t<duration) {
                    if(t<s.Span) {
                        double p=(double)(t/Math.Max(1,s.delay_between_steps)+1)/Math.Max(1,s.steps);
                        for(int i=0;i<4;i++)c[i]=ColorMath.Mix(start[i],c[i],p);
                    }
                    return c;
                }
                t-=duration;start=c;
            }
            return start;
        }
        internal static Clip Example(){
            var steps=new List<FrameStep>();
            for(int j=0;j<4;j++) {
                int[] cs={0x0ae9c4,0x0944c2,0xc346f3,0xfc6681};
                int[] a=new int[12];
                for(int i=0;i<4;i++){int c=cs[(j+i)%4];a[3*i]=c>>16;a[3*i+1]=(c>>8)&255;a[3*i+2]=c&255;}
                steps.Add(new FrameStep{rgb_array=a,step_type="Transition",brightness=2,steps=72,delay_between_steps=18,sleep=140});
            }
            return new Clip{name="Aurora Drift",should_loop=true,effect_steps=steps.ToArray()}.Checked();
        }
    }
    // Profiles have the public 4JX fields plus optional KeyLit preferences.
    sealed class Library {
        static JavaScriptSerializer Json(){return new JavaScriptSerializer {MaxJsonLength=1024*1024,RecursionLimit=24};}
        public static string Text(object obj){return Json().Serialize(obj);}
        static Dictionary<string,object> Object(object value) {
            var d=value as Dictionary<string,object>;
            if(d==null)throw new InvalidDataException("Unexpected JSON structure.");
            return d;
        }
        static object Get(Dictionary<string,object> o,string k,object def){object v;return o.TryGetValue(k,out v)&&v!=null?v:def;}
        static int Num(Dictionary<string,object> d,string k,int def,int lo,int hi) {
            int n=Convert.ToInt32(Get(d,k,def),CultureInfo.InvariantCulture);
            if(n<lo||n>hi)throw new InvalidDataException("Value for "+k+" is out of range.");
            return n;
        }
        public static string Profile(Options o,string title) {
            int f=o.Scene;
            string s=f==13?"Temperature":Motion.Names[f];
            object effect=s;
            if(f==6)effect=new { AmbientLight=new {fps=o.Rate,saturation_boost=o.Boost*.01} };
            if(f==7||f==8)effect=new Dictionary<string,object>{{s,new{mode=o.Swipe==0?"Change":"Fill",clean_with_black=o.Clear}}};
            return Text(new { name=title, effect=effect, brightness=o.Brightness>50?"High":"Low",speed=Math.Min(Motion.MaxSpeed(f),o.Speed),
                direction=o.Direction==1?"Right":"Left",rgb_zones=o.Current.Select(c=>new {rgb=new[]{c>>16,(c>>8)&255,c&255},enabled=true}).ToArray(),
                keylit=new { brightness=o.Brightness,style=o.Style==Options.ColorShift?1:o.Style,music_style=Options.StyleNames[o.Style],band_mask=o.Selection,filter=o.Selection==1?1:0,source=o.Source,sensitivity=o.Sensitivity,
                    palette=o.Palette,custom=o.Custom,rate=o.Rate,boost=o.Boost,swipe=o.Swipe,clear=o.Clear,speed=o.Speed,
                    track=o.Track } });
        }
        public static string Read(string path){
            if(new FileInfo(path).Length>1024*1024)throw new InvalidDataException("JSON files must be 1 MB or smaller.");
            return File.ReadAllText(path);
        }
        public static Clip ParseClip(string data) {
            if(data.Contains("__type"))throw new InvalidDataException("Unsupported JSON format.");
            var c=Json().Deserialize<Clip>(data);
            if(c==null)throw new InvalidDataException("The effect is empty.");
            return c.Checked();
        }
        public static Options Parse(string json) {
            if(json.Length>1048576||json.Contains("__type"))throw new InvalidDataException("Unsupported file.");
            var d=Object(Json().DeserializeObject(json));
            var o=new Options();
            if(d.ContainsKey("effect_steps")){o.Track=ParseClip(json);o.Scene=14;return o;}
            object e=Get(d,"effect","Static");
            var sub=new Dictionary<string,object>();
            string label=e as string;
            if(label==null){
                var dict=Object(e);label=dict.Keys.Single();sub=Object(dict[label]);
            }
            int scene=Motion.SceneIndex(label);
            if(scene<0)throw new InvalidDataException("Unknown effect.");
            o.Scene=scene;o.Direction=Get(d,"direction","Right").ToString()=="Left"?0:1;
            o.Brightness=Get(d,"brightness","High").ToString()=="Low"?50:100;
            o.Speed=Num(d,"speed",3,1,10);o.Rate=Num(sub,"fps",12,1,60);
            o.Boost=(int)Math.Round(Math.Min(1,Math.Max(0,Convert.ToDouble(Get(sub,"saturation_boost",.2),CultureInfo.InvariantCulture)))*100);
            o.Swipe=Get(sub,"mode","Change").ToString()=="Fill"?1:0;
            o.Clear=Convert.ToBoolean(Get(sub,"clean_with_black",false));
            object[] zones=Get(d,"rgb_zones",null) as object[];
            if(zones==null||zones.Length!=4)throw new InvalidDataException("A profile needs four zones.");
            var colors=new int[4];
            for(int i=0;i<4;i++){
                var zone=Object(zones[i]);var a=Json().ConvertToType<int[]>(zone["rgb"]);
                if(a==null||a.Length!=3||a.Any(x=>x<0||x>255))throw new InvalidDataException("Invalid RGB color.");
                colors[i]=Convert.ToBoolean(Get(zone,"enabled",true))?ColorMath.RGB(a[0],a[1],a[2]):0;
            }
            o.Custom=colors;o.Palette=5;
            if(d.ContainsKey("keylit")){
                var k=Object(d["keylit"]);
                o.Source=Num(k,"source",1,0,2);
                o.Selection=Num(k,"band_mask",Options.LegacyFilter(Get(k,"filter",0).ToString()),1,BeatBands.All);
                string style=Get(k,"music_style","").ToString();
                o.Style=style.Length==0?Options.ReadStyle(Num(k,"style",0,0,2),k.ContainsKey("band_mask"))
                    :Array.IndexOf(Options.StyleNames,style);
                if(o.Style<0)throw new InvalidDataException("Unknown music style.");
                o.Sensitivity=Num(k,"sensitivity",55,1,100);
                o.Palette=Num(k,"palette",5,0,5);o.Brightness=Num(k,"brightness",75,1,100);
                o.Boost=Num(k,"boost",20,0,100);o.Rate=Num(k,"rate",12,1,60);
                o.Swipe=Num(k,"swipe",0,0,1);o.Clear=Convert.ToBoolean(Get(k,"clear",false));o.Speed=Num(k,"speed",3,1,10);
                if(k.ContainsKey("custom")&&o.Palette!=5){
                    var c=Json().ConvertToType<int[]>(k["custom"]);
                    if(c!=null&&c.Length==4&&c.All(v=>v>=0&&v<=0xffffff))o.Custom=c;
                }
                if(k.ContainsKey("track"))o.Track=ParseClip(Text(k["track"]));
            }
            return o;
        }
        public static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KeyLit");
        // Keep existing on-disk paths so earlier sessions and user collections remain available.
        public static readonly string Last=Path.Combine(Root,"sesi.json");
        public static string Folder(bool clip){return Path.Combine(Root,clip?"Efek":"Profil");}
        public static string[] Items(bool clip){
            string dir=Folder(clip);return Directory.Exists(dir)?Directory.GetFiles(dir,"*.json").OrderBy(f=>f).ToArray():new string[0];
        }
        public static string SafeName(string title,bool clip){
            title=title.Trim();
            if(title.Length<1||title.Length>60||title.IndexOfAny(Path.GetInvalidFileNameChars())>=0||title.EndsWith("."))
                throw new InvalidDataException("Use 1 to 60 characters and avoid invalid file name characters.");
            return Path.Combine(Folder(clip),title+".json");
        }
        public static void Save(string path,string text) {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllText(tmp,text);
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
        }
    }
}
