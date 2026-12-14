# Key Finder

An Android-first .NET MAUI prototype for traveling and gigging musicians. Open the app when the singer starts. It first shows the strongest detected note, then a likely home note and major/minor only after enough consistent musical evidence. Lock the result to keep it on-screen. This is separate from Keys Scape.

## Try it

Use .NET 10 with the MAUI Android workload, JDK 21, Android SDK 36, and an Android 7.0+ ARM64 phone with USB debugging. See the [MAUI Android device guide](https://learn.microsoft.com/dotnet/maui/android/device/setup).

    dotnet workload install maui-android
    dotnet run --project tests/KeyFinder.Checks
    dotnet build src/KeyFinder -c Debug -r android-arm64 -t:Run

The GitHub Actions workflow is configured to build an ARM64 debug APK for sideloading, not Play Store distribution. Download the ZIP from a successful run, extract the signed APK, and install it on a test phone, for example with `adb install -r <apk>`.

1. Tap **Listen** and grant microphone permission.
2. Start with one held note: the display should show a note, not assign a key.
3. Try a recognizable phrase, then repeat with voice and keys/bass. Note estimated key and time from first sound; use a keyboard or bandleader as the reference. Compare unaccompanied intros, full mix, and noisy rooms. Listen in airplane mode as a privacy check.
4. Lock a likely key, then change key. The display should stay locked until unlocked. Tap **Stop** or background the app; verify the Android mic indicator clears.

The app runs the analysis in memory, on the device. No accounts, uploads, model calls, or saved audio. The debug Android tooling may add network-related permissions for debugging; the app code makes no network calls.

## What this prototype does and doesn't do

A short-time FFT extracts note-class evidence from the mic. It downweights likely overtones and compares a rolling note profile to rotated major/minor profiles. A minimum evidence window, pitch diversity, score margin, and stability gate all have to agree before displaying a key. This is a heuristic, not a probability or a promise of accuracy. It does not identify songs, separate the singer from the band, or track individual chords. Quiet intros, sustained notes, modulations, and some relative major/minor melodies are inherently ambiguous. See [Essentia's key extraction documentation](https://essentia.upf.edu/reference/std_KeyExtractor.html) for background on the general approach; this prototype does not depend on Essentia.

