namespace Mpai.Mmm.Server;

// HOW A CAV PROCESS IS STARTED (2026-12-18): from the published program when there is one (Apps\CAV\CAO\Mmm\bin\publish: on the Thalia server, which builds nothing), else from the source with dotnet run.
public static class CavLaunch
{
    public static IEnumerable<string> Args(string repo, string project, string[] program)
    {
        var dll = Path.Combine(project, "bin", "publish", "Mpai.Cav.Mmm.dll");
        return File.Exists(dll) ? new[] { dll }.Concat(program) : new[] { "run", "--no-build", "--project", project, "--" }.Concat(program);
    }
}
