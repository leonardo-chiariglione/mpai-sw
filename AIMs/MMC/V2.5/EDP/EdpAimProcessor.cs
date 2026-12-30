// NOTICE (third-party models and data). This source file is released under the BSD 3-Clause licence of this repository.
// The models and the databases it uses, and the data derived from them, are not part of it: each has its own licence, and some
// restrict use (for example to non-commercial research). Read THIRD-PARTY-NOTICES.md and the Terms of the AccessSources of the AIM.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using AIF.Controller;
using AIF.SharedStorage;

using Mpai.Core;
using Mpai.Core.OSD;

namespace Mpai.Mmc.Edp;

// MMC-EDP-V2.5 - Entity Dialogue Processing, as an AIF IAimProcessor.
//
// Composes the human's situational picture - what they said (Basic Text Object),
// its meaning (Text Descriptors), how they are (Personal Status), who they are
// (User ID), the scene's objects (Object IIDs), and the Basic Audio-Visual Scene
// (BMS) - together with the running Summary (dialogue memory), into a prompt for a
// local LLM (Ollama). It produces the Machine's response Text, the Machine's own
// Personal Status (how the machine chooses to present itself), and an updated
// Summary. The LLM is asked to return a small JSON block so the machine's Personal
// Status is structured enough to drive avatar rendering downstream.
//
// IN THE CAV (M3243 3.2): given the Offline Map, or an AMS-HCI Message, EDP holds
// the passenger's dialogue about where to go (CavDialogue): what the passenger says,
// understood against the places the map names, becomes an AMS-HCI Message to the
// AMS; what the AMS answers is told the passenger. Its state is the AIM's Private
// Storage.
public sealed class EdpAimProcessor : IAimProcessor
{
    private readonly string _instanceId;
    private readonly OllamaClient _llm;
    // THE DIALOGUE MEMORY IS NOT KEPT HERE. It arrives on the Summary input and
    // leaves, updated, on the EditedSummary output; the workflow carries it from
    // one turn to the next. This AIM is shared by every App and every client of a
    // Service, so nothing one person says may stay in it: a conversation's memory
    // belongs to that conversation, begins empty with it and ends with it.
    //
    // Bounded: only the last few exchanges are carried, because a small language
    // model given a long transcript loses the thread and breaks the reply format.
    private const int RecentExchanges = 6;

    private readonly string _summaryPort;    // MMC-SUM
    private readonly string _textPort;       // OSD-BTO
    private readonly string _descriptorsPort;// MMC-TDO
    private readonly string _psPort;         // MMC-EPS
    private readonly string _userIdPort;     // OSD-IID #1
    private readonly string _visualObjectIdsPort; // OSD-IID #2
    private readonly string _audioObjectIdsPort;  // OSD-IID #3
    private readonly string _bmsPort;        // OSD-BMS

    private readonly string _outTextPort;    // OSD-BTO
    private readonly string _outPsPort;      // MMC-EPS
    private readonly string _outSummaryPort; // MMC-SUM

    private readonly string _mapPort;        // OSD-BOO (the CAV's Offline Map)
    private readonly string _ahmInPort;      // CAV-AHM, from the AMS
    private readonly string _ahmOutPort;     // CAV-AHM, to the AMS
    private readonly ISharedStorage? _private;
    private string? _cavState;               // where no Private Storage is given
    private const string CavKey = "cav-dialogue";

    // WHO SPEAKS: the persona interacting with the person - MPAI as a Service when EDP runs
    // there, the CAV in the car. Given by the provider, which knows where EDP runs.
    private readonly string _persona;

    public EdpAimProcessor(string instanceId, OllamaClient llm, AimPortReader ports, ISharedStorage? privateStorage = null,
                           string persona = "MPAI as a Service", string avatarModel = "cav-avatar.glb")
    {
        _persona          = persona;
        _private          = privateStorage;
        _mapPort          = ports.InputOrDefault("OSD-BOO-V1.5", "");
        _ahmInPort        = ports.InputOrDefault("CAV-AHM-V2.0", "");
        _ahmOutPort       = ports.OutputOrDefault("CAV-AHM-V2.0", "");
        _instanceId       = instanceId;
        _llm              = llm;
        _summaryPort      = ports.Input("MMC-SUM-V2.5");
        _textPort         = ports.Input("OSD-BTO-V1.5");
        _descriptorsPort  = ports.Input("MMC-TDO-V2.5");
        _psPort           = ports.Input("MMC-EPS-V2.5");
        _userIdPort       = ports.InputOrDefault("OSD-IID-V1.5", 1, "");
        _visualObjectIdsPort = ports.InputOrDefault("OSD-IID-V1.5", 2, "");
        _audioObjectIdsPort  = ports.InputOrDefault("OSD-IID-V1.5", 3, "");
        _bmsPort          = ports.InputOrDefault("OSD-BMS-V1.5", "");
        _outTextPort      = ports.Output("OSD-BTO-V1.5");
        _outPsPort        = ports.Output("MMC-EPS-V2.5");
        _outSummaryPort   = ports.Output("MMC-SUM-V2.5", 1);

        // THE SECRETARY (PAF-VMS): an L3 with a second Summary output, the Output
        // Summary, and the Refined Text as its own input (#3). A Port that is not
        // there resolves to the one of its Data Type that is, hence the comparisons.
        var outputSummary = ports.OutputOrDefault("MMC-SUM-V2.5", 2, "");
        var refined       = ports.InputOrDefault("OSD-BTO-V1.5", 3, "");
        _secretary        = outputSummary.Length > 0 && outputSummary != _outSummaryPort;
        _outSummary2Port  = _secretary ? outputSummary : "";
        _refinedTextPort  = _secretary && refined != _textPort ? refined : "";
        _outModelPort     = _secretary ? ports.OutputOrDefault("OSD-B3O-V1.5", "") : "";
        _avatarModel      = avatarModel;

        // WITH FACTS (the Voice Command Interface): an L3 whose Refined Text is its own input (#3) and that is not the secretary. What arrives there is not a text of the
        // person: it is what an application did or did not do, told as the Response Hint, and the reply says it.
        _factsPort        = !_secretary && refined.Length > 0 && refined != _textPort ? refined : "";
        _knowledgePort    = ports.InputOrDefault("MMC-DKN-V2.5", "");
        _hciDataPort      = ports.OutputOrDefault("MMC-HMD-V2.5", "");
    }

    // DOMAIN KNOWLEDGE (MMC-DKN, 2026-11-27): what the application knows of its domain that is relevant to what the person said, retrieved by Domain Knowledge Retrieval
    // (MMC-DKR). EDP knows no application: what it may say of the domain is what it is told here. With the Port connected, what the person said is answered when the knowledge
    // retrieved for it has come (whichever comes first).
    private readonly string _knowledgePort;
    private Message? _waitingForKnowledge;
    // ONLY WHERE DOMAIN KNOWLEDGE COMES (N-79, 2026-12-06). The L3 of this AIM declares a Domain Knowledge Port since 2026-11-28, so every Module that uses it had its
    // dialogue held until Domain Knowledge came - also the Modules that connect nothing to that Port (MCA, AMC, CAS, CPS), whose Entity Dialogue Processing then never
    // answered. A turn waits for Domain Knowledge only once some has come on the Port: the application that gives it (CAV-HCI) gives it first, unasked.
    private bool _knowledgeCame;
    private string? _known;
    private string? _knownJson;          // that Domain Knowledge as it came on its Port (MMC-DKN JSON); _known is its text, as the model is given it
    private string? _knownThisTurn;      // the Domain Knowledge the answer of this turn was given from, as JSON: the Passenger Request its HCI Data records
    private readonly string _hciDataPort;
    private string? KnowledgeOf(Message message)
    {
        if (_knowledgePort.Length == 0 || !message.Ports.TryGetValue(_knowledgePort, out var json) || string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var k = System.Text.Json.Nodes.JsonNode.Parse(json);
            var items = (k?["Items"] as System.Text.Json.Nodes.JsonArray ?? []).OfType<System.Text.Json.Nodes.JsonObject>().Select(i => "- " + (string?)i["Text"]).ToList();
            var domain = (string?)k?["Domain"];
            return (domain is { Length: > 0 } ? domain + Environment.NewLine : "") + (items.Count == 0 ? "(nothing of the domain is relevant to this)" : string.Join(Environment.NewLine, items));
        }
        catch (System.Text.Json.JsonException) { return null; }
    }

    // ---- What the application acts on by itself -----------------------------------------------------------------------------------------------------------------------------
    // The application's knowledge may say, in its item "ActedOn", the References it now acts on and reports itself (space-separated; "A+B": only when both are named).
    private string[] _actedOn = [];

    // Whether what was retrieved for the sentence names (Relevance 1) something the application acts on.
    private bool ActedOn(string? retrieved)
    {
        if (_actedOn.Length == 0 || retrieved is null) return false;
        try
        {
            var named = (JsonNode.Parse(retrieved)?["Items"] as JsonArray ?? []).OfType<JsonObject>().Where(i => (double?)i["Relevance"] >= 1)
                        .Select(i => (string?)i["Reference"]).OfType<string>().ToHashSet();
            return _actedOn.Any(a => a.Split('+').All(named.Contains));
        }
        catch (JsonException) { return false; }
    }

    // ---- News: Domain Knowledge given unasked (N-70) ---------------------------------------------------------------------------------------------------------------------
    // The application's Domain Knowledge as it was last given unasked, by its DomainKnowledgeID: ItemID -> Text.
    private readonly Dictionary<string, Dictionary<string, string>> _unaskedSeen = new();

    // Domain Knowledge given unasked: no item carries a Relevance (a retrieval for what the person said gives each item its Relevance).
    private static JsonObject? Unasked(string json)
    {
        try
        {
            if (JsonNode.Parse(json) is not JsonObject k) return null;
            var items = (k["Items"] as JsonArray ?? []).OfType<JsonObject>().ToList();
            return items.Any(i => i.ContainsKey("Relevance")) ? null : k;
        }
        catch (JsonException) { return null; }
    }

    // The names in a text: its words written with a capital that are not the first of a sentence and have no digit.
    public static IEnumerable<string> NamesIn(string text)
    {
        foreach (var sentence in System.Text.RegularExpressions.Regex.Split(text, @"(?<=[.!?:;])\s+"))
        {
            var words = System.Text.RegularExpressions.Regex.Matches(sentence, @"[\p{L}\p{N}]+").Select(m => m.Value).ToList();
            for (var i = 1; i < words.Count; i++)
                if (char.IsUpper(words[i][0]) && !words[i].Any(char.IsDigit)) yield return words[i];
        }
    }

    // WHAT IS NEW, SAID ONCE: the items added or changed since this Domain Knowledge was last given. Said in the words of the items - the language model only makes them a sentence
    // or two; it is told to add nothing. Nothing new, or the first time it is given: nothing is said.
    private Message News(Message message, JsonObject given)
    {
        var none = new Message { MessageId = message.MessageId, MessageType = message.MessageType, Ports = new Dictionary<string, string>() };
        var id = (string?)given["DomainKnowledgeID"] ?? "";
        var now = new Dictionary<string, string>();
        foreach (var i in (given["Items"] as JsonArray ?? []).OfType<JsonObject>())
            if ((string?)i["ItemID"] is { Length: > 0 } item && (string?)i["Text"] is { Length: > 0 } text) now[item] = text;
        if ((given["Items"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(i => (string?)i["ItemID"] == "ActedOn") is { } acted)
            _actedOn = ((string?)acted["Reference"] ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var first = !_unaskedSeen.TryGetValue(id, out var before);
        _unaskedSeen[id] = now;
        if (first) return none;
        var news = now.Where(kv => !before!.TryGetValue(kv.Key, out var was) || was != kv.Value).Select(kv => kv.Value).ToList();
        if (news.Count == 0) return none;

        const char Nl = (char)10;
        // WHAT IS TO BE SAID AS IT IS (2026-12-30): an item whose ItemID ends in "/said" carries the very words; where such items are news, they are the whole message and no language model words it
        var asItIs = now.Where(kv => kv.Key.EndsWith("/said", StringComparison.Ordinal) && (!before!.TryGetValue(kv.Key, out var had) || had != kv.Value)).Select(kv => kv.Value).ToList();
        var system =
            $"You are {_persona}, a courteous conversational machine. Something has just changed in what you are part of, and you tell the person aloud, without being asked. " +
            "Say it in one or two short, plain sentences, from the facts given and nothing else: never add a place, a time, a distance or a fact that is not in them; say the numbers as they are, rounded as a person would say them. " +
            "Never mention identifiers, items, lists, JSON or the system. Return only what you say, as plain text.";
        var prompt = new StringBuilder();
        if ((string?)given["Domain"] is { Length: > 0 } domain) prompt.AppendLine("What this is about: " + domain);
        prompt.AppendLine("What is new:");
        foreach (var n in news) prompt.AppendLine("- " + n);
        string reply;
        if (asItIs.Count > 0) { news = asItIs; reply = string.Join(" ", asItIs); }
        else try { reply = _llm.ChatAsync(system, prompt.ToString()).GetAwaiter().GetResult().Trim(); }
        catch (Exception ex) { AimLog.Write(_instanceId, $"[news] the language model did not answer ({ex.Message}): the facts are said as they are"); reply = string.Join(" ", news); }
        if (reply.Length == 0) reply = string.Join(" ", news);
        // NO NAME LOST (2026-12-05): "The car has arrived at the Central Station." was said "It has arrived." - the place, what the news is about, gone. A word of the facts written
        // with a capital and not first in its sentence (a name: Central Station, Hospital), and without digits (identifiers are not said), must be in what is said; if one is
        // missing, the facts are said as they are.
        var lost = news.SelectMany(NamesIn).Distinct(StringComparer.OrdinalIgnoreCase).Where(n => reply.IndexOf(n, StringComparison.OrdinalIgnoreCase) < 0).ToList();
        if (lost.Count > 0)
        {
            AimLog.Write(_instanceId, $"[news] the language model left out {string.Join(", ", lost)}: the facts are said as they are");
            reply = string.Join(" ", news);
        }
        var memory = (Read<Summary>(message, _summaryPort)?.Text() ?? "").Split(Nl, StringSplitOptions.RemoveEmptyEntries).ToList();
        memory.Add(_persona + ": " + reply.Replace(Nl, ' ').Trim());
        while (memory.Count > RecentExchanges * 2) memory.RemoveAt(0);
        return new Message
        {
            MessageId = message.MessageId, MessageType = message.MessageType,
            Ports = new Dictionary<string, string>
            {
                [_outTextPort] = MpaiJson.ToJson(BasicTextObject.FromText(reply)),
                [_outSummaryPort] = MpaiJson.ToJson(Summary.Of(string.Join(Nl, memory)))
            }
        };
    }

    private readonly string _factsPort;         // OSD-BTO #3: the Response Hint an application's response comes to
    private string? _heard;                     // what the person last said, until the Response Hint about it comes

    // ---- The Virtual Meeting Secretary --------------------------------------------
    private readonly bool _secretary;
    private readonly string _outSummary2Port;   // MMC-SUM #2: the Summary out of the Module
    private readonly string _refinedTextPort;   // OSD-BTO #3: the Refined Text, from NLU
    private readonly string _outModelPort;      // OSD-B3O: the secretary's Avatar Model
    private readonly string _avatarModel;       // its ID: the model the User Agent has

    // A participant who says the word speaks to the secretary.
    private static readonly System.Text.RegularExpressions.Regex Addressed =
        new(@"\bsecretary\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public string InstanceId => _instanceId;

    public System.Threading.Tasks.Task<Message> ProcessAsync(Message message)
    {
        if (_secretary) return System.Threading.Tasks.Task.FromResult(Secretary(message));
        if (Cav(message) is { } cav) return System.Threading.Tasks.Task.FromResult(cav);
        // WITH FACTS (the Voice Command Interface): what an application did, or why it did not, arrives as the Refined Text; the reply says it. What the person said
        // arrives before, on its own, and is kept until the Response Hint comes (it may come after the application has done what was asked): it is the dialogue's, and it ends
        // with the reply. A text of the person alone is nothing to answer yet.
        if (_factsPort.Length > 0)
        {
            var said = ReadText(message, _textPort);
            if (!string.IsNullOrWhiteSpace(said)) _heard = said;
            if (ReadText(message, _factsPort) is not { } facts)
                return System.Threading.Tasks.Task.FromResult(new Message { MessageId = message.MessageId, MessageType = message.MessageType, Ports = new Dictionary<string, string>() });
            var heardNow = _heard;
            _heard = null;
            return System.Threading.Tasks.Task.FromResult(Facts(message, facts, heardNow));
        }
        if (_knowledgePort.Length > 0)
        {
            var knowledge = KnowledgeOf(message);
            if (message.Ports.TryGetValue(_knowledgePort, out var k) && !string.IsNullOrWhiteSpace(k)) _knowledgeCame = true;
            var spoken = ReadText(message, _textPort);
            // DOMAIN KNOWLEDGE WITH NOTHING SAID (N-70, 2026-12-04): what the application gives of itself, unasked (its items carry no Relevance: they are not retrieved for what the
            // person said), is not an answer to keep for the next turn. What changed in it since the last time is news, said once; the first time, nothing is new.
            if (knowledge is not null && string.IsNullOrWhiteSpace(spoken) && _waitingForKnowledge is null && Unasked(message.Ports[_knowledgePort]) is { } given)
                return System.Threading.Tasks.Task.FromResult(News(message, given));
            if (knowledge is not null) { _known = knowledge; _knownJson = message.Ports.GetValueOrDefault(_knowledgePort); }
            if (!string.IsNullOrWhiteSpace(spoken) && _known is null && _knowledgeCame) { _waitingForKnowledge = message; return System.Threading.Tasks.Task.FromResult(new Message { MessageId = message.MessageId, MessageType = message.MessageType, Ports = new Dictionary<string, string>() }); }
            if (string.IsNullOrWhiteSpace(spoken))
            {
                if (_waitingForKnowledge is not { } waiting || _known is null)
                    return System.Threading.Tasks.Task.FromResult(new Message { MessageId = message.MessageId, MessageType = message.MessageType, Ports = new Dictionary<string, string>() });
                message = waiting with { MessageId = message.MessageId };
                _waitingForKnowledge = null;
            }
        }
        string? userText = ReadText(message, _textPort);
        // A message that carries no text but something else - the geometry of a scene, say - is context, not words: nothing is said to it. An empty message is the error.
        if (userText is null)
            return System.Threading.Tasks.Task.FromResult(
                message.Ports.Values.Any(v => !string.IsNullOrWhiteSpace(v))
                    ? new Message { MessageId = message.MessageId, MessageType = message.MessageType, Ports = new Dictionary<string, string>() }
                    : Message.Error(message.MessageId, _instanceId, "no Text Object on input port"));

        // NO WORDS - a sound, a silence - IS NOTHING SAID: no reply, and the
        // conversation's memory goes on as it came in.
        if (string.IsNullOrWhiteSpace(userText))
            return System.Threading.Tasks.Task.FromResult(new Message
            {
                MessageId = message.MessageId,
                MessageType = message.MessageType,
                Ports = new Dictionary<string, string>
                {
                    [_outSummaryPort] = MpaiJson.ToJson(Summary.Of(Read<Summary>(message, _summaryPort)?.Text() ?? ""))
                }
            });

        // AN ORDER THE APPLICATION CARRIES OUT AND REPORTS ITSELF (2026-12-29): nothing is said of it here - the application's words come as news. The sentence is remembered.
        if (_known is not null && ActedOn(_knownJson))
        {
            _known = null;
            var kept = (Read<Summary>(message, _summaryPort)?.Text() ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).Append("User: " + userText.Replace('\n', ' ').Trim())
                       .TakeLast(RecentExchanges * 2);
            return System.Threading.Tasks.Task.FromResult(new Message
            {
                MessageId = message.MessageId, MessageType = message.MessageType,
                Ports = new Dictionary<string, string> { [_outSummaryPort] = MpaiJson.ToJson(Summary.Of(string.Join("\n", kept))) }
            });
        }

        var psIn        = Read<EntityPersonalStatus>(message, _psPort);   // MMC-EPS in (may be absent)
        bool affect     = psIn is not null;                               // EPS in -> affect path; else plain
        string userStatus = affect ? VerbalisePersonalStatus(psIn) : "";
        string userId     = ReadInstanceLabel(message, _userIdPort);
        string sceneClause = VerbaliseScene(message);
        var memory = (Read<Summary>(message, _summaryPort)?.Text() ?? "")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
        while (memory.Count > RecentExchanges * 2) memory.RemoveAt(0);
        string summaryIn   = string.Join("\n", memory);   // the memory the workflow carried in

        // System prompt. EDP INPUT->OUTPUT RULE: the machine produces a Personal
        // Status ONLY when a Personal Status was provided as input. With no EPS in
        // (e.g. anonymous dialogue), we neither ask the LLM for affect nor emit a
        // machine EPS - the avatar renders neutrally.
        // THE DATE AND THE TIME (2026-11-18): the language model has no clock; asked what day it was, it made one up ("the first day of the month") and kept to it.
        // It is told them, as a person would be, and told not to invent what it does not know.
        var now = DateTime.Now;
        string today = $"Today is {now.ToString("dddd d MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-GB"))} and the time is {now:HH:mm}. " +
                       "If you do not know something, say that you do not know: never make up facts. ";
        string system = affect
            ? $"You are {_persona}, a courteous conversational machine holding a face-to-face " +
              "conversation with a person. Reply naturally and briefly to what the person said. " + today +
              "Adapt your TONE to be appropriate and empathetic to how the person seems to feel, " +
              "but NEVER mention, describe, name, or refer to their emotion, mood, feelings, or " +
              "personal status - just respond naturally to what they say. " +
              "Then choose how YOU present yourself. " +
              "Return ONLY a compact JSON object with these exact keys: " +
              "\"response\" (your spoken reply as a short plain string - no labels, no JSON inside it), " +
              "\"emotion\" (one of HAPPINESS, CALMNESS, SADNESS, ANGER, FEAR, NEUTRAL), " +
              "\"attitude\" (one of respectful, friendly, confident, neutral), " +
              "\"summary\" (a one-sentence updated running summary). " +
              "Output ONLY the JSON object and nothing else - no code fences, no prose before or after."
            : $"You are {_persona}, a courteous conversational machine holding a face-to-face " +
              "conversation with a person. Reply naturally and briefly to what the person said. " + today +
              "Return ONLY your spoken reply as plain text - no JSON, no labels, no commentary.";

        var prompt = new StringBuilder();
        prompt.Append("Please respond to the following Text provided by the user");
        if (!string.IsNullOrWhiteSpace(userId)) prompt.Append($" with ID {userId}");
        if (!string.IsNullOrWhiteSpace(sceneClause))
            prompt.Append($", who is located in a scene populated by {sceneClause}");
        prompt.AppendLine(".");
        // The user's affect conditions TONE only - given to the model as private
        // guidance, never to be echoed or named in the reply.
        if (!string.IsNullOrWhiteSpace(userStatus))
            prompt.AppendLine($"(Private tone guidance - do NOT mention this to the user: they currently seem {userStatus}. Respond with matching empathy, without ever naming their state.)");
        if (!string.IsNullOrWhiteSpace(summaryIn))
            prompt.AppendLine($"The conversation so far: {summaryIn}");
        if (_known is { } known)
        {
            prompt.AppendLine("What you know of the domain of this conversation - answer from it, and never name a place, a thing or a fact of the domain that is not in it:");
            prompt.AppendLine(known);
            _knownThisTurn = _knownJson;
            _known = null;
        }
        prompt.AppendLine($"Text: \"{userText}\"");

        string reply;
        try
        {
            reply = _llm.ChatAsync(system, prompt.ToString()).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            return System.Threading.Tasks.Task.FromResult(
                Message.Error(message.MessageId, _instanceId, $"LLM call failed (is Ollama running?): {ex.Message}"));
        }

        // Determine the spoken response (and, in the affect path, the machine EPS).
        string responseText;
        EntityPersonalStatus? machinePs = null;
        if (affect)
        {
            var (rt, emotion, attitude, _) = ParseReply(reply, userText);
            responseText = rt;
            // What the model chose - the only place it can be seen.
            var raw = reply.Replace('\n', ' ').Trim();
            // The words of the dialogue are the person's: in the log only with diagnostics on.
            Console.WriteLine($"[MMC-EDP-V2.5] emotion {emotion}, attitude {attitude}" + (MpaiDiag.Enabled
                              ? "; model said: " + (raw.Length > 200 ? raw[..200] + "..." : raw) : ""));
            machinePs = MachinePersonalStatus(emotion, attitude);
            MpaiDiag.Emotion("EDP", $"told \"{userStatus}\" -> chose {emotion} ({machinePs.TextPersonalStatus?.TextEmotion?.Category} " +
                $"{machinePs.TextPersonalStatus?.TextEmotion?.Degree:0.0}), attitude {attitude}; the model said: {raw}");
        }
        else
        {
            responseText = reply.Trim();   // plain text; no JSON, no affect
        }

        var machineText = BasicTextObject.FromText(responseText);
        // The memory goes back out with this exchange added, one line per turn.
        memory.Add("User: " + userText.Replace('\n', ' ').Trim());
        memory.Add("CAV: " + responseText.Replace('\n', ' ').Trim());
        while (memory.Count > RecentExchanges * 2) memory.RemoveAt(0);
        var editedSummary = Summary.Of(string.Join("\n", memory));

        var ports = new Dictionary<string, string>
        {
            [_outTextPort]    = MpaiJson.ToJson(machineText),
            [_outSummaryPort] = MpaiJson.ToJson(editedSummary)
        };
        if (machinePs is not null)                       // EPS out ONLY if EPS was in
            ports[_outPsPort] = MpaiJson.ToJson(machinePs);
        // HCI DATA (MMC-HMD-V2.5, 2026-11-28): the record of this turn, for HCI Memory - what the person said and what was answered, with the Personal Status of each (a neutral
        // one where none is known) and the Passenger Request the answer was given from. Given where the L3 has the Port.
        if (_hciDataPort.Length > 0)
        {
            var neutral = MachinePersonalStatus("NEUTRAL", "neutral");
            var record = new JsonObject
            {
                ["Header"] = "MMC-HMD-V2.5",
                ["UserText"] = JsonNode.Parse(MpaiJson.ToJson(BasicTextObject.FromText(userText))),
                ["UserPersonalStatus"] = JsonNode.Parse(MpaiJson.ToJson(psIn ?? neutral)),
                ["MachineText"] = JsonNode.Parse(MpaiJson.ToJson(machineText)),
                ["MachinePersonalStatus"] = JsonNode.Parse(MpaiJson.ToJson(machinePs ?? neutral))
            };
            try { if (_knownThisTurn is { } asked && JsonNode.Parse(asked) is JsonObject request) record["PassengerRequest"] = request; } catch (JsonException) { }   // not Domain Knowledge: not recorded
            ports[_hciDataPort] = record.ToJsonString();
        }
        _knownThisTurn = null;

        return System.Threading.Tasks.Task.FromResult(new Message
        {
            MessageId = message.MessageId,
            MessageType = message.MessageType,
            Ports = ports
        });
    }

    // THE REPLY TO THE RESPONSE HINT. The Response Hint - what the application did, what it did not and why, or what it needs from the person - are said to the person in a word or two, as
    // they are: this AIM adds nothing, and knows nothing of the application. The text the person said, if it is there, tells what they asked.
    private Message Facts(Message message, string facts, string? heard)
    {
        const char Nl = (char)10;
        var memory = (Read<Summary>(message, _summaryPort)?.Text() ?? "").Split(Nl, StringSplitOptions.RemoveEmptyEntries).ToList();
        while (memory.Count > RecentExchanges * 2) memory.RemoveAt(0);

        var system =
            $"You are {_persona}, a courteous conversational machine. A person talks to an application by voice, and you tell them aloud what happened. " +
            "Say in one or two short, plain sentences what the Response Hint says: what was done, what was not and why, or what you need from the person (a number, a name). " +
            "If the Response Hint says no command was formed, say what you understood the person wanted and what is missing or why this cannot be done here, helpfully; never say that the person did not send a command. "+
            "In the Response Hint, \"on X\" means the object or scene named X: say its name, and say a list as a list of names; if nothing is stored, say so plainly. "+
            "Use only the Response Hint: add nothing. Say names and numbers as they are in the Response Hint. Never mention JSON, commands, schemas or errors of the system. " +
            "Return only what you say, as plain text.";
        var prompt = new StringBuilder();
        if (memory.Count > 0) prompt.AppendLine("The conversation so far: " + string.Join(Nl, memory));
        if (!string.IsNullOrWhiteSpace(heard)) prompt.AppendLine($"What the person said: \"{heard}\"");
        prompt.AppendLine($"Response Hint: {facts}");

        string reply;
        // A Response Hint that is already what is to be said is said as it is: no language model is asked.
        if (facts.StartsWith("SAY: ", StringComparison.Ordinal))
        {
            // several Response Hints that came together are said one after the other, each as it is: the mark is never said (2026-11-25: "Done: ... SAY: I could not ...")
            reply = string.Join(" ", facts.Split("SAY: ", StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).Where(p => p.Length > 0));
            if (!string.IsNullOrWhiteSpace(heard)) memory.Add("User: " + heard.Replace(Nl, ' ').Trim());
            memory.Add(_persona + ": " + reply.Replace(Nl, ' ').Trim());
            while (memory.Count > RecentExchanges * 2) memory.RemoveAt(0);
            return new Message
            {
                MessageId = message.MessageId, MessageType = message.MessageType,
                Ports = new Dictionary<string, string>
                {
                    [_outTextPort] = MpaiJson.ToJson(BasicTextObject.FromText(reply)),
                    [_outSummaryPort] = MpaiJson.ToJson(Summary.Of(string.Join(Nl, memory)))
                }
            };
        }
        var timer = System.Diagnostics.Stopwatch.StartNew();
        try { reply = _llm.ChatAsync(system, prompt.ToString()).GetAwaiter().GetResult().Trim(); AimLog.Write(_instanceId, $"[timing] dialogue language model: {timer.ElapsedMilliseconds} ms"); }
        catch (Exception ex)
        {
            return Message.Error(message.MessageId, _instanceId, $"LLM call failed (is Ollama running?): {ex.Message}");
        }

        if (!string.IsNullOrWhiteSpace(heard)) memory.Add("User: " + heard.Replace(Nl, ' ').Trim());
        memory.Add(_persona + ": " + reply.Replace(Nl, ' ').Trim());
        while (memory.Count > RecentExchanges * 2) memory.RemoveAt(0);
        return new Message
        {
            MessageId = message.MessageId,
            MessageType = message.MessageType,
            Ports = new Dictionary<string, string>
            {
                [_outTextPort] = MpaiJson.ToJson(BasicTextObject.FromText(reply)),
                [_outSummaryPort] = MpaiJson.ToJson(Summary.Of(string.Join(Nl, memory)))
            }
        };
    }

    // THE VIRTUAL MEETING SECRETARY. Each utterance of a participant arrives with the
    // Summary that Summary Creation made of the meeting so far, the utterance added.
    // The Summary goes back to Summary Creation (Edited Summary) and out of the Module
    // (Output Summary). Only when the utterance names the secretary does it answer -
    // from the Summary, with the language model - giving its Text, its Personal
    // Status and its Avatar Model, of which Personal Status Display forms the VMS
    // Portable Avatar; asked to record something, it adds a note to the Summary.
    // Without the language model the secretary keeps the Summary and says nothing.
    private Message Secretary(Message message)
    {
        var summary = Read<Summary>(message, _summaryPort)?.Text() ?? "";
        var said = (_refinedTextPort.Length > 0 ? ReadText(message, _refinedTextPort) : null) ?? ReadText(message, _textPort) ?? "";
        var ports = new Dictionary<string, string>();

        if (Addressed.IsMatch(said))
        {
            var system =
                "You are the secretary of a meeting held by avatars. You keep its Summary: one line per " +
                "utterance, \"Who (how they felt): what they said\". A participant has just spoken to you. " +
                "Answer briefly, from the Summary only, what they ask; if they ask you to record, note or " +
                "minute something, say that you did. Return ONLY a compact JSON object with these keys: " +
                "\"response\" (your spoken reply, a short plain string), " +
                "\"emotion\" (one of HAPPINESS, CALMNESS, SADNESS, ANGER, FEAR, NEUTRAL), " +
                "\"attitude\" (one of respectful, friendly, confident, neutral), " +
                "\"note\" (what to add to the Summary as the secretary's note, or an empty string).";
            var prompt = $"The Summary of the meeting so far:\n{summary}\n\nWhat was said to you: \"{said}\"";
            try
            {
                var raw = _llm.ChatJsonAsync(system, prompt).GetAwaiter().GetResult();
                var (response, emotion, attitude, _) = ParseReply(raw, said);
                var note = NoteOf(raw);
                if (!string.IsNullOrWhiteSpace(note))
                    summary = (summary.Length == 0 ? "" : summary + "\n") + "Secretary's note: " + note.Replace('\n', ' ').Trim();
                // The Text last: written in this order, the Avatar Model and the
                // Personal Status are waiting when the Text sets Personal Status
                // Display going, on a Module that runs continuously.
                if (!string.IsNullOrWhiteSpace(response))
                {
                    if (_outModelPort.Length > 0)
                        ports[_outModelPort] = MpaiJson.ToJson(new Basic3DModelObject { Basic3DModelObjectID = _avatarModel });
                    ports[_outPsPort] = MpaiJson.ToJson(MachinePersonalStatus(emotion, attitude));
                    ports[_outTextPort] = MpaiJson.ToJson(BasicTextObject.FromText(response));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MMC-EDP-V2.5] the secretary could not answer (is Ollama running?): {ex.Message}");
            }
        }

        var edited = MpaiJson.ToJson(Summary.Of(summary));
        ports[_outSummaryPort] = edited;
        ports[_outSummary2Port] = edited;
        return new Message { MessageId = message.MessageId, MessageType = message.MessageType, Ports = ports };
    }

    private static string? NoteOf(string reply)
    {
        try
        {
            return FirstBalancedObject(StripFences(reply)) is { } obj && JsonNode.Parse(obj)?["note"] is JsonValue v
                   && v.TryGetValue<string>(out var note) ? note : null;
        }
        catch { return null; }
    }

    // THE CAV'S DIALOGUE: null where this is not one - no map, no AMS-HCI Message,
    // no dialogue begun.
    private Message? Cav(Message message)
    {
        string? Port(string key) => key.Length > 0 && message.Ports.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v : null;
        var map = Port(_mapPort);
        var ahm = Port(_ahmInPort);
        var saved = LoadCav();
        if (map is null && ahm is null && saved is null) return null;

        var state = CavDialogue.Load(saved);
        var dialogue = new CavDialogue((system, user) => _llm.ChatJsonAsync(system, user));
        var replies = new List<string>();
        JsonObject? toAms = null;
        if (map is not null)
        {
            state.Places = CavDialogue.PlacesOf(JsonNode.Parse(map)!, out var mapId);
            state.MapId = mapId;
        }
        if (ahm is not null && dialogue.Told(JsonNode.Parse(ahm)!, state) is { } told) replies.Add(told);
        var text = ReadText(message, _textPort);
        if (!string.IsNullOrWhiteSpace(text))
        {
            try
            {
                var (reply, send) = dialogue.HeardAsync(text, state).GetAwaiter().GetResult();
                replies.Add(reply);
                toAms = send;
            }
            catch (Exception ex)
            {
                return Message.Error(message.MessageId, _instanceId, $"LLM call failed (is Ollama running?): {ex.Message}");
            }
        }
        SaveCav(CavDialogue.Save(state));

        var ports = new Dictionary<string, string>();
        if (replies.Count > 0) ports[_outTextPort] = MpaiJson.ToJson(BasicTextObject.FromText(string.Join(" ", replies)));
        if (toAms is not null && _ahmOutPort.Length > 0) ports[_ahmOutPort] = toAms.ToJsonString();
        if (Port(_summaryPort) is { } summary) ports[_outSummaryPort] = summary;
        return new Message { MessageId = message.MessageId, MessageType = message.MessageType, Ports = ports };
    }

    private string? LoadCav()
    {
        if (_private is null) return _cavState;
        return _private.MPAI_AIFM_SharedStorage_Exists(CavKey) ? Encoding.UTF8.GetString(_private.MPAI_AIFM_SharedStorage_Get(CavKey)) : null;
    }

    private void SaveCav(string state)
    {
        if (_private is null) _cavState = state;
        else _private.MPAI_AIFM_SharedStorage_Put(CavKey, Encoding.UTF8.GetBytes(state));
    }

    // Verbalise the user's Personal Status into a natural phrase for the prompt,
    // e.g. "happy (face), calm (voice), respectful (words)".
    private static string VerbalisePersonalStatus(EntityPersonalStatus? eps)
    {
        if (eps is null) return "";
        var parts = new List<string>();
        void Add(string? cat, string? gen, string modality)
        {
            var label = gen ?? cat;
            if (!string.IsNullOrWhiteSpace(label)) parts.Add($"{label} ({modality})");
        }
        Add(eps.TextPersonalStatus?.TextEmotion?.Category, eps.TextPersonalStatus?.TextEmotion?.GeneralAdjectival, "words");          // typed words carry only this and the attitude
        Add(eps.TextPersonalStatus?.TextSocialAttitude?.Category, eps.TextPersonalStatus?.TextSocialAttitude?.GeneralAdjectival, "words");
        Add(eps.SpeechPersonalStatus?.SpeechEmotion?.Category, eps.SpeechPersonalStatus?.SpeechEmotion?.GeneralAdjectival, "voice");
        Add(eps.FacePersonalStatus?.FaceEmotion?.Category, eps.FacePersonalStatus?.FaceEmotion?.GeneralAdjectival, "face");
        return string.Join(", ", parts);
    }

    // Verbalise the scene per the template: the visual objects and (if identified)
    // the audio objects populating it, each named by its Instance Identifier (its
    // type) and, when the Basic AV Scene is present, located at its spatial attitude.
    // Aligned audio+visual objects (the same entity seen and heard) are described
    // jointly. When no objects are identified, returns "".
    private string VerbaliseScene(Message message)
    {
        var visual = ReadIdList(message, _visualObjectIdsPort);
        var audio  = ReadIdList(message, _audioObjectIdsPort);
        if (visual.Count == 0 && audio.Count == 0) return "";

        bool haveScene = message.Ports.ContainsKey(_bmsPort) &&
                         !string.IsNullOrWhiteSpace(message.Ports[_bmsPort]);
        string located = haveScene ? " located at their respective spatial attitudes in the scene" : "";

        var clauses = new List<string>();
        if (visual.Count > 0)
            clauses.Add($"the following visual objects{located}: {string.Join(", ", visual.Select(DescribeType))}");
        if (audio.Count > 0)
            clauses.Add($"the following audio objects{located}: {string.Join(", ", audio.Select(DescribeType))}");
        // (Aligned audio+visual objects would be merged into joint descriptions when the
        //  BMS AlignedMMObjects declares them; the app supplies the alignment.)
        return string.Join(", and ", clauses);
    }

    // Describe an object's type from its Instance Identifier, hedging when the
    // identification is uncertain - a low top confidence, or two leading candidates
    // of similar confidence ("possibly a person, or perhaps a mannequin").
    private static string DescribeType(InstanceIdentifier iid)
    {
        var cands = (iid.InstanceIdentifierData ?? new List<InstanceCandidate>())
            .Where(c => !string.IsNullOrWhiteSpace(c.InstanceLabel))
            .OrderByDescending(c => c.LabelConfidenceLevel)
            .ToList();
        if (cands.Count == 0) return "an unidentified object";

        var top = cands[0];
        double topConf = top.LabelConfidenceLevel;
        if (cands.Count >= 2)
        {
            var second = cands[1];
            if (topConf < 0.5 || (topConf - second.LabelConfidenceLevel) < 0.15)
                return $"possibly {top.InstanceLabel}, or perhaps {second.InstanceLabel}";
        }
        if (topConf < 0.5) return $"possibly {top.InstanceLabel}";
        return top.InstanceLabel!;
    }

    // Read an OSD-IID port whose payload is a JSON array of Instance Identifiers
    // (the VII / ASI output list), or a single Instance Identifier, or empty.
    private static List<InstanceIdentifier> ReadIdList(Message message, string port)
    {
        var list = new List<InstanceIdentifier>();
        if (!message.Ports.TryGetValue(port, out var json) || string.IsNullOrWhiteSpace(json))
            return list;
        var trimmed = json.TrimStart();
        if (trimmed.StartsWith("["))
        {
            var arr = MpaiJson.FromJson<List<InstanceIdentifier>>(json);
            if (arr is not null) list.AddRange(arr);
        }
        else
        {
            var one = MpaiJson.FromJson<InstanceIdentifier>(json);
            if (one is not null) list.Add(one);
        }
        return list;
    }

    private static string? ReadText(Message message, string port)
    {
        if (!message.Ports.TryGetValue(port, out var json) || string.IsNullOrWhiteSpace(json)) return null;
        return MpaiJson.FromJson<BasicTextObject>(json)?.GetText();
    }

    private static string ReadInstanceLabel(Message message, string port)
    {
        if (!message.Ports.TryGetValue(port, out var json) || string.IsNullOrWhiteSpace(json)) return "";
        var iid = MpaiJson.FromJson<InstanceIdentifier>(json);
        return iid?.InstanceIdentifierData?.FirstOrDefault()?.InstanceLabel ?? "";
    }

    private static T? Read<T>(Message message, string port) where T : class
    {
        if (!message.Ports.TryGetValue(port, out var json) || string.IsNullOrWhiteSpace(json)) return null;
        return MpaiJson.FromJson<T>(json);
    }

    // Parse the LLM's JSON reply; fall back gracefully to plain text if it did not
    // return clean JSON.
    private static (string response, string emotion, string attitude, string summary) ParseReply(string reply, string userText)
    {
        string emotion = "NEUTRAL", attitude = "neutral", summary = "";
        string? response = null;

        var cleaned = StripFences(reply);
        var obj = FirstBalancedObject(cleaned);
        if (obj is not null)
        {
            try
            {
                using var doc = JsonDocument.Parse(obj);
                var root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    if (root.TryGetProperty("response", out var r) && r.ValueKind == JsonValueKind.String)
                        response = r.GetString();
                    if (root.TryGetProperty("emotion", out var e) && e.ValueKind == JsonValueKind.String)
                        emotion = e.GetString() ?? emotion;
                    if (root.TryGetProperty("attitude", out var a) && a.ValueKind == JsonValueKind.String)
                        attitude = a.GetString() ?? attitude;
                    if (root.TryGetProperty("summary", out var s) && s.ValueKind == JsonValueKind.String)
                        summary = s.GetString() ?? summary;
                }
            }
            catch { /* fall through to a safe reply below */ }
        }

        // A REPLY WHOSE JSON IS MALFORMED ELSEWHERE (2026-11-28): the small model at times leaves the other values unquoted ("emotion": NEUTRAL) - the object does not parse,
        // but its "response" string is whole. It is taken, with the emotion and attitude where they can be read, rather than "could you say that again?".
        if (string.IsNullOrWhiteSpace(response))
        {
            var said = System.Text.RegularExpressions.Regex.Match(cleaned, "\"response\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            if (said.Success)
            {
                try { response = JsonSerializer.Deserialize<string>("\"" + said.Groups[1].Value + "\""); } catch { response = said.Groups[1].Value; }
                string? Bare(string key) => System.Text.RegularExpressions.Regex.Match(cleaned, $"\"{key}\"\\s*:\\s*\"?([A-Za-z]+)") is { Success: true } m ? m.Groups[1].Value : null;
                emotion = Bare("emotion")?.ToUpperInvariant() ?? emotion;
                attitude = Bare("attitude")?.ToLowerInvariant() ?? attitude;
            }
        }

        // The spoken channel must NEVER contain JSON. If we didn't get a clean
        // "response" string, use the non-JSON remainder of the model output; if
        // that still looks like JSON, use a safe neutral line.
        if (string.IsNullOrWhiteSpace(response))
        {
            var stripped = RemoveJsonBlocks(cleaned).Trim();
            response = LooksLikeJson(stripped) || string.IsNullOrWhiteSpace(stripped)
                ? "I'm sorry, could you say that again?"
                : stripped;
        }

        return (Sanitise(response!), emotion, attitude, summary);
    }

    // Remove ```json ... ``` (or ``` ... ```) fences, keeping the inner content.
    private static string StripFences(string s)
    {
        if (string.IsNullOrEmpty(s)) return s ?? "";
        s = System.Text.RegularExpressions.Regex.Replace(s, "```[a-zA-Z]*", "");
        return s.Replace("```", "").Trim();
    }

    // Return the first balanced {...} object substring, or null. Handles nested
    // braces and braces inside strings.
    private static string? FirstBalancedObject(string s)
    {
        int start = s.IndexOf('{');
        if (start < 0) return null;
        int depth = 0; bool inStr = false; bool esc = false;
        for (int i = start; i < s.Length; i++)
        {
            char c = s[i];
            if (inStr)
            {
                if (esc) esc = false;
                else if (c == '\\') esc = true;
                else if (c == '"') inStr = false;
                continue;
            }
            if (c == '"') { inStr = true; continue; }
            if (c == '{') depth++;
            else if (c == '}') { depth--; if (depth == 0) return s.Substring(start, i - start + 1); }
        }
        return null;
    }

    // Delete any balanced {...} blocks from the text (used to recover a plain-text
    // reply when the model wrapped everything, or added prose around JSON).
    private static string RemoveJsonBlocks(string s)
    {
        if (string.IsNullOrEmpty(s)) return s ?? "";
        string prev;
        do { prev = s; var obj = FirstBalancedObject(s); if (obj is null) break; s = s.Replace(obj, " "); }
        while (s != prev);
        return s;
    }

    private static bool LooksLikeJson(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return false;
        var t = s.TrimStart();
        return t.StartsWith("{") || t.StartsWith("[") ||
              System.Text.RegularExpressions.Regex.IsMatch(s, @"(?i)""?(response|emotion|attitude|summary)""?\s*:");
    }

    // Strip any emotion/attitude labels the model leaked into the spoken response.
    // A weak model sometimes appends its structured fields as prose ("... Emotion:
    // happy, Attitude: friendly"); those must drive the face, never be spoken.
    private static string Sanitise(string response)
    {
        if (string.IsNullOrWhiteSpace(response)) return response;
        // Cut off at the first occurrence of a leaked label.
        var cut = System.Text.RegularExpressions.Regex.Match(
            response,
            @"(?i)[\s,;.\-]*(emotion|attitude|summary)\s*[:=]",
            System.Text.RegularExpressions.RegexOptions.None);
        if (cut.Success) response = response.Substring(0, cut.Index);
        // Remove any stray trailing JSON-ish braces/quotes.
        response = response.Trim().Trim('{', '}', '[', ']', '"', ',', ' ');
        return response.Trim();
    }
    // Build the machine's Personal Status from the LLM's stated emotion + attitude.
    // Carried as a Text modality PS inside the Entity Personal Status; PAF-PDR will
    // de-multiplex it to speech/face/body for avatar rendering.
    private static EntityPersonalStatus MachinePersonalStatus(string emotion, string attitude)
    {
        FactorLabel emo = emotion.ToUpperInvariant() switch
        {
            // A small model does not always use the exact word it was given: the
            // words it uses instead for the same emotion are taken as that emotion.
            "HAPPINESS" or "HAPPY" or "JOY" or "JOYFUL" or "EXCITED" or "EXCITEMENT" or "DELIGHTED" or "CHEERFUL"
                        => FactorLabel.Of("HAPPINESS", "happy", null, 0.8),
            "SADNESS" or "SAD"
                        => FactorLabel.Of("SADNESS", "sad", null, 0.8),
            "ANGER" or "ANGRY"
                        => FactorLabel.Of("ANGER", "angry", null, 0.8),
            "FEAR" or "AFRAID" or "SCARED" or "FEARFUL"
                        => FactorLabel.Of("FEAR", "fearful/scared", null, 0.8),
            "CALMNESS" or "CALM"
                        => FactorLabel.Of("CALMNESS", "calm", null, 0.8),
            _           => FactorLabel.Of("CALMNESS", "calm", null, 0.5)
        };
        SocialAttitude? att = attitude.ToLowerInvariant() switch
        {
            "respectful" => SocialAttitude.Of(FactorLabel.Of("SOCIAL RANK", "respectful", null, 0.8)),
            "friendly"   => SocialAttitude.Of(FactorLabel.Of("ACCEPTANCE", "friendly", null, 0.8)),
            "confident"  => SocialAttitude.Of(FactorLabel.Of("SOCIAL DOMINANCE/CONFIDENCE", "confident", null, 0.8)),
            _            => null
        };
        return new EntityPersonalStatus
        {
            TextPersonalStatus = new TextPersonalStatus
            {
                TextEmotion        = Emotion.Of(emo),
                TextSocialAttitude = att
            },
            FacePersonalStatus = new FacePersonalStatus
            {
                FaceEmotion = Emotion.Of(emo)
            },
            SpeechPersonalStatus = new SpeechPersonalStatus
            {
                SpeechEmotion = Emotion.Of(emo)
            }
        };
    }
}
