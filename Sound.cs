using System;
using System.IO;
#if !UNIX
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
#endif

static class Sound
{
    const int Rate = 48000;
    const int Lead = Rate / 6;
    static float Peak(int level) { return Math.Min(100, Math.Max(0, level)) / 100f; }

    public static float[] Notes(int level) {
        // Three separated notes, first left, then right, then both.
        double[] hz = { 165, 220, 330 };
        int step = Rate / 2;
        int length = Rate / 3;
        float[] frames = new float[4 * (Lead + 3 * step)];
        for (int note = 0; note < 3; ++note) {
            for (int i = 0; i < length; ++i) {
                double ramp = Math.Min(1, Math.Min(i, length-1-i) / 720.0);
                float sample = (float)(Peak(level) * ramp * Math.Sin(2*Math.PI*hz[note]*i/Rate));
                int pos = (Lead + note * step + i) * 4;
                if (note != 1) frames[pos + 2] = sample;
                if (note != 0) frames[pos + 3] = sample;
            }
        }
        return frames;
    }

    public static float[] Voice(string text, string name, int level, bool lower, bool boost = true) {
        byte[] pcm;
        int rate = 24000;
#if UNIX
        pcm = Unix.Synthesize(text, name, lower, out rate);
#else
        using (var stream = new MemoryStream())
        using (var synth = new SpeechSynthesizer()) {
            if (!string.IsNullOrEmpty(name)) synth.SelectVoice(name);
            synth.SetOutputToAudioStream(stream, new SpeechAudioFormatInfo(
                24000, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
            synth.Rate = lower ? 1 : -1;
            synth.Speak(text);
            pcm = stream.ToArray();
        }
#endif
        double step = (lower ? 0.76 : 1.0) * rate / Rate;
        int count = (int)((pcm.Length/2 - 1) / step);
        if (count < 1) throw new InvalidOperationException("Try a phrase with spoken words.");
        if (count > 12 * Rate) throw new InvalidOperationException("Try a shorter phrase (up to 12 seconds).");

        // Resample and suppress DC, then emphasize consonants and soften high frequencies.
        float[] samples = new float[count];
        double dc = 0, bass = 0, smooth = 0, max = 0;
        for (int i = 0; i < count; ++i) {
            double t = i * step;
            int j = (int)t;
            double a = BitConverter.ToInt16(pcm, 2*j);
            double b = BitConverter.ToInt16(pcm, 2*j+2);
            double raw = a + (b-a) * (t-j);
            dc += 0.012 * (raw - dc);
            double ac = raw - dc;
            bass += 0.075 * (ac - bass);
            smooth += 0.35 * (ac + 1.5*(ac - bass) - smooth);
            samples[i] = (float)smooth;
            max = Math.Max(max, Math.Abs(smooth));
        }
        if (max < 1) throw new InvalidOperationException("No speech generated. Try another phrase.");
        float[] frames = new float[4 * (Lead + count + Rate/12)];
        // A centered 40 ms RMS window looks ahead to the next syllable. Limit
        // extra gain to 8x so pauses and faint synthesis noise stay quiet.
        const int half = Rate / 50;
        double energy = 0;
        float peak = Peak(level);
        if (boost) {
            for (int j = 0; j < Math.Min(half, count); j++)
                energy += (double)samples[j] * samples[j];
        }
        for (int i = 0; i < count; ++i) {
            double gain = 3.0 / max;
            if (boost) {
                if (i + half < count)
                    energy += (double)samples[i+half] * samples[i+half];
                if (i >= half)
                    energy -= (double)samples[i-half] * samples[i-half];
                double rms = Math.Sqrt(Math.Max(0, energy) / (2 * half));
                const double targetRms = 0.85;
                gain = Math.Max(gain, targetRms / Math.Max(rms, targetRms * max / 24.0));
            }
            double ramp = Math.Min(1, Math.Min(i, count-1-i) / 480.0);
            float s = (float)(peak * ramp * Math.Tanh(gain * samples[i]));
            int pos = (Lead + i) * 4;
            frames[pos + 2] = frames[pos + 3] = s;
        }
        return frames;
    }
}
