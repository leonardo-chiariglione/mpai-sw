// NOTICE (third-party models and data). This source file is released under the BSD 3-Clause licence of this repository.
// The models and the databases it uses, and the data derived from them, are not part of it: each has its own licence, and some
// restrict use (for example to non-commercial research). Read THIRD-PARTY-NOTICES.md and the Terms of the AccessSources of the AIM.
using System;
using System.Collections.Generic;

using AIF.Controller;
using AIF.Store;

namespace Mpai.Pgm;

// The AIMs of the first slice of PGM-AUA, as the Controller asks for them by AIM name. The language model, the speech recogniser and the speech synthesiser are given (or left to the
// defaults: Ollama with the model of the setting Llm.Model; a recogniser that recognises nothing; a synthesiser of silence).
public sealed class PgmProvider : IAimProvider
{
    public static readonly string[] Aims =
    [
        "1PGM-AUC-V1.0-I01", "1PGM-CXT-V1.0-I01", "1PGM-IPD-V1.0-I01", "1PGM-PCX-V1.0-I01", "1PGM-PPF-V1.0-I01", "1PGM-BKN-V1.0-I01", "1PGM-DAC-V1.0-I01", "1PGM-USR-V1.0-I01", "1PGM-PAL-V1.0-I01", "1PGM-AUF-V1.0-I01",
        "1PGM-PLN-V1.0-I01", "1PGM-PSD-V1.0-I01", "1PGM-FRD-V1.0-I01", "1PGM-BPL-V1.0-I01", "1PGM-AOG-V1.0-I01", "1PGM-EFD-V1.0-I01", "1PGM-EBD-V1.0-I01", "1PGM-ASD-V1.0-I01", "1PGM-HRM-V1.0-I01", "1PGM-STG-V1.0-I01", "1PGM-EXE-V1.0-I01", "1PGM-WHR-V1.0-I01", "1PGM-IIC-V1.0-I01", "1PGM-RBA-V1.0-I01",
        "1PGM-ASE-V1.0-I01", "1PGM-AEA-V1.0-I01", "1PGM-AII-V1.0-I01", "1PGM-ASM-V1.0-I01", "1PGM-EAM-V1.0-I01"
    ];

    private readonly AmdStore _store;
    private readonly ILanguageModel? _model;
    private readonly ISpeechRecogniser? _recogniser;
    private readonly ISpeechSynthesiser _voice;

    public PgmProvider(AmdStore store, ILanguageModel? model = null, ISpeechRecogniser? recogniser = null, ISpeechSynthesiser? voice = null)
    {
        _store = store; _model = model; _recogniser = recogniser; _voice = voice ?? new SilentSynthesiser();
    }

    public bool CanCreate(string aimName) => Array.IndexOf(Aims, aimName) >= 0;

    public IAimProcessor Create(string aimName, IReadOnlyDictionary<string, string> settings, AIF.SharedStorage.ISharedStorage? storage) => Make(aimName, settings);

    // A-User Control keeps what became of the Process Actions in its Private Storage.
    public IAimProcessor Create(string aimName, IReadOnlyDictionary<string, string> settings, AIF.SharedStorage.ISharedStorage? storage, AIF.SharedStorage.ISharedStorage? privateStorage)
    {
        var aim = Make(aimName, settings);
        if (aim is AucAim auc) auc.Records = privateStorage;
        return aim;
    }

    // The sound classifier of Audio Instance Identification of the CAE reference software (YAMNet), when the settings give its model and its classes; loaded at the first sound that needs it.
    private static Func<float[], (string Label, double Score)?>? Sounds(IReadOnlyDictionary<string, string> settings)
    {
        if (!settings.TryGetValue(AiiAim.ModelSetting, out var model) || model.Length == 0 || !settings.TryGetValue(AiiAim.ClassesSetting, out var classes) || classes.Length == 0) return null;
        var classifier = new Lazy<Mpai.Cae.Aii.SoundClassifier>(() => new Mpai.Cae.Aii.SoundClassifier(model, classes));
        return samples => { var top = classifier.Value.Classify(samples, 1); return top.Count > 0 ? (top[0].Label, top[0].Score) : null; };
    }

    public PgmAim Make(string aimName, IReadOnlyDictionary<string, string> settings)
    {
        AimPortReader Ports(string name) => AimPortReader.Load(_store, name);
        var persona = settings.TryGetValue(BknAim.PersonaSetting, out var p) && p.Length > 0 ? p : "a-user-persona";
        string[]? List(string key) => settings.TryGetValue(key, out var v) && v.Length > 0 ? v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : null;
        int? Number(string key) => settings.TryGetValue(key, out var v) && int.TryParse(v, out var n) ? n : null;
        var behaviours = List(BplAim.BehavioursSetting);
        return aimName switch
        {
            // The Rights of the A-User's User in the M-Instance (a file of the Access: MMM-RGT-V3.0 Rights and the Process Actions they name; a relative path is of the repository)
            "1PGM-AUC-V1.0-I01" => new AucAim(aimName, Ports(aimName))
            {
                FunctionLevel = Number(AucAim.LevelSetting) ?? 1, Persona = persona, Places = List(AucAim.PlacesSetting) ?? [],
                Rights = settings.TryGetValue(AucAim.RightsSetting, out var rf) && rf.Length > 0 && System.IO.Path.Combine(Mpai.Core.MpaiPaths.Root, rf) is var rff && System.IO.File.Exists(rff)
                    ? System.Text.Json.Nodes.JsonNode.Parse(System.IO.File.ReadAllText(rff)) as System.Text.Json.Nodes.JsonArray : null,
                Rules = settings.TryGetValue(AucAim.RulesSetting, out var ruf) && ruf.Length > 0 && System.IO.Path.Combine(Mpai.Core.MpaiPaths.Root, ruf) is var rulf && System.IO.File.Exists(rulf)
                    ? System.Text.Json.Nodes.JsonNode.Parse(System.IO.File.ReadAllText(rulf)) as System.Text.Json.Nodes.JsonObject : null
            },
            "1PGM-CXT-V1.0-I01" => new CxtAim(aimName, Ports(aimName), _recogniser) { KeepsHistory = settings.TryGetValue(CxtAim.HistorySetting, out var keeps) && keeps == "1", Ase = (AseAim)Make("1PGM-ASE-V1.0-I01", settings) },
            "1PGM-ASD-V1.0-I01" => new AsdAim(aimName, Ports(aimName)),
            // Audio Scene Enhancement (N-107) builds its Sub-AIMs from their own Metadata.
            "1PGM-ASE-V1.0-I01" => new AseAim(aimName, Ports(aimName), (AsdAim)Make("1PGM-ASD-V1.0-I01", settings), (AeaAim)Make("1PGM-AEA-V1.0-I01", settings), (AiiAim)Make("1PGM-AII-V1.0-I01", settings),
                (AsmAim)Make("1PGM-ASM-V1.0-I01", settings), (EamAim)Make("1PGM-EAM-V1.0-I01", settings)),
            "1PGM-AEA-V1.0-I01" => new AeaAim(aimName, Ports(aimName)),
            "1PGM-AII-V1.0-I01" => new AiiAim(aimName, Ports(aimName), Sounds(settings)),
            "1PGM-ASM-V1.0-I01" => new AsmAim(aimName, Ports(aimName)),
            "1PGM-EAM-V1.0-I01" => new EamAim(aimName, Ports(aimName)),
            "1PGM-IPD-V1.0-I01" => new IpdAim(aimName, Ports(aimName)),
            "1PGM-PCX-V1.0-I01" => new PcxAim(aimName, Ports(aimName)) { Tone = settings.TryGetValue(PcxAim.ToneSetting, out var tone) && tone.Length > 0 ? tone : "neutral" },
            "1PGM-PPF-V1.0-I01" => new PpfAim(aimName, Ports(aimName)) { Items = List(PpfAim.ItemsSetting) ?? ["doors", "window", "table", "lamp"], MLocations = List(PpfAim.MLocationsSetting) ?? [], PersonaBehaviours = behaviours ?? Communicative.Behaviours },
            "1PGM-BKN-V1.0-I01" => new BknAim(aimName, Ports(aimName), _model ?? OllamaModel.From(settings), persona) { LevelDeclared = Number(BknAim.LevelSetting) ?? 1, PlansOrders = settings.TryGetValue(BknAim.OrdersSetting, out var po) && po == BknAim.PlanOrders,
                LeavesInstructionsToTranslation = settings.TryGetValue(BknAim.InstructionsSetting, out var it) && it == "1" },
            "1PGM-DAC-V1.0-I01" => new DacAim(aimName, Ports(aimName))
            {
                // The Domain Knowledge of the App (a file; a relative path is of the repository)
                Knowledge = settings.TryGetValue(DacAim.KnowledgeSetting, out var dk) && dk.Length > 0 && System.IO.Path.Combine(Mpai.Core.MpaiPaths.Root, dk) is var dkf && System.IO.File.Exists(dkf)
                    ? System.Text.Json.Nodes.JsonNode.Parse(System.IO.File.ReadAllText(dkf)) as System.Text.Json.Nodes.JsonObject : null,
                // The ontologies it draws upon (a folder of vocabulary files; a relative path is of the repository)
                Ontologies = settings.TryGetValue(DacAim.OntologiesSetting, out var dof) && dof.Length > 0 ? OntologyIndex.Load(System.IO.Path.Combine(Mpai.Core.MpaiPaths.Root, dof)) : OntologyIndex.Empty
            },
            "1PGM-PLN-V1.0-I01" => new PlnAim(aimName, Ports(aimName), System.IO.Path.Combine(Mpai.Core.MpaiPaths.Root,
                settings.TryGetValue(PlnAim.KnowledgeSetting, out var pk) && pk.Length > 0 ? pk : System.IO.Path.Combine("AIMs", "PGM", "V1.0", "Planning"))) { KeepsHistory = settings.TryGetValue(CxtAim.HistorySetting, out var recalls) && recalls == "1", MotionProcess = settings.TryGetValue(Ride.ProcessSetting, out var goes) && goes.Length > 0 ? goes : null },
            "1PGM-IIC-V1.0-I01" => new InterpretationAim(aimName, Ports(aimName), _model ?? OllamaModel.From(settings))
            {
                AsksDomainAccess = settings.TryGetValue(InterpretationAim.AsksDomainAccessSetting, out var asks) && asks == "1",
                MotionProcess = settings.TryGetValue(Ride.ProcessSetting, out var motion) && motion.Length > 0 ? motion : null,
                FixedOrders = !(settings.TryGetValue(InterpretationAim.FixedOrdersSetting, out var fixedOrders) && fixedOrders == "0")
            },
            "1PGM-RBA-V1.0-I01" => new ReadbackAim(aimName, Ports(aimName)) { MotionProcess = settings.TryGetValue(Ride.ProcessSetting, out var told) && told.Length > 0 ? told : null },
            "1PGM-HRM-V1.0-I01" => new HrmAim(aimName, Ports(aimName)),
            "1PGM-WHR-V1.0-I01" => new WhrAim(aimName, Ports(aimName)),
            "1PGM-STG-V1.0-I01" => new StgAim(aimName, Ports(aimName)),
            "1PGM-EXE-V1.0-I01" => new ExeAim(aimName, Ports(aimName)) { Processes = List(ExeAim.ProcessesSetting) ?? [] },
            "1PGM-USR-V1.0-I01" => new UsrAim(aimName, Ports(aimName)),
            "1PGM-PAL-V1.0-I01" => new PalAim(aimName, Ports(aimName)),
            "1PGM-PSD-V1.0-I01" => new PsdAim(aimName, Ports(aimName)),
            "1PGM-FRD-V1.0-I01" => new FrdAim(aimName, Ports(aimName)),
            "1PGM-BPL-V1.0-I01" => new BplAim(aimName, Ports(aimName), behaviours),
            "1PGM-AOG-V1.0-I01" => new AogAim(aimName, Ports(aimName)),
            "1PGM-EFD-V1.0-I01" => new EfdAim(aimName, Ports(aimName)),
            "1PGM-EBD-V1.0-I01" => new EbdAim(aimName, Ports(aimName)),
            // The composite builds its Sub-AIMs from their own Metadata.
            "1PGM-AUF-V1.0-I01" => new AufAim(aimName, Ports(aimName),
                (PsdAim)Make("1PGM-PSD-V1.0-I01", settings), (FrdAim)Make("1PGM-FRD-V1.0-I01", settings), (BplAim)Make("1PGM-BPL-V1.0-I01", settings), (AogAim)Make("1PGM-AOG-V1.0-I01", settings), (EfdAim)Make("1PGM-EFD-V1.0-I01", settings),
                (EbdAim)Make("1PGM-EBD-V1.0-I01", settings), _voice, settings.TryGetValue("Avatar.Id", out var a) && a.Length > 0 ? a : "a-user-avatar"),
            _ => throw new NotSupportedException($"PgmProvider does not provide '{aimName}'.")
        };
    }
}
