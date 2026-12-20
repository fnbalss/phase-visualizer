using System;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace Phase {
[ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator {}
[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface IEnum {
    void EnumAudioEndpoints(int flow,int mask,out IntPtr col);
    void GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
}
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface IDevice {
    void Activate(ref Guid id,uint flags,IntPtr param,[MarshalAs(UnmanagedType.IUnknown)]out object client);
    void OpenPropertyStore(int access,out IProperties store);
    void GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
}
[StructLayout(LayoutKind.Sequential,Pack=4)]struct PropertyKey {public Guid id;public int pid;}
[StructLayout(LayoutKind.Explicit,Size=24)]struct Value {[FieldOffset(0)]public ushort type; [FieldOffset(8)]public IntPtr text;}
[ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface IProperties {
    void GetCount(out int n); void GetAt(int i,out PropertyKey k);void GetValue(ref PropertyKey key,out Value value);
}
[ComImport,Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface IAudio {
    void Initialize(int mode,uint flags,long duration,long period,IntPtr fmt,IntPtr session);
    void GetBufferSize(out uint size);void GetStreamLatency(out long t);void GetCurrentPadding(out uint n);
    [PreserveSig]int IsFormatSupported(int mode,IntPtr f,out IntPtr close);
    void GetMixFormat(out IntPtr fmt); void GetDevicePeriod(out long normal,out long min);
    void Start();void Stop();void Reset();void SetEventHandle(IntPtr h);
    void GetService(ref Guid id,[MarshalAs(UnmanagedType.IUnknown)]out object obj);
}
[ComImport,Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface IGrab {
    void GetBuffer(out IntPtr data,out uint count,out uint flags,IntPtr devicePosition,IntPtr time);
    void ReleaseBuffer(uint count);void GetNextPacketSize(out uint frames);
}
sealed class Capture:IDisposable {
    [DllImport("ole32.dll")]static extern int PropVariantClear(ref Value v);
    IEnum devices;IDevice dev;IAudio client;IGrab grab;Audio audio;
    public Capture(Audio audio){this.audio=audio;}
    static void Release(object o){if(o!=null)Marshal.ReleaseComObject(o);}
    string Name(){
        IProperties props=null;Value v=new Value();
        try {
            dev.OpenPropertyStore(0,out props);
            var k=new PropertyKey{id=new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),pid=14};props.GetValue(ref k,out v);
            if(v.type==31)return Marshal.PtrToStringUni(v.text);
        }catch{}finally{PropVariantClear(ref v);Release(props);}
        return "Выход Windows";
    }
    public void Run(){
        devices=(IEnum)new DeviceEnumerator();devices.GetDefaultAudioEndpoint(0,0,out dev);
        string id;dev.GetId(out id); string name=Name();
        Guid g=typeof(IAudio).GUID;object obj;
        dev.Activate(ref g,23,IntPtr.Zero,out obj); client=(IAudio)obj;
        IntPtr fmt;client.GetMixFormat(out fmt);
        int channels,rate,bits,stride;bool fp;
        try{
            int tag=(ushort)Marshal.ReadInt16(fmt,0);channels=Marshal.ReadInt16(fmt,2);rate=Marshal.ReadInt32(fmt,4);
            stride=Marshal.ReadInt16(fmt,12);bits=Marshal.ReadInt16(fmt,14);
            if(tag==65534)tag=Marshal.ReadInt32(fmt,24);
            fp=tag==3;
            if(channels<1 || channels>32 || rate<8000 || rate>768000 || stride!=channels*(bits/8) ||
               (fp ? bits!=32 && bits!=64 : tag!=1 || (bits!=8 && bits!=16 && bits!=24 && bits!=32)))throw new Exception("Неизвестный формат аудио");
            client.Initialize(0,0x20000,1000000,0,fmt,IntPtr.Zero);
        }finally{Marshal.FreeCoTaskMem(fmt);}
        g=typeof(IGrab).GUID;client.GetService(ref g,out obj);grab=(IGrab)obj;
        audio.Reset(rate,channels);client.Start();audio.Device=name;audio.Error="";audio.Connected=true;
        var clock=Stopwatch.StartNew();long check=0,last=0;bool cleared=true;
        while(!audio.Quit && audio.Source==0){
            uint n;grab.GetNextPacketSize(out n);
            while(n!=0){
                IntPtr p;uint frames,flags;grab.GetBuffer(out p,out frames,out flags,IntPtr.Zero,IntPtr.Zero);
                try{audio.Feed(p,(int)frames,bits,fp,(flags&2)!=0,stride);}
                finally{grab.ReleaseBuffer(frames);}
                last=clock.ElapsedMilliseconds;cleared=false;grab.GetNextPacketSize(out n);
            }
            long ms=clock.ElapsedMilliseconds;
            if(ms-last>100 && !cleared){audio.Reset(rate,channels);cleared=true;}
            if(ms-check>1250){
                check=ms;IDevice current;devices.GetDefaultAudioEndpoint(0,0,out current);
                try{string newer;current.GetId(out newer);if(newer!=id)break;}
                finally{Release(current);}
            }
            Thread.Sleep(5);
        }
    }
    public void Dispose(){
        audio.Connected=false;
        try{if(client!=null)client.Stop();}catch{}
        Release(grab);Release(client);Release(dev);Release(devices);
    }
}
}

