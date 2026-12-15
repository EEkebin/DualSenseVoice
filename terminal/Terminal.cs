using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
#if !UNIX
using System.Speech.Synthesis;
#endif

static class Terminal {
    static int level = 50;
    static bool lower, boost = true;
    static string phrase = "Hello. Can you hear me?";
    static string voice;
    static string message = "Connect one DualSense by USB. Press Enter to speak.";
    static readonly List<string> voices = new List<string>();
    static bool interactive;
    static volatile bool quit;
    static volatile CancellationTokenSource current;

    static void Print(string line, ConsoleColor color = ConsoleColor.Gray) {
        if (interactive) Console.ForegroundColor = color;
        Console.WriteLine(line);
        if (interactive) Console.ResetColor();
    }
    static string Clean(string input) {
        return new string(Array.FindAll(input.ToCharArray(), c => !char.IsControl(c)));
    }
    static void Draw() {
        Console.Clear();
        Print("  D U A L S E N S E    /    V O I C E", ConsoleColor.Cyan);
        Print("  USB     48 kHz     GRIPS 3 + 4     FRONTS SILENT", ConsoleColor.DarkGray);
        Print("");
        Print("  " + phrase, ConsoleColor.White);
        Print("");
        Print("  Peak    [" + new string('=', level/5) + new string('-', 20-level/5) + "]  " + level + "%", ConsoleColor.Cyan);
        Print("  Voice    " + (voice ?? "System default"));
        Print("  Pitch    " + (lower ? "Low" : "Normal") + "     Boost  " + (boost ? "On" : "Off"));
        Print("");
        Print("  ENTER  Speak     E  Edit      T  Grip tones");
        Print("  - / +  Level     V  Voice     P  Pitch");
        Print("      B  Boost     Q  Quit      SPACE  Stop");
        Print("");
        Print("  " + Clean(message), ConsoleColor.Yellow);
    }
    static void Edit() {
        Console.Write("\n  New phrase (blank keeps this one)\n  > ");
        string line = Clean(Console.ReadLine() ?? "").Trim();
        if (line.Length > 100) message = "Limit phrases to 100 characters.";
        else if (line.Length > 0) { phrase = line; message = "Press Enter to speak."; }
    }
    static void ChangeVoice() {
        if (voices.Count == 0) {
#if UNIX
            voices.AddRange(Unix.Voices());
#else
            using (var synth = new SpeechSynthesizer())
                foreach (var v in synth.GetInstalledVoices())
                    if (v.Enabled) voices.Add(v.VoiceInfo.Name);
#endif
        }
        int next = voices.IndexOf(voice) + 1;
        voice = next < voices.Count ? voices[next] : null;
        message = "Press Enter to speak with this voice.";
    }
    static void Send(float[] audio, CancellationToken stop) {
        if (stop.IsCancellationRequested) return;
#if UNIX
        Unix.Play(audio, stop);
#else
        using (var pad = new PadAudio()) {
            pad.Connect();
            pad.Play(audio, stop);
        }
#endif
    }
    // Show the actual waveform envelope. The moving marker estimates playback time.
    static char[] Envelope(float[] audio, int width) {
        char[] line = new char[width];
        const string scale = " .:-=+*#%@";
        for (int i = 0; i < width; i++) {
            double sum = 0;
            int a = i * (audio.Length/4) / width, b = (i+1) * (audio.Length/4) / width;
            for (int n = a; n < b; n++) {
                double x = Math.Max(Math.Abs(audio[n*4+2]),Math.Abs(audio[n*4+3]));
                sum += x*x;
            }
            line[i] = scale[Math.Min(9, (int)(Math.Sqrt(sum/(b-a))*1200/level))];
        }
        return line;
    }
    static void Play(bool tones) {
        if (interactive) Print(tones ? "  Left  /  right  /  both" : "  Rendering speech...", ConsoleColor.Cyan);
        using (var source = new CancellationTokenSource()) {
            current = source;
            try {
                var audio = tones ? Sound.Notes(level) : Sound.Voice(phrase,voice,level,lower,boost);
                if (!interactive) { Send(audio, source.Token); return; }
                var wave = Envelope(audio, Math.Max(8, Math.Min(52,Console.WindowWidth-6)));
                var clock = Stopwatch.StartNew();
                var task = Task.Run(() => Send(audio, source.Token));
                try {
                    while (!task.IsCompleted) {
                        if (Console.KeyAvailable) {
                            var key = Console.ReadKey(true).Key;
                            if (key == ConsoleKey.Q) quit = true;
                            if (quit || key == ConsoleKey.Spacebar || key == ConsoleKey.Escape) source.Cancel();
                        }
                        int pos = (int)Math.Min(wave.Length-1,clock.ElapsedMilliseconds*192*wave.Length/audio.Length);
                        char old = wave[pos];
                        wave[pos] = '|';
                        Console.Write("\r  " + new string(wave));
                        wave[pos] = old;
                        Thread.Sleep(35);
                    }
                } finally {
                    if (!task.IsCompleted) source.Cancel();
                    task.GetAwaiter().GetResult();
                }
                message = source.IsCancellationRequested ? "Stopped." : "Done. Enter to repeat or E to change the phrase.";
            } finally { current = null; }
        }
    }
    static void Menu() {
        while (!quit) {
            Draw();
            var k = Console.ReadKey(true);
            try {
                if (k.KeyChar == '+') { level = Math.Min(100,level+5); continue; }
                if (k.KeyChar == '-') { level = Math.Max(5,level-5); continue; }
                switch (k.Key) {
                    case ConsoleKey.Enter: Play(false); break;
                    case ConsoleKey.T: Play(true); break;
                    case ConsoleKey.E: Edit(); break;
                    case ConsoleKey.V: ChangeVoice(); break;
                    case ConsoleKey.P: lower = !lower; break;
                    case ConsoleKey.B: boost = !boost; break;
                    case ConsoleKey.LeftArrow: case ConsoleKey.Subtract: case ConsoleKey.OemMinus:
                        level = Math.Max(5,level-5); break;
                    case ConsoleKey.RightArrow: case ConsoleKey.Add: case ConsoleKey.OemPlus:
                        level = Math.Min(100,level+5); break;
                    case ConsoleKey.Escape: case ConsoleKey.Q: quit = true; break;
                }
            } catch (Exception ex) { message = ex.Message; }
        }
        Console.ResetColor();
        Console.WriteLine();
    }

    [STAThread] static int Main(string[] args) {
        try {
            bool tones = false;
            var words = new List<string>();
            for (int i=0; i<args.Length; i++) {
                switch (args[i]) {
                    case "--licenses":
                        var assembly = typeof(Terminal).Assembly;
                        foreach (string name in assembly.GetManifestResourceNames()) {
                            using (var file = new System.IO.StreamReader(assembly.GetManifestResourceStream(name)))
                                Print(file.ReadToEnd());
                        }
                        return 0;
                    case "-h": case "--help":
                        Print("dualsense-voice [--level 5..100] [--low] [--no-boost] [--voice NAME] [--tones | TEXT]");
                        Print("Without TEXT or --tones, opens the interactive terminal. USB DualSense required.");
                        Print("Use --licenses for license notices.");
                        return 0;
                    case "--tones": tones = true; break;
                    case "--low": lower = true; break;
                    case "--no-boost": boost = false; break;
                    case "--voice":
                        if (++i >= args.Length) throw new ArgumentException("Supply a voice name.");
                        voice = Clean(args[i]); break;
                    case "--level":
                        if (++i >= args.Length || !int.TryParse(args[i],out level) || level < 5 || level > 100)
                            throw new ArgumentException("Use --level 5 through 100.");
                        break;
                    case "--": while (++i < args.Length) words.Add(args[i]); break;
                    default:
                        if (args[i].StartsWith("--")) throw new ArgumentException("Unknown option. See --help.");
                        words.Add(args[i]); break;
                }
            }
            if (words.Count > 0) {
                phrase = Clean(string.Join(" ", words)).Trim();
                if (tones || phrase.Length < 1 || phrase.Length > 100)
                    throw new ArgumentException("Supply either --tones or 1 to 100 characters of speech.");
            }
            interactive = !tones && words.Count == 0;
            Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs e) {
                var active = current;
                if (active == null) return;
                e.Cancel = true;
                quit = true;
                try { active.Cancel(); } catch (ObjectDisposedException) {}
            };
            if (!interactive) Play(tones);
            else if (Console.IsInputRedirected || Console.IsOutputRedirected)
                throw new Exception("Use an interactive terminal or supply a phrase.");
            else Menu();
            return 0;
        } catch (Exception ex) { Console.Error.WriteLine(Clean(ex.Message)); return 1; }
    }
}

