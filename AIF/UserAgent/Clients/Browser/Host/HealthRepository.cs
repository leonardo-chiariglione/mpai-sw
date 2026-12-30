// THE REPOSITORY OF HEALTH DATA (2026-12-18): the public data sets used to test federated learning. Fall: UP-Fall, UMAFall, Erciyes (the windows of features of each End User,
// Test\Data\Fall); chest X-ray: the NIH ChestX-ray14 images kept as features (Test\Data\ChestXray\features). A person picks one End User of one data set. Read when first asked and
// kept; a data set that is not on this machine is listed as empty. The lists name no one: an End User is a number of the public data set.
using System.Text.Json.Nodes;

static class HealthRepository
{
    private static JsonObject? known;
    private static readonly object Hold = new();

    // THE AIMS A PERSON CAN CHOOSE. InStore says whether the AIM (the network, with its watermark) is in the MPAI Store: the two AIMs are still to be made and uploaded.
    // ONLY FALL DETECTION IS OFFERED (2026-12-18, the user): the chest X-ray network runs a DenseNet on every image, whose time on the server is not known; it is offered later by adding
    // ("cxr", "Chest X-ray", false) here (the data set below is ready).
    private static readonly (string Id, string Name, bool InStore)[] Aims = [("fall", "Fall detection", false)];

    // THE FALL DATA SETS OFFERED (2026-12-18, after the licences were looked up): Erciyes (UCI, CC BY 4.0) and UMAFall (CC BY-NC 4.0, so a non-commercial demonstration only), each with the
    // acknowledgement it asks for, shown on the page. UP-Fall is NOT offered: its project page states no licence or terms of redistribution, only a request to cite; add
    // ("upfall", "UP-Fall", "upfall-windows.csv", "...") here once its terms are settled.
    private static readonly (string Id, string Name, string File, string Ack)[] FallSets =
    [
        ("erciyes", "Erciyes", "erciyes-windows.csv",
            "Erciyes: Özdemir, A. T., and Barshan, B., Simulated Falls and Daily Living Activities Data Set, UCI Machine Learning Repository, doi:10.24432/C52028, licence CC BY 4.0. Features computed from it by MPAI."),
        ("umafall", "UMAFall", "umafall-windows.csv",
            "UMAFall: Casilari, E., Santoyo-Ramón, J. A., and Cano-García, J. M., UMAFall: A Multisensor Dataset for the Research on Automatic Fall Detection, Universidad de Málaga, doi:10.6084/m9.figshare.4214283, licence CC BY-NC 4.0 (non-commercial use). Features computed from it by MPAI.")
    ];

    public static JsonObject Listing(string root)
    {
        lock (Hold) return known ??= Build(root);
    }

    // WHETHER THE MPAI STORE HAS THE AIM, asked each time (the Store of this machine: THL_STORE_URL, default http://127.0.0.1:5020). The Fall detection AIM is the latest AIH-FAD-V1.1; before any round has
    // uploaded one, the AIH-NNM-V1.1 whose Description begins "Fall detection"; the latest one is named, with its version. A Store that does not answer leaves InStore false.
    private static readonly HttpClient StoreHttp = new() { Timeout = TimeSpan.FromSeconds(3) };

    public static async Task<JsonObject> WithStoreAsync(JsonObject listing)
    {
        var shown = (JsonObject)listing.DeepClone();
        var url = (Environment.GetEnvironmentVariable("THL_STORE_URL") ?? "http://127.0.0.1:5020").TrimEnd('/');
        string? aimId = null; string? version = null;
        try
        {
            var all = JsonNode.Parse(await StoreHttp.GetStringAsync(url + "/MPAI/Store/L3?name=AIH-FAD-V1.1"))!.AsArray();
            if (all.Count == 0) all = JsonNode.Parse(await StoreHttp.GetStringAsync(url + "/MPAI/Store/L3?name=AIH-NNM-V1.1"))!.AsArray();      // no round has uploaded one yet
            foreach (var entry in all.OfType<JsonObject>().OrderByDescending(e => (string?)e["published"]))
            {
                var id = (string?)entry["id"]; if (id is null) continue;
                var l3 = JsonNode.Parse(await StoreHttp.GetStringAsync(url + "/MPAI/Store/L3/" + Uri.EscapeDataString(id)));
                if (((string?)l3?["Description"] ?? "").StartsWith("Fall detection", StringComparison.Ordinal)) { aimId = id; version = entry["version"]?.ToString(); break; }
            }
        }
        catch (Exception) { }                                              // a Store that does not answer, or answers something else: the AIM is not in it
        foreach (var a in shown["aims"]!.AsArray().OfType<JsonObject>().Where(a => (string?)a["id"] == "fall"))
        {
            a["inStore"] = aimId is not null;
            if (aimId is not null) { a["storeAim"] = aimId; a["storeVersion"] = version; }
        }
        return shown;
    }

    private static JsonObject Build(string root)
    {
        var aims = new JsonArray();
        foreach (var (id, name, inStore) in Aims)
        {
            var sets = new JsonArray();
            if (id == "fall")
                foreach (var (setId, setName, file, ack) in FallSets)
                    sets.Add((JsonNode)Set(setId, setName, Count(Path.Combine(root, "Test", "Data", "Fall", file), 0, 1), ack));
            else
                sets.Add((JsonNode)Set("nih", "NIH ChestX-ray14", Count(Path.Combine(root, "Test", "Data", "ChestXray", "features", "cxr-all-index.csv"), 1, 1)));
            aims.Add((JsonNode)new JsonObject { ["id"] = id, ["name"] = name, ["inStore"] = inStore, ["datasets"] = sets });
        }
        return new JsonObject { ["aims"] = aims };
    }

    private static JsonObject Set(string id, string name, SortedDictionary<int, int> endUsers, string ack = "")
    {
        var list = new JsonArray();
        foreach (var (user, n) in endUsers) list.Add((JsonNode)new JsonObject { ["id"] = user.ToString(), ["records"] = n });
        return new JsonObject { ["id"] = id, ["name"] = name, ["endUsers"] = list, ["acknowledgement"] = ack };
    }

    // the number of records of each End User: the End User is column 'column' of a comma-separated file with a header line
    private static SortedDictionary<int, int> Count(string file, int column, int skip)
    {
        var d = new SortedDictionary<int, int>();
        if (!File.Exists(file)) return d;
        foreach (var line in File.ReadLines(file).Skip(skip))
        {
            var parts = line.Split(',', column + 2);
            if (parts.Length > column && int.TryParse(parts[column], out var user)) d[user] = d.GetValueOrDefault(user) + 1;
        }
        return d;
    }

    public static bool Valid(string root, string aim, string dataset, string endUser) =>
        Listing(root)["aims"]!.AsArray().OfType<JsonObject>().FirstOrDefault(a => (string?)a["id"] == aim)?["datasets"]!.AsArray().OfType<JsonObject>().FirstOrDefault(s => (string?)s["id"] == dataset)
            ?["endUsers"]!.AsArray().OfType<JsonObject>().Any(u => (string?)u["id"] == endUser) == true;
}
