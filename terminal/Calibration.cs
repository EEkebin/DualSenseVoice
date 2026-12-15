using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

// Ear-based calibration. No audio capture, gain correction, or speech processing.
sealed class Calibration {
    const int Min=80, Max=6000;
    static readonly int[] Steps={1,5,10,25,50,100,250};
    static readonly string[] Grips={"Both","Left","Right"};
    enum Mode { Once, Repeat, Scan, Compare }

    // One slot per second, with a gap long enough to hear each note separately.
    // Drive the display from rendered sample positions, not a UI stopwatch.
    sealed class Tones : ILiveAudio {
        public readonly Mode Kind;
        public readonly int[] Sequence;
        public volatile int Selected;
        public volatile int Slot;
        public volatile bool Sounding;
        readonly double amplitude;
        readonly int grip;
        double phase;
        const int Rate=48000, Lead=7200, Length=33600, Fade=720;
        public Tones(Mode kind,int[] sequence,int strength,int channel) {
            Kind=kind; Sequence=sequence; Selected=sequence[0];
            amplitude=strength/100.0; grip=channel;
        }
        public int Frames { get { return Lead+Sequence.Length*Rate; } }
        public int Current { get { return Kind==Mode.Repeat ? Selected : Sequence[Slot]; } }
        public void Fill(float[] buffer,int at,int count) {
            int selected=Selected, slot=0;
            bool on=false;
            for(int i=at;i<at+count;i+=4) {
                int frame=i/4-Lead;
                if(frame<0) continue;
                slot=frame/Rate;
                int j=frame%Rate;
                on=j<Length;
                if(!on) continue;
                // Each burst starts at zero phase. Manual tuning within a burst
                // changes only the increment, keeping the waveform continuous.
                if(j==0) phase=0;
                int hz=Kind==Mode.Repeat?selected:Sequence[slot];
                double ramp=Math.Min(1,Math.Min(j,Length-1-j)/(double)Fade);
                float v=(float)(amplitude*ramp*Math.Sin(phase));
                phase+=2*Math.PI*hz/Rate;
                if(phase>=2*Math.PI) phase-=2*Math.PI;
                if(grip!=2) buffer[i+2]=v;
                if(grip!=1) buffer[i+3]=v;
            }
            if(count>0) { Slot=slot; Sounding=on; }
        }
    }

    struct Mark {
        public int Hz, Level, Grip;
        public override string ToString() {
            return Hz+" Hz / "+Grips[Grip]+" / "+Level+"%";
        }
    }
    readonly List<Mark> marks=new List<Mark>();
    int hz=400, stepIndex=2, level, grip, reference, recall=-1;
    int Step { get { return Steps[stepIndex]; } }
    string notice="Press Enter for one pulse, or S to scan around 400 Hz.";
    string typed=null, saved;
    Tones tones;
    Task player;
    CancellationTokenSource cancel;
    public Calibration(int strength) { level=strength; }
    int Current { get { return tones==null?hz:tones.Current; } }

    void Start(Mode mode) {
        Stop();
        int[] sequence;
        if(mode==Mode.Scan) {
            var notes=new List<int>();
            for(int j=-5;j<=5;j++) {
                int n=hz+j*Step;
                if(n>=Min && n<=Max) notes.Add(n);
            }
            sequence=notes.ToArray();
            notice="M marks the displayed tone. Space stops here. The scan returns to center.";
        } else if(mode==Mode.Compare) {
            if(reference==0 || reference==hz) {
                notice="Press A to set a reference, tune to a different frequency, then B.";
                return;
            }
            sequence=new[]{reference,hz,reference,hz,reference,hz};
            notice="A and B use the same grip and level. M marks the displayed frequency.";
        } else {
            sequence=new int[mode==Mode.Once?1:10];
            for(int j=0;j<sequence.Length;j++) sequence[j]=hz;
            notice=mode==Mode.Once?"One pulse. Press Enter to repeat.":"Tune with left / right. Space stops. Automatically stops after 10 pulses.";
        }
        var source=new Tones(mode,sequence,level,grip);
        tones=source;
        cancel=new CancellationTokenSource();
        var token=cancel.Token;
        player=Task.Run(()=>Terminal.Send(new float[source.Frames*4],token,source));
    }
    void Stop(bool here=false) {
        if(player==null) return;
        if(here) hz=Current;
        cancel.Cancel();
        try { player.GetAwaiter().GetResult(); }
        catch(Exception e) { notice="Audio: "+e.Message; }
        finally {
            cancel.Dispose(); cancel=null; player=null; tones=null;
        }
    }
    void Tune(int next) {
        if(tones!=null && tones.Kind!=Mode.Repeat) Stop();
        hz=Math.Max(Min,Math.Min(Max,next));
        if(tones!=null) tones.Selected=hz;
        else notice="Enter plays "+hz+" Hz. S scans "+Math.Max(Min,hz-5*Step)+" to "+Math.Min(Max,hz+5*Step)+" Hz.";
    }
    void ToggleMark() {
        var m=new Mark{Hz=Current,Grip=grip,Level=level};
        int found=marks.IndexOf(m);
        if(found<0) {
            marks.Add(m);
            notice="Marked "+m+". Tab recalls marks. W writes a CSV.";
        } else {
            marks.RemoveAt(found);
            notice="Removed "+m+".";
        }
        recall=-1;
    }
    void Recall() {
        if(marks.Count==0) { notice="Mark a frequency with M first."; return; }
        Stop();
        recall=(recall+1)%marks.Count;
        Mark m=marks[recall];
        hz=m.Hz; grip=m.Grip; level=m.Level;
        notice="Mark "+(recall+1)+" of "+marks.Count+"   /   "+m+"   /   Enter plays.";
    }
    void Save() {
        if(marks.Count==0) { notice="Nothing to export. M marks a frequency."; return; }
        string folder=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if(string.IsNullOrEmpty(folder)) { notice="Home directory unavailable. Marks will print on exit."; return; }
        string name="DualSense-peaks-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".csv";
        string path=Path.Combine(folder,name);
        try {
            using(var writer=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write))) {
                writer.WriteLine("frequency_hz,grip,peak_percent");
                foreach(var m in marks) writer.WriteLine(m.Hz+","+Grips[m.Grip]+","+m.Level);
            }
            saved=path;
            notice="Saved in your home folder: "+name;
        } catch(Exception ex) { notice="Save failed: "+ex.Message; }
    }
    void Input(ConsoleKeyInfo key) {
        if(typed!=null) {
            if(key.Key==ConsoleKey.Escape) typed=null;
            else if(key.Key==ConsoleKey.Backspace && typed.Length>0) typed=typed.Substring(0,typed.Length-1);
            else if(key.Key==ConsoleKey.Enter) {
                int value;
                if(int.TryParse(typed,out value) && value>=Min && value<=Max) { typed=null; Tune(value); }
                else { typed=""; notice="Enter a whole number from 80 to 6000."; }
            } else if(key.KeyChar>='0' && key.KeyChar<='9' && typed.Length<4) typed+=key.KeyChar;
            return;
        }
        if(key.KeyChar=='+' || key.KeyChar=='=' || key.KeyChar=='-') {
            Stop(true);
            level=Math.Min(100,Math.Max(5,level+(key.KeyChar=='-'?-5:5)));
            notice="Peak level "+level+"%. Keep this fixed when comparing frequencies."; return;
        }
        switch(key.Key) {
            case ConsoleKey.D1: case ConsoleKey.NumPad1: stepIndex=2; Tune(400); break;
            case ConsoleKey.D2: case ConsoleKey.NumPad2: stepIndex=5; Tune(4000); break;
            case ConsoleKey.LeftArrow: Tune(Current-Step); break;
            case ConsoleKey.RightArrow: Tune(Current+Step); break;
            case ConsoleKey.UpArrow: stepIndex=Math.Min(Steps.Length-1,stepIndex+1); Tune(Current); break;
            case ConsoleKey.DownArrow: stepIndex=Math.Max(0,stepIndex-1); Tune(Current); break;
            case ConsoleKey.F: Stop(true); typed=""; notice="Enter a frequency from 80 to 6000 Hz. Esc cancels."; break;
            case ConsoleKey.G: Stop(true); grip=(grip+1)%3; notice="Output: "+Grips[grip]+". Enter to play."; break;
            case ConsoleKey.Spacebar:
                if(player==null) Start(Mode.Repeat);
                else { Stop(true); notice="Stopped at "+hz+" Hz."; }
                break;
            case ConsoleKey.Enter: Start(Mode.Once); break;
            case ConsoleKey.S: Start(Mode.Scan); break;
            case ConsoleKey.M: ToggleMark(); break;
            case ConsoleKey.Tab: Recall(); break;
            case ConsoleKey.W: Save(); break;
            case ConsoleKey.A: reference=Current; notice="Reference A: "+reference+" Hz. Tune B, then press B to compare."; break;
            case ConsoleKey.B: Start(Mode.Compare); break;
        }
    }

    static int X(int n) {
        return 5+(int)Math.Round(69*Math.Log(n/(double)Min)/Math.Log(Max/(double)Min));
    }
    void Draw(Stage s) {
        int slot=tones==null?0:tones.Slot;
        int freq=Current;
        s.Clear();
        s.Put(3,0,"DUALSENSE VOICE   /   RESONANCE",2);
        s.Put(52,0,"USB 48 kHz   /   GRIPS",0);
        s.Put(3,1,new string('─',74),0);
        string state=tones==null?"PAUSED":tones.Kind.ToString().ToUpperInvariant()+"  "+(slot+1)+"/"+tones.Sequence.Length;
        if(tones!=null && tones.Kind==Mode.Compare) state+=slot%2==0?"  A":"  B";
        s.Put(4,2," "+state+" ",3);
        s.Put(28,2,Grips[grip]+"  /  "+level+"%  /  step "+Step+" Hz",2);
        s.Put(61,2,tones!=null && tones.Sounding?"  TONE  ":"  ····  ",tones!=null && tones.Sounding?3:0);
        s.Frequency(freq,4);
        s.Put(5,10,new string('─',70),0);
        foreach(int tick in new[]{80,200,400,1000,2000,4000,6000}) {
            int x=X(tick);
            s.Put(x,10,"+"); s.Put(x-1,11,tick>=1000?tick/1000+"k":tick.ToString(),0);
        }
        foreach(var m in marks) s.Put(X(m.Hz),10,"*",2);
        s.Put(X(freq),9,"v",2); s.Put(X(freq),10,"|",3);
        s.Put(4,13,"A  "+(reference==0?"unset":reference+" Hz")+"    B  "+hz+" Hz",2);
        s.Put(35,13,"Marks "+marks.Count+"   "+(marks.Count==0?"":marks[marks.Count-1].ToString()),1);
        s.Put(4,14,notice.Length>72?notice.Substring(0,72):notice,0);
        s.Put(3,15,new string('─',74),0);
        s.Put(4,16,"1  400 Hz     2  4000 Hz     F  Type frequency     G  Cycle grips",2);
        s.Put(4,17,"Left / Right  Tune           Up / Down  Step       - / +  Level");
        s.Put(4,18,"Enter  One pulse             Space  Repeat / stop  S  Scan nearby");
        s.Put(4,19,"A  Set reference             B  Compare A and B     M  Mark / unmark");
        s.Put(4,20,"Tab  Recall mark             W  Write CSV          Q  Quit");
        if(typed!=null) s.Center(22,"  Frequency in Hz   "+typed+"_    Enter to set   Esc to cancel  ",3);
        else s.Center(22,"Listen for the loudest tone at a fixed level. No microphone is used.",0);
        s.Flush();
    }
    public void Run(Stage stage,Func<bool> interrupted) {
        try {
            while(!interrupted()) {
                if(player!=null && player.IsCompleted) {
                    notice="Finished. Enter replays the selected frequency.";
                    Stop();
                }
                Draw(stage);
                if(!Console.KeyAvailable) { Thread.Sleep(30); continue; }
                var key=Console.ReadKey(true);
                if(key.Key==ConsoleKey.Q || (key.Key==ConsoleKey.Escape && typed==null)) return;
                Input(key);
            }
        } finally { Stop(); }
    }
    public void Summary() {
        Console.WriteLine("DualSense Voice  /  "+marks.Count+" resonance marks");
        foreach(var m in marks) Console.WriteLine("  "+m);
        if(saved!=null) Console.WriteLine("Last export: "+saved);
    }
}
