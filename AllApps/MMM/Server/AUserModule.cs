using System.Text.Json.Nodes;
using AIF.Controller;
using AIF.Store;
using Mpai.Aif.Api;
using Mpai.Pgm;

namespace Mpai.Mmm.Server;

// THE CONTROLLER'S SIDE OF THE A-USER (MPAI-AIF V3.0, UA-2 to UA-4): which AI Modules make the Module, their Metadata, their settings, the code that provides them and the data of the
// domain they read are configured here. The User Agent (AUserAgent) names the Module only, and reaches it through the Controller API: it is the shield of the Module (zero trust) and gives it
// data at its boundary Ports, the State, the geometry and the Domain Knowledge of its domain among them; it sets nothing on an AIM and reads nothing out of one.
internal sealed class AUserModule
{
    private static readonly string[] Aims =
    [
        "1PGM-AUC-V1.0-I01", "1PGM-CXT-V1.0-I01", "1PGM-IPD-V1.0-I01", "1PGM-PCX-V1.0-I01", "1PGM-PPF-V1.0-I01", "1PGM-BKN-V1.0-I01", "1PGM-DAC-V1.0-I01", "1PGM-USR-V1.0-I01", "1PGM-PAL-V1.0-I01", "1PGM-AUF-V1.0-I01", "1PGM-PLN-V1.0-I01",
        "1PAF-PDX-V1.6-I01", Atu, "1PGM-PSD-V1.0-I01", "1PGM-FRD-V1.0-I01", "1PGM-BPL-V1.0-I01", "1PGM-AOG-V1.0-I01", "1PGM-EFD-V1.0-I01", "1PGM-EBD-V1.0-I01", "1PGM-ASD-V1.0-I01",
        // Audio Scene Enhancement and its Sub-AIMs (N-107), which Context Description runs
        "1PGM-ASE-V1.0-I01", "1PGM-AEA-V1.0-I01", "1PGM-AII-V1.0-I01", "1PGM-ASM-V1.0-I01", "1PGM-EAM-V1.0-I01",
        // the Autonomous User of the H-A User Dialogue Architecture (2026-12-17): Translation, Planning, Read-back & Acceptance, State Generation, Execution, Harmoniser
        "1PGM-IIC-V1.0-I01", "1PGM-RBA-V1.0-I01", "1PGM-STG-V1.0-I01", "1PGM-EXE-V1.0-I01", "1PGM-HRM-V1.0-I01",
        // the four major Sub-AIMs of the Autonomous User and the W-Harmoniser (M3367)
        "1PGM-FEN-V1.0-I01", "1PGM-CNV-V1.0-I01", "1PGM-ORD-V1.0-I01", "1PGM-APG-V1.0-I01", "1PGM-PRC-V1.0-I01", "1PGM-WHR-V1.0-I01"
    ];

    // The A-User Module the Controller starts (PGM-ATU): the one every A-User of the MMM runs, the A-Users of the world and the HCI of a CAV.
    public const string Atu = "1PGM-ATU-V1.0-I01";

    public ControllerApi Api { get; }

    // The words of a Portable Avatar the Module gave: the Speech Object it carries has them in its DescrMetadata. Null when it carries none.
    public static string? SpokenWordsOf(JsonObject pav) =>
        pav["SPOOrSPOID"] is JsonArray { Count: > 0 } speeches && speeches[0] is JsonObject speech && (string?)speech["DescrMetadata"] is { Length: > 0 } words ? words : null;

    public AUserModule(string repo, string folder, string persona, IEnumerable<string> doors, IEnumerable<string> places, IEnumerable<string> placeIds, JsonObject knowledge, JsonArray rights, ILanguageModel model, ISpeechSynthesiser voice, bool plansOrders = true, JsonObject? rules = null, JsonObject? settingsMore = null, bool keepsHistory = false)
    {
        Directory.CreateDirectory(folder);
        foreach (var aim in Aims) File.Copy(Path.Combine(repo, "AIMs", "AMDs", aim + ".json"), Path.Combine(folder, aim + ".json"), overwrite: true);
        // (in a folder of their own: the Controller reads each .json of its folder as an AIM Metadata)
        var data = Directory.CreateDirectory(Path.Combine(folder, "data")).FullName;
        var knowledgeFile = Path.Combine(data, "domain-knowledge.json"); File.WriteAllText(knowledgeFile, knowledge.ToJsonString());
        var rightsFile = Path.Combine(data, "rights.json"); File.WriteAllText(rightsFile, rights.ToJsonString());
        // the Rules the M-Instance has in force, as A-User Control gives them to Planning and the Harmoniser
        var rulesFile = rules is null ? "" : Path.Combine(data, "rules.json"); if (rules is not null) File.WriteAllText(rulesFile, rules.ToJsonString());
        var settings = new JsonObject
        {
            ["1PGM-BKN-V1.0-I01"] = new JsonObject { [BknAim.PersonaSetting] = persona, [BknAim.LevelSetting] = "1" },
            ["1PGM-DAC-V1.0-I01"] = new JsonObject { [DacAim.KnowledgeSetting] = knowledgeFile, [DacAim.OntologiesSetting] = Path.Combine(repo, "Services", "ontologies") },
            ["1PGM-AUC-V1.0-I01"] = new JsonObject { [AucAim.LevelSetting] = "1", [BknAim.PersonaSetting] = persona, [AucAim.RightsSetting] = rightsFile, [AucAim.RulesSetting] = rulesFile, [AucAim.PlacesSetting] = string.Join(",", placeIds) },
            ["1PGM-EXE-V1.0-I01"] = new JsonObject { [ExeAim.ProcessesSetting] = Mpai.Mmm.Client.CreateMeetingProcess.ID },
            ["1PGM-AUF-V1.0-I01"] = new JsonObject { ["Avatar.Id"] = persona, [BknAim.PersonaSetting] = persona },
            ["1PGM-IIC-V1.0-I01"] = new JsonObject { [InterpretationAim.AsksDomainAccessSetting] = "1" }
        };
        // The User Agent keeps the Interaction History: Context Description writes and reads it, and Translation resolves "there" (M3367)
        if (keepsHistory)
        {
            settings["1PGM-CXT-V1.0-I01"] = new JsonObject { [CxtAim.HistorySetting] = "1" };
            settings["1PGM-IIC-V1.0-I01"]![CxtAim.HistorySetting] = "1";
            settings["1PGM-PLN-V1.0-I01"] = new JsonObject { [CxtAim.HistorySetting] = "1" };   // Planning reads in it what was taught
        }
        // Orders go through Planning (translation, read-back, acceptance) only where the User Agent runs the accepted Workflow; the places and Items Prompt Creation lists come with them.
        if (plansOrders) { settings["1PGM-BKN-V1.0-I01"]![BknAim.OrdersSetting] = BknAim.PlanOrders; settings["1PGM-BKN-V1.0-I01"]![BknAim.InstructionsSetting] = "1"; }
        if (doors.Any() || places.Any())
            settings["1PGM-PPF-V1.0-I01"] = new JsonObject { [PpfAim.ItemsSetting] = doors.Any() ? string.Join(",", doors) : " ", [PpfAim.MLocationsSetting] = string.Join(",", places) };
        // WHAT THE DOMAIN OF THIS A-USER CHANGES (2026-12-18, the HCI A-User of a CAV): settings of its own for the AIMs, added to those above or over them - the ontologies it is given, the knowledge Planning
        // reads, whether Translation starts from the fixed orders of the apartment.
        foreach (var (aim, more) in settingsMore ?? [])
            if (more is JsonObject given)
            {
                var into = settings[aim] as JsonObject ?? (JsonObject)(settings[aim] = new JsonObject())!;
                foreach (var (key, value) in given) into[key] = value?.DeepClone();
            }
        File.WriteAllText(Path.Combine(folder, "settings.json"), settings.ToJsonString());
        Api = new ControllerApi(folder, Path.Combine(folder, "settings.json"), store => new Provider(store, model, voice));
    }

    // The Module's provider: the PGM-AUA AIMs, with the language model, the voice, and PAF-PDX.
    private sealed class Provider(AmdStore store, ILanguageModel model, ISpeechSynthesiser voice) : IAimProvider
    {
        private readonly PgmProvider pgm = new(store, model, null, voice);
        public bool CanCreate(string aimName) => pgm.CanCreate(aimName) || aimName == "1PAF-PDX-V1.6-I01";
        public IAimProcessor Create(string aimName, IReadOnlyDictionary<string, string> settings, AIF.SharedStorage.ISharedStorage? storage) =>
            Create(aimName, settings, storage, null);
        public IAimProcessor Create(string aimName, IReadOnlyDictionary<string, string> settings, AIF.SharedStorage.ISharedStorage? storage, AIF.SharedStorage.ISharedStorage? privateStorage) =>
            aimName == "1PAF-PDX-V1.6-I01" ? new Mpai.Paf.Pdx.PdxAimProcessor(aimName, AimPortReader.Load(store, aimName))
                : pgm.Create(aimName, settings, storage, privateStorage);
    }
}
