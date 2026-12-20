using System.Runtime.CompilerServices;

namespace Mpai.Aif.Tests;

// THE TESTS DO NOT DOWNLOAD. A run of the tests reads what this machine holds (the Access folder, files, its own loopback) and reaches no other host; a test that
// needs data it does not hold fails and says so. To let a run download on purpose, set MPAI_ACCESS_OFFLINE=0 before it.
internal static class OfflineByDefault
{
    [ModuleInitializer]
    internal static void Init()
    {
        if (System.Environment.GetEnvironmentVariable("MPAI_ACCESS_OFFLINE") is null)
            System.Environment.SetEnvironmentVariable("MPAI_ACCESS_OFFLINE", "1");
    }
}
