using System;
using System.Reflection;
using System.Speech.Synthesis;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

class App {
    readonly Window window;
    readonly TextBox phrase;
    readonly TextBlock status;
    readonly Slider level;
    readonly ComboBox voices;
    readonly CheckBox lower, boost;
    readonly Button speak, test, stop;
    CancellationTokenSource current;

    [STAThread] static void Main() {
        var app = new Application();
        app.Run(new App().window);
    }

    public App() {
        using (var xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml"))
            window = (Window)XamlReader.Load(xaml);
        phrase = (TextBox)window.FindName("Phrase");
        status = (TextBlock)window.FindName("Status");
        voices = (ComboBox)window.FindName("Voices");
        lower = (CheckBox)window.FindName("Lower");
        boost = (CheckBox)window.FindName("Boost");
        speak = (Button)window.FindName("Speak");
        test = (Button)window.FindName("Test");
        stop = (Button)window.FindName("Stop");
        level = (Slider)window.FindName("Level");
        var label = (TextBlock)window.FindName("LevelText");
        label.Text = level.Value + "%";
        level.ValueChanged += delegate { label.Text = level.Value + "%"; };
        speak.Click += delegate { Play(false); };
        test.Click += delegate { Play(true); };
        stop.Click += delegate { Cancel(); };
        window.Closing += delegate { Cancel(); };
        window.Loaded += delegate {
            phrase.Focus();
            phrase.SelectAll();
            try {
                using (var synth = new SpeechSynthesizer())
                    foreach (var v in synth.GetInstalledVoices())
                        if (v.Enabled) voices.Items.Add(v.VoiceInfo.Name);
                voices.SelectedIndex = 0;
                SetBusy(false);
                using (var output = new PadAudio()) {
                    output.Connect();
                    PadHid.Find(output.Container);
                }
                status.Text = "USB audio + haptics connected. Test grips plays left, right, then both.";
            } catch (Exception e) { status.Text = e.Message; }
        };
    }

    void Cancel() { if (current != null) current.Cancel(); }
    void SetBusy(bool busy) {
        stop.IsEnabled = busy;
        speak.IsEnabled = !busy && voices.SelectedIndex >= 0;
        test.IsEnabled = phrase.IsEnabled = level.IsEnabled = lower.IsEnabled = boost.IsEnabled = voices.IsEnabled = !busy;
    }
    async void Play(bool notes) {
        if (current != null) return;
        string text = phrase.Text.Trim();
        string voice = voices.SelectedItem as string;
        int peak = (int)level.Value;
        bool low = lower.IsChecked == true;
        bool boosted = boost.IsChecked == true;
        if (!notes && text.Length == 0) { status.Text = "Enter a phrase first."; return; }
        current = new CancellationTokenSource();
        CancellationToken token = current.Token;
        SetBusy(true);
        status.Text = notes ? "Playing left, right, then both grips..." : "Speaking through both grips...";
        try {
            await Task.Run(delegate {
                float[] audio = notes ? Sound.Notes(peak) : Sound.Voice(text, voice, peak, low, boosted);
                if (token.IsCancellationRequested) return;
                using (var output = new PadAudio()) {
                    output.Connect();
                    output.Play(audio, token);
                }
            });
            status.Text = token.IsCancellationRequested ? "Stopped." : "Done. Try resting the controller on a wooden desk for more sound.";
        } catch (Exception e) { status.Text = e.Message; }
        finally {
            current.Dispose();
            current = null;
            SetBusy(false);
        }
    }
}

