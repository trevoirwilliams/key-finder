using Android.Media;
using KeyFinder.Core;

namespace KeyFinder;

internal static class MicCapture
{
    public static void Run(CancellationToken token, Action<Reading> report)
    {
        const int sampleRate = 44100;
        const ChannelIn channel = ChannelIn.Mono;
        const Encoding encoding = Encoding.Pcm16bit;
        int minSize = AudioRecord.GetMinBufferSize(sampleRate, channel, encoding);
        if (minSize <= 0) throw new InvalidOperationException("Microphone format not supported.");
        if (token.IsCancellationRequested) return;
        using var record = new AudioRecord(AudioSource.Mic, sampleRate, channel, encoding,
            Math.Max(minSize, KeyTracker.FrameSize * sizeof(short) * 2));
        if (record.State != State.Initialized)
            throw new InvalidOperationException("Could not open the microphone.");
        var samples = new short[KeyTracker.FrameSize];
        var tracker = new KeyTracker(sampleRate);
        try
        {
            record.StartRecording();
            if (record.RecordingState != RecordState.Recording)
                throw new InvalidOperationException("Could not start the microphone.");
            int used = 0;
            while (!token.IsCancellationRequested)
            {
                int n = record.Read(samples, used, samples.Length - used);
                if (token.IsCancellationRequested) break;
                if (n <= 0) throw new InvalidOperationException("Microphone capture was interrupted.");
                used += n;
                if (used != samples.Length) continue;
                report(tracker.Analyze(samples));
                used = 0;
            }
        }
        finally
        {
            Array.Clear(samples);
            if (record.RecordingState == RecordState.Recording) record.Stop();
        }
    }
}
