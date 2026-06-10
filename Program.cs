using Microsoft.Extensions.Configuration;

namespace ClaudeStatus;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(true, "ClaudeStatusWidget_SingleInstance", out bool isNew);
        if (!isNew) return;

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => LogError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            LogError(e.ExceptionObject as Exception
                     ?? new Exception(e.ExceptionObject?.ToString()));

        ApplicationConfiguration.Initialize();

        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .Build();

        var settings = config.GetSection("Claude").Get<ClaudeSettings>() ?? new ClaudeSettings();
        Application.Run(new WidgetApplicationContext(settings));
    }

    static void LogError(Exception? ex)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ClaudeStatus");
            Directory.CreateDirectory(dir);
            File.AppendAllText(
                Path.Combine(dir, "error.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n");
        }
        catch { /* logging must not throw */ }
    }
}
