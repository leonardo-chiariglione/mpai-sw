using Mpai.Mmm;
using Mpai.Mmm.Server;
using Xunit;

namespace Mpai.Aif.Tests;

// "RESTARTING THE APP SHOULD ERASE THE MEMORY" (2026-12-26): the orders an A-User kept are gone.
public sealed class ForgetTests
{
    [Fact]
    public void TheKeptOrderIsErased()
    {
        var folder = Directory.CreateTempSubdirectory("forget-");
        var kept = Path.Combine(folder.FullName, "Pete.txt");
        File.WriteAllText(kept, "when there is a ring, answer"); File.WriteAllText(kept + ".accepted", "");
        var none = new Dictionary<string, string>();
        new AUserAgents(new MInstance(Repository.Schemas), new HttpClient(), none, none, null!, null!, Repository.Root) { OrdersFolder = folder.FullName }.Forget(["Pete"]);
        Assert.Empty(folder.GetFiles());
        folder.Delete();
    }
}
