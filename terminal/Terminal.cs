// DualSense Voice. Show adapted from NoSpeaker by Cody Collier, MIT.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
#if !UNIX
using System.Speech.Synthesis;
#endif

static class Terminal {
    static int level=100, lines;
    static bool low, boost=true, dark, plain, keys;
    static VoiceMode voiceMode=VoiceMode.Classic;
    static volatile bool end, finish;
    static string voice;
    static Stage screen;
    static readonly Stopwatch watch=new Stopwatch();
    static double Now { get { return watch.Elapsed.TotalSeconds; } }
    const string Help="space skip   ·   s say anything   ·   q end";
    const string Greeting="Hello. I'm your controller. You're hearing the motors in my grips.";
    const string Rap="Two grips. One beat. Feel the rhythm underneath.";
    const string Turn="Your turn. Play a note.";
    const string Goodbye="Back to the game.";
    static string Clean(string s) { return new string(Array.FindAll(s.ToCharArray(), c=>!char.IsControl(c))); }
    static Speech Voice(string text) { return new Speech(text,voice,level,low,boost,voiceMode); }
    static string VoiceLabel {
        get { return voiceMode==VoiceMode.Tuned ? "Tuned grips 330-570 Hz" :
                     voiceMode==VoiceMode.Classic ? "Classic formants" : "Filtered PCM"; }
    }
    internal static void Send(float[] audio,CancellationToken token,ILiveAudio live) {
        if(token.IsCancellationRequested) return;
#if UNIX
        Unix.Play(audio,token,live);
#else
        using (var pad=new PadAudio()) {
            pad.Connect();
            pad.Play(audio,token,true,live);
        }
#endif
    }
    static void ListVoices() {
#if UNIX
        foreach(string name in Unix.Voices()) Console.WriteLine(Clean(name));
#else
        using(var synth=new SpeechSynthesizer())
            foreach(var v in synth.GetInstalledVoices()) if(v.Enabled) Console.WriteLine(v.VoiceInfo.Name);
#endif
    }

    static volatile bool skipToVoice;
    static bool Skip(int part,Instrument live) {
        if(end || (skipToVoice && part<9)) return true;
        while(keys && Console.KeyAvailable) {
            var key=Console.ReadKey(true);
            if (key.Key==ConsoleKey.Q || key.Key==ConsoleKey.Escape) { end=true; return true; }
            if (key.Key==ConsoleKey.Spacebar) return true;
            if (key.Key==ConsoleKey.S && part<8) { skipToVoice=true; return true; }
            if (live!=null) live.Key(Instrument.Keys.IndexOf(char.ToUpperInvariant(key.KeyChar)));
        }
        return false;
    }

    static void DrawInstrument(Instrument live,double remaining) {
        int touch=live.Contact, note=touch<0?-1:(touch&4095)/192;
        screen.Put(3,10,"+"+new string('-',36)+"+");
        for(int y=11;y<19;y++) screen.Put(3,y,"|"+new string(' ',36)+"|");
        screen.Put(3,19,"+"+new string('-',36)+"+");
        for(int i=0;i<10;i+=3) screen.Put(5+i*34/10,18,Instrument.Names[i],0);
        if (touch>=0) screen.Put(4+35*(touch&4095)/1920,11+7*(touch>>12)/1080,"@",3);
        screen.Put(44,10,"TOUCH TO PLAY",2);
        screen.Put(44,12,live.Hint);
        screen.Put(44,13,"Move up for vibrato");
        screen.Put(44,15,"A S D F G H J K L ;",2);
        if(note>=0) screen.Put(44,17,Instrument.Names[note]+"   "+Math.Round(Instrument.Hz[note])+" Hz",2);
        screen.Put(44,19,(remaining>12?"Waiting for input":"Playing")+"    "+Math.Ceiling(remaining>12?remaining-12:remaining)+"s");
    }

    static void Play(int part,string title,float[] audio,Speech speech=null,Instrument live=null) {
        if (end || (skipToVoice && part<9)) return;
        if (screen==null) Console.WriteLine("{0:00}   {1}   {2}",part,title,speech==null?"":speech.Text);
        using (var stop=new CancellationTokenSource()) {
            Task listener=live==null?null:Task.Run(()=>live.Listen(stop.Token));
            var task=Task.Run(()=>Send(audio,stop.Token,live));
            double start=Now, first=-1;
            try {
                while (!task.IsCompleted) {
                    double elapsed=Now-start,t=elapsed-Score.Lead;
                    if (Skip(part,live)) break;
                    if (live!=null) {
                        if(first<0 && live.Contact>=0) first=elapsed;
                        if(elapsed>(first<0?8:first+12)) break;
                    }
                    if(screen!=null) {
                        string name=part==6 && t>=Score.Step*32?"RAP":title;
                        screen.Begin(part,name,Now,level,part==8?"space skip   ·   q end":Help);
                        switch(part) {
                            case 2:
                                string[] art={",d88b.d88b,","88888888888","Y8888888Y","Y888Y","Y"};
                                for(int i=0;i<art.Length;i++) screen.Center(11+i,art[i],Score.Pulse(t)>.12?2:0);
                                screen.Center(19,"waking up the grips",0); break;
                            case 4: screen.Sweep(t); break;
                            case 5: screen.Melody(t); break;
                            case 6: screen.Beat(t,speech); break;
                            case 8: DrawInstrument(live,first<0?20-elapsed:first+12-elapsed); break;
                            case 10: Credits(); break;
                            default:
                                if(speech!=null) screen.Talk(speech,t);
                                if(part==7) screen.Center(19,"Slide a finger on the controller touchpad when prompted.",0);
                                break;
                        }
                        int at=Math.Min(audio.Length-4,Math.Max(0,(int)(elapsed*48000)*4));
                        double peak=0;
                        for(int i=at;i<Math.Min(audio.Length,at+3840);i+=4)
                            peak=Math.Max(peak,Math.Max(Math.Abs(audio[i+2]),Math.Abs(audio[i+3])));
                        screen.Put(40,21,Stage.Bar(peak,13));
                        screen.Flush();
                    }
                    Thread.Sleep(32);
                }
            } finally {
                stop.Cancel();
                if (listener!=null) listener.Wait(250);
                task.GetAwaiter().GetResult();
            }
        }
    }

    static void SayAnything() {
        if(screen==null) return;
        string[] ideas={"Can you hear me?","I live in your controller.","Please stop dropping me.","One more game?","Look, no speaker."};
        string text="",notice="";
        double changed=Now;
        while(!end && Now-changed<25 && lines<5) {
            string idea=ideas[(int)(Now/3)%ideas.Length];
            screen.Begin(9,"SAY ANYTHING",Now,level,"tab suggestion   ·   enter speak   ·   esc credits");
            screen.Put(6,10,"» SAY ANYTHING",2);
            screen.Put(6,11,"Type a line and press Enter. The grips will say it.");
            string border="+"+new string('-',66)+"+";
            screen.Put(6,12,border); screen.Put(6,14,border);
            screen.Put(6,13,"| > "); screen.Put(73,13,"|");
            screen.Put(10,13,text.Substring(Math.Max(0,text.Length-60))+((int)(Now*2)%2==0?"_":" "),2);
            if (text.Length==0) screen.Put(12,13,"try "+idea+"    [tab]",0);
            screen.Put(6,16,notice.Length>68?notice.Substring(0,68):notice,2);
            screen.Put(6,17,VoiceLabel,0);
            screen.Put(6,18,"line "+(lines+1)+" of 5   ·   "+(100-text.Length)+" characters left",0);
            screen.Put(6,19,"Empty Enter or Esc for credits");
            screen.Flush();
            if(!Console.KeyAvailable) { Thread.Sleep(32); continue; }
            var k=Console.ReadKey(true);
            changed=Now; notice="";
            if(k.Key==ConsoleKey.Escape) return;
            if(k.Key==ConsoleKey.Backspace) {
                if(text.Length>0) text=text.Remove(text.Length-1);
            } else if(k.Key==ConsoleKey.Tab) text=idea;
            else if(k.Key==ConsoleKey.Enter) {
                if(text.Trim().Length==0) return;
                screen.Put(6,16,"Preparing the voice...".PadRight(68),2);
                screen.Flush();
                try {
                    var speech=Voice(text.Trim());
                    Play(9,"SAY ANYTHING",speech.Audio,speech);
                    lines++; text="";
                } catch(Exception ex) { notice=Clean(ex.Message); }
                changed=Now;
            } else if(!char.IsControl(k.KeyChar) && text.Length<100) text+=k.KeyChar;
        }
    }

    static void Credits() {
        screen.Center(10,"C R E D I T S",2);
        screen.Center(12,"Original NoSpeaker   ...................   Cody Collier");
        screen.Center(13,"DualSense Voice      ........................   EEkebin");
        screen.Center(14,"Speaker channels used  .........................   zero");
        screen.Center(16,"github.com/EEkebin/DualSenseVoice",2);
        screen.Center(19,"Thanks for listening.",0);
    }
    static void Show(bool sayOnly,bool playOnly) {
        if(sayOnly && screen==null) throw new Exception("--say needs an interactive terminal.");
        if(!sayOnly && !playOnly) {
            string[] phrases={Greeting,Rap,Turn,Goodbye};
            Speech[] speech=new Speech[4];
            int ready=0;
            var prepare=Task.Run(delegate {
                for(int i=0;i<4 && !end && !skipToVoice;i++) {
                    speech[i]=Voice(phrases[i]);
                    Interlocked.Increment(ref ready);
                }
            });
            double intro=Now;
            bool fast=false;
            if (screen==null) Console.WriteLine("DualSense Voice   /   USB haptics   /   space skips, q exits");
            while(!prepare.IsCompleted || (!fast && Now-intro<3.5)) {
                if(Skip(1,null)) fast=true;
                if(screen!=null) {
                    screen.Begin(1,"LOADING",Now,level,Help);
                    screen.Put(10,11,"$ ./dualsense-voice",2);
                    screen.Put(12,13,"preparing voices   ["+Stage.Bar(ready/4.0,28)+"]  "+ready+"/4");
                    screen.Center(14,VoiceLabel,1);
                    screen.Center(15,"Grip level "+level+"%   /   Speech boost "+(boost?"ON":"OFF"),2);
                    screen.Center(16,"  THE GRIPS MAKE THE SOUND   /   SPEAKER CHANNELS SILENT  ",3);
                    screen.Center(19,"Rest the controller on a table. Keep USB audio enabled.",0);
                    screen.Flush();
                }
                Thread.Sleep(35);
            }
            prepare.GetAwaiter().GetResult();
            if(!end && !skipToVoice) Play(2,"WAKING UP",Score.Heart(level));
            if(!end && !skipToVoice) Play(3,"FIRST WORDS",speech[0].Audio,speech[0]);
            if(!end && !skipToVoice) Play(4,"SWEEP",Score.Sweep(level));
            if(!end && !skipToVoice) Play(5,"MELODY",Score.Tune(level));
            if(!end && !skipToVoice) Play(6,"BEAT",Score.Groove(level,speech[1].Audio),speech[1]);
            if(!end && !skipToVoice) Play(7,"YOUR TURN",speech[2].Audio,speech[2]);
            goodbye=speech[3];
        }
        if(!sayOnly && !end && !skipToVoice && keys) {
            if (screen==null) Console.WriteLine("Slide on the DualSense touchpad or use A S D F G H J K L ;");
            Play(8,"TOUCH TO PLAY",new float[21*192000],null,new Instrument(level));
        }
        if(!playOnly && !end) SayAnything();
        if(finish || playOnly) return;
        if (!end) {
            var bye=goodbye??Voice(Goodbye);
            Play(10,"OUTRO",bye.Audio,bye);
            if(!end) Play(10,"OUTRO",Score.Tune(level,true));
        }
        if(screen!=null && !finish) {
            screen.Begin(10,"CREDITS",Now,level,"any key to exit");
            Credits(); screen.Flush();
            double done=Now;
            while(!finish && !Console.KeyAvailable && Now-done<10) Thread.Sleep(35);
            if(Console.KeyAvailable) Console.ReadKey(true);
        }
    }
    static Speech goodbye;
    static void Interrupt(object sender,ConsoleCancelEventArgs e) {
        e.Cancel=true;
        if(end) finish=true;
        end=true;
    }
    [STAThread] static int Main(string[] args) {
        try {
            string mode="";
            bool voiceModeSelected=false;
            var words=new List<string>();
            for(int i=0;i<args.Length;i++) {
                switch(args[i]) {
                    case "--licenses":
                        var assembly=typeof(Terminal).Assembly;
                        foreach(string name in assembly.GetManifestResourceNames())
                            using(var file=new System.IO.StreamReader(assembly.GetManifestResourceStream(name)))
                                Console.WriteLine(file.ReadToEnd());
                        return 0;
                    case "-h":case "--help":
                        Console.WriteLine("DualSense Voice  /  NoSpeaker for USB DualSense");
                        Console.WriteLine("dualsense-voice [options] [text or --sweep | --tones | --play | --say | --calibrate]");
                        Console.WriteLine("--calibrate opens the silent resonance tuner. Press Enter for one tone or S to scan.");
                        Console.WriteLine("No arguments: the show. Space skips, S jumps to speech, Q ends.");
                        Console.WriteLine("Defaults: 100% grip level, speech boost on. Use --level 50 or --no-boost to reduce it.");
                        Console.WriteLine("Classic voice by default (--classic). Use --new for tuned grips (330-570 Hz) or --pcm for filtered speech.");
                        Console.WriteLine("--dark --plain --level 5..100 --low --voice NAME --voices --no-boost --licenses");
                        return 0;
                    case "--voices": ListVoices(); return 0;
                    case "--dark": dark=true; break;
                    case "--plain": plain=true; break;
                    case "--new": case "--classic": case "--pcm":
                        if(voiceModeSelected) throw new Exception("Choose just one of --new, --classic or --pcm.");
                        voiceModeSelected=true;
                        voiceMode=args[i]=="--new" ? VoiceMode.Tuned :
                                  args[i]=="--pcm" ? VoiceMode.Pcm : VoiceMode.Classic;
                        break;
                    case "--low": low=true; break;
                    case "--no-boost": boost=false; break;
                    case "--sweep":case "--tones":case "--play":case "--say":case "--calibrate":
                        if(mode!="") throw new Exception("Choose a single mode.");
                        mode=args[i]; break;
                    case "--level":
                        if(++i>=args.Length || !int.TryParse(args[i],out level) || level<5 || level>100)
                            throw new Exception("Use --level 5 through 100.");
                        break;
                    case "--voice":
                        if(++i>=args.Length) throw new Exception("Supply a voice name.");
                        voice=Clean(args[i]); break;
                    case "--": while(++i<args.Length) words.Add(args[i]); break;
                    default:
                        if(args[i].StartsWith("--")) throw new Exception("Unknown option. See --help.");
                        words.Add(args[i]); break;
                }
            }
            keys=!Console.IsInputRedirected;
            Console.CancelKeyPress+=Interrupt;
            watch.Start();
            if(words.Count>0) {
                string phrase=Clean(string.Join(" ",words)).Trim();
                if(mode!="" || phrase.Length==0 || phrase.Length>100) throw new Exception("Supply just one phrase of 1-100 characters.");
                var speech=Voice(phrase);
                Play(9,"SPEAKING",speech.Audio,speech);
            } else if (mode=="--tones") Play(2,"GRIP TONES",Sound.Notes(level));
            else if (mode=="--sweep") Play(4,"100 Hz to 4 kHz",Score.Sweep(level));
            else {
                if(mode=="--calibrate" && (plain || !keys || Console.IsOutputRedirected))
                    throw new Exception("Calibration requires an interactive terminal with visuals.");
                if(!keys && mode=="--play") throw new Exception("Use an interactive terminal to play notes.");
                if(!plain && keys && !Console.IsOutputRedirected) {
                    if(Console.WindowWidth<80 || Console.WindowHeight<24)
                        Console.WriteLine("Resize to 80 x 24 to start. Ctrl+C exits.");
                    while(!end && (Console.WindowWidth<80 || Console.WindowHeight<24)) Thread.Sleep(150);
                    if(end) return 0;
                    screen=new Stage(dark);
                }
                if(mode=="--calibrate") {
                    var tuner=new Calibration(level);
                    try { tuner.Run(screen,()=>end); }
                    finally { screen.Dispose(); tuner.Summary(); }
                    return 0;
                }
                try { Show(mode=="--say",mode=="--play"); }
                finally { if(screen!=null) screen.Dispose(); }
                Console.WriteLine("DualSense Voice  /  {0:0}s  /  {1} typed lines  /  0 speaker channels",Now,lines);
                Console.WriteLine("EEkebin/DualSenseVoice   +   os6/nospeaker");
            }
            return 0;
        } catch(Exception ex) { Console.Error.WriteLine(Clean(ex.Message)); return 1; }
    }
}

