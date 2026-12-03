using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;
using Xplore.Core.Localization;
using Xplore.Core.Logging;
using Xplore.Core.Settings;

namespace Xplore.App;

public partial class App : Application
{
    private ServiceProvider? _services;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        WatchForFailures();
        _services = await CompositionRoot.BuildAsync();
        ConfigureLog(_services.GetRequiredService<ISettings>());
        Log.Info($"Started: pid {Environment.ProcessId}, {Environment.OSVersion}, {Environment.ProcessPath}");
        var language = XmlLanguage.GetLanguage((Loc.Culture ?? CultureInfo.CurrentUICulture).IetfLanguageTag);
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(language));
        MainWindow = _services.GetRequiredService<MainWindow>();
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Info($"Exit requested, code {e.ApplicationExitCode}; disposing services");
        WatchShutdown();
        _services?.Dispose();
        Log.Info("Services disposed");
        base.OnExit(e);
    }

    private static void ConfigureLog(ISettings settings)
    {
        void Apply(AppSettings s) => Log.Configure(s.LogLevel, s.LogRetentionDays);
        Apply(settings.Current);
        settings.Changed += Apply;
    }

    private void WatchForFailures()
    {
        DispatcherUnhandledException += (_, e) => Log.Error("Unhandled exception on the UI thread", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Error($"Unhandled exception, terminating: {e.IsTerminating}", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => Log.Warning("Unobserved task exception", e.Exception);
    }

    // A process that outlives its own exit is held by a foreground thread or a stuck dispose; the report repeats while it lasts.
    private static void WatchShutdown() =>
        new Thread(() =>
        {
            foreach (var seconds in new[] { 5, 25, 60 })
            {
                Thread.Sleep(TimeSpan.FromSeconds(seconds));
                using var self = Process.GetCurrentProcess();
                Log.Warning($"Still running after exit: {self.Threads.Count} threads, {Environment.WorkingSet / 1024 / 1024} MB");
            }
        })
        {
            IsBackground = true,
            Name = "Shutdown watchdog",
        }.Start();
}
