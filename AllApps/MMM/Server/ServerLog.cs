using System.Text;

namespace Mpai.Mmm.Server;

// WHAT THE SERVER SAYS, IN ITS WINDOW AND IN A FILE (2026-12-03: after a meeting that went wrong nothing of what the server had said was left). One file a run, in
// %LOCALAPPDATA%\MPAI\MMM\logs, each line with its time.
public static class ServerLog
{
    public static string? Start(string? folder = null)
    {
        try
        {
            folder ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MPAI", "MMM", "logs");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, $"server-{DateTime.Now:yyyy-MM-dd-HHmmss}.log");
            var file = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read), new UTF8Encoding(false)) { AutoFlush = true };
            var gate = new object();
            Console.SetOut(new Tee(Console.Out, file, gate));
            Console.SetError(new Tee(Console.Error, file, gate));
            return path;
        }
        catch (Exception e) { Console.Error.WriteLine("no log file: " + e.Message); return null; }
    }

    private sealed class Tee(TextWriter window, TextWriter file, object gate) : TextWriter
    {
        private bool atStart = true;
        public override Encoding Encoding => window.Encoding;
        public override void Write(char value)
        {
            lock (gate)
            {
                window.Write(value);
                if (atStart) file.Write($"{DateTime.Now:HH:mm:ss} ");
                file.Write(value);
                atStart = value == '\n';
            }
        }
        public override void Flush() { lock (gate) { window.Flush(); file.Flush(); } }
    }
}