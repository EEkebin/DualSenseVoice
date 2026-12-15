# DualSense Voice

Make a PlayStation 5 controller talk through the **two haptic actuators in its grips**. Type a phrase, choose a voice and press Enter. The built-in speaker channels get silence.

Inspired by [NoSpeaker](https://github.com/os6/nospeaker). This experiment uses the DualSense as a four-channel USB audio device. Expect a quiet, buzzy voice. A hollow wooden desk can help the sound carry.

```text
  D U A L S E N S E    /    V O I C E
  USB     48 kHz     GRIPS 3 + 4     FRONTS SILENT

  Hello. Can you hear me?

  Peak    [==========----------]  50%
  Voice    System default
  Pitch    Normal     Boost  On

  ENTER  Speak     E  Edit      T  Grip tones
  - / +  Level     V  Voice     P  Pitch
      B  Boost     Q  Quit      SPACE  Stop

  Connect one DualSense by USB. Press Enter to speak.
```

## Run it

Use a **standard DualSense** (Sony USB ID `054c:0ce6`) and a USB data cable. Connect one controller. Bluetooth and DualSense Edge are outside this release. The menu waits for a key before sending any audio.

These commands download and run code. Review the [PowerShell launcher](play.ps1) or [shell launcher](play.sh) first, or [download a binary directly](https://github.com/EEkebin/DualSenseVoice/releases/tag/v0.1.0). The launchers cache the correct release and check its SHA-256 digest before running it. They never install drivers, change the default audio output or request administrator privileges.

### Windows 10 or 11 · x64

Open PowerShell in Windows Terminal. Windows PowerShell 5.1 and PowerShell 7 can both launch the .NET Framework 4.8 app.

```powershell
irm https://raw.githubusercontent.com/EEkebin/DualSenseVoice/v0.1.0/play.ps1 | iex
```

Prefer buttons? Download [DualSenseVoice.exe](https://github.com/EEkebin/DualSenseVoice/releases/download/v0.1.0/DualSenseVoice.exe) for the Windows desktop interface. Both versions use installed Windows desktop speech voices. The binaries are unsigned.

### macOS · Apple Silicon or Intel

Run in Terminal. Uses the built-in `say` command, Core Audio and IOKit. If prompted, allow the USB accessory to connect. The binary is not Apple-notarized.

```sh
curl -fsSL https://raw.githubusercontent.com/EEkebin/DualSenseVoice/v0.1.0/play.sh | sh
```

### Linux · x86-64 or ARM64 with glibc

Requires `curl`, `aplay` (alsa-utils) and `espeak-ng` or `espeak`. On Debian or Ubuntu, install any missing packages with `sudo apt install curl alsa-utils espeak-ng`. Run the launcher as your normal user.

```sh
curl -fsSL https://raw.githubusercontent.com/EEkebin/DualSenseVoice/v0.1.0/play.sh | sh
```

The same script detects Linux and macOS. Both builds include the .NET runtime. They use the host's audio stack and standard system libraries.

**Release status** · Experimental. The Windows prototype produced physical vibration on a USB DualSense. The v0.1.0 terminal builds were compiled without runtime or controller testing. The macOS and Linux backends especially need feedback. Please [open an issue](https://github.com/EEkebin/DualSenseVoice/issues) with OS, CPU, controller model and any error text.

## Using the terminal

Press **T** for three notes, left grip, right grip, then both. Press **E** to edit the phrase and **Enter** to save it. Press **Enter** again to speak. During playback the meter shows the generated signal with an estimated playhead. **Space** stops playback. **Q** exits.

**V** cycles the available voices or Linux presets. **P** lowers pitch. **B** toggles compression for quieter syllables. **+** and **−** adjust the peak digital signal from 5% to 100%. Begin at the default 50%. A higher setting can add distortion. Each phrase is limited to 100 characters and 12 seconds.

### One phrase from the command line

When using a downloaded binary, use its full path or rename it to `dualsense-voice` and put it on your PATH. On Linux and macOS, make it executable with `chmod +x` first.

```sh
dualsense-voice "Hello from the left and right grips"
dualsense-voice --low --level 65 "Can you hear me?"
dualsense-voice --tones
dualsense-voice --help
```

Use `--voice NAME` for an installed voice or eSpeak voice code and `--no-boost` to skip compression. Local copies of the launchers also forward arguments, for example `sh play.sh --level 60 "Hello"` or `.\play.ps1 --tones`.

## No vibration?

- Use a data cable. Close games and controller utilities that can switch the pad back into conventional rumble mode.
- **Windows** · Enable and unmute Speakers (DualSense Wireless Controller). The WASAPI mix format must be quadraphonic at 48 kHz.
- **macOS** · Check Audio MIDI Setup for a four-channel 48 kHz USB DualSense output. The app requires one interleaved four-channel float stream.
- **Linux** · Check `aplay -l` for the USB controller. The app uses direct ALSA hardware playback. If the card is busy, close clients using it or turn off the controller's audio profile in PipeWire or PulseAudio to release the ALSA device. Your user needs write access to the matching `/dev/hidraw*` device. Check your distribution's game controller udev rules, such as `steam-devices` on Debian. Avoid running the app as root.
- If the grips move but the sound is faint, try a rigid tabletop, a different voice, or the lower pitch option. The actuators have limited acoustic output.

## How it works

Speech synthesis stays local. Windows renders PCM in memory. macOS and Linux use a private temporary directory for the phrase and WAV, removed after synthesis. The app resamples the voice, filters it, adjusts gain over a 40 ms window and soft-limits the result. Before playback it sends USB HID output report `0x02` with rumble emulation cleared to select audio haptics.

| USB channel | Samples sent |
| --- | --- |
| 1 and 2 | Zero |
| 3 | Left grip |
| 4 | Right grip |

No microphone or loopback capture. No fallback to the system speakers. System audio effects can still change routing downstream. See the [SDL DualSense driver](https://github.com/libsdl-org/SDL/blob/main/src/joystick/hidapi/SDL_hidapi_ps5.c) for the mode flags and [DualSense haptics](https://github.com/sendement/dualsense-haptics) for background on USB channel mapping.

## Build from source

From the repository root on Windows with Windows PowerShell 5.1 and .NET Framework 4.8:

```powershell
.\terminal\build-windows.ps1
.\build.ps1 -BuildOnly
```

The first command builds `dist\dualsense-voice-win-x64.exe`. The second builds `DualSenseVoice.exe`, the optional GUI. Omitting `-BuildOnly` also runs the existing Windows signal checks. The optional `--usb` check opens the device and sends silence.

On a machine with a .NET 10 or newer SDK, publish a self-contained Unix binary. Replace `linux-x64` with `linux-arm64`, `osx-arm64` or `osx-x64` as needed.

```sh
dotnet publish terminal/Unix.csproj -c Release -r linux-x64 -o dist/linux-x64
```

The launchers always use pinned release assets. Run the local build directly when developing.

## License

[MIT](LICENSE) © 2026 EEkebin. Self-contained releases include the [.NET license](notices/dotnet-LICENSE.txt) and [third-party notices](notices/dotnet-NOTICES.txt). Run the terminal binary with `--licenses` to read the embedded notices.
