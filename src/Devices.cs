using System;
using System.Globalization;
using Microsoft.Win32;

namespace KeyLit {
    // Four-zone lighting collections from 4JX/L5P-Keyboard-RGB, driver/src/lib.rs.
    // A product year describes the controller generation, not a BIOS constraint.
    sealed class Controller {
        public readonly ushort Product;
        public readonly string Series;
        public readonly int Year;
        Controller(ushort product,string series,int year) {
            Product=product;Series=series;Year=year;
        }
        static readonly Controller[] Known={
            new Controller(0xC983,"LOQ",2023),
            new Controller(0xC993,"LOQ",2024),
            new Controller(0xC955,"Legion",2020),
            new Controller(0xC965,"Legion",2021),
            new Controller(0xC975,"Legion",2022),
            new Controller(0xC984,"Legion / Slim",2023),
            new Controller(0xC994,"Legion / Slim",2024),
            new Controller(0xC985,"Legion Pro",2023),
            new Controller(0xC995,"Legion Pro",2024)
        };
        public string Id {get {return "048D:"+Product.ToString("X4");}}
        public string Detail {get {return "ITE "+Id+"  ·  FF89:00CC  ·  33 byte  ·  RGB 4 zona";}}
        public static string List() {
            return string.Join(Environment.NewLine,Array.ConvertAll(Known,c=>c.Id+"  "+c.Series+" "+c.Year));
        }
        public static ushort PathProduct(string path) {
            const string prefix=@"\\?\hid#vid_048d&pid_";
            int pos=prefix.Length;
            if(path==null || !path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)
               || path.Length<=pos+4 || (path[pos+4]!='&' && path[pos+4]!='#'))return 0;
            ushort id;
            return ushort.TryParse(path.Substring(pos,4),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out id)?id:(ushort)0;
        }
        public static Controller Lookup(ushort product) {
            foreach(var entry in Known)if(entry.Product==product)return entry;
            return null;
        }
        public bool Matches(ushort vendor,ushort product,ushort page,ushort usage,ushort bytes) {
            return vendor==0x048D && product==Product && page==0xFF89 && usage==0x00CC && bytes==33;
        }
        public string Label(string model) {
            model=(model??"").Trim();
            if(model.StartsWith("Lenovo ",StringComparison.OrdinalIgnoreCase))model=model.Substring(7).Trim();
            string family=Series=="LOQ"?"LOQ":"Legion";
            if(model.Length<=46 && model.StartsWith(family+" ",StringComparison.OrdinalIgnoreCase)
               && model.IndexOfAny(new[]{'\r','\n','\t'})<0)return "Lenovo "+model;
            return "Lenovo "+Series+" ("+Year+")";
        }
        public string Model() {
            const string bios=@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS";
            try {
                foreach(string value in new[]{"SystemVersion","SystemFamily"}) {
                    string display=Label(Registry.GetValue(bios,value,null) as string);
                    if(display!=Label(null))return display;
                }
            } catch(System.Security.SecurityException) {} catch(UnauthorizedAccessException) {} catch(System.IO.IOException) {}
            return Label(null);
        }
    }

    sealed class Detection {
        public readonly Controller Device;
        public readonly string Message;
        public Detection(Controller device) {Device=device;Message=device.Detail;}
        public Detection(string error) {Message=error;}
        public string Report() {
            return (Device==null?"Pratinjau saja":Device.Model())+Environment.NewLine+Message+
                Environment.NewLine+"Kontroler RGB 4 zona yang didukung"+Environment.NewLine+Controller.List();
        }
    }
}
