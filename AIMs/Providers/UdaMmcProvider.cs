using System;
using System.Collections.Generic;

using AIF.Controller;
using AIF.Store;

using Mpai.Pgm;

namespace Mpai.Providers;

// The AIMs of MMC that the H-A User Dialogue Architecture (PGM-UDA) uses: Translation (the order into a Goal, with the language model of the setting Llm.Model), Planning (the Workflow that
// reaches the Goal; its knowledge is the setting Planning.Knowledge) and Read-back & Acceptance. State Generation, Execution and the Harmoniser are AIMs of PGM-AUA (PgmProvider).
public sealed class UdaMmcProvider : IAimProvider
{
    public static readonly string[] Aims = ["1MMC-TRL-V2.5-I01", "1MMC-PLN-V2.5-I01", "1MMC-RBA-V2.5-I01"];

    private readonly AmdStore _store;
    private readonly ILanguageModel? _model;

    public UdaMmcProvider(AmdStore store, ILanguageModel? model = null) { _store = store; _model = model; }

    public bool CanCreate(string aimName) => Array.IndexOf(Aims, aimName) >= 0;

    public IAimProcessor Create(string aimName, IReadOnlyDictionary<string, string> settings, AIF.SharedStorage.ISharedStorage? storage)
    {
        var ports = AimPortReader.Load(_store, aimName);
        return aimName switch
        {
            "1MMC-TRL-V2.5-I01" => new Mpai.Mmc.Trl.TranslationAim(aimName, ports, _model ?? OllamaModel.From(settings))
            {
                ResolvesThere = settings.TryGetValue(Mpai.Pgm.CxtAim.HistorySetting, out var keeps) && keeps == "1",
                AsksDomainAccess = settings.TryGetValue(Mpai.Mmc.Trl.TranslationAim.AsksDomainAccessSetting, out var asks) && asks == "1",
                FixedOrders = !(settings.TryGetValue(Mpai.Mmc.Trl.TranslationAim.FixedOrdersSetting, out var fixedOrders) && fixedOrders == "0")
            },
            "1MMC-PLN-V2.5-I01" => new Mpai.Mmc.Pln.PlanningAim(aimName, ports, System.IO.Path.Combine(Mpai.Core.MpaiPaths.Root,
                settings.TryGetValue(PlnAim.KnowledgeSetting, out var k) && k.Length > 0 ? k : System.IO.Path.Combine("AIMs", "PGM", "V1.0", "Planning"))),
            "1MMC-RBA-V2.5-I01" => new Mpai.Mmc.Rba.ReadbackAim(aimName, ports),
            _ => throw new NotSupportedException($"UdaMmcProvider does not provide '{aimName}'.")
        };
    }
}
