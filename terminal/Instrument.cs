using System;
using System.Diagnostics;
using System.Threading;

// Called by the selected audio backend as it queues each quad chunk.
interface ILiveAudio {
    void Fill(float[] buffer,int at,int count);
}

sealed class Instrument : ILiveAudio {
    public static readonly string[] Names = {"G4","A4","B4","C5","E5","F5","G5","A5","B5","C6"};
    public const string Keys = "ASDFGHJKL;";
    public static readonly double[] Hz = {392,440,493.88,523.25,659.26,698.46,783.99,880,987.77,1046.5};
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly double peak;
    volatile int touch = -1, keyboard = -1, until, received;
    public volatile string Hint = "Opening USB touchpad";
    double phase, gain, pitch = 440;
    public Instrument(int level) { peak = level / 100.0; }
    public void Key(int key) {
        if (key < 0) return;
        keyboard = key;
        until = (int)clock.ElapsedMilliseconds + 300;
    }
    public int Contact {
        get {
            int now = (int)clock.ElapsedMilliseconds;
            if (now < until) return keyboard * 192 + 96 + (700 << 12);
            return now - received < 180 ? touch : -1;
        }
    }
    // USB report 0x01, first multitouch contact at offsets 33..36.
    public void Report(byte[] b,int count) {
        if (count < 37 || b[0]!=1) return;
        int x = b[34] | ((b[35]&15)<<8);
        int y = (b[35]>>4) | (b[36]<<4);
        touch = (b[33]&128)==0 && x<1920 && y<1080 ? x+(y<<12) : -1;
        received = (int)clock.ElapsedMilliseconds;
        Hint = "Slide left / right for pitch";
    }
    public void Listen(CancellationToken stop) {
        try {
#if UNIX
            if (OperatingSystem.IsMacOS()) MacPad.Listen(this,stop);
            else LinuxPad.Listen(this,stop);
#else
            PadHid.Listen(this,stop);
#endif
        } catch (Exception) { Hint = "Touch unavailable: use keys"; }
    }
    public void Fill(float[] buffer,int at,int count) {
        int pos=Contact;
        double target=pos<0 ? pitch : Hz[(pos&4095)/192];
        double depth=pos<0 ? 0 : .003+.03*(1-(pos>>12)/1080.0);
        for (int i=at; i<at+count; i+=4) {
            gain += ((pos<0 ? 0 : peak)-gain)*.006;
            pitch += (target-pitch)*.003;
            phase += (2*Math.PI/48000)*pitch*(1+depth*Math.Sin(2*Math.PI*6*i/192000.0));
            if (phase>2*Math.PI) phase-=2*Math.PI;
            buffer[i+2]=buffer[i+3]=(float)(gain*Math.Sin(phase));
        }
    }
}
