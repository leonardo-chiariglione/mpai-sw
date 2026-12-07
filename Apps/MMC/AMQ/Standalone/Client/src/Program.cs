using System;
using System.IO;
namespace MmcAmq;
// THE CLIENT PACKAGE: the same window as AmqApp (Standalone/App/src/MainWindow.xaml.cs, which runs MMC-AMQ.orch), with the Controller
// on MPAI as a Service: MPAI_MAS_SERVER (required) and MPAI_MAS_TOKEN. It holds no models (N-80, 2026-12-07).
internal static class Program
{
    // Empty when unset: App.OnStartup then says so and closes (a type initializer that threw would also break Record).
    public static readonly string ControllerUrl = Environment.GetEnvironmentVariable("MPAI_MAS_SERVER") ?? "";
    public static readonly string? ControllerToken = Environment.GetEnvironmentVariable("MPAI_MAS_TOKEN");
    public static readonly string CrashLog =
        Path.Combine(AppContext.BaseDirectory, "amq-crash.log");
    public static void Record(string context, Exception error)
    {
        try { File.AppendAllText(CrashLog, $"{DateTime.Now:o}  [{context}]  {error}{Environment.NewLine}"); }
        catch { }
    }
}
