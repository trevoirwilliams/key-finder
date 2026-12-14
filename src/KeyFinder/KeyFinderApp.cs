using KeyFinder.Core;
using Microsoft.Maui.Controls.Shapes;

namespace KeyFinder;

public sealed class KeyFinderApp : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var page = new ListenPage();
        var window = new Window(page);
        window.Stopped += (_, _) => page.Stop();
        window.Destroying += (_, _) => page.Stop();
        return window;
    }
}

internal sealed class ListenPage : ContentPage
{
    private static readonly Color Ink = Color.FromArgb("#EDF3F1");
    private static readonly Color Muted = Color.FromArgb("#A9BAB5");
    private static readonly Color Mint = Color.FromArgb("#A6ECC7");
    private readonly Label status = Line("READY TO LISTEN", 13, Mint, true);
    private readonly Label tonic = Line("♪", 88, Ink, true);
    private readonly Label mode = Line("Find the home note", 21, Ink, true);
    private readonly Label detail = Line("Tap Listen when the singer or band starts.", 15, Muted);
    private readonly Button listen = new() { Text = "Listen", BackgroundColor = Mint,
        TextColor = Color.FromArgb("#102117"), FontAttributes = FontAttributes.Bold,
        FontSize = 20, CornerRadius = 15, HeightRequest = 60 };
    private readonly Button hold = new() { Text = "Lock key", IsEnabled = false,
        BackgroundColor = Color.FromArgb("#253431"), TextColor = Ink,
        CornerRadius = 15, HeightRequest = 52 };
    private CancellationTokenSource? session;
    private Reading? latest;
    private KeyGuess? locked;
    private int generation;

    public ListenPage()
    {
        BackgroundColor = Color.FromArgb("#101418");
        listen.Clicked += async (_, _) =>
        {
            if (session is not null) Stop();
            else await StartAsync();
        };
        hold.Clicked += (_, _) =>
        {
            if (locked is null) locked = latest?.Key;
            else locked = null;
            if (latest is { } reading) Show(reading);
        };
        var board = new VerticalStackLayout { Spacing = 9, Padding = new Thickness(18, 27) };
        foreach (var item in new[] { status, tonic, mode, detail }) board.Add(item);
        var card = new Border { BackgroundColor = Color.FromArgb("#192321"),
            Stroke = Color.FromArgb("#344740"), StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(24) },
            Content = board };
        var items = new VerticalStackLayout { Spacing = 16, Padding = new Thickness(22, 36, 22, 26) };
        items.Add(Line("KEY FINDER", 27, Ink, true));
        items.Add(Line("Find your way in, even when the singer starts first.", 15, Muted));
        items.Add(card);
        items.Add(listen);
        items.Add(hold);
        items.Add(Line("Uses your mic only while listening. Audio stays on your phone and isn't saved.", 13, Muted));
        Content = new ScrollView { Content = items };
    }

    private async Task StartAsync()
    {
        listen.IsEnabled = false;
        int request = ++generation;
        try
        {
            var permission = await Permissions.RequestAsync<Permissions.Microphone>();
            if (request != generation) return;
            if (permission != PermissionStatus.Granted)
            {
                status.Text = "MICROPHONE ACCESS NEEDED";
                detail.Text = "Allow microphone access in Android settings, then tap Listen.";
                return;
            }
            var source = new CancellationTokenSource();
            session = source;
            var token = source.Token;
            latest = null;
            locked = null;
            DeviceDisplay.Current.KeepScreenOn = true;
            listen.Text = "Stop";
            listen.IsEnabled = true;
            status.Text = "LISTENING";
            detail.Text = "Sing or play a phrase.";
            await Task.Run(() => MicCapture.Run(token, reading =>
                Dispatcher.Dispatch(() => { if (session == source) Show(reading); })));
        }
        catch (Exception ex)
        {
            if (request != generation) return;
            System.Diagnostics.Debug.WriteLine(ex);
            Stop();
            status.Text = "MICROPHONE UNAVAILABLE";
            detail.Text = "Check Android's mic access and close any app that's using it, then retry.";
        }
        finally
        {
            if (request == generation && session is { } finished)
            {
                session = null;
                finished.Dispose();
                DeviceDisplay.Current.KeepScreenOn = false;
            }
            listen.IsEnabled = true;
        }
    }

    internal void Stop()
    {
        generation++;
        var previous = session;
        session = null;
        if (previous is not null) listen.IsEnabled = false;
        previous?.Cancel();
        previous?.Dispose();
        latest = null;
        locked = null;
        DeviceDisplay.Current.KeepScreenOn = false;
        hold.Text = "Lock key";
        hold.IsEnabled = false;
        listen.Text = "Listen";
        status.Text = "READY TO LISTEN";
        tonic.Text = "♪";
        mode.Text = "Find the home note";
        detail.Text = "Tap Listen when the singer or band starts.";
    }

    protected override void OnDisappearing()
    {
        Stop();
        base.OnDisappearing();
    }

    private void Show(Reading reading)
    {
        latest = reading;
        var guess = locked ?? reading.Key;
        status.Text = locked is not null ? "KEY LOCKED"
            : guess is not null ? "LIKELY KEY" : "LISTENING";
        tonic.Text = guess is not null ? KeyTracker.NoteName(guess.Tonic)
            : reading.Note is { } n ? KeyTracker.NoteName(n) : "♪";
        mode.Text = guess is not null ? (guess.Minor ? "Minor" : "Major")
            : reading.Note is not null ? "Note, not key" : "Waiting for music";
        detail.Text = locked is not null ? "Unlock to follow a key change."
            : guess is not null ? "Confirm by ear, or tap Lock key to keep it on screen."
            : reading.HasSignal ? "Keep listening. One note doesn't tell us the key."
            : "Move the phone closer to the music.";
        hold.IsEnabled = guess is not null;
        hold.Text = locked is not null ? "Unlock" : "Lock key";
    }

    private static Label Line(string text, double size, Color color, bool bold = false) => new()
    {
        Text = text, FontSize = size, TextColor = color,
        HorizontalTextAlignment = TextAlignment.Center,
        FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None
    };
}
