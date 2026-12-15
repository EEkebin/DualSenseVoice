using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

static class Unix {
    static bool Mac => OperatingSystem.IsMacOS();
    static string Engine {
        get {
            if (Mac) return "/usr/bin/say";
            foreach (var file in new[]{"/usr/bin/espeak-ng","/usr/bin/espeak","/usr/local/bin/espeak-ng","/usr/local/bin/espeak"})
                if (File.Exists(file)) return file;
            throw new Exception("Install espeak-ng for offline speech.");
        }
    }

    public static string[] Voices() {
        if (!Mac) return new[] { "en-us", "en-gb", "en-us+m3", "en-us+f3", "es", "fr", "de" };
        var list = new System.Collections.Generic.List<string>();
        var start = new ProcessStartInfo(Engine) { RedirectStandardOutput = true, UseShellExecute = false };
        start.ArgumentList.Add("-v");
        start.ArgumentList.Add("?");
        using var proc = Process.Start(start);
        while (proc.StandardOutput.ReadLine() is string line) {
            // say lists the voice name followed by locale and a # sample.
            string fields = line.Split('#')[0].Trim();
            int space = fields.LastIndexOfAny(new[]{' ', '\t'});
            if (space > 0) list.Add(fields.Substring(0,space).Trim());
        }
        proc.WaitForExit();
        return list.ToArray();
    }

    public static byte[] Synthesize(string text, string name, bool lower, out int rate) {
        var start = new ProcessStartInfo(Engine) { UseShellExecute = false, RedirectStandardError = true };
        if (!string.IsNullOrEmpty(name)) {
            start.ArgumentList.Add("-v");
            start.ArgumentList.Add(name);
        }
        var dir = Directory.CreateTempSubdirectory("dsvoice-");
        try {
            string input = Path.Combine(dir.FullName,"phrase.txt");
            string output = Path.Combine(dir.FullName,"voice.wav");
            File.WriteAllText(input,text);
            string[] args = Mac
                ? new[]{"-r",lower?"190":"155","-o",output,"--file-format=WAVE","--data-format=LEI16@24000","-f",input}
                : new[]{"-s",lower?"185":"150","-w",output,"-b","1","-f",input};
            foreach (string arg in args) start.ArgumentList.Add(arg);
            using var proc = Process.Start(start);
            string error = proc.StandardError.ReadToEnd();
            proc.WaitForExit();
            if (proc.ExitCode != 0 || !File.Exists(output))
                throw new Exception("Voice synthesis failed. " + error.Trim());
            return ReadWave(output,out rate);
        } finally { dir.Delete(true); }
    }

    static byte[] ReadWave(string path, out int rate) {
        using var reader = new BinaryReader(File.OpenRead(path));
        string Tag() => Encoding.ASCII.GetString(reader.ReadBytes(4));
        if (Tag() != "RIFF") throw new Exception("Expected RIFF speech audio.");
        reader.ReadUInt32();
        if (Tag() != "WAVE") throw new Exception("Expected WAV speech audio.");
        rate = 0;
        var stream = reader.BaseStream;
        while (stream.Position + 8 <= stream.Length) {
            string tag = Tag();
            uint size = reader.ReadUInt32();
            long next = stream.Position + size + (size & 1);
            if (stream.Position + size > stream.Length) break;
            if (tag == "fmt " && size >= 16) {
                int format = reader.ReadUInt16(), channels = reader.ReadUInt16();
                rate = reader.ReadInt32();
                reader.ReadUInt32();
                reader.ReadUInt16();
                if (format != 1 || channels != 1 || reader.ReadUInt16() != 16 || rate < 8000 || rate > 96000)
                    throw new Exception("This voice must output mono 16-bit PCM.");
            } else if (tag == "data" && rate > 0) {
                if (size > 24L * rate) throw new Exception("Shorten the phrase to 12 seconds.");
                return reader.ReadBytes((int)size);
            }
            stream.Position = next;
        }
        throw new Exception("Missing speech audio. Try a different voice.");
    }

    public static void Play(float[] audio, CancellationToken stop, ILiveAudio live) {
        if (Mac) MacPad.Play(audio,stop,live);
        else if (OperatingSystem.IsLinux()) LinuxPad.Play(audio,stop,live);
        else throw new PlatformNotSupportedException();
    }
}

static class LinuxPad {
    // Resolve both sysfs links to the same physical USB device, regardless of card number.
    static (string card,string hid) Find() {
        foreach (string dir in Directory.GetDirectories("/sys/class/sound","card*")) {
            string card = Path.GetFileName(dir).Substring(4);
            if (!int.TryParse(card,out _)) continue;
            var link = new DirectoryInfo(dir+"/device").ResolveLinkTarget(true);
            if (link == null) continue;
            var usb = new DirectoryInfo(link.FullName);
            while (usb != null && !File.Exists(usb.FullName+"/idVendor")) usb = usb.Parent;
            if (usb == null || File.ReadAllText(usb.FullName+"/idVendor").Trim()!="054c" ||
                File.ReadAllText(usb.FullName+"/idProduct").Trim()!="0ce6") continue;
            foreach (string raw in Directory.GetDirectories("/sys/class/hidraw","hidraw*")) {
                var hid = new DirectoryInfo(raw+"/device").ResolveLinkTarget(true);
                if (hid != null && hid.FullName.StartsWith(usb.FullName+"/",StringComparison.Ordinal))
                    return (card,"/dev/"+Path.GetFileName(raw));
            }
        }
        throw new Exception("No DualSense USB audio and hidraw pair. Check the cable and sound driver.");
    }

    [System.Runtime.InteropServices.DllImport("libc")]
    static extern int poll(ref long descriptor,nuint count,int timeout);
    [System.Runtime.InteropServices.DllImport("libc")]
    static extern nint read(Microsoft.Win32.SafeHandles.SafeFileHandle fd,byte[] data,nuint size);
    public static void Listen(Instrument instrument,CancellationToken stop) {
        using var hid=File.OpenHandle(Find().hid,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
        byte[] data=new byte[64];
        while (!stop.IsCancellationRequested) {
            // pollfd { fd, POLLIN, 0 } on little-endian x64 and arm64.
            long descriptor=hid.DangerousGetHandle().ToInt64() | (1L<<32);
            int ready=poll(ref descriptor,1,40);
            if (ready<0) break;
            if (ready==0) continue;
            int n=(int)read(hid,data,64);
            if (n<=0) break;
            instrument.Report(data,n);
        }
    }

    public static void Play(float[] audio, CancellationToken stop,ILiveAudio live) {
        var device = Find();
        if (!File.Exists("/usr/bin/aplay")) throw new Exception("Install alsa-utils to provide aplay.");
        var start = new ProcessStartInfo("/usr/bin/aplay") {
            RedirectStandardInput=true, RedirectStandardError=true, UseShellExecute=false
        };
        // hw: prevents ALSA plug conversions and default-device fallback.
        foreach (var arg in new[]{"-q","-D","hw:"+device.card+",0","-t","raw","-f","S16_LE","-c","4","-r","48000"})
            start.ArgumentList.Add(arg);
        start.ArgumentList.Add("--buffer-time=60000");
        byte[] pcm = new byte[3840];
        using var hid = File.OpenHandle(device.hid,FileMode.Open,FileAccess.Write,FileShare.ReadWrite);
        byte[] report = new byte[48];
        report[0]=2;
        if (write(hid,report,48)!=48) throw new IOException("Cannot switch DualSense to audio haptics.");
        if (stop.IsCancellationRequested) return;
        using var proc = Process.Start(start);
        using var cancel = stop.Register(() => {
            try { if (!proc.HasExited) proc.Kill(); } catch (InvalidOperationException) {}
        });
        var error = proc.StandardError.ReadToEndAsync();
        IOException brokenPipe = null;
        try {
            using var input = proc.StandardInput;
            for (int at=0;at<audio.Length && !stop.IsCancellationRequested;at+=pcm.Length/2) {
                int n=Math.Min(pcm.Length/2,audio.Length-at);
                if (live!=null) live.Fill(audio,at,n);
                for (int i=0;i<n;i++) {
                    short sample=(short)Math.Round(audio[at+i]*32767);
                    pcm[2*i]=(byte)sample;
                    pcm[2*i+1]=(byte)(sample>>8);
                }
                input.BaseStream.Write(pcm,0,n*2);
            }
        } catch (IOException ex) { brokenPipe = ex; }
        proc.WaitForExit();
        if (!stop.IsCancellationRequested && proc.ExitCode != 0)
            throw new Exception("ALSA could not open quad output. " + error.Result.Trim());
        if (!stop.IsCancellationRequested && brokenPipe != null) throw brokenPipe;
    }

    [System.Runtime.InteropServices.DllImport("libc",SetLastError=true)]
    static extern nint write(Microsoft.Win32.SafeHandles.SafeFileHandle fd,byte[] data,nuint size);
}
