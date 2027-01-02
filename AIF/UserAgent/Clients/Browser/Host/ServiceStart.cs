using System.Diagnostics;

// IS THE SERVICE LOADING (2027-01-02; RULES.md W37: "loading" is said only after checking). The Service writes the number of its process here when it starts, and takes it away when it answers
// (MasService, Program.cs). Loading is: the note is there and that process is running.
internal static class ServiceStart
{
    public static bool Loading(int port)
    {
        try
        {
            var note = Path.Combine(Path.GetTempPath(), $"mpai-mas-loading-{port}.txt");
            if (!File.Exists(note) || !int.TryParse(File.ReadAllText(note), out var id)) return false;
            using var process = Process.GetProcessById(id);
            return !process.HasExited && process.StartTime.ToUniversalTime() <= File.GetLastWriteTimeUtc(note);
        }
        catch (Exception e) when (e is IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { return false; }
    }
}
