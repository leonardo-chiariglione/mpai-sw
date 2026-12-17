using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;
using Mpai.Pgm;

namespace Mpai.Mmc.Trl;

// MMC-TRL-V2.5 - Translation. Turns the sentence of the H-User into the Goal of an order (a Goal of MMC-GOA-V2.5, with the Source ID of whoever gave it in its Provenance). A sentence that is
// not an order is passed on unchanged as a Text Descriptors Object (Not an Order: Prompt Creation and Basic Knowledge answer it as any other sentence); one that cannot be taken further is
// Not Understood, with the reason. The language model is the one the A-User is given; the sentence is the Text Descriptors Object.
public sealed class TranslationAim : PgmAim
{
    private readonly string _tdo, _sdo, _source, _cxd, _onqIn, _auc, _goal, _nun, _notOrder, _onqOut, _aucOut;
    private readonly ILanguageModel _model;

    public TranslationAim(string instanceId, AimPortReader ports, ILanguageModel model) : base(instanceId, ports)
    {
        _model = model;
        _tdo = In("MMC-TDO-V2.5"); _sdo = In("MMC-SDO-V2.5"); _source = In("string"); _cxd = In("PGM-CXD-V1.0"); _onqIn = In("MMC-ONQ-V2.5"); _auc = In(Auc.Trl);
        _goal = Out("MMC-GOA-V2.5"); _nun = Out("MMC-NUN-V2.5"); _notOrder = Out("MMC-TDO-V2.5"); _onqOut = Out("MMC-ONQ-V2.5"); _aucOut = Out(Auc.Trl);
    }

    // The words of a Text Descriptors Object (its inline data).
    public static string TextOf(JsonObject tdo) => string.Concat((tdo["TextDescriptorsData"] as JsonArray ?? []).OfType<JsonObject>().Select(d => (string?)d["Data"]));

    // DOMAIN ACCESS (2026-12-17). A sentence that is no order of the steps Translation knows is asked of Domain Access (an Ontology Query: what do the ontologies hold of its words?) and held
    // until it answers. Then, if the sentence asks for something to be done, the order is Not Understood - with what is known of its words, or that nothing is - and the H-User is told;
    // any other sentence is passed on as before. Without Domain Access (the setting Translation.AsksDomainAccess) a sentence that is no order is passed on at once.
    public const string AsksDomainAccessSetting = "Translation.AsksDomainAccess";
    public bool AsksDomainAccess { get; init; }
    private readonly Dictionary<string, (JsonObject Tdo, string Sentence, string? From)> _asked = new();

    // Whether the sentence asks the one it is said to to DO something (an instruction or a request), as against a question, a statement or a greeting.
    private async Task<bool> IsInstructionAsync(string sentence)
    {
        var schema = new JsonObject { ["type"] = "object", ["properties"] = new JsonObject { ["instruction"] = new JsonObject { ["type"] = "boolean" } }, ["required"] = new JsonArray("instruction") };
        const string system = "A User says something to another User who serves it. Say whether the sentence asks the other User to DO something (an order, an instruction, a request for an action) "
            + "or not (a question, a statement, a greeting, thanks). 'where are you' and 'hello' are not; 'go to the kitchen', 'bring me a glass' and 'please close the window' are.";
        try { return JsonNode.Parse(await _model.AnswerAsync(system, "The sentence: " + sentence, schema)) is JsonObject a && a["instruction"]?.GetValue<bool>() == true; }
        catch (Exception e) { Console.WriteLine($"Translation: could not tell whether the sentence is an order: {e.Message}"); return false; }
    }

    // What the H-User is told when an order cannot be taken further: what the ontologies hold of its words, or that they hold nothing.
    private static string ReasonOf(JsonObject answer)
    {
        var known = (answer["Entries"] as JsonArray ?? []).OfType<JsonObject>().Where(e => ((string?)e["Meaning"] ?? "").Contains(Asked) is false).Take(3).Select(e => (string?)e["Meaning"] ?? "")
            .Select(m => m.IndexOf(". ", StringComparison.Ordinal) is var i and > 0 ? m[..i] : m).Where(m => m.Length > 0)
            .Select(m => m.IndexOf(": ", StringComparison.Ordinal) is var j and > 0 ? $"{m[..j]} ({m[(j + 2)..]})" : m).ToList();
        if (answer["Found"]?.GetValue<bool>() == true && known.Count > 0) return "I do not know how to do that. I know " + string.Join(", ", known) + ", but not how to carry out what you ask.";
        if (answer["Found"]?.GetValue<bool>() == false && (string?)answer["DescrMetadata"] is { Length: > 0 }) return "I do not know how to do that, and I could not read my ontologies.";
        return "I do not know how to do that.";
    }

    // WHAT THE A-USER MAY BE ASKED FOR (2026-12-17): the Actions Domain Access gives with what each needs to be told. The sentence is matched to one of them by the language model, which also
    // takes from the sentence what the Action needs; the Goal is an act (an Objective whose IntentPayload names the Action and its Parameters), read back and carried out like any order.
    private const string Asked = "It can be asked for by giving: ", ReadAs = "It is read back as: ";
    private async Task<JsonObject?> AskedForAsync(JsonObject answer, JsonObject tdo, string sentence, string? from)
    {
        var options = new List<(string Id, string Name, string Words, List<(string Name, string What)> Wants, string Say)>();
        foreach (var e in (answer["Entries"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var meaning = (string?)e["Meaning"] ?? ""; var at = meaning.IndexOf(Asked, StringComparison.Ordinal);
            if (at < 0 || (string?)e["Term"] is not { } iri) continue;
            var said = meaning.IndexOf(ReadAs, StringComparison.Ordinal) is var r and >= 0 && r < at ? meaning[(r + ReadAs.Length)..at].Trim() : "";
            var wants = meaning[(at + Asked.Length)..].Split(" | ", StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.IndexOf(" (", StringComparison.Ordinal) is var i and > 0 ? (p[..i], p[(i + 2)..].TrimEnd(')')) : (p, "")).ToList();
            var id = iri[(iri.IndexOf('#') + 1)..];
            options.Add((id, id, meaning.Split(':')[0], wants, said));
        }
        if (options.Count == 0) return null;
        var properties = new JsonObject { ["action"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(options.Select(o => (JsonNode)o.Id).Append("none").ToArray()) } };
        foreach (var w in options.SelectMany(o => o.Wants).GroupBy(w => w.Name)) properties[w.Key] = new JsonObject { ["type"] = "string" };
        var schema = new JsonObject { ["type"] = "object", ["properties"] = properties, ["required"] = new JsonArray("action") };
        var system = "A User says something to another User who serves it. Say which of these things the sentence asks the other User to do, or none, and take from the sentence what that thing needs to be told; "
            + "leave out what the sentence does not say. The time now is " + DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm'Z'") + " UTC. Things: "
            + string.Join(" ", options.Select(o => $"{o.Id}: {o.Words}. Needs: " + string.Join("; ", o.Wants.Select(w => $"{w.Name} = {w.What}")) + "."));
        JsonObject? chosen;
        try { chosen = JsonNode.Parse(await _model.AnswerAsync(system, "The sentence: " + sentence, schema)) as JsonObject; }
        catch (Exception e) { Console.WriteLine($"Translation: could not match the sentence to an Action: {e.Message}"); return null; }
        if ((string?)chosen?["action"] is not { } picked || options.FirstOrDefault(o => o.Id == picked) is not { Id: not null } option) return null;
        var parameters = new JsonObject();
        foreach (var w in option.Wants) if ((string?)chosen![w.Name] is { Length: > 0 } value) parameters[w.Name] = value;
        var session = Session.Of(tdo);
        var goal = new JsonObject { ["Header"] = "MMC-GOA-V2.5" };
        session.Stamp(goal);
        goal["GoalID"] = NewId("goa"); goal["GoalTime"] = Time();
        goal["Provenance"] = new JsonObject { ["Source"] = "human_command" };
        if (from is not null) goal["Provenance"]!["SourceID"] = from;
        goal["Objectives"] = new JsonArray(new JsonObject
        {
            ["ObjectiveID"] = "O1", ["Description"] = option.Words, ["ActionType"] = "act",
            ["IntentPayload"] = new JsonObject { ["Action"] = option.Id, ["Parameters"] = parameters }.ToJsonString()
        });
        goal["Language"] = "en";
        goal["ReadBack"] = ReadBackOf(option.Say, option.Words, parameters);
        return goal;
    }

    // What the A-User says it will do: the sentences of the Action's own template whose values were given ("me" is "I"); with no template, the Action's words and its values.
    private static string ReadBackOf(string template, string words, JsonObject values)
    {
        if (template.Length == 0) return "I will " + words + (values.Count > 0 ? ": " + string.Join(", ", values.Select(p => $"{p.Key} {p.Value}")) : "") + ". Shall I?";
        var sentences = System.Text.RegularExpressions.Regex.Split(template, @"(?<=[.?!])\s+").Select(t => System.Text.RegularExpressions.Regex.Replace(t, @"\{(\w+)\}", m =>
            (string?)values[m.Groups[1].Value] is { Length: > 0 } v ? (v.ToLowerInvariant() is "me" or "myself" ? "I" : v) : "\u0001"));
        return string.Join(" ", sentences.Where(t => !t.Contains('\u0001')));
    }

    public override async Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        if (Read(message, _onqIn) is { } answer && (string?)answer["Mode"] == "RS" && _asked.Remove((string?)answer["RequestID"] ?? "", out var held))
        {
            if (!await IsInstructionAsync(held.Sentence)) outputs.Add((_notOrder, held.Tdo));
            else if (await AskedForAsync(answer, held.Tdo, held.Sentence, held.From) is { } asked) outputs.Add((_goal, asked));
            else
            {
                var nun = new JsonObject { ["Header"] = "MMC-NUN-V2.5" };
                Session.Of(held.Tdo).Stamp(nun);
                nun["NotUnderstoodID"] = NewId("nun"); nun["NotUnderstoodTime"] = Time(); nun["From"] = "Translation";
                nun["Sentence"] = held.Tdo.DeepClone(); nun["Reason"] = ReasonOf(answer);
                outputs.Add((_nun, nun));
            }
        }
        if (Read(message, _auc) is { } rq && Auc.IsRequest(rq)) outputs.Add((_aucOut, Auc.Status(rq)));
        var from = message.Ports.TryGetValue(_source, out var raw) && !string.IsNullOrWhiteSpace(raw) ? (JsonNode.Parse(raw) is JsonValue v && v.TryGetValue<string>(out var s) ? s : raw) : null;
        if (Read(message, _tdo) is { } tdo && TextOf(tdo) is { Length: > 0 } sentence)
        {
            var session = Session.Of(tdo);
            var order = await OrderGoal.Of(_model, sentence, session);
            if (TurnTrace.Enabled) Console.WriteLine($"DIAGTRL sentence=[{sentence}] from=[{from}] order={(order is null ? "null" : "goal")}");
            if (order is null && AsksDomainAccess)
            {
                var id = NewId("onq");
                _asked[id] = (tdo, sentence, from);
                var query = new JsonObject { ["Header"] = "MMC-ONQ-V2.5", ["Mode"] = "RQ" };
                session.Stamp(query);
                query["OntologyQueryID"] = id; query["OntologyQueryTime"] = Time(); query["Part"] = "ActionsAndProcessActions"; query["Query"] = sentence;
                outputs.Add((_onqOut, query));
            }
            else if (order is null) outputs.Add((_notOrder, tdo));
            else
            {
                var goal = (JsonObject)order.Goal.DeepClone();
                if (from is not null && goal["Provenance"] is JsonObject provenance) provenance["SourceID"] = from;
                outputs.Add((_goal, goal));
            }
        }
        return Give(message, outputs);
    }
}
