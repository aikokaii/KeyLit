using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Collections.Generic;

namespace KeyLit {
    // WASAPI loopback only. No audio crosses this process boundary after capture.
    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioClient {
        [PreserveSig] int Initialize(int share, uint flags, long buffer, long period, ref Wave format, IntPtr session);
        [PreserveSig] int BufferSize(out uint frames);
        [PreserveSig] int Latency(out long duration);
        [PreserveSig] int Padding(out uint frames);
        [PreserveSig] int Supported(int share, IntPtr format, IntPtr closest);
        [PreserveSig] int Mix(out IntPtr format);
        [PreserveSig] int Period(IntPtr def, IntPtr min);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int Event(IntPtr handle);
        [PreserveSig] int Service(ref Guid iid, [MarshalAs(UnmanagedType.Interface)]out ICapture capture);
    }
    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICapture {
        [PreserveSig] int GetBuffer(out IntPtr bytes, out uint frames, out uint flags, IntPtr pos, IntPtr time);
        [PreserveSig] int ReleaseBuffer(uint frames);
        [PreserveSig] int GetNextPacketSize(out uint frames);
    }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices {
        [PreserveSig] int Enum(int flow, uint state, out IntPtr devices);
        [PreserveSig] int Default(int flow, int role, out IDevice dev);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice {
        [PreserveSig] int Activate(ref Guid iid, uint ctx, IntPtr param, [MarshalAs(UnmanagedType.Interface)] out IAudioClient obj);
        [PreserveSig] int PropertyStore(int mode, out IntPtr store);
        [PreserveSig] int Id([MarshalAs(UnmanagedType.LPWStr)]out string id);
    }
    [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IOperation {
        [PreserveSig] int GetActivateResult(out int status, [MarshalAs(UnmanagedType.IUnknown)] out object client);
    }
    [ComVisible(true), Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ICompleted {
        [PreserveSig] int ActivateCompleted(IOperation op);
    }
    [ComVisible(true), Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAgileObject { }
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public sealed class Completion : ICompleted, IAgileObject {
        internal readonly ManualResetEvent Done = new ManualResetEvent(false);
        internal IAudioClient Client;
        internal Exception Error;
        public int ActivateCompleted(IOperation op) {
            try {
                int hr; object client;
                Marshal.ThrowExceptionForHR(op.GetActivateResult(out hr, out client));
                Marshal.ThrowExceptionForHR(hr);
                Client = (IAudioClient)client;
            } catch(Exception e) { Error = e; }
            finally { Done.Set(); }
            return 0;
        }
    }
    [StructLayout(LayoutKind.Sequential,Pack=2)]
    public struct Wave {
        public ushort Type, Channels;
        public uint Rate, Avg;
        public ushort Align, Bits, Extra;
    }
    internal class Audio : IDisposable {
        [StructLayout(LayoutKind.Explicit,Size=24)]
        struct Variant {
            [FieldOffset(0)] public ushort Type;
            [FieldOffset(8)] public int Size;
            [FieldOffset(16)] public IntPtr Data;
        }
        [DllImport("Mmdevapi.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]
        static extern int ActivateAudioInterfaceAsync(string path, ref Guid iid,ref Variant v,
            [MarshalAs(UnmanagedType.Interface)] ICompleted handler, out IOperation op);
        [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32First(IntPtr h, ref Entry e);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32Next(IntPtr h, ref Entry e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool ProcessIdToSessionId(uint pid,out uint session);
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Entry {
            public uint Size, RefCount, Pid;
            public UIntPtr Heap;
            public uint Module, Threads, Parent;
            public int Priority;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=260)] public string Exe;
        }
        public static int Spotify() {
            IntPtr h=CreateToolhelp32Snapshot(2,0);
            if(h==new IntPtr(-1)) return 0;
            try {
                Entry e=new Entry(); e.Size=(uint)Marshal.SizeOf(e);
                var all=new Dictionary<uint,uint>();
                uint sid;
                using(var p=Process.GetCurrentProcess()) sid=(uint)p.SessionId;
                if(Process32First(h,ref e)) do {
                    uint session;
                    if(string.Equals(e.Exe,"Spotify.exe",StringComparison.OrdinalIgnoreCase)
                        && ProcessIdToSessionId(e.Pid,out session) && session==sid) all[e.Pid]=e.Parent;
                } while(Process32Next(h,ref e));
                int root=0,score=-1;
                foreach(var kv in all) {
                    if(all.ContainsKey(kv.Value)) continue;
                    int children=0;
                    foreach(uint p in all.Values) if(p==kv.Key) children++;
                    if(children>score){score=children;root=(int)kv.Key;}
                }
                return root;
            } finally { CloseHandle(h); }
        }
        static IAudioClient ProcessClient(int pid, bool exclude=false) {
            if(pid<=0) throw new ArgumentException("PID");
            var done=new Completion();
            var blob=new Variant {Type=65, Size=12, Data=Marshal.AllocCoTaskMem(12)};
            IOperation op=null;
            try {
                Marshal.WriteInt32(blob.Data,0,1); // PROCESS_LOOPBACK
                Marshal.WriteInt32(blob.Data,4,pid);
                Marshal.WriteInt32(blob.Data,8,exclude?1:0); // include Spotify's tree, or exclude only KeyLit
                Guid iid=typeof(IAudioClient).GUID;
                Marshal.ThrowExceptionForHR(ActivateAudioInterfaceAsync(@"VAD\Process_Loopback",ref iid,ref blob,done,out op));
                if(!done.Done.WaitOne(4000)) throw new TimeoutException("Aktivasi audio terlalu lama");
                if(done.Error!=null) throw done.Error;
                return done.Client;
            } finally {
                Marshal.FreeCoTaskMem(blob.Data);
                if(op!=null) Marshal.ReleaseComObject(op);
                GC.KeepAlive(done);
            }
        }
        static string Output(out IAudioClient client, bool open) {
            var devices=(IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
            IDevice dev=null; client=null;
            try {
                Marshal.ThrowExceptionForHR(devices.Default(0,0,out dev)); // render, console
                string id; Marshal.ThrowExceptionForHR(dev.Id(out id));
                if(open) {
                    Guid iid=typeof(IAudioClient).GUID;
                    Marshal.ThrowExceptionForHR(dev.Activate(ref iid,23,IntPtr.Zero,out client));
                }
                return id;
            } finally {
                if(dev!=null) Marshal.ReleaseComObject(dev);
                Marshal.ReleaseComObject(devices);
            }
        }
        public bool DefaultOnly {get {return output!=null;}}
        public bool OutputChanged() {
            IAudioClient ignore;
            return output!=null && output!=Output(out ignore,false);
        }
        IAudioClient client;
        ICapture capture;
        readonly AutoResetEvent ready=new AutoResetEvent(false);
        string output;
        short[] pcm=new short[9600];
        bool started;
        public long Frames;
        public int Peak;
        public Audio(int pid,bool start=true) {
            try {
                if(pid==0) {
                    // System audio across render endpoints, independent of the user's default device.
                    try { using(var own=Process.GetCurrentProcess()) client=ProcessClient(own.Id,true); }
                    catch(COMException) {output=Output(out client,true);}
                } else client=ProcessClient(pid);
                Wave wave=new Wave {Type=1,Channels=2,Rate=48000,Avg=192000,Align=4,Bits=16};
                // Shared loopback, event callback and automatic conversion to signed 16-bit stereo.
                Marshal.ThrowExceptionForHR(client.Initialize(0,0x80060000u,1000000,0,ref wave,IntPtr.Zero));
                Guid id=typeof(ICapture).GUID;
                Marshal.ThrowExceptionForHR(client.Service(ref id,out capture));
                Marshal.ThrowExceptionForHR(client.Event(ready.SafeWaitHandle.DangerousGetHandle()));
                if(start) { Marshal.ThrowExceptionForHR(client.Start()); started=true; }
            } catch { Dispose(); throw; }
        }
        public int Read(Detector dsp,int sensitivity) {
            ready.WaitOne(15);
            uint count,frames,flags; int total=0;
            for(int batch=0;batch<24;batch++) {
                Marshal.ThrowExceptionForHR(capture.GetNextPacketSize(out count));
                if(count==0) break;
                IntPtr raw;
                Marshal.ThrowExceptionForHR(capture.GetBuffer(out raw,out frames,out flags,IntPtr.Zero,IntPtr.Zero));
                int n=checked((int)frames*2);
                try {
                    if(n>pcm.Length) pcm=new short[n];
                    if((flags&2)!=0 || raw==IntPtr.Zero) Array.Clear(pcm,0,n);
                    else Marshal.Copy(raw,pcm,0,n);
                } finally { Marshal.ThrowExceptionForHR(capture.ReleaseBuffer(frames)); }
                for(int i=0;i<n;i+=2) {
                    int l=pcm[i],r=pcm[i+1];
                    if(l>Peak) Peak=l;
                    if(r>Peak) Peak=r;
                    dsp.Add(l/32768.0, r/32768.0, sensitivity);
                }
                Frames+=frames; total+=(int)frames;
            }
            return total;
        }
        public void Dispose() {
            if(started) { client.Stop(); started=false; }
            if(capture!=null) {Marshal.ReleaseComObject(capture);capture=null;}
            if(client!=null) {Marshal.ReleaseComObject(client);client=null;}
            ready.Dispose();
        }
    }
}
