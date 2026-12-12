using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using AIF.Controller;
using AIF.Store;
using Mpai.Aif.Api;
using Mpai.Pgm;

namespace Mpai.Mmm.Server;

// THE CONTROLLER'S SIDE OF THE A-USER (MPAI-AIF V3.0, UA-2 to UA-4): which AI Modules make the Module, their Metadata, their settings, the code that provides them and the data of the
// domain they read are configured here. The User Agent (AUserAgent) names the Module only, and reaches it through the Controller API.
internal sealed class AUserModule
{
    private static readonly string[] Aims =
    [
        "1PGM-AUC-V1.0-I01", "1PGM-CXT-V1.0-I01", "1PGM-PRC-V1.0-I01", "1PGM-BKN-V1.0-I01", "1PGM-DAC-V1.0-I01", "1PGM-USR-V1.0-I01", "1PGM-PAL-V1.0-I01", "1PGM-AUF-V1.0-I01", "1PGM-PLN-V1.0-I01",
        "1PAF-PDX-V1.6-I01", AUserAgent.Module, "1PGM-PSD-V1.0-I01", "1PGM-FRD-V1.0-I01", "1PGM-BPL-V1.0-I01", "1PGM-AOG-V1.0-I01", "1PGM-EFD-V1.0-I01", "1PGM-EBD-V1.0-I01", "1PGM-ASD-V1.0-I01"
    ];

    private Provider? provider;

    public ControllerApi Api { get; }

    // The AIMs the provider made, by AIM Instance ID, for a status page.
    public IReadOnlyDictionary<string, IAimProcessor>? MadeAims => provider?.Made;

    // What the Domain Access of the Module reads of the M-Instance, as it is when asked.
    public Func<JsonObject?>? State { get; init; }

    public AUserModule(string repo, string folder, string persona, IEnumerable<string> doors, IEnumerable<string> places, IEnumerable<string> placeIds, JsonObject knowledge, JsonArray rights, ILanguageModel model, ISpeechSynthesiser voice, bool plansOrders = true)
    {
        Directory.CreateDirectory(folder);
        foreach (var aim in Aims) File.Copy(Path.Combine(repo, "AIMs", "AMDs", aim + ".json"), Path.Combine(folder, aim + ".json"), overwrite: true);
        // (in a folder of their own: the Controller reads each .json of its folder as an AIM Metadata)
        var data = Directory.CreateDirectory(Path.Combine(folder, "data")).FullName;
        var knowledgeFile = Path.Combine(data, "domain-knowledge.json"); File.WriteAllText(knowledgeFile, knowledge.ToJsonString());
        var rightsFile = Path.Combine(data, "rights.json"); File.WriteAllText(rightsFile, rights.ToJsonString());
        var settings = new JsonObject
        {
            ["1PGM-BKN-V1.0-I01"] = new JsonObject { [BknAim.PersonaSetting] = persona, [BknAim.LevelSetting] = "1" },
            ["1PGM-DAC-V1.0-I01"] = new JsonObject { [DacAim.KnowledgeSetting] = knowledgeFile },
            ["1PGM-AUC-V1.0-I01"] = new JsonObject { [AucAim.LevelSetting] = "1", [BknAim.PersonaSetting] = persona, [AucAim.RightsSetting] = rightsFile, [AucAim.PlacesSetting] = string.Join(",", placeIds) },
            ["1PGM-AUF-V1.0-I01"] = new JsonObject { ["Avatar.Id"] = persona, [BknAim.PersonaSetting] = persona }
        };
        // Orders go through Planning (translation, read-back, acceptance) only where the User Agent runs the accepted Workflow; the places and Items Prompt Creation lists come with them.
        if (plansOrders) settings["1PGM-BKN-V1.0-I01"]![BknAim.OrdersSetting] = BknAim.PlanOrders;
        if (doors.Any() || places.Any())
            settings["1PGM-PRC-V1.0-I01"] = new JsonObject { [PrcAim.ItemsSetting] = doors.Any() ? string.Join(",", doors) : " ", [PrcAim.MLocationsSetting] = string.Join(",", places) };
        File.WriteAllText(Path.Combine(folder, "settings.json"), settings.ToJsonString());
        Api = new ControllerApi(folder, Path.Combine(folder, "settings.json"), store => provider = new Provider(store, model, voice));
    }

    private T? Made<T>(string aim) where T : class => provider?.Made.GetValueOrDefault(aim) as T;

    // What Domain Access knows, given anew (a lesson accepted or withdrawn).
    public void Learned(Func<JsonObject> knowledge) { if (Made<DacAim>("1PGM-DAC-V1.0-I01") is { } dac) dac.Knowledge = knowledge(); }

    // Before a command: where Domain Access reads the State, and the geometry as it is now (doors open or closed), where the A-User has a place.
    public void Prepare(Func<JsonObject>? geometry)
    {
        if (Made<DacAim>("1PGM-DAC-V1.0-I01") is not { } dac) return;
        dac.State = State;
        if (geometry is not null) dac.Geometry = geometry();
    }

    // The words A-User Formation last formed, and those last formed for the human: the Module's Ports give the speech, not the words.
    public string? SpokenWords => Between(Made<AufAim>("1PGM-AUF-V1.0-I01")?.Trace.LastOrDefault(), "speech \"");
    public string? WordsToHuman => Between(Made<AufAim>("1PGM-AUF-V1.0-I01")?.Trace.LastOrDefault(t => t.Contains("words to the human")), "\"");

    private static string? Between(string? line, string opening)
    {
        if (line is null || line.IndexOf(opening, StringComparison.Ordinal) is var q && q < 0) return null;
        var from = q + opening.Length;
        var to = line.IndexOf('"', from);
        return to > from ? line[from..to] : null;
    }

    // The Module's provider: the PGM-AUA AIMs, with the language model, the voice, and PAF-PDX.
    private sealed class Provider(AmdStore store, ILanguageModel model, ISpeechSynthesiser voice) : IAimProvider
    {
        private readonly PgmProvider pgm = new(store, model, null, voice);
        public readonly ConcurrentDictionary<string, IAimProcessor> Made = new();
        public bool CanCreate(string aimName) => pgm.CanCreate(aimName) || aimName == "1PAF-PDX-V1.6-I01";
        public IAimProcessor Create(string aimName, IReadOnlyDictionary<string, string> settings, AIF.SharedStorage.ISharedStorage? storage) =>
            Create(aimName, settings, storage, null);
        public IAimProcessor Create(string aimName, IReadOnlyDictionary<string, string> settings, AIF.SharedStorage.ISharedStorage? storage, AIF.SharedStorage.ISharedStorage? privateStorage) =>
            Made[aimName] = aimName == "1PAF-PDX-V1.6-I01" ? new Mpai.Paf.Pdx.PdxAimProcessor(aimName, AimPortReader.Load(store, aimName))
                : pgm.Create(aimName, settings, storage, privateStorage);
    }
}
