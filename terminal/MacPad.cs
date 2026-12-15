using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

// Bind only the selected Core Audio device. No default-device stream or downmix.
static unsafe class MacPad {
    const string CA = "/System/Library/Frameworks/CoreAudio.framework/CoreAudio";
    const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    const string IO = "/System/Library/Frameworks/IOKit.framework/IOKit";

    [StructLayout(LayoutKind.Sequential)]
    struct Address { public uint selector, scope, element; }
    [StructLayout(LayoutKind.Sequential)]
    struct Format {
        public double rate;
        public uint id, flags, packetBytes, packetFrames, frameBytes, channels, bits, reserved;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct BufferList {
        public uint count;
        // First AudioBuffer, aligned to a pointer on both supported architectures.
        public uint padding, channels, bytes;
        public float* data;
    }
    delegate int Output(uint id, nint now, nint input, nint inputTime, BufferList* output, nint outputTime, nint context);

    [DllImport(CA)] static extern int AudioObjectGetPropertyDataSize(uint id,ref Address addr,uint q,nint value,out uint size);
    [DllImport(CA)] static extern int AudioObjectGetPropertyData(uint id,ref Address addr,uint q,nint value,ref uint size,void* data);
    [DllImport(CA)] static extern int AudioDeviceCreateIOProcID(uint id,Output callback,nint context,out nint proc);
    [DllImport(CA)] static extern int AudioDeviceStart(uint id,nint proc);
    [DllImport(CA)] static extern int AudioDeviceStop(uint id,nint proc);
    [DllImport(CA)] static extern int AudioDeviceDestroyIOProcID(uint id,nint proc);

    [DllImport(CF)] static extern void CFRelease(nint obj);
    [DllImport(CF)] static extern nint CFStringCreateWithCString(nint allocator,string value,uint encoding);
    [DllImport(CF)] static extern byte CFStringGetCString(nint str,byte[] buffer,nint length,uint encoding);
    [DllImport(CF)] static extern byte CFNumberGetValue(nint obj,nint type,out int value);
    [DllImport(IO)] static extern nint IOServiceMatching(string name);
    [DllImport(IO)] static extern int IOServiceGetMatchingServices(uint port,nint matching,out uint iterator);
    [DllImport(IO)] static extern uint IOIteratorNext(uint iterator);
    [DllImport(IO)] static extern int IOObjectRelease(uint obj);
    [DllImport(IO)] static extern nint IOHIDDeviceCreate(nint allocator,uint service);
    [DllImport(IO)] static extern nint IOHIDDeviceGetProperty(nint device,nint key);
    [DllImport(IO)] static extern int IOHIDDeviceOpen(nint device,uint options);
    [DllImport(IO)] static extern int IOHIDDeviceClose(nint device,uint options);
    [DllImport(IO)] static extern int IOHIDDeviceSetReport(nint device,int type,nint id,byte[] report,nint size);

    static uint Code(string s) => (uint)(s[0]<<24 | s[1]<<16 | s[2]<<8 | s[3]);
    static void Check(int status,string action) {
        if (status!=0) throw new Exception(action+" failed (0x"+status.ToString("X8")+").");
    }
    static string Text(nint value) {
        byte[] buf = new byte[1024];
        if (value==0 || CFStringGetCString(value,buf,buf.Length,0x08000100)==0) return "";
        return System.Text.Encoding.UTF8.GetString(buf,0,Array.IndexOf(buf,(byte)0));
    }
    static nint Property(nint device,string key) {
        var k = CFStringCreateWithCString(0,key,0x08000100);
        try { return IOHIDDeviceGetProperty(device,k); }
        finally { CFRelease(k); }
    }
    static int Number(nint device,string key) {
        var prop = Property(device,key);
        return prop!=0 && CFNumberGetValue(prop,3,out int n)!=0 ? n : -1;
    }
    delegate void Input(nint ctx,int result,nint sender,int type,uint id,nint bytes,nint size);
    [DllImport(IO)] static extern void IOHIDDeviceRegisterInputReportCallback(nint pad,nint bytes,nint size,Input callback,nint ctx);
    [DllImport(IO)] static extern void IOHIDDeviceScheduleWithRunLoop(nint pad,nint loop,nint mode);
    [DllImport(IO)] static extern void IOHIDDeviceUnscheduleFromRunLoop(nint pad,nint loop,nint mode);
    [DllImport(CF)] static extern nint CFRunLoopGetCurrent();
    [DllImport(CF)] static extern int CFRunLoopRunInMode(nint mode,double seconds,byte once);
    public static void Listen(Instrument instrument,CancellationToken stop) {
        OpenPad(pad => {
            var mode=CFStringCreateWithCString(0,"kCFRunLoopDefaultMode",0x08000100);
            var loop=CFRunLoopGetCurrent();
            var buffer=Marshal.AllocHGlobal(128);
            var report=new byte[128];
            Input callback=(ctx,result,sender,type,id,bytes,size)=>{
                if (result!=0 || size<37 || size>128) return;
                Marshal.Copy(bytes,report,0,(int)size);
                instrument.Report(report,(int)size);
            };
            try {
                IOHIDDeviceRegisterInputReportCallback(pad,buffer,128,callback,0);
                IOHIDDeviceScheduleWithRunLoop(pad,loop,mode);
                while (!stop.IsCancellationRequested) {
                    if (CFRunLoopRunInMode(mode,0.04,0)==1) break;
                }
            } finally {
                IOHIDDeviceUnscheduleFromRunLoop(pad,loop,mode);
                IOHIDDeviceRegisterInputReportCallback(pad,buffer,128,null,0);
                Marshal.FreeHGlobal(buffer);
                CFRelease(mode);
                GC.KeepAlive(callback);
            }
        });
    }
    static void OpenPad(Action<nint> action) {
        Check(IOServiceGetMatchingServices(0,IOServiceMatching("IOHIDDevice"),out uint iterator),"HID lookup");
        nint pad=0;
        try {
            uint service;
            while ((service=IOIteratorNext(iterator))!=0) {
                var hid = IOHIDDeviceCreate(0,service);
                IOObjectRelease(service);
                if (hid==0) continue;
                try {
                    if (Number(hid,"VendorID")!=0x054c || Number(hid,"ProductID")!=0x0ce6 ||
                        Text(Property(hid,"Transport"))!="USB") continue;
                    if (pad!=0) throw new Exception("Connect just one DualSense over USB.");
                    pad=hid;
                    hid=0;
                } finally { if (hid!=0) CFRelease(hid); }
            }
            if (pad==0) throw new Exception("No USB DualSense HID interface. Check the cable and app permissions.");
            Check(IOHIDDeviceOpen(pad,0),"Opening DualSense USB");
            try { action(pad); } finally { IOHIDDeviceClose(pad,0); }
        } finally { if (pad!=0) CFRelease(pad); IOObjectRelease(iterator); }
    }

    static uint[] Ids(uint id,string selector,string scope) {
        var a=new Address{selector=Code(selector),scope=Code(scope)};
        Check(AudioObjectGetPropertyDataSize(id,ref a,0,0,out uint size),"Audio device list");
        if (size==0) return Array.Empty<uint>();
        uint[] ids=new uint[size/4];
        fixed (uint* ptr=ids) Check(AudioObjectGetPropertyData(id,ref a,0,0,ref size,ptr),"Audio device list");
        Array.Resize(ref ids,(int)size/4);
        return ids;
    }
    static T Read<T>(uint id,string selector) where T:unmanaged {
        var a=new Address{selector=Code(selector),scope=Code("glob")};
        uint size=(uint)sizeof(T);
        T value=default;
        if (AudioObjectGetPropertyData(id,ref a,0,0,ref size,&value)!=0 || size!=sizeof(T)) return default;
        return value;
    }
    static uint Find() {
        uint selected=0;
        foreach (var id in Ids(1,"dev#","glob")) {
            if (Read<uint>(id,"tran")!=Code("usb ")) continue;
            var name=Read<nint>(id,"lnam");
            if (name==0) continue;
            try {
                if (!Text(name).Contains("DualSense",StringComparison.OrdinalIgnoreCase)) continue;
            } finally { CFRelease(name); }
            var streams=Ids(id,"stm#","outp");
            if (streams.Length!=1) continue;
            var f=Read<Format>(streams[0],"sfmt");
            if (f.rate!=48000 || f.id!=Code("lpcm") || (f.flags&0x23)!=1 ||
                f.bits!=32 || f.channels!=4 || f.frameBytes!=16) continue;
            if (selected!=0) throw new Exception("Connect just one DualSense over USB.");
            selected=id;
        }
        if (selected==0) throw new Exception("Need USB DualSense with one 4-channel 48 kHz output. Check Audio MIDI Setup.");
        return selected;
    }

    public static void Play(float[] audio,CancellationToken stop,ILiveAudio live) {
        uint device=Find();
        OpenPad(pad=>{
            byte[] report = new byte[48];
            report[0]=2;
            Check(IOHIDDeviceSetReport(pad,1,2,report,48),"Selecting audio haptics");
        });
        int position=0, done=0;
        Output callback=(id,now,input,inputTime,output,outputTime,context)=>{
            if (output==null || output->count!=1 || output->channels!=4 ||
                output->data==null || output->bytes%16!=0 || output->bytes>16777216) {
                Volatile.Write(ref done,-1);
                return 0;
            }
            var target=new Span<float>(output->data,(int)output->bytes/4);
            int n=Math.Min(audio.Length-position,target.Length);
            if (live!=null) live.Fill(audio,position,n);
            audio.AsSpan(position,n).CopyTo(target);
            target.Slice(n).Clear();
            position+=n;
            if (n==0) Volatile.Write(ref done,1);
            return 0;
        };
        Check(AudioDeviceCreateIOProcID(device,callback,0,out nint proc),"Preparing Core Audio");
        try {
            Check(AudioDeviceStart(device,proc),"Starting DualSense playback");
            try {
                var timer=Stopwatch.StartNew();
                while (!stop.IsCancellationRequested && Volatile.Read(ref done)==0) {
                    if (timer.ElapsedMilliseconds > audio.Length/192+2500)
                        throw new TimeoutException("Core Audio stalled. Reconnect the controller.");
                    Thread.Sleep(5);
                }
                if (done<0) throw new Exception("Unexpected Core Audio buffer layout.");
            } finally { AudioDeviceStop(device,proc); }
        } finally {
            AudioDeviceDestroyIOProcID(device,proc);
            GC.KeepAlive(callback);
        }
    }
}
