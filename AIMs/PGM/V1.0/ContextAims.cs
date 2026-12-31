using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;

namespace Mpai.Pgm;

// PGM-CXT-V1.0 - Context Description. Takes what the User Agent acquired (Text, Speech, Audio, Visual Objects) and the Request of A-User Control, and gives the Context
// Descriptors. Of its Sub-AIMs, Audio Scene Enhancement (PGM-ASE) describes the audio scene (N-107); the speech is recognised (the recogniser is given); the descriptors of the visual
// scene and the User State are minimal valid Data - STUBS.
//
// WHERE THE RECOGNISED TEXT GOES. The words the human said or typed travel in the RecognisedText property of the Context Descriptors (PGM-CXD), a Basic Text Object.
public sealed class CxtAim : PgmAim
{
    private readonly string _audio, _visual, _text, _speech, _request, _domainIn, _historyIn, _descriptors, _domainOut, _historyOut, _response;
    private readonly ISpeechRecogniser? _recogniser;
    private JsonObject? _pendingRequest, _lastRequest;
    private string? _words, _seen;
    // Where the A-User is (the User Agent says so), and the turn that waits for the geometry asked of Domain Access.
    private (double X, double Y)? _at;
    private (string Query, JsonObject Cxd, JsonObject Response)? _located;
    // INTERACTION HISTORY (M3367, 2026-12-25): where the User Agent keeps it, what is said to the A-User and near it is written there as Turns, and "there" is the place last named in them.
    public const string HistorySetting = "Interaction.History";
    public bool KeepsHistory { get; init; }
    private (string Exchange, string Words, JsonObject Cxd, JsonObject Response, JsonObject Geometry)? _recalling;

    // "there" as a place ("go there", "what do they have there"), not "is there a show" or "there are".
    public static bool SaysThere(string words) => System.Text.RegularExpressions.Regex.IsMatch(words,
        @"(?<!\b(is|are|was|were)\s)\bthere\b(?!\s+(is|are|was|were|any|a|an)\b)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private JsonObject HistoryRequest(Session session, string said, bool read)
    {
        var q = new JsonObject { ["Header"] = "PGM-IHI-V1.0", ["Mode"] = "RQ" };
        session.Stamp(q);
        q["SourceAIM"] = "PGM-CXT-V1.0"; q["Subject"] = "context";
        q["ExchangeID"] = NewId("ihi"); q["ExchangeTime"] = Time();
        q["Write"] = new JsonArray(new JsonObject { ["Category"] = "Turns", ["Content"] = new JsonObject { ["Words"] = said } });
        if (read) q["Read"] = new JsonArray(new JsonObject { ["Category"] = "Turns" });
        return q;
    }
    private JsonObject? _watch;         // a Request of A-User Control to report an Audio Event (the Condition of a pending goal): answered when the event is heard

    // What it heard last (for a report): the Audio Event, the Basic Audio Object, why.
    public (string Class, string AudioID, string Why)? LastAudioEvent { get; private set; }

    // The Sub-AIM Audio Scene Enhancement (PGM-ASE), built from its own Metadata by the provider, and the Enhanced Audio Scene Descriptors it gave last (N-107).
    public AseAim? Ase { get; init; }
    public JsonObject? LastAudioScene { get; private set; }

    public CxtAim(string instanceId, AimPortReader ports, ISpeechRecogniser? recogniser = null) : base(instanceId, ports)
    {
        _recogniser = recogniser;
        _audio = In("OSD-BAO-V1.5"); _visual = In("OSD-BVO-V1.5"); _request = In(Auc.Cxt); _domainIn = In("PGM-DOM-V1.0"); _historyIn = In("PGM-IHI-V1.0");
        _text = In("OSD-BTO-V1.5"); _speech = In("OSD-BSO-V1.5");
        _descriptors = Out("PGM-CXD-V1.0"); _domainOut = Out("PGM-DOM-V1.0"); _historyOut = Out("PGM-IHI-V1.0"); _response = Out(Auc.Cxt);
    }

    private JsonObject? _soundCxd, _aseDomain, _aseHistory;

    // THE A-USER'S OWN PERSONA IS IN THE VISUAL SCENE (2026-12-31): the Visual Object that says where it is, as one Entity of the Enhanced Visual Scene Descriptors. Behaviour Planning reads from it
    // whether an order to walk was carried out. Nothing else is described of the visual scene yet.
    public const string Self = "A-User";
    private JsonObject? _self;
    private JsonObject WithSelf(JsonObject cxd)
    {
        if (_self is not null) ((JsonArray)cxd["EnhancedVisualSceneDescriptors"]!["Entities"]!).Add(new JsonObject
        {
            ["EntityID"] = Self, ["VSDItemID"] = (string?)_self["BasicVisualObjectID"] ?? Self, ["VisualObject"] = _self.DeepClone()
        });
        return cxd;
    }
    // Where the scene says the A-User's Persona is, or null.
    public static (double X, double Y)? PlaceOfSelf(JsonObject cxd) =>
        Space.Position((string?)(cxd["EnhancedVisualSceneDescriptors"]?["Entities"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(e => (string?)e["EntityID"] == Self)?["VisualObject"]?["DescrMetadata"]);

    // A BELL OR A KNOCK IS CONTEXT FOR WHOEVER WAITS FOR IT (an Execution at "when the bell rings"): heard without a watch of A-User Control's, it is given as Context Descriptors whose
    // audio entity is named for the class ("bell-<id>"). A watched event is answered as before.
    public override async Task<Message> ProcessAsync(Message message)
    {
        _soundCxd = _aseDomain = _aseHistory = null;
        // what Domain Access and Private Storage answer goes to Audio Scene Enhancement too, which takes what answers it
        if (Ase is not null && (Read(message, _domainIn) is not null || Read(message, _historyIn) is not null))
        {
            var answers = new Dictionary<string, string>();
            if (message.Ports.TryGetValue(_domainIn, out var d) && d.Length > 0) answers[Ase.InputKey("PGM-DOM-V1.0")] = d;
            if (message.Ports.TryGetValue(_historyIn, out var h) && h.Length > 0) answers[Ase.InputKey("PGM-IHI-V1.0")] = h;
            await Ase.ProcessAsync(new Message { Ports = answers });
        }
        var result = await ProcessCore(message);
        // its Requests to them (made only when A-User Control allows them) leave by the Ports of Context Description
        if (_aseDomain is not null && !result.Ports.ContainsKey(_domainOut)) result.Ports[_domainOut] = _aseDomain.ToJsonString();
        if (_aseHistory is not null && !result.Ports.ContainsKey(_historyOut)) result.Ports[_historyOut] = _aseHistory.ToJsonString();
        if (_soundCxd is not null && !result.Ports.ContainsKey(_descriptors)) result.Ports[_descriptors] = _soundCxd.ToJsonString();
        return result;
    }

    private async Task<Message> ProcessCore(Message message)
    {
        // What somebody other than the human said (a Speech Object that says who and what): reported to A-User Control, never taken for the human's words.
        if (Read(message, _speech) is { } others && (string?)others["DescrMetadata"] is { } who && who.StartsWith(OthersSpeech.SaidBy, StringComparison.Ordinal))
        {
            if (_lastRequest is null) return Give(message, []);
            var kept = KeepsHistory ? HistoryRequest(Session.Of(_lastRequest), who[OthersSpeech.SaidBy.Length..].Replace(OthersSpeech.Company, ""), false) : null;
            var heardResponse = Auc.Make(Auc.Cxt, Auc.Response, Session.Of(_lastRequest), Auc.IdOf(_lastRequest));
            heardResponse["Outcome"] = "achieved";
            heardResponse["GoalUnderstood"] = new JsonObject { ["Objective"] = "What was said to the A-User", ["Constraints"] = new JsonArray((JsonNode)who) };
            return Give(message, [(_response, heardResponse), (_historyOut, kept)]);
        }
        // what was kept, read back: the latest earlier Turn that names a place of the geometry says where "there" is
        if (_recalling is { } asked && Read(message, _historyIn) is { } history && (string?)history["Mode"] == "RS" && (string?)history["RequestID"] == asked.Exchange)
        {
            _recalling = null;
            var turns = (history["Items"] as JsonArray ?? []).Select(i => (string?)i?["Content"]?["Words"] ?? "").ToList();
            if (turns.Count > 0 && turns[^1] == asked.Words) turns.RemoveAt(turns.Count - 1);
            for (var n = turns.Count - 1; n >= 0; n--)
                if (Space.Named(asked.Geometry, turns[n]) is { Count: > 0 } named)
                {
                    asked.Cxd["DescrMetadata"] = $"{(string?)asked.Cxd["DescrMetadata"]}{ThereMark}{named[^1].Name}";
                    break;
                }
            return Give(message, [(_descriptors, asked.Cxd), (_response, asked.Response)]);
        }
        if (Read(message, _request) is { } rq && Auc.IsRequest(rq))
        {
            _lastRequest = rq;
            // A Request whose Goal names an Audio Event (in its Constraints) asks to be told when it is heard; any other is a turn of the dialogue.
            if (WatchedEvent(rq) is not null) _watch = rq; else _pendingRequest = rq;
        }
        // What was seen last: who, as the Visual Object says it ("Seen: Leo"); reported with the Audio Event.
        if (Read(message, _visual) is { } sight && (string?)sight["DescrMetadata"] is { } description && description.StartsWith("Seen: ", StringComparison.Ordinal)) _seen = description;
        if (Read(message, _visual) is { } own && Space.Position((string?)own["DescrMetadata"]) is { } position) (_at, _self) = (position, own);
        // SPATIAL AWARENESS (2026-12-08): the geometry has come from Domain Access - the Context Descriptors say where the A-User is and what is around it.
        if (_located is { } waiting && Read(message, _domainIn) is { } domain && (string?)domain["Mode"] == "RS" && (string?)domain["RequestID"] == waiting.Query)
        {
            _located = null;
            if (domain["LocationObject"] is JsonObject geometry && _at is { } at && Space.Describe(geometry, at.X, at.Y) is { Length: > 0 } around) waiting.Cxd["DescrMetadata"] = around;
            var said = WordsOf(waiting.Cxd) ?? "";
            var keep = KeepsHistory ? HistoryRequest(Session.Of(waiting.Response), said, SaysThere(said)) : null;
            if (keep?["Read"] is not null && domain["LocationObject"] is JsonObject places)
            {
                _recalling = ((string)keep["ExchangeID"]!, said, waiting.Cxd, waiting.Response, (JsonObject)places.DeepClone());
                return Give(message, [(_historyOut, keep)]);
            }
            return Give(message, [(_descriptors, waiting.Cxd), (_response, waiting.Response), (_historyOut, keep)]);
        }
        if (Read(message, _audio) is { } audio && AudioEvents.PcmOf(audio) is { } pcm)
        {
            // The Audio Event, from the Enhanced Audio Scene Descriptors of the Sub-AIM Audio Scene Enhancement (PGM-ASE) when the composite has it; else from the classifier directly.
            var id = (string?)audio["BasicAudioObjectID"] ?? NewId("bao");
            audio["BasicAudioObjectID"] = id;
            string cls, why; JsonObject? heardOutcome = null;
            if (Ase is not null)
            {
                var inputs = new Dictionary<string, string> { [Ase.InputKey("OSD-BAO-V1.5")] = audio.ToJsonString() };
                if ((_watch ?? _lastRequest) is { } scope) inputs[Ase.InputKey(Auc.Cxt)] = scope.ToJsonString();
                var ase = await Ase.ProcessAsync(new Message { Ports = inputs });
                LastAudioScene = Read(ase, Ase.OutputKey("OSD-EAD-V1.5"));
                heardOutcome = Read(ase, Ase.OutputKey(Auc.Cxt))?["AudioOutcome"] as JsonObject;
                (_aseDomain, _aseHistory) = (Read(ase, Ase.OutputKey("PGM-DOM-V1.0")), Read(ase, Ase.OutputKey("PGM-IHI-V1.0")));
            }
            else LastAudioScene = null;
            (cls, why) = AudioEvents.EventOf(LastAudioScene) ?? AudioEvents.Classify(pcm);
            // the scene of the sound: what Audio Scene Enhancement gave, or the one Audio Object
            JsonObject Heard(Session of) => WithSelf(Descriptors(of, new JsonObject { ["EntityID"] = cls.ToLowerInvariant() + "-" + id, ["ASDItemID"] = id, ["AudioObject"] = audio.DeepClone() }, LastAudioScene));
            LastAudioEvent = (cls, id, why);
            // a sound Audio Instance Identification has named (YAMNet: "dog-<id>", "music-<id>") is told as context too; one nobody could name, and silence, are not
            var named = (LastAudioScene?["Entities"] as JsonArray ?? []).Any(e => (string?)e?["EntityID"] is { } entity
                && !entity.StartsWith(AudioEvents.Other, StringComparison.OrdinalIgnoreCase) && !entity.StartsWith(AudioEvents.Silence, StringComparison.OrdinalIgnoreCase));
            if ((cls is AudioEvents.Bell or AudioEvents.Knock || named) && !(_watch is { } w0 && WatchedEvent(w0) == cls)) _soundCxd = Heard(Session.Of(audio));
            if (_watch is { } watch && WatchedEvent(watch) == cls)
            {
                _watch = null;
                var wsession = Session.Of(watch);
                var wcxd = Heard(wsession);
                var wresponse = Auc.Make(Auc.Cxt, Auc.Response, wsession, Auc.IdOf(watch));
                wresponse["Outcome"] = "achieved";
                wresponse["GoalUnderstood"] = new JsonObject
                {
                    ["Objective"] = (string?)watch["Goal"]?["Objective"] ?? "",
                    ["Constraints"] = new JsonArray((JsonNode)(BknAim.AudioEventPrefix + cls), (JsonNode)("Heard: " + id + " (" + why + ")"))
                };
                if (_seen is not null) ((JsonArray)wresponse["GoalUnderstood"]!["Constraints"]!).Add((JsonNode)_seen);
                wresponse["AudioOutcome"] = heardOutcome?.DeepClone() ?? new JsonObject { ["Outcome"] = "produced", ["ChannelState"] = "active" };
                wresponse["ContextDescriptorsID"] = (string)wcxd["ContextDescriptorsID"]!;
                return Give(message, [(_descriptors, wcxd), (_response, wresponse)]);
            }
        }
        if (Read(message, _text) is { } text) _words = TextOf(text);
        else if (Read(message, _speech) is { } speech)
            _words = _recogniser is not null ? await _recogniser.RecogniseAsync(speech) : "";

        if (_pendingRequest is null || _words is null) return Give(message, []);
        var request = _pendingRequest; var words = _words;
        _pendingRequest = null; _words = null;

        var session = Session.Of(request);
        var response = Auc.Make(Auc.Cxt, Auc.Response, session, Auc.IdOf(request));
        if (words.Length == 0)
        {
            response["Outcome"] = "not_achieved";
            response["Reason"] = new JsonObject { ["Code"] = "insufficient_data", ["Description"] = "no words could be recognised" };
            return Give(message, [(_response, response)]);
        }
        response["Outcome"] = "achieved";

        var cxd = WithSelf(Descriptors(session, new JsonObject { ["EntityID"] = "human", ["ASDItemID"] = "human-speech" }));
        cxd["RecognisedText"] = Text(words);
        if (_at is null) return Give(message, [(_descriptors, cxd), (_response, response)]);
        // An A-User whose position is known asks Domain Access for the geometry first.
        var query = new JsonObject { ["Header"] = "PGM-DOM-V1.0", ["Mode"] = "RQ" };
        session.Stamp(query);
        query["SourceAIM"] = "PGM-CXT-V1.0"; query["Subject"] = "context";
        query["QueryID"] = NewId("dom"); query["QueryTime"] = Time();
        _located = ((string)query["QueryID"]!, cxd, response);
        return Give(message, [(_domainOut, query)]);
    }

    // The Audio Event a Request of A-User Control asks to be told of (the Constraint "Audio Event: Bell" of its Goal), or null.
    private static string? WatchedEvent(JsonObject rq) =>
        (rq["Goal"]?["Constraints"] as JsonArray)?.Select(c => (string?)c).FirstOrDefault(c => c?.StartsWith(BknAim.AudioEventPrefix, StringComparison.Ordinal) == true)?[BknAim.AudioEventPrefix.Length..].Trim();

    // The Context Descriptors with the audio scene given, or one Entity of it; the visual scene and the User State minimal (stubs).
    private static JsonObject Descriptors(Session session, JsonObject audioEntity, JsonObject? audioScene = null)
    {
        var cxd = new JsonObject { ["Header"] = "PGM-CXD-V1.0" };
        session.Stamp(cxd);
        cxd["ContextDescriptorsID"] = NewId("cxd");
        cxd["ContextDescriptorsTime"] = Time();
        cxd["EnhancedAudioSceneDescriptors"] = audioScene?.DeepClone() ?? new JsonObject
        {
            ["Header"] = "OSD-EAD-V1.5", ["EnhancedAudioSceneDescriptorsID"] = NewId("ead"), ["BaseASDID"] = NewId("asd"),
            ["Entities"] = new JsonArray(audioEntity)
        };
        cxd["EnhancedVisualSceneDescriptors"] = new JsonObject
        {
            ["Header"] = "OSD-EVD-V1.5", ["EnhancedVisualSceneDescriptorsID"] = NewId("evd"), ["BaseVSDID"] = NewId("vsd"), ["Entities"] = new JsonArray()
        };
        cxd["UserState"] = new JsonObject { ["Header"] = "MMC-EST-V2.5", ["EntityStateID"] = NewId("est"), ["Engagement"] = new JsonObject { ["Level"] = "medium", ["Mode"] = "interactive" } };
        return cxd;
    }

    // Where Context Description says, in the Context Descriptors, what "there" is.
    public const string ThereMark = "; there: ";

    // The words the CXD carries, for the AIM that reads them.
    public static string? WordsOf(JsonObject cxd) => TextOf(cxd["RecognisedText"] as JsonObject);
}

// PGM-PPF-V1.0 - Prompt Planning and Formatting. From the Context Descriptors, the Request of A-User Control and what Prompt Contextualisation gives (Goal, Personality, Propositions)
// it makes the PC Prompt for Basic Knowledge, once Prompt Contextualisation has answered; to a query of Basic Knowledge it answers.
public sealed class PpfAim : PgmAim
{
    private readonly string _request, _historyIn, _query, _prompt, _queryOut, _response, _historyOut, _state, _propositions, _actIn, _relationsIn, _sceneIn, _goalIn, _personality, _contextualised;
    private JsonObject? _speaker, _goal, _prs;
    private JsonArray? _prp;
    private JsonObject? _scene;   // the latest Context Descriptors: the scene
    private bool _ready;
    private JsonObject? _pendingRequest, _act;
    // The Process Actions A-User Control allows (the Actions of its AUC-PRC Request, from the Rights of the A-User's User - N-56): the Repertoire of the PC Prompt.
    private string[] _repertoire = ["Property Change", "MM-Animate"];
    private static JsonArray Repertoire(string[] allowed) => new(allowed.Select(a => (JsonNode)a).ToArray());

    // The Items of the Space that may be Targets (setting Space.Items) and the Behaviours of the Persona (setting Persona.Behaviours): configuration of the implementation.
    public const string ItemsSetting = "Space.Items";
    public string[] Items { get; init; } = ["doors", "window", "table", "lamp"];
    public string[] PersonaBehaviours { get; init; } = Communicative.Behaviours;
    // The M-Locations of the Space the Persona may go to (setting Space.MLocations): configuration of the implementation.
    public const string MLocationsSetting = "Space.MLocations";
    public string[] MLocations { get; init; } = [];

    public PpfAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _request = In(Auc.Prc); _historyIn = In("PGM-IHI-V1.0"); _query = In("PGM-KPR-V1.0");
        _actIn = In(Understanding.ActType); _relationsIn = In(Understanding.RelationType); _sceneIn = In("PGM-CXD-V1.0");   // from Interpretation in Context, with the Propositions
        _state = In("MMC-EST-V2.5"); _propositions = In(Understanding.PropositionType); _goalIn = In("MMC-GOA-V2.5"); _personality = In("PGM-PRS-V1.0");
        _contextualised = In(Auc.Prc, 2); In("PGM-IHI-V1.0", 2);
        _prompt = Out("PGM-PCP-V1.0"); _queryOut = Out("PGM-KPR-V1.0"); _response = Out(Auc.Prc); _historyOut = Out("PGM-IHI-V1.0");
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        if (Read(message, _actIn) is { } act && !(_pendingRequest is null && Understanding.FunctionOf(act) is "confirm" or "disconfirm" && OrderGoal.Answer(Understanding.SentenceOf(act) ?? "") is not null)) { _act = act; _prp = null; }
        Read(message, _relationsIn);
        if (Read(message, _sceneIn) is { } scene) _scene = scene;
        if (Read(message, _state) is { } speaker) _speaker = speaker;
        if (message.Ports.TryGetValue(_propositions, out var said) && JsonNode.Parse(said) is JsonArray prp) _prp = prp;
        if (Read(message, _goalIn) is { } goal) _goal = goal;
        if (Read(message, _personality) is { } prs) _prs = prs;
        if (Read(message, _contextualised) is not null) _ready = true;
        if (Read(message, _request) is { } rq && Auc.IsRequest(rq))
        {
            _pendingRequest = rq;
            if ((rq["Actions"]?["Allowed"] as JsonArray)?.Select(x => (string?)x).Where(x => x is not null).Select(x => x!).ToArray() is { Length: > 0 } allowed) _repertoire = allowed;
        }

        if (Read(message, _query) is { } q && (string?)q["Mode"] == Auc.Request)
        {
            var answer = Knowledge.Answer("PGM-KPR-V1.0", q);
            answer["Kind"] = (string?)q["Kind"] ?? "action_context";
            answer["Representation"] = new JsonObject
            {
                ["ActionContext"] = new JsonObject { ["Repertoire"] = Repertoire(_repertoire), ["MaxSteps"] = AucAim.MaxSteps }
            };
            outputs.Add((_queryOut, answer));
        }

        // the sentence is in the Dialogue Act: there is no prompt until it is here
        if (_pendingRequest is not null && _ready && _act is not null)
        {
            var request = _pendingRequest;
            _pendingRequest = null;
            var session = Session.Of(request);
            var prompt = new JsonObject { ["Header"] = "PGM-PCP-V1.0" };
            session.Stamp(prompt);
            prompt["PCPromptID"] = NewId("pcp");
            prompt["PCPromptTime"] = Time();
            prompt["DialogID"] = (string?)request["RequestID"] ?? Auc.IdOf(request);
            prompt["Prompt"] = Understanding.SentenceOf(_act) ?? "";
            if (_speaker?["Intentions"] is JsonArray { Count: > 0 } intentions) prompt["Intent"] = intentions[0]!.DeepClone();
            var links = Understanding.Bodies(_prp).Select(p => (JsonNode)new JsonObject
                {
                    ["Subject"] = (string?)p.Body["Subject"],
                    ["Predicate"] = ((string?)p.Body["Polarity"] == "negative" ? "not " : "") + ((string?)p.Body["PredicateCategory"] == "Action" ? (string?)p.Body["Object"] : "is"),
                    ["Object"] = (string?)p.Body["PredicateCategory"] == "Action" ? (string?)p.Body["Target"] ?? "" : (string?)p.Body["Object"]
                }).ToArray();
            if (_scene is not null) prompt["SceneContext"] = _scene.DeepClone();
            if (links.Length > 0) prompt["Propositions"] = new JsonArray(links);
            if (_goal?["Objectives"] is JsonArray objectives)
                prompt["GoalConstraints"] = new JsonArray(objectives.Select(o => (string?)o?["Description"]).Where(d => d is { Length: > 0 }).Select(d => (JsonNode)d!).ToArray());
            if ((string?)_prs?["Tone"] is { } tone) prompt["ExpressiveConfiguration"] = new JsonObject { ["Personality"] = tone };
            _act = null; _speaker = null; _prp = null; _goal = null; _prs = null; _ready = false;
            // The Action context: the Process Actions, the Items of the Space that may be Targets, and what the Persona can express with its body (the Functions and Behaviours
            // of its repertoire).
            prompt["ActionContext"] = new JsonObject
            {
                ["Repertoire"] = Repertoire(_repertoire), ["MaxSteps"] = AucAim.MaxSteps,
                ["Items"] = new JsonArray(Items.Select(i => (JsonNode)i).ToArray()),
                ["MLocations"] = new JsonArray(MLocations.Select(l => (JsonNode)l).ToArray()),
                ["Functions"] = new JsonArray(Communicative.Functions.Select(f => (JsonNode)f).ToArray()),
                ["Behaviours"] = new JsonArray(PersonaBehaviours.Select(b => (JsonNode)b).ToArray())
            };
            outputs.Add((_prompt, prompt));
            var response = Auc.Make(Auc.Prc, Auc.Response, session, Auc.IdOf(request));
            response["Outcome"] = "achieved";
            outputs.Add((_response, response));
        }
        return Done(Give(message, outputs));
    }
}

// The answer of a partner of Basic Knowledge to one of its queries (PGM-KPR, KDA, KUS, KPA): the Response mode of the same Data Type.
public static class Knowledge
{
    public static JsonObject Answer(string header, JsonObject query)
    {
        var a = new JsonObject { ["Header"] = header, ["Mode"] = "RS" };
        PgmAim.Session.Of(query).Stamp(a);
        a["DialogID"] = (string?)query["DialogID"] ?? "";
        a["TurnIndex"] = (int?)query["TurnIndex"] ?? 0;
        a["QueryID"] = PgmAim.NewId("ans");
        a["QueryTime"] = PgmAim.Time();
        a["RequestID"] = (string?)query["QueryID"] ?? "";
        a["Outcome"] = "answered";
        return a;
    }

    public static JsonObject Query(string header, PgmAim.Session session, string dialogId, int turn)
    {
        var q = new JsonObject { ["Header"] = header, ["Mode"] = "RQ" };
        session.Stamp(q);
        q["DialogID"] = dialogId;
        q["TurnIndex"] = turn;
        q["QueryID"] = PgmAim.NewId("qry");
        q["QueryTime"] = PgmAim.Time();
        return q;
    }
}

// PGM-DAC-V1.0 - Domain Access. It answers Basic Knowledge, A-User Control and the domain requests. Its domain is a Domain Knowledge (MMC-DKN-V2.5) of the Access of the
// implementation (setting Domain.Knowledge, a file): the things of the M-Instance, each with its Name, Synonyms, Reference and Type (the class of an MPAI ontology).
// GROUNDING (2026-11-30, the author: Domain Access reads the door Domain Knowledge): to a semantic_grounding query of Basic Knowledge, whose Question is what the human said,
// it answers with the published BKN-DAC Answer: Relations (Reference, rdf:type, Type) and (Reference, rdfs:label, Name) for every item that has a Reference, the items the
// Question names (by their Name or a Synonym) first, with (Reference, "is named in the request as", the words) for those; Text, what is known of each, one line each.
public sealed class DacAim : PgmAim
{
    public const string KnowledgeSetting = "Domain.Knowledge";
    public const string RdfType = "http://www.w3.org/1999/02/22-rdf-syntax-ns#type", RdfsLabel = "http://www.w3.org/2000/01/rdf-schema#label", NamedAs = "is named in the request as";
    // THE DOMAIN, as the Module is given it at its boundary Ports (2026-12-13: the User Agent is the shield of the Module and gives data at Ports; it sets nothing on an AIM): the Domain Knowledge
    // (MMC-DKN-V2.5; the Setting gives the first, and the Port gives it anew when an App's domain grows - what a human teaches its A-User, N-82), the geometry of the domain (a Location Object, Space,
    // OSD-LOC-V1.5; also given anew while the Module runs: doors open and close) and the State of the domain now (a State, MMC-STT-V2.5), the latest each given. Each is kept until given again.
    public JsonObject? Knowledge { get; set; }
    // The geometry of the domain (a Location Object, Space), given to a Request for it; set also while the Module runs (doors open and close).
    public JsonObject? Geometry { get; private set; }
    // The State of the domain, given with the Response to a Domain Request.
    public JsonObject? State { get; private set; }
    private readonly string _auc, _domainIn, _query, _historyIn, _domainOut, _answer, _historyOut, _response, _stateIn, _geometryIn, _knowledgeIn, _outsideIn, _outsideOut;

    public DacAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _auc = In(Auc.Dac); _domainIn = In("PGM-DOM-V1.0"); _query = In("PGM-KDA-V1.0"); _historyIn = In("PGM-IHI-V1.0");
        _domainOut = Out("PGM-DOM-V1.0"); _answer = Out("PGM-KDA-V1.0"); _historyOut = Out("PGM-IHI-V1.0"); _response = Out(Auc.Dac);
        _stateIn = In("MMC-STT-V2.5"); _geometryIn = In("OSD-LOC-V1.5"); _knowledgeIn = In("MMC-DKN-V2.5");
        _outsideIn = In("PGM-DOM-V1.0", 2); _outsideOut = Out("PGM-DOM-V1.0", 2);
        // The switchboard to the services of the domain: the requests of the dialogue AIMs (Translation, Planning, State Generation, Read-back & Acceptance, Execution, ports 1-5) and the
        // Ontology (port 6), one of the services; nothing is sent through them yet.
        for (var n = 1; n <= 6; n++) { _onqIn[n] = In("MMC-ONQ-V2.5", n); _onqOut[n] = Out("MMC-ONQ-V2.5", n); }
    }

    // THE ONTOLOGIES (2026-12-17): where Domain Access looks for what the dialogue AIMs ask about (the Ontology Query of MMC V2.5): in all the ontologies it is given, not in one.
    public const string OntologiesSetting = "Domain.Ontologies";
    public OntologyIndex Ontologies { get; set; } = OntologyIndex.Empty;
    private readonly string[] _onqIn = new string[7], _onqOut = new string[7];

    // The Response to an Ontology Query Request: what the ontologies hold about the words of the Query (Found says whether they hold anything), each term as its identifier in the ontology and
    // what it means there. When no ontology could be read the Response says so (DescrMetadata): an answer of "not found" is never given for a source that was not there.
    private JsonObject OntologyResponse(JsonObject rq)
    {
        var r = new JsonObject { ["Header"] = "MMC-ONQ-V2.5", ["Mode"] = "RS" };
        Session.Of(rq).Stamp(r);
        r["OntologyQueryID"] = NewId("onq"); r["OntologyQueryTime"] = Time(); r["RequestID"] = (string?)rq["OntologyQueryID"] ?? "";
        r["Part"] = (string?)rq["Part"] ?? "ItemsAndSpace";
        var hits = Ontologies.Find((string?)rq["Query"] ?? "");
        var entries = hits.Select(h => (JsonNode)new JsonObject { ["Term"] = h.Term.Iri, ["Meaning"] = Ontologies.Meaning(h.Term) }).ToList();
        // THE GEOMETRY IS A SERVICE OF DOMAIN ACCESS (2026-12-18, the user: "DAC includes ontology and MMM Geometry. MMM Geometry is a Location Service"): the places of the geometry the Module was given that the
        // words of the Query name are answered with the ontologies' terms, each with what the geometry says of it.
        if (Geometry is not null)
            entries.AddRange(Space.Named(Geometry, (string?)rq["Query"] ?? "").Select(p => (JsonNode)new JsonObject { ["Term"] = "geometry:" + p.Id, ["Meaning"] = p.Meaning }));
        r["Found"] = entries.Count > 0;
        // WHAT THE A-USER MAY BE ASKED FOR (2026-12-17): about its Actions, the ontologies also give the Actions that can be asked for, with what each needs to be told
        if ((string?)rq["Part"] == "ActionsAndProcessActions")
            entries.AddRange(Ontologies.AskableFor((string?)rq["Query"] ?? "").Where(a => hits.All(h => h.Term.Iri != a.Term.Iri)).Select(a => (JsonNode)new JsonObject { ["Term"] = a.Term.Iri, ["Meaning"] = Ontologies.Meaning(a.Term) }));
        r["Entries"] = new JsonArray(entries.ToArray());
        if (Ontologies.Terms.Count == 0) r["DescrMetadata"] = "No ontology could be read" + (Ontologies.Unreadable.Count > 0 ? ": " + string.Join("; ", Ontologies.Unreadable) : ".");
        else if (Ontologies.Unreadable.Count > 0) r["DescrMetadata"] = "Not read: " + string.Join("; ", Ontologies.Unreadable);
        if (r["DescrMetadata"] is JsonValue d && ((string)d!).Length > 2048) r["DescrMetadata"] = ((string)d!)[..2048];
        return r;
    }

    // The State of the domain as Domain Access gives it: the State it was given, with the places of the geometry one can be asked to go to (2026-12-22).
    private JsonObject? StateNow()
    {
        if (State?.DeepClone() is not JsonObject state) return null;
        if (Geometry is not null) Space.AddPlaces(state, Geometry);
        return state;
    }

    // The Response to a Domain Request: the geometry and the State of the domain.
    private JsonObject DomainResponse(JsonObject d)
    {
        var r = new JsonObject { ["Header"] = "PGM-DOM-V1.0", ["Mode"] = "RS" };
        Session.Of(d).Stamp(r);
        r["SourceAIM"] = "PGM-DAC-V1.0"; r["Subject"] = (string?)d["Subject"] ?? "context";
        r["QueryID"] = NewId("dom"); r["QueryTime"] = Time(); r["RequestID"] = (string?)d["QueryID"] ?? "";
        if (Geometry is not null) r["LocationObject"] = Geometry.DeepClone();
        if (StateNow() is { } state) { Session.Of(d).Stamp(state); r["State"] = state; }
        // Behaviour Planning asks where the Targets of what the Persona does are (2026-12-31): those that the geometry, the State or the Domain Knowledge has are resolved, by their identifiers
        if ((string?)d["Subject"] == "planning" && d["Targets"] is JsonArray targets)
        {
            var domain = new[] { Geometry, State, Knowledge }.OfType<JsonObject>().Select(o => o.ToJsonString()).ToList();
            var asked = targets.Select(t => (string?)t ?? "").Where(t => t.Length > 0).Distinct().ToList();
            var resolved = asked.Where(t => domain.Any(o => o.Contains(JsonValue.Create(t)!.ToJsonString(), StringComparison.Ordinal))).ToList();
            r["ResolvedTargets"] = new JsonArray(resolved.Select(t => (JsonNode)t).ToArray());
            r["ResponseStatus"] = domain.Count == 0 ? "Inconclusive" : resolved.Count == asked.Count ? "Affirmed" : resolved.Count > 0 ? "Conditional" : "Rejected";
        }
        return r;
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        // what the Module is given of its domain, before it answers
        if (Read(message, _knowledgeIn) is { } knowledge) Knowledge = knowledge;
        if (Read(message, _geometryIn) is { } geometry) Geometry = geometry;
        if (Read(message, _stateIn) is { } state0) State = state0;
        if (Read(message, _query) is { } q && (string?)q["Mode"] == Auc.Request)
        {
            var a = Mpai.Pgm.Knowledge.Answer("PGM-KDA-V1.0", q);
            if ((string?)q["Kind"] == "semantic_grounding" && (Knowledge is not null || Ontologies.Terms.Count > 0)) Ground(a, (string?)q["Question"] ?? "");
            outputs.Add((_answer, a));
        }
        if (Read(message, _auc) is { } rq && Auc.IsRequest(rq))
        {
            var r = Auc.Make(Auc.Dac, Auc.Response, Session.Of(rq), Auc.IdOf(rq));
            r["Outcome"] = "achieved";
            outputs.Add((_response, r));
        }
        if (Read(message, _domainIn) is { } d && (string?)d["Mode"] == Auc.Request) outputs.Add((_domainOut, DomainResponse(d)));
        // A Domain Request from outside the Module (PGM-HCI: PGM-RSP of the Autonomous Motion Subsystem): answered on its own Port, with the places of the geometry that its Targets name.
        if (Read(message, _outsideIn) is { } od && (string?)od["Mode"] == Auc.Request)
        {
            var r = DomainResponse(od);
            if (Geometry is not null && od["Targets"] is JsonArray targets)
                r["ResolvedTargets"] = new JsonArray(Space.Named(Geometry, string.Join(" . ", targets.Select(t => (string?)t))).Select(x => (JsonNode)x.Id).ToArray());
            outputs.Add((_outsideOut, r));
        }
        // the dialogue AIMs (Translation 1, Planning 2, State Generation 3, Read-back & Acceptance 4, Execution 5) ask what the ontologies hold; each is answered on its own Port
        for (var n = 1; n <= 5; n++)
            if (Read(message, _onqIn[n]) is { } oq && (string?)oq["Mode"] == "RQ")
            {
                var rs = OntologyResponse(oq);
                // State Generation (3) is given with the Response the State of the domain as it is now.
                if (n == 3 && StateNow() is { } now) { Session.Of(oq).Stamp(now); rs["State"] = now; }
                outputs.Add((_onqOut[n], rs));
            }
        return Done(Give(message, outputs));
    }

    // The words of a text, lower case, separated by single spaces and with a space at each end, so that a phrase is found only as whole words.
    private static string Spaced(string s) => " " + string.Join(' ', System.Text.RegularExpressions.Regex.Split(s.ToLowerInvariant(), @"[^\p{L}\p{N}']+").Where(w => w.Length > 0)) + " ";

    private void Ground(JsonObject answer, string question)
    {
        var said = Spaced(question);
        var items = ((Knowledge?["Items"] as JsonArray) ?? []).OfType<JsonObject>().Where(i => (string?)i["Reference"] is { Length: > 0 }).ToList();
        string? NamedBy(JsonObject i) => new[] { (string?)i["Name"] }.Concat((i["Synonyms"] as JsonArray ?? []).Select(s => (string?)s))
            .Where(w => w is { Length: > 0 }).OrderByDescending(w => w!.Length).FirstOrDefault(w => Spaced(w!).Trim().Length > 0 && said.Contains(Spaced(w!)));
        var ordered = items.Select(i => (Item: i, Named: NamedBy(i))).OrderBy(x => x.Named is null).ToList();
        var relations = new JsonArray();
        var text = new List<string>();
        foreach (var (i, named) in ordered)
        {
            var reference = (string)i["Reference"]!;
            if ((string?)i["Type"] is { Length: > 0 } type) relations.Add(new JsonObject { ["Subject"] = reference, ["Predicate"] = RdfType, ["Object"] = type });
            if ((string?)i["Name"] is { Length: > 0 } name) relations.Add(new JsonObject { ["Subject"] = reference, ["Predicate"] = RdfsLabel, ["Object"] = name });
            if (named is not null) relations.Add(new JsonObject { ["Subject"] = reference, ["Predicate"] = NamedAs, ["Object"] = named });
            if ((string?)i["Text"] is { Length: > 0 } t) text.Add($"{reference}: {t}");
        }
        // What the ontologies hold of the words of the Question (any of them, not that of the App): the term, its kind, its label and the words by which it was named.
        var sources = new List<string>();
        if (Knowledge is not null) sources.Add((string?)Knowledge["DomainKnowledgeID"] ?? "Domain Knowledge");
        foreach (var hit in Ontologies.Find(question))
        {
            relations.Add(new JsonObject { ["Subject"] = hit.Term.Iri, ["Predicate"] = RdfType, ["Object"] = hit.Term.KindIri });
            relations.Add(new JsonObject { ["Subject"] = hit.Term.Iri, ["Predicate"] = RdfsLabel, ["Object"] = hit.Term.Words });
            relations.Add(new JsonObject { ["Subject"] = hit.Term.Iri, ["Predicate"] = NamedAs, ["Object"] = hit.Named });
            text.Add($"{hit.Term.Iri}: {Ontologies.Meaning(hit.Term)}");
            if (!sources.Contains(hit.Term.Ontology + " ontology")) sources.Add(hit.Term.Ontology + " ontology");
        }
        answer["Answer"] = new JsonObject { ["Relations"] = relations, ["Text"] = string.Join("\n", text) };
        answer["SourcesUsed"] = new JsonArray(sources.Select(s => (JsonNode)s).ToArray());
        answer["Outcome"] = relations.Count > 0 ? "answered" : "not_answered";
    }

    // What a grounding Answer says: the References of the things of a Type (Items, M-Locations) and what is known of the domain, for Basic Knowledge.
    public static string[] OfType(JsonObject? answer, string type) =>
        (answer?["Answer"]?["Relations"] as JsonArray ?? []).OfType<JsonObject>().Where(r => (string?)r["Predicate"] == RdfType && (string?)r["Object"] == type)
            .Select(r => (string)r["Subject"]!).Distinct().ToArray();
}

// PGM-USR-V1.0 - User State Refinement. Passes the User State through (no refinement in this slice) and answers.
public sealed class UsrAim : PgmAim
{
    private readonly string _auc, _stateIn, _query, _historyIn, _stateOut, _response, _answer, _historyOut;
    private JsonObject? _state;

    public UsrAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _auc = In(Auc.Usr); _stateIn = In("MMC-EST-V2.5"); _query = In("PGM-KUS-V1.0"); _historyIn = In("PGM-IHI-V1.0");
        _stateOut = Out("MMC-EST-V2.5"); _response = Out(Auc.Usr); _answer = Out("PGM-KUS-V1.0"); _historyOut = Out("PGM-IHI-V1.0");
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        if (Read(message, _stateIn) is { } s) _state = s;
        if (Read(message, _query) is { } q && (string?)q["Mode"] == Auc.Request)
        {
            outputs.Add((_answer, Knowledge.Answer("PGM-KUS-V1.0", q)));
            outputs.Add((_stateOut, _state ?? new JsonObject { ["Header"] = "MMC-EST-V2.5", ["EntityStateID"] = NewId("est"), ["Engagement"] = new JsonObject { ["Level"] = "medium", ["Mode"] = "interactive" } }));
        }
        if (Read(message, _auc) is { } rq && Auc.IsRequest(rq))
        {
            var r = Auc.Make(Auc.Usr, Auc.Response, Session.Of(rq), Auc.IdOf(rq));
            r["Outcome"] = "achieved";
            outputs.Add((_response, r));
        }
        return Done(Give(message, outputs));
    }
}

// PGM-PAL-V1.0 - Personality Alignment. Gives the default A-User State (no alignment in this slice).
public sealed class PalAim : PgmAim
{
    private readonly string _auc, _stateIn, _query, _historyIn, _aUserState, _response, _answer, _historyOut;

    public PalAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _auc = In(Auc.Pal); _stateIn = In("MMC-EST-V2.5"); _query = In("PGM-KPA-V1.0"); _historyIn = In("PGM-IHI-V1.0");
        _aUserState = Out("MMC-EST-V2.5"); _response = Out(Auc.Pal); _answer = Out("PGM-KPA-V1.0"); _historyOut = Out("PGM-IHI-V1.0");
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        if (Read(message, _query) is { } q && (string?)q["Mode"] == Auc.Request)
        {
            outputs.Add((_answer, Knowledge.Answer("PGM-KPA-V1.0", q)));
            outputs.Add((_aUserState, new JsonObject { ["Header"] = "MMC-EST-V2.5", ["EntityStateID"] = NewId("a-user-state"), ["Engagement"] = new JsonObject { ["Level"] = "medium", ["Mode"] = "interactive" } }));
        }
        if (Read(message, _auc) is { } rq && Auc.IsRequest(rq))
        {
            var r = Auc.Make(Auc.Pal, Auc.Response, Session.Of(rq), Auc.IdOf(rq));
            r["Outcome"] = "achieved";
            outputs.Add((_response, r));
        }
        return Done(Give(message, outputs));
    }
}
