using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace KeyLit {
    sealed class Command {
        public bool Hidden,List;
        public Options Profile;
        public string Save;
        [DllImport("kernel32.dll")]static extern bool AttachConsole(uint parent);
        public static void Print(string text){
            if(!Console.IsOutputRedirected)AttachConsole(0xffffffff);
            using(var output=new StreamWriter(Console.OpenStandardOutput()))output.WriteLine(text);
        }
        static int Range(string n,int max){
            int v; if(!int.TryParse(n,out v)||v<1||v>max)throw new ArgumentException("Nilai di luar rentang 1–"+max);
            return v;
        }
        public static Command Parse(string[] args){
            var c=new Command();
            string task="",effect="Static",path=null,colors=null,speed=null,brightness="High",direction="Right";
            for(int i=0;i<args.Length;i++){
                string key=args[i].ToLowerInvariant();
                switch(key) {
                    case "-g":case "--gui":break;
                    case "-w":case "--hide-window":c.Hidden=true;break;
                    case "list":case "--list":c.List=true;break;
                    case "set":case "load-profile":case "custom-effect":task=key;break;
                    case "-e":case "--effect":effect=args[++i];break;
                    case "-p":case "--path":path=args[++i];break;
                    case "-b":case "--brightness":brightness=args[++i];break;
                    case "-c":case "--colors":colors=args[++i];break;
                    case "-s":case "--speed":speed=args[++i];break;
                    case "-d":case "--direction":direction=args[++i];break;
                    case "--save":c.Save=Path.GetFullPath(args[++i]);break;
                    default:throw new ArgumentException("Opsi tidak dikenali. Lihat panduan KeyLit.");
                }
            }
            if(task=="set"){
                var o=new Options();
                if(effect.Equals("Temperature",StringComparison.OrdinalIgnoreCase))effect="Suhu GPU";
                o.Scene=Array.FindIndex(Motion.Names,n=>n.Equals(effect,StringComparison.OrdinalIgnoreCase));
                if(o.Scene<0)throw new ArgumentException("Efek tidak dikenali.");
                if(colors!=null){
                    var a=colors.Split(',').Select(x=>byte.Parse(x)).ToArray();
                    if(a.Length!=12)throw new ArgumentException("Gunakan 12 komponen RGB.");
                    o.Custom=Enumerable.Range(0,4).Select(i=>ColorMath.RGB(a[3*i],a[3*i+1],a[3*i+2])).ToArray();o.Palette=5;
                }
                if(speed!=null)o.Speed=Range(speed,Motion.MaxSpeed(o.Scene));
                o.Direction=direction.ToLowerInvariant()=="left"?0:1;
                o.Brightness=brightness.ToLowerInvariant()=="high"?100:brightness.ToLowerInvariant()=="low"?50:Range(brightness,100);
                c.Profile=o;
            }else if(task!=""){
                if(string.IsNullOrEmpty(path))throw new ArgumentException("Sertakan jalur JSON dengan -p.");
                c.Profile=Library.Parse(Library.Read(path));
                if(task=="custom-effect"&&c.Profile.Scene!=14)throw new ArgumentException("Pilih JSON efek kustom.");
            }
            if(c.Save!=null){
                if(c.Profile==null||!c.Save.EndsWith(".json",StringComparison.OrdinalIgnoreCase)||File.Exists(c.Save))throw new IOException("Gunakan nama JSON baru untuk --save.");
                Library.Save(c.Save,Library.Profile(c.Profile,Path.GetFileNameWithoutExtension(c.Save)));
            }
            return c;
        }
    }
}
