using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

// Match the USB audio and HID interfaces by physical device container.
static class PadHid {
    [StructLayout(LayoutKind.Sequential)]
    struct Key { public Guid group; public uint index; }
    [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_ID_List_SizeW(out int length, string filter, uint flags);
    [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] ids, int length, uint flags);
    [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
    static extern int CM_Locate_DevNodeW(out uint node, string id, uint flags);
    [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
    static extern int CM_Get_DevNode_PropertyW(uint node, ref Key key, out uint type, out Guid data, ref int length, uint flags);
    [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_Interface_ListW(ref Guid cls, string id, [Out] char[] paths, int length, uint flags);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool WriteFile(SafeFileHandle handle, byte[] report, int length, out int written, IntPtr overlapped);

    public static string Find(Guid container) {
        const uint presentHid = 0x101; // ENUMERATOR | PRESENT
        int length;
        if (CM_Get_Device_ID_List_SizeW(out length,"HID",presentHid)!=0)
            throw new InvalidOperationException("Cannot enumerate controller devices.");
        char[] ids = new char[length];
        if (CM_Get_Device_ID_ListW("HID",ids,length,presentHid)!=0)
            throw new InvalidOperationException("USB devices changed. Try again.");
        var key = new Key { group = new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), index = 2 };
        Guid cls = new Guid("4d1e55b2-f16f-11cf-88cb-001111000030");
        foreach (string id in new string(ids).Split((char)0)) {
            if (!id.StartsWith(@"HID\VID_054C&PID_0CE6&MI_03\",StringComparison.OrdinalIgnoreCase)) continue;
            uint node, type;
            Guid actual;
            int size = 16;
            if (CM_Locate_DevNodeW(out node,id,0)!=0 ||
                CM_Get_DevNode_PropertyW(node,ref key,out type,out actual,ref size,0)!=0 ||
                type!=13 || size!=16 || actual!=container) continue;
            char[] paths = new char[1024];
            if (CM_Get_Device_Interface_ListW(ref cls,id,paths,paths.Length,0)==0 && paths[0]!=0)
                return new string(paths).Split((char)0)[0];
        }
        throw new InvalidOperationException("DualSense HID interface unavailable. Check controller utilities and reconnect USB.");
    }

    public static void Listen(Instrument instrument,System.Threading.CancellationToken stop) {
        string path;
        using (var pad=new PadAudio()) {
            pad.Connect();
            path=Find(pad.Container);
        }
        using (var handle=CreateFile(path,0x80000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero)) {
            if (handle.IsInvalid) throw new Win32Exception();
            using (var stream=new System.IO.FileStream(handle,System.IO.FileAccess.Read,1,true)) {
                var report=new byte[64];
                while (!stop.IsCancellationRequested) {
                    int n=stream.ReadAsync(report,0,report.Length,stop).GetAwaiter().GetResult();
                    if (n==0) break;
                    instrument.Report(report,n);
                }
            }
        }
    }

    public static void EnableAudio(Guid container) {
        using (var handle = CreateFile(Find(container),0x40000000,3,IntPtr.Zero,3,0,IntPtr.Zero)) {
            if (handle.IsInvalid) throw new Win32Exception();
            // USB output 0x02, clear rumble emulation. No LED, speaker or trigger update flags.
            var report = new byte[48];
            report[0] = 0x02;
            int written;
            if (!WriteFile(handle,report,report.Length,out written,IntPtr.Zero)) throw new Win32Exception();
            if (written != report.Length) throw new InvalidOperationException("Incomplete DualSense mode switch.");
        }
    }
}
