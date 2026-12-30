using AIF.Controller;
using Mpai.Aif.Api;

namespace Mpai.Cav.Mmm;

// THE CAVs TELL EACH OTHER WHERE THEY ARE AND WHERE THEY ARE GOING (2026-12-30: "this must be implemented. even in a physical cav ... we have invented Bout to facilitate communication of
// the same information to many other CAVs"). Each CAV's Controller links the External Ports of its Module - the Ego-Remote AMS Messages, given in Bouts - to those of the other CAVs
// (MPAI-AIF, Communication 9). One of them is the Trust Authority that admits the others: the one that holds the lock file of the folder they share; when it ends, the next takes its place.
public static class CavLinks
{
    private const string Policy = """{"Roles":["CAV"],"DefaultRole":"CAV","AuthorityRole":"CAV","Exchange":[["CAV","CAV"]],"LifetimeMinutes":720}""";

    public static async Task KeepAsync(ControllerApi api, int module, string cav, CancellationToken stop)
    {
        var folder = Path.Combine(Path.GetTempPath(), "MMM", "cav-net");
        Directory.CreateDirectory(folder);
        string anchorFile = Path.Combine(folder, "authority.json"), lockFile = Path.Combine(folder, "authority.lock");
        api.ExternalAnchorFile = Path.Combine(folder, "authority-key.json");      // the same anchor whoever is the Authority
        FileStream? held = null;
        string? joined = null, told = null;
        // EACH RUN JOINS UNDER ITS OWN NAME (2026-12-30): a CAV starts afresh for each drive, with a new key, and was refused because the Authority remembered its name with the old one.
        var run = $"{cav}-{Guid.NewGuid():N}";
        void Say(string what) { if (what != told) Console.WriteLine($"CAVs: {told = what}"); }
        try
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    if (held is null)
                    {
                        FileStream? free = null;
                        try { free = new FileStream(lockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); } catch (IOException) { }
                        if (free is not null)
                        {
                            if (joined is not null) { api.ExternalLeave(module); joined = null; }
                            var made = api.ExternalAuthority(module, Policy);
                            if (made == AifError.OK)
                            {
                                held = free;
                                File.WriteAllText(anchorFile, new System.Text.Json.Nodes.JsonObject { ["Anchor"] = api.ExternalAnchor(module), ["Rendezvous"] = api.ExternalRendezvous(module) }.ToJsonString());
                                Say($"{cav} admits the other CAVs.");
                            }
                            else { free.Dispose(); Say($"no Authority ({made}: {api.ExternalError})."); }
                        }
                        else if (File.Exists(anchorFile) && File.ReadAllText(anchorFile) is var text && text != joined
                                 && System.Text.Json.Nodes.JsonNode.Parse(text) is { } at)
                        {
                            if (joined is not null) { api.ExternalLeave(module); joined = null; }
                            var admitted = api.ExternalJoin(module, (string)at["Anchor"]!, (string)at["Rendezvous"]!, controllerId: run);
                            if (admitted == AifError.OK) { joined = text; Say($"{cav} is linked to the other CAVs."); }
                            else Say($"not linked yet ({admitted}: {api.ExternalError}).");
                        }
                    }
                }
                catch (Exception e) { Say($"not linked ({e.Message})."); }      // a CAV that cannot be linked drives all the same
                await Task.Delay(TimeSpan.FromSeconds(10), stop);
            }
        }
        catch (OperationCanceledException) { }
        finally { held?.Dispose(); }
    }
}
