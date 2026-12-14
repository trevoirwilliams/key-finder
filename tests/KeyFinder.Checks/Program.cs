using KeyFinder.Core;

static void Require(bool ok, string what)
{
    if (!ok) throw new Exception("FAIL: " + what);
    Console.WriteLine("PASS: " + what);
}
static short[] Frame(params int[] notes)
{
    return Enumerable.Range(0, KeyTracker.FrameSize).Select(i =>
        (short)(notes.Sum(n => Math.Sin(2 * Math.PI * 440 * Math.Pow(2, (n - 69) / 12d) * i / 44100)) *
                10000 / notes.Length)).ToArray();
}
var tracker = new KeyTracker();
Require(!tracker.Analyze(new short[KeyTracker.FrameSize]).HasSignal, "silence");
var g = Frame(67);
var result = tracker.Analyze(g);
Require(result.Note == 7 && result.Key is null, "G detected without guessing a key");
for (var i = 0; i < 27; i++) result = tracker.Analyze(g);
Require(result.Key is null, "sustained isolated note stays unresolved");
var random = new Random(42);
var noise = Enumerable.Range(0, KeyTracker.FrameSize).Select(_ => (short)random.Next(-7000, 7001)).ToArray();
Require(!tracker.Analyze(noise).HasSignal, "broadband noise rejected");
foreach (var (shift, minor) in new[] { (0, false), (3, false), (9, true) })
{
    tracker = new();
    var sequence = minor
        ? new[] { 60, 67, 63, 60, 65, 68, 65, 67, 62, 59, 60, 63, 67, 60 }
        : new[] { 60, 64, 67, 60, 64, 65, 67, 65, 62, 67, 64, 60, 67, 60 };
    foreach (int n in sequence)
        for (var i = 0; i < 2; i++) result = tracker.Analyze(Frame(n + shift));
    Require(result.Key is { } key && key.Tonic == shift && key.Minor == minor,
        $"synthetic {KeyTracker.NoteName(shift)} {(minor ? "minor" : "major")} phrase");
    for (var i = 0; i < 10; i++) result = tracker.Analyze(new short[KeyTracker.FrameSize]);
    Require(!result.HasSignal && result.Key is null && result.Seconds == 0, "clears stale key after silence");
}
