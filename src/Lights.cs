using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace KeyLit {
    // Only verified four-zone lighting collections. No input reports or keyboard events.
    sealed class Lights : IDisposable {
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr SetupDiGetClassDevs(ref Guid guid,string enumerator,IntPtr window,uint flags);
        [DllImport("setupapi.dll",SetLastError=true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set,IntPtr info,ref Guid guid,uint index,ref Interface data);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set,ref Interface data, IntPtr detail,uint size,out uint required,IntPtr dev);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr attr,uint disposition,uint flags,IntPtr template);
        [DllImport("hid.dll",SetLastError=true)] static extern bool HidD_GetAttributes(SafeFileHandle h,ref Attributes attrs);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h,out IntPtr ptr);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr ptr);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr ptr, out Caps caps);
        [DllImport("hid.dll",SetLastError=true)] static extern bool HidD_SetFeature(SafeFileHandle h, byte[] buf, int size);
        [DllImport("hid.dll",SetLastError=true)] static extern bool HidD_GetFeature(SafeFileHandle h,[In,Out] byte[] buf,int size);
        [StructLayout(LayoutKind.Sequential)] struct Interface {public uint Size;public Guid Guid;public uint Flags;public UIntPtr Context;}
        [StructLayout(LayoutKind.Sequential)] struct Attributes {public int Size; public ushort VID,PID,Version;}
        [StructLayout(LayoutKind.Sequential,Size=64)] struct Caps {public ushort Usage,Page,InputBytes,OutputBytes,FeatureBytes;}
        SafeFileHandle handle;
        byte[] backup, last;
        public int Writes {get; private set;}
        public bool CanRestore {get {return backup!=null;}}
        public Controller Device {get;private set;}
        public string Detail {get {return Device.Detail;}}
        static bool Match(SafeFileHandle h,Controller expected) {
            if(h.IsInvalid) return false;
            var a=new Attributes { Size=Marshal.SizeOf(typeof(Attributes)) };
            if(!HidD_GetAttributes(h,ref a))return false;
            IntPtr ptr;
            if(!HidD_GetPreparsedData(h,out ptr)) return false;
            try {
                Caps c;
                return HidP_GetCaps(ptr,out c)==0x110000 && expected.Matches(a.VID,a.PID,c.Page,c.Usage,c.FeatureBytes);
            } finally { HidD_FreePreparsedData(ptr); }
        }
        public static Detection Detect() {
            string ignored;
            try {return Locate(out ignored);}
            catch(Win32Exception e) {return new Detection("HID scan failed  ·  Windows "+e.NativeErrorCode);}
        }
        // The scanner only opens handles with zero access. No feature reports.
        static Detection Locate(out string selected) {
            selected=null;
            Controller found=null;
            var ids=new System.Collections.Generic.List<string>();
            Guid g; HidD_GetHidGuid(out g);
            IntPtr set=SetupDiGetClassDevs(ref g,null,IntPtr.Zero,0x12);
            if(set==new IntPtr(-1)) throw new Win32Exception();
            try {
                var i=new Interface {Size=(uint)Marshal.SizeOf(typeof(Interface))};
                for(uint j=0;SetupDiEnumDeviceInterfaces(set,IntPtr.Zero,ref g,j,ref i);j++) {
                    uint len;
                    SetupDiGetDeviceInterfaceDetail(set,ref i,IntPtr.Zero,0,out len,IntPtr.Zero);
                    if(len<8||len>65536) continue;
                    var p=Marshal.AllocHGlobal((int)len);
                    try {
                        Marshal.WriteInt32(p,8);
                        if(!SetupDiGetDeviceInterfaceDetail(set,ref i,p,len,out len,IntPtr.Zero)) continue;
                        string path=Marshal.PtrToStringUni(IntPtr.Add(p,4));
                        ushort product=Controller.PathProduct(path);
                        if(product==0)continue;
                        string id="048D:"+product.ToString("X4");
                        if(!ids.Contains(id))ids.Add(id);
                        var candidate=Controller.Lookup(product);
                        if(candidate==null)continue;
                        using(var probe=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero)) {
                            if(!Match(probe,candidate))continue;
                        }
                        if(found!=null) {
                            selected=null;
                            return new Detection("Multiple RGB controllers detected. Disconnect additional devices.");
                        }
                        selected=path;
                        found=candidate;
                    } finally { Marshal.FreeHGlobal(p); }
                }
                int error=Marshal.GetLastWin32Error();
                if(error!=259)throw new Win32Exception(error); // ERROR_NO_MORE_ITEMS
            } finally { SetupDiDestroyDeviceInfoList(set); }
            if(found!=null)return new Detection(found);
            if(ids.Count!=0)return new Detection("Incompatible or busy 4-zone RGB device  ·  "+string.Join(", ",ids));
            return new Detection("No supported LOQ or Legion 4-zone RGB controller detected");
        }
        public Lights() {
            string path;
            Detection result=Locate(out path);
            if(result.Device==null)throw new InvalidOperationException(result.Message);
            var h=CreateFile(path,0xc0000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
            try {
                if(h.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error());
                // Recheck the actual handle before attempting any feature I/O.
                if(!Match(h,result.Device))throw new InvalidOperationException("The controller changed. Scan for the keyboard again.");
                Device=result.Device;
                handle=h;
            } catch { h.Dispose();throw; }
        }
        // Only accept a documented, replayable lighting frame as a backup.
        static bool Valid(byte[] b) {
            if(b==null||b.Length!=33||b[0]!=0xcc||b[1]!=0x16||b[3]<1||b[3]>4||b[4]<1||b[4]>2) return false;
            if(b[2]!=1&&b[2]!=3&&b[2]!=4&&b[2]!=6) return false;
            for(int i=17;i<b.Length;i++) if(b[i]!=0 && !(b[2]==4&&(i==18||i==19)&&b[i]==1)) return false;
            if(b[2]==4&&b[18]+b[19]!=1) return false;
            return true;
        }
        public bool Snapshot() {
            byte[] b=new byte[33]; b[0]=0xcc;
            backup=HidD_GetFeature(handle,b,b.Length)&&Valid(b)?b:null;
            return CanRestore;
        }
        public static byte[] Frame(int[] rgb) {
            if(rgb==null||rgb.Length!=4) throw new ArgumentException("Four zones required");
            byte[] b=new byte[33];b[0]=0xcc;b[1]=0x16;b[2]=1;b[3]=1;b[4]=2;
            for(int i=0;i<4;i++) {
                b[5+i*3]=(byte)(rgb[i]>>16); b[6+i*3]=(byte)(rgb[i]>>8); b[7+i*3]=(byte)rgb[i];
            }
            return b;
        }
        void Send(byte[] b) {
            if(!Valid(b)) throw new ArgumentException("Invalid RGB format");
            if(last!=null) {
                bool same=true;
                for(int i=0;i<b.Length;i++) if(b[i]!=last[i]) {same=false;break;}
                if(same) return;
            }
            if(!HidD_SetFeature(handle,b,b.Length)) throw new Win32Exception(Marshal.GetLastWin32Error());
            last=b; Writes++;
        }
        public void Paint(int[] rgb) { Send(Frame(rgb)); }
        public void Rest() {
            if(last==null) return;
            Send(backup??Frame(new int[]{0x383838,0x383838,0x383838,0x383838}));
            last=null;
        }
        public void Dispose() { if(handle!=null) {handle.Dispose();handle=null;} }
    }
}
