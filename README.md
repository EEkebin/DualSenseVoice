# DualSense Voice

```
    _   __ ____      _____  ____   ______ ___     __ __  ______ ____
   / | / // __ \    / ___/ / __ \ / ____//   |   / //_/ / ____// __ \
  /  |/ // / / /    \__ \ / /_/ // __/  / /| |  / ,<   / __/  / /_/ /
 / /|  // /_/ /    ___/ // ____// /___ / ___ | / /| | / /___ / _, _/
/_/ |_/ \____/    /____//_/    /_____//_/  |_|/_/ |_|/_____//_/ |_|

haptic voice synthesis  ────────────────────────────  DualSense Voice
```

**Hear your controller sing, play its touchpad, then type something for it to say.** The two actuators in the grips make the sound. Both speaker channels get silence.

A terminal adaptation of [Cody Collier's NoSpeaker](https://github.com/os6/nospeaker) for the USB DualSense. The Windows, macOS and Linux editions share the same show and synthesizer.

## Run it

Use a **standard DualSense** (Sony USB ID `054c:0ce6`) and a USB data cable. Connect one controller. Bluetooth and DualSense Edge are outside this release. Use a terminal at least 80 columns by 24 rows. **Playback starts automatically at 100% grip strength with speech boost on.** Keep the controller audio device enabled. The Windows executable is unsigned.

These commands download and run code. Review the [PowerShell launcher](play.ps1) or [shell launcher](play.sh) first, or [download a binary directly](https://github.com/EEkebin/DualSenseVoice/releases/tag/v0.3.0). The launchers cache the correct release and check its SHA-256 digest before running it. They never install drivers, change the default audio output or request administrator privileges.

### Windows 10 or 11 · x64

Open PowerShell in Windows Terminal. Windows PowerShell 5.1 and PowerShell 7 can both launch the .NET Framework 4.8 app.

```powershell
irm https://raw.githubusercontent.com/EEkebin/DualSenseVoice/v0.3.0/play.ps1 | iex
```

### macOS · Apple Silicon or Intel

Run in Terminal. Uses the built-in `say` command, Core Audio and IOKit. If prompted, allow the USB accessory to connect. The binary is not Apple-notarized.

```sh
curl -fsSL https://raw.githubusercontent.com/EEkebin/DualSenseVoice/v0.3.0/play.sh | sh
```

### Linux · x86-64 or ARM64 with glibc

Requires `curl`, `aplay` (alsa-utils) and `espeak-ng` or `espeak`. On Debian or Ubuntu, install any missing packages with `sudo apt install curl alsa-utils espeak-ng`. Run the launcher as your normal user.

```sh
curl -fsSL https://raw.githubusercontent.com/EEkebin/DualSenseVoice/v0.3.0/play.sh | sh
```

The same script detects Linux and macOS. Both builds include the .NET runtime. They use the host's audio stack and standard system libraries.

**Release status** · Experimental. The Windows prototype produced physical vibration on a USB DualSense. The v0.3.0 terminal builds were compiled without runtime or controller testing. The macOS and Linux backends especially need feedback. Please [open an issue](https://github.com/EEkebin/DualSenseVoice/issues) with OS, CPU, controller model and any error text.

## The show

| Part | What happens |
| --- | --- |
| 01–03 | A heartbeat moves across the grips, then the controller introduces itself. |
| 04 | A rising tone sweeps from 100 Hz to 4 kHz. Listen for changes in resonance. |
| 05 | Follow the notes on a scrolling piano roll. The melody is transposed down an octave for the grips. |
| 06 | A 92 BPM drum sequencer brings in kick, snare, hats, bass and a spoken line. |
| 07–08 | Slide on the DualSense touchpad to play notes. Move up for more vibrato. |
| 09 | Type a phrase, press Enter and watch the speech meters as the grips speak. |
| 10 | A closing arpeggio and credits. |

**Space** skips the current part. **S** jumps to speech during parts 1–7. **Q** goes to the end outside the text editor.

**Touch to play** waits up to eight seconds for the first note and gives you twelve seconds to play. You can also use the keys `A S D F G H J K L ;` from low to high. The keyboard works even when the OS blocks touch input. Bluetooth and DualSense Edge are unsupported.

**Say anything** accepts up to five lines of 100 characters or 12 seconds each. Tab fills in the current suggestion. Esc, an empty Enter, or 25 seconds of inactivity ends the session. The grip actuators can still sound quiet and buzzy at full digital strength. A hard wooden surface can help it carry.

## Tuned voice

Speech defaults to a two-grip vocoder based on listening observations from one USB controller. The left grip carries the lower vowel resonance at 330–430 Hz and the right carries the upper one at 430–570 Hz. Both share a 450 Hz carrier. Its amplitude follows the speech envelope and a compressed version of the source pitch. The two channels stay separate in the beat as well.

Try the same phrase with the default voice, `--classic` or `--pcm`. These modes change speech only. Music, calibration tones and the touch instrument keep their own frequencies. The tuned range is a starting point, not a hardware specification. Clarity and loudness can vary with grip, controller and surface.

## Resonance calibrator

Use `--calibrate` in an interactive 80 by 24 terminal. In a Windows source checkout, you can also open `calibrate.cmd` after building.

Windows PowerShell

```powershell
& ([scriptblock]::Create((irm https://raw.githubusercontent.com/EEkebin/DualSenseVoice/v0.3.0/play.ps1))) --calibrate
```

macOS or Linux

```sh
curl -fsSL https://raw.githubusercontent.com/EEkebin/DualSenseVoice/v0.3.0/play.sh | sh -s -- --calibrate
```

Start with the controller on a stable surface. The tuner opens silently at 400 Hz. Press **1** then **S** to scan 350–450 Hz in 10 Hz steps. Press **2** then **S** for 3500–4500 Hz in 100 Hz steps. Mark a loud tone with **M**. Press **Space** during a scan to stop on the displayed frequency, then reduce the step with **Down** and scan again. The default digital level is 100%. Use **−** to reduce it before listening if needed.

| Keys | Function |
| --- | --- |
| Enter / Space | One 700 ms pulse / repeat for up to 10 pulses or stop |
| Left / Right, Up / Down | Tune frequency, change step size |
| F | Type a frequency from 80 to 6000 Hz |
| G, − / + | Cycle both, left and right grips, adjust level |
| A, then B | Pin A, tune another frequency and press B for three matched pairs |
| M / Tab | Toggle a mark / recall a marked frequency, grip and level |
| W / Q | Save marks in a new CSV in your home folder / exit and print marks |

These are listening notes. Each mark records the requested tone, grip and level. There is no microphone measurement or automatic EQ. Compare adjacent tones at the same level, then repeat while holding the controller to hear what the surface contributes.

## Shortcuts and options

From a local copy of the launcher, pass options after `sh play.sh` or `.\play.ps1`. The same arguments work with the release executable. Give a downloaded Unix executable permission to run using `chmod +x` first.

```sh
sh play.sh --dark
sh play.sh --play
sh play.sh --say --level 75
sh play.sh "Hello from the grips"
sh play.sh --classic "Hello from the grips"
sh play.sh --pcm "Hello from the grips"
```

| Option | Action |
| --- | --- |
| `--dark` | White on black. Default is black on warm white. |
| `--plain` | Print the parts without the full-screen visuals or typing prompt. |
| `--play` / `--say` | Start directly at the instrument or text editor. |
| `--sweep` / `--tones` | Play the sweep or three grip tones alone. |
| `--calibrate` | Open the resonance calibrator. Starts silent. |
| `--level 5..100` | Set peak digital strength. Default 100%. Lower it if you hear distortion. |
| `--voices` / `--voice NAME` | List voices or presets, or select one. |
| `--low` / `--no-boost` | Lower pitch or disable the default boost for quieter syllables. |
| `--classic` | Use the original NoSpeaker-style two-tone voice. |
| `--pcm` | Use the earlier filtered speech waveform. |

## No vibration?

- Use a data cable. Close games and controller utilities that can switch the pad back into conventional rumble mode.
- **Windows** · Enable and unmute Speakers (DualSense Wireless Controller). The WASAPI mix format must be quadraphonic at 48 kHz.
- **macOS** · Check Audio MIDI Setup for a four-channel 48 kHz USB DualSense output. The app requires one interleaved four-channel float stream.
- **Linux** · Check `aplay -l` for the USB controller. The app uses direct ALSA hardware playback. If the card is busy, close clients using it or turn off the controller's audio profile in PipeWire or PulseAudio to release the ALSA device. Your user needs write access to the matching `/dev/hidraw*` device. Check your distribution's game controller udev rules, such as `steam-devices` on Debian. Avoid running the app as root.
- If the grips move but the sound is faint, try a rigid tabletop, a different voice, or the lower pitch option. The actuators have limited acoustic output.

## How it works

Speech is synthesized locally. Windows uses installed desktop voices in memory. macOS and Linux use a private temporary directory for the phrase and WAV, removed after synthesis. Every 10 ms the app analyzes a 25 ms speech window. It estimates pitch by autocorrelation and finds two vocal resonances in the linear prediction spectrum.

The tuned mode maps those resonances logarithmically into the grip bands and keeps oscillator phase continuous. A 5 ms envelope of high-frequency speech drives bursts of narrow-band noise for consonants. A shared gain preserves the balance between grips. The classic mode restarts its two tones on each pitch period and uses high-frequency bursts for unvoiced consonants.

Before playback the app sends USB HID output report `0x02` to select audio haptics. During the instrument scene it reads the first contact position from USB input reports. It does not record contacts or use a microphone.

| USB channel | Samples sent |
| --- | --- |
| 1 and 2 | Zero |
| 3 | Left grip |
| 4 | Right grip |

No fallback to the system speakers. System audio effects can still change routing downstream. See the [SDL DualSense driver](https://github.com/libsdl-org/SDL/blob/main/src/joystick/hidapi/SDL_hidapi_ps5.c) for the mode flags and [DualSense haptics](https://github.com/sendement/dualsense-haptics) for background on USB channel mapping.

## Build from source

From the repository root in Windows PowerShell 5.1 with .NET Framework 4.8, run `.\build.ps1`. The terminal executable is written to `dist\dualsense-voice-win-x64.exe`. Optional `-Check` runs the basic waveform checks. Adding `--usb` to `-Check` also sends 100 ms of silence.

With a .NET 10 or newer SDK, publish a self-contained Unix binary. Replace `linux-x64` with `linux-arm64`, `osx-arm64` or `osx-x64` as needed.

```sh
dotnet publish terminal/Unix.csproj -c Release -r linux-x64 -o dist/linux-x64
```

The launchers use pinned release assets. Run the local build directly when developing.

## Credits and license

DualSense Voice is [MIT licensed](LICENSE) © 2026 EEkebin.

The show, terminal artwork, melody, rhythm patterns and speech algorithms are adapted from [NoSpeaker](https://github.com/os6/nospeaker/blob/390da3e7cc395727fb02870267dc661ba08bd0f3/nospeaker.swift) © 2026 Cody Collier, [MIT](notices/NoSpeaker-LICENSE.txt). This is an independent port.

Self-contained releases include the [.NET license](notices/dotnet-LICENSE.txt) and [third-party notices](notices/dotnet-NOTICES.txt). Use `--licenses` to read embedded notices.
