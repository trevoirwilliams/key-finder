using Android.App;
using Android.Runtime;
using Microsoft.Extensions.Logging;

namespace KeyFinder;

[Application]
public class MainApplication(IntPtr handle, JniHandleOwnership ownership) : MauiApplication(handle, ownership)
{
    protected override MauiApp CreateMauiApp() => MauiApp.CreateBuilder()
        .UseMauiApp<KeyFinderApp>().Build();
}
