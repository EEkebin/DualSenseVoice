using System;
using System.Threading;
class Check {
    static void Verify(float[] audio, float cap, bool notes) {
        int seen = 0;
        for (int i = 0; i < audio.Length; i+=4) {
            float l = audio[i+2], r = audio[i+3];
            if (audio[i] != 0 || audio[i+1] != 0) throw new Exception("Front channel leak");
            if (!(Math.Abs(l) <= cap && Math.Abs(r) <= cap)) throw new Exception("Peak limit");
            if (l != 0 || r != 0) seen |= l == 0 ? 2 : r == 0 ? 1 : 4;
        }
        if (seen != (notes ? 7 : 4)) throw new Exception("Grip routing");
        Console.WriteLine("PASS {0:F2} s, silent fronts, correct grip channels and peak limit", audio.Length/192000.0);
    }
    [STAThread] static int Main(string[] args) {
        return System.Threading.Tasks.Task.Run(() => Run(args)).GetAwaiter().GetResult();
    }
    static int Run(string[] args) {
        try {
            Verify(Sound.Notes(100), 1.0f, true);
            foreach (bool low in new[] {false,true})
                Verify(Sound.Voice("Hello. Can you hear me?", null, 20, low), 0.2f, false);
            if (Array.IndexOf(args,"--usb") >= 0) {
                using (var pad = new PadAudio()) {
                    pad.Connect();
                    Console.WriteLine("Paired HID: " + PadHid.Find(pad.Container));
                    pad.Play(new float[4800*4], CancellationToken.None, false);
                    Console.WriteLine("PASS Quad float stream accepted 100 ms of silence.");
                }
            }
            return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}


