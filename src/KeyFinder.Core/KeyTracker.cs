namespace KeyFinder.Core;

public sealed record KeyGuess(int Tonic, bool Minor, double Fit);
public sealed record Reading(bool HasSignal, int? Note, KeyGuess? Key, double Seconds);

/// <summary>Single capture-thread analyzer for signed 16-bit mono frames.</summary>
public sealed class KeyTracker(int sampleRate = 44100)
{
    public const int FrameSize = 8192;
    private const int HistorySize = 36;
    private const int MinimumFrames = 12;
    public static string NoteName(int pitchClass) =>
        new[] { "C", "C♯", "D", "E♭", "E", "F", "F♯", "G", "A♭", "A", "B♭", "B" }[pitchClass];
    private static readonly double[] Window = Enumerable.Range(0, FrameSize)
        .Select(i => .5 - .5 * Math.Cos(2 * Math.PI * i / (FrameSize - 1))).ToArray();
    private static readonly double[][] Profiles = MakeProfiles();

    private readonly double[] real = new double[FrameSize];
    private readonly double[] imag = new double[FrameSize];
    private readonly double[] historySum = new double[12];
    private readonly Queue<double[]> history = new();
    private KeyGuess? candidate;
    private int streak;
    private int quietFrames;

    public Reading Analyze(ReadOnlySpan<short> samples)
    {
        if (samples.Length != FrameSize) throw new ArgumentException("Wrong frame length.", nameof(samples));
        double energy = 0;
        for (int i = 0; i < FrameSize; i++)
        {
            var x = samples[i] / 32768d;
            energy += x * x;
            real[i] = x * Window[i];
            imag[i] = 0;
        }
        if (energy / FrameSize < .000009) return Quiet();
        Fft();
        int lo = (int)Math.Ceiling(65d * FrameSize / sampleRate);
        int hi = Math.Min(FrameSize / 2 - 2, (int)(1500d * FrameSize / sampleRate));
        double max = 0, totalPower = 0;
        for (int i = lo - 1; i <= hi + 1; i++)
        {
            var mag = Math.Sqrt(real[i] * real[i] + imag[i] * imag[i]);
            imag[i] = mag;
            if (i >= lo && i <= hi) { max = Math.Max(max, mag); totalPower += mag * mag; }
        }
        if (max == 0 || max * max < totalPower * .08) return Quiet();

        var peaks = new List<(double Hz, double Amplitude, int Pitch)>();
        for (int i = lo; i <= hi; i++)
        {
            var y = imag[i];
            if (y < max * .075 || y <= imag[i - 1] || y < imag[i + 1]) continue;
            double a = Math.Log(Math.Max(1e-12, imag[i - 1])), b = Math.Log(y),
                   c = Math.Log(Math.Max(1e-12, imag[i + 1]));
            double d = a - 2 * b + c;
            double hz = (i + (Math.Abs(d) < 1e-9 ? 0 : Math.Clamp(.5 * (a - c) / d, -.5, .5))) * sampleRate / FrameSize;
            double midi = 69 + 12 * Math.Log2(hz / 440);
            int nearest = (int)Math.Round(midi);
            if (Math.Abs(midi - nearest) <= .43) peaks.Add((hz, y, (nearest % 12 + 12) % 12));
        }
        if (peaks.Count == 0) return Quiet();
        quietFrames = 0;
        var frame = new double[12];
        double bestWeight = 0;
        int? bestNote = null;
        foreach (var peak in peaks)
        {
            double w = peak.Amplitude / max;
            // Downweight upper harmonics, but leave evidence from coincident chord tones.
            foreach (var lower in peaks)
            {
                if (lower.Hz * 1.9 > peak.Hz) break;
                double ratio = peak.Hz / lower.Hz;
                if (ratio <= 6.05 && Math.Abs(ratio - Math.Round(ratio)) < .045 &&
                    lower.Amplitude >= peak.Amplitude * .55)
                { w *= .22; break; }
            }
            frame[peak.Pitch] += w;
            if (w > bestWeight) { bestWeight = w; bestNote = peak.Pitch; }
        }
        double sum = frame.Sum();
        for (int i = 0; i < 12; i++) { frame[i] /= sum; historySum[i] += frame[i]; }
        history.Enqueue(frame);
        if (history.Count > HistorySize)
        {
            var old = history.Dequeue();
            for (int i = 0; i < 12; i++) historySum[i] -= old[i];
        }
        double seconds = history.Count * (double)FrameSize / sampleRate;
        KeyGuess? stable = null;
        if (history.Count >= MinimumFrames && historySum.Count(v => v >= history.Count * .075) >= 4)
        {
            double mean = history.Count / 12d;
            double norm = Math.Sqrt(historySum.Sum(v => (v - mean) * (v - mean)));
            if (norm > 1e-8)
            {
                var ranked = Profiles.Select((p, k) =>
                    (Id: k, Fit: p.Select((v, i) => v * (historySum[i] - mean)).Sum() / norm))
                    .OrderByDescending(s => s.Fit).Take(2).ToArray();
                var top = ranked[0];
                if (top.Fit >= .60 && top.Fit - ranked[1].Fit >= .075)
                {
                    int root = top.Id % 12;
                    bool minor = top.Id >= 12;
                    streak = candidate is { } prev && prev.Tonic == root && prev.Minor == minor ? streak + 1 : 1;
                    candidate = new(root, minor, top.Fit);
                    if (streak >= 3) stable = candidate;
                }
                else { candidate = null; streak = 0; }
            }
        }
        return new(true, bestNote, stable, seconds);
    }

    private Reading Quiet()
    {
        if (++quietFrames >= 9) { history.Clear(); Array.Clear(historySum); candidate = null; streak = 0; }
        return new(false, null, null, history.Count * (double)FrameSize / sampleRate);
    }

    private static double[][] MakeProfiles()
    {
        double[] major = [6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88];
        double[] minor = [6.33, 2.68, 3.52, 5.38, 2.60, 3.53, 2.54, 4.75, 3.98, 2.69, 3.34, 3.17];
        return Enumerable.Range(0, 24).Select(k =>
        {
            var p = k < 12 ? major : minor;
            double mean = p.Average(), norm = Math.Sqrt(p.Sum(v => (v - mean) * (v - mean)));
            return Enumerable.Range(0, 12).Select(i => (p[(i - k % 12 + 12) % 12] - mean) / norm).ToArray();
        }).ToArray();
    }

    private void Fft()
    {
        for (int i = 1, j = 0; i < FrameSize; i++)
        {
            int bit = FrameSize >> 1;
            while ((j & bit) != 0) { j ^= bit; bit >>= 1; }
            j ^= bit;
            if (i < j) (real[i], real[j]) = (real[j], real[i]);
        }
        for (int len = 2; len <= FrameSize; len <<= 1)
        {
            double angle = -2 * Math.PI / len;
            double stepR = Math.Cos(angle), stepI = Math.Sin(angle);
            for (int offset = 0; offset < FrameSize; offset += len)
            {
                double wr = 1, wi = 0;
                for (int j = 0; j < len / 2; j++)
                {
                    int a = offset + j, b = a + len / 2;
                    double tr = wr * real[b] - wi * imag[b], ti = wr * imag[b] + wi * real[b];
                    real[b] = real[a] - tr; imag[b] = imag[a] - ti;
                    real[a] += tr; imag[a] += ti;
                    (wr, wi) = (wr * stepR - wi * stepI, wr * stepI + wi * stepR);
                }
            }
        }
    }
}
