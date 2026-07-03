using Avalonia;

namespace MirrorsEdgeTweaks.Avalonia
{
    // Application entry point. This file did not exist yet in the WPF->Avalonia port - WPF projects
    // get a generated Main() from the SDK, but Avalonia desktop apps need an explicit one that builds
    // and starts the classic desktop application lifetime.
    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args) =>
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .WithInterFont()
                .LogToTrace();
    }
}
