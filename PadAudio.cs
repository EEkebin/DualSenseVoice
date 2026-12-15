using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

// Windows Core Audio. Only the vtable entries up to each last used method are needed.
sealed class PadAudio : IDisposable
{
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Enumerator { void EnumAudioEndpoints(int flow, int state, out Devices list); }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Devices { void GetCount(out uint count); void Item(uint index, out Device item); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Device {
        void Activate(ref Guid id, int context, IntPtr options, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        void OpenPropertyStore(int mode, out Properties store);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Key { public Guid group; public uint index; }
    [StructLayout(LayoutKind.Explicit, Size=24)]
    struct Variant { [FieldOffset(0)] public ushort type; [FieldOffset(8)] public IntPtr data; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant v);
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Properties {
        void GetCount(out uint count);
        void GetAt(uint i, out Key key);
        void GetValue(ref Key key, out Variant value);
    }
    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Client {
        void Initialize(int mode, uint flags, long duration, long period, IntPtr format, IntPtr session);
        void GetBufferSize(out int size);
        void GetStreamLatency(out long delay);
        void GetCurrentPadding(out int count);
        void IsFormatSupported(int mode, IntPtr format, IntPtr closest);
        void GetMixFormat(out IntPtr format);
        void GetDevicePeriod(out long normal, out long minimum);
        void Start();
        void Stop();
        void Reset();
        void SetEventHandle(IntPtr handle);
        void GetService(ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }
    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Render {
        void GetBuffer(int frames, out IntPtr data);
        void ReleaseBuffer(int frames, int flags);
    }

    readonly Stack<object> resources = new Stack<object>();
    T Keep<T>(T resource) { resources.Push(resource); return resource; }
    public void Dispose() {
        while (resources.Count > 0) Marshal.ReleaseComObject(resources.Pop());
    }
    static string Read(Properties store, string group, uint index) {
        Key k = new Key { group = new Guid(group), index = index };
        Variant v;
        store.GetValue(ref k, out v);
        try { return v.type == 31 ? Marshal.PtrToStringUni(v.data) : ""; }
        finally { PropVariantClear(ref v); }
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface EndpointVolume {
        void RegisterControlChangeNotify(IntPtr callback);
        void UnregisterControlChangeNotify(IntPtr callback);
        void GetChannelCount(out int count);
        void SetMasterVolumeLevel(float db, IntPtr ctx);
        void SetMasterVolumeLevelScalar(float scalar, IntPtr ctx);
        void GetMasterVolumeLevel(out float db);
        void GetMasterVolumeLevelScalar(out float scalar);
        void SetChannelVolumeLevel(int channel, float db, IntPtr ctx);
        void SetChannelVolumeLevelScalar(int channel, float scalar, IntPtr ctx);
        void GetChannelVolumeLevel(int channel, out float db);
        void GetChannelVolumeLevelScalar(int channel, out float scalar);
        void SetMute(int mute, IntPtr ctx);
        void GetMute(out int mute);
    }
    public bool Muted {get; private set;}
    public float Volume {get; private set;}
    public Guid Container {get; private set;}
    static Guid ReadContainer(Properties store) {
        Key k = new Key { group = new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), index = 2 };
        Variant v;
        store.GetValue(ref k, out v);
        try {
            if (v.type != 72 || v.data == IntPtr.Zero)
                throw new InvalidOperationException("Missing USB device container ID.");
            return (Guid)Marshal.PtrToStructure(v.data,typeof(Guid));
        } finally { PropVariantClear(ref v); }
    }
    void ReadVolume(Device d) {
        Guid id = typeof(EndpointVolume).GUID;
        object obj;
        d.Activate(ref id, 1, IntPtr.Zero, out obj);
        var vol = (EndpointVolume)Keep(obj);
        int mute;
        float level;
        vol.GetMute(out mute);
        vol.GetMasterVolumeLevelScalar(out level);
        Volume = level;
        Muted = mute != 0;
        if (Muted || Volume == 0)
            throw new InvalidOperationException("DualSense audio is muted or at zero. Check its Windows playback volume.");
    }

    Client client;
    Render render;
    int capacity;
    public void Connect() {
        var cls = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"));
        var e = Keep((Enumerator)Activator.CreateInstance(cls));
        Devices list;
        e.EnumAudioEndpoints(0, 1, out list); // active playback devices
        Keep(list);
        uint count;
        list.GetCount(out count);
        for (uint i = 0; i < count; ++i) {
            Device d;
            list.Item(i, out d);
            Keep(d);
            Properties props;
            d.OpenPropertyStore(0, out props);
            Keep(props);
            string usb = Read(props, "80f111c3-b103-42e1-afb6-db7a6fa8be1f", 0);
            if (!usb.StartsWith(@"USB\VID_054C&PID_0CE6&", StringComparison.OrdinalIgnoreCase)) continue;
            object obj;
            ReadVolume(d);
            Container = ReadContainer(props);
            Guid id = typeof(Client).GUID;
            d.Activate(ref id, 1, IntPtr.Zero, out obj);
            client = (Client)Keep(obj);
            IntPtr f;
            client.GetMixFormat(out f);
            try {
                // WAVEFORMATEXTENSIBLE, float32, FL/FR/BL/BR. Never downmix to stereo.
                if (Marshal.ReadInt16(f,0) != -2 || Marshal.ReadInt16(f,2) != 4 ||
                    Marshal.ReadInt32(f,4) != 48000 || Marshal.ReadInt16(f,12) != 16 ||
                    Marshal.ReadInt16(f,14) != 32 || Marshal.ReadInt16(f,16) < 22 ||
                    Marshal.ReadInt32(f,20) != 0x33 ||
                    !new Guid("00000003-0000-0010-8000-00aa00389b71").Equals(
                        Marshal.PtrToStructure(IntPtr.Add(f,24), typeof(Guid))))
                    throw new InvalidOperationException("Set the DualSense to quadraphonic, 48 kHz in Windows Sound.");
                client.Initialize(0, 0, 600000, 0, f, IntPtr.Zero);
            } finally { Marshal.FreeCoTaskMem(f); }
            client.GetBufferSize(out capacity);
            id = typeof(Render).GUID;
            client.GetService(ref id, out obj);
            render = (Render)Keep(obj);
            return;
        }
        throw new InvalidOperationException("Connect a DualSense via USB and enable its playback device.");
    }

    public void Play(float[] quad, CancellationToken cancel, bool enableHaptics = true, Instrument live = null) {
        if (cancel.IsCancellationRequested) return;
        if (enableHaptics) PadHid.EnableAudio(Container);
        int written = 0;
        bool started = false;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try {
            while (!cancel.IsCancellationRequested) {
                int queued;
                client.GetCurrentPadding(out queued);
                if (written == quad.Length && queued == 0) break;
                if (clock.ElapsedMilliseconds > quad.Length / 192 + 2000)
                    throw new TimeoutException("Audio stalled. Reconnect the controller.");
                int frames = Math.Min(capacity - queued, (quad.Length - written)/4);
                if (frames > 0) {
                    if (live != null) live.Fill(quad,written,frames*4);
                    IntPtr dest;
                    render.GetBuffer(frames, out dest);
                    Marshal.Copy(quad, written, dest, frames*4);
                    render.ReleaseBuffer(frames, 0);
                    written += frames*4;
                    if (!started) { client.Start(); started = true; }
                }
                Thread.Sleep(4);
            }
        } finally { if (started) client.Stop(); }
    }
}
