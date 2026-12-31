using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

using AIF.Controller;

namespace Mpai.Pgm;

// The Sub-AIMs of PGM-AUF-V1.0 that this slice implements, each against the Ports of its own Metadata.

// PGM-PSD-V1.0 - Personal Status Demultiplexing: splits the A-User State into the Speech, Face and Body Personal Statuses.
public sealed class PsdAim : PgmAim
{
    private readonly string _state, _request, _speech, _face, _body, _response;

    public PsdAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _state = In("MMC-EST-V2.5"); _request = In(Auc.Auf);
        _speech = Out("MMC-SPS-V2.5"); _face = Out("MMC-FPS-V2.5"); _body = Out("MMC-BPS-V2.5"); _response = Out(Auc.Auf);
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        var state = Read(message, _state);
        if (state is not null)
        {
            outputs.Add((_speech, new JsonObject { ["Header"] = "MMC-SPS-V2.5", ["SpeechPersonalStatusID"] = NewId("sps") }));
            outputs.Add((_face, new JsonObject { ["Header"] = "MMC-FPS-V2.5", ["FacePersonalStatusID"] = NewId("fps") }));
            outputs.Add((_body, new JsonObject { ["Header"] = "MMC-BPS-V2.5", ["BodyPersonalStatusID"] = NewId("bps") }));
        }
        if (Read(message, _request) is { } rq && Auc.IsRequest(rq)) outputs.Add((_response, AufResponse.Make(rq)));
        return Done(Give(message, outputs));
    }
}

// PGM-FRD-V1.0 - Final Response Demultiplexing. Takes apart the Final Response of Basic Knowledge: the Text (for Text-To-Speech and the Portable Avatar), the Actions of MMM-TEC V3.0 that go
// with the text (for Animation Object Generation) and the Process Actions, more remote from the text (they leave A-User Formation unchanged).
// A Port carries one Message at a time: of the Actions the Port carries the first (in this slice Basic Knowledge gives at most one).
public sealed class FrdAim : PgmAim
{
    private readonly string _request, _final, _nun1, _nun2, _text, _functions, _action, _actions, _response;

    public FrdAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _request = In(Auc.Auf); _final = In("PGM-FRS-V1.0"); _nun1 = In("OSD-BTO-V1.5", 1); _nun2 = In("OSD-BTO-V1.5", 2);
        _text = Out("OSD-BTO-V1.5"); _functions = Out(Communicative.Header); _action = Out("MMM-ACT-V3.0"); _actions = Out("MMM-PAT-V3.0"); _response = Out(Auc.Auf);
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        if (Read(message, _final) is { } fr)
        {
            // What was not understood is said to who gave the order: it is the Text, in place of one of the Final Response.
            var notUnderstood = Read(message, _nun1) ?? Read(message, _nun2);
            if ((notUnderstood ?? fr["Text"] as JsonObject) is { } text) outputs.Add((_text, text.DeepClone()));
            // The Communicative Functions, as a Communicative Functions Data Type for Behaviour Planning (a Level 0 Final Response has none).
            if (fr["CommunicativeFunctions"] is JsonArray { Count: > 0 } functions)
            {
                var cfn = new JsonObject { ["Header"] = Communicative.Header };
                Session.Of(fr).Stamp(cfn);
                cfn["CommunicativeFunctionsID"] = NewId("cfn");
                cfn["CommunicativeFunctionsTime"] = Time();
                cfn["FinalResponseID"] = (string?)fr["FinalResponseID"] ?? "";
                cfn["Level"] = Communicative.LevelOf(fr);
                cfn["Functions"] = functions.DeepClone();
                outputs.Add((_functions, cfn));
            }
            if (fr["Actions"] is JsonArray { Count: > 0 } actions && actions[0] is JsonObject first) outputs.Add((_action, first.DeepClone()));
            if (fr["ProcessActions"] is JsonObject processActions) outputs.Add((_actions, processActions.DeepClone()));
            if (Read(message, _request) is { } rq && Auc.IsRequest(rq)) outputs.Add((_response, AufResponse.Make(rq)));
        }
        return Done(Give(message, outputs));
    }
}

// PGM-AOG-V1.0 - Animation Object Generation. Generates the animation of the Persona of the A-User from the Communicative Functions planned by Behaviour Planning (each with its Behaviour
// and its times) and from an Action of MMM-TEC V3.0 that goes with the text (MM-Animate: the Persona moves in the M-Instance): a Face Animation Object (PAF-AMO, Port 1) with the
// Behaviours of the eyes and the face, and a Body Animation Object (PAF-AMO, Port 2) with those of the head, the hands and the torso. A STUB of the movement: the Animation Qualifier
// names a symbolic format (PoseToken) and each item of the data is one timed Behaviour ("Nod Head 1.20-1.90 peak 1.45 amplitude 0.65 towards User"); the frames of the face (FACS) and
// of the body (BAP, BVH) are for a realiser to make.
public sealed class AogAim : PgmAim
{
    private readonly string _request, _functions, _action, _planned, _face, _body, _response;

    // Where the Persona walks to, when the Action is a walk (the M-Location of the MM-Animate Process Action of the Final Response): A-User Formation gives it.
    public string? WalkTarget { get; set; }

    public AogAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _request = In(Auc.Auf); _functions = In(Communicative.Header); _action = In("MMM-ACT-V3.0"); _planned = In("MMM-ACT-V3.0", 2);
        _face = Out("PAF-AMO-V1.6", 1); _body = Out("PAF-AMO-V1.6", 2); _response = Out(Auc.Auf);
    }

    private JsonObject Animation(string idPrefix, IEnumerable<string> items) => new()
    {
        ["Header"] = "PAF-AMO-V1.6", ["AnimationObjectID"] = NewId(idPrefix),
        ["AnimationObjectData"] = new JsonArray(items.Select(i => (JsonNode)new JsonObject { ["Data"] = i }).ToArray()),
        ["AnimationQualifier"] = new JsonObject { ["Header"] = "TFA-AMQ-V1.5", ["AnimationQualifierID"] = NewId("amq"), ["SubTypes"] = "Animation", ["Formats"] = new JsonObject { ["ContentFormat"] = "PoseToken" } }
    };

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        var action = Read(message, _action) ?? Read(message, _planned);
        var functions = Read(message, _functions);
        if (action is null && functions is null) return Done(Give(message, outputs));

        var face = new List<string>(); var body = new List<string>();
        foreach (var f in functions?["Functions"] as JsonArray ?? [])
        {
            if (f is not JsonObject o || (string?)o["Behaviour"]?["Name"] is not { } b) continue;
            var t = o["Times"];
            var target = o["Target"] is JsonObject tg && (bool?)o["Behaviour"]?["TowardsTarget"] != false ? " towards " + ((string?)tg["ID"] ?? (string?)tg["Kind"]) : "";
            var item = $"{b} {(string?)o["Behaviour"]?["BodyPart"]} {(double?)t?["Start"]:0.00}-{(double?)t?["End"]:0.00} peak {(double?)t?["Peak"]:0.00} amplitude {(double?)o["Behaviour"]?["Amplitude"]:0.00}{target} ({(string?)o["Function"]} {(string?)o["FunctionID"]})";
            (Communicative.IsFace(b) ? face : body).Add(item);
        }
        var keyword = (string?)action?["Action"] ?? "";
        if (keyword == "MM-Animate") body.Add(WalkTarget is { Length: > 0 } place ? $"Walk Body to {place}" : "MM-Animate: the Persona moves in the M-Instance");
        if (face.Count > 0) outputs.Add((_face, Animation("fan", face)));
        if (body.Count > 0) outputs.Add((_body, Animation("ban", body)));
        if (Read(message, _request) is { } rq && Auc.IsRequest(rq))
        {
            var r = AufResponse.Make(rq);
            if (action is not null) r["ActionStatus"] = new JsonArray(new JsonObject { ["Action"] = keyword, ["Status"] = keyword != "MM-Animate" ? "failed" : WalkTarget is { Length: > 0 } ? "proceeding" : "completed" });      // a walk is over when the scene shows it (Behaviour Planning)
            outputs.Add((_response, r));
        }
        return Done(Give(message, outputs));
    }
}

// PGM-EFD-V1.0 - Entity Face Description. The Face Descriptors of the A-User: mostly from its speech, with the Face Animation Object and the Face Personal Status when there are.
// The descriptors are a STUB: a note of what the face is to do, in the Data property of the Face Descriptors Object.
public sealed class EfdAim : PgmAim
{
    private readonly string _request, _final, _speech, _motion, _status, _face, _response;

    public EfdAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _request = In(Auc.Auf); _final = In("PGM-FRS-V1.0"); _speech = In("OSD-BSO-V1.5"); _motion = In("PAF-AMO-V1.6"); _status = In("MMC-FPS-V2.5");
        _face = Out("PAF-FDO-V1.6"); _response = Out(Auc.Auf);
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        if (Read(message, _speech) is not null)
        {
            var note = Read(message, _motion)?["AnimationObjectData"] is JsonArray { Count: > 0 } g ? "speaking; " + string.Join("; ", g.Select(i => (string?)i?["Data"])) : "speaking";
            outputs.Add((_face, new JsonObject
            {
                ["Header"] = "PAF-FDO-V1.6", ["FaceDescriptorsObjectID"] = NewId("fdo"),
                ["FaceDescriptorsData"] = new JsonArray(new JsonObject { ["Confidence"] = 1.0, ["Data"] = note })
            }));
        }
        if (Read(message, _request) is { } rq && Auc.IsRequest(rq)) outputs.Add((_response, AufResponse.Make(rq)));
        return Done(Give(message, outputs));
    }
}

// PGM-EBD-V1.0 - Entity Body Description. The Body Descriptors of the A-User: from the Body Animation Object and the Body Personal Status. A STUB: a note of what the body is to do.
public sealed class EbdAim : PgmAim
{
    private readonly string _request, _final, _status, _motion, _body, _response;

    public EbdAim(string instanceId, AimPortReader ports) : base(instanceId, ports)
    {
        _request = In(Auc.Auf); _final = In("PGM-FRS-V1.0"); _status = In("MMC-BPS-V2.5"); _motion = In("PAF-AMO-V1.6");
        _body = Out("PAF-BDO-V1.6"); _response = Out(Auc.Auf);
    }

    public override Task<Message> ProcessAsync(Message message)
    {
        var outputs = new List<(string, JsonNode?)>();
        if (Read(message, _final) is not null)
        {
            var note = Read(message, _motion)?["AnimationObjectData"] is JsonArray { Count: > 0 } g ? string.Join("; ", g.Select(i => (string?)i?["Data"])) : "at rest";
            outputs.Add((_body, new JsonObject
            {
                ["Header"] = "PAF-BDO-V1.6", ["BodyDescriptorsObjectID"] = NewId("bdo"),
                ["BodyDescriptorsData"] = new JsonArray(new JsonObject { ["Confidence"] = 1.0, ["Data"] = note })
            }));
        }
        if (Read(message, _request) is { } rq && Auc.IsRequest(rq)) outputs.Add((_response, AufResponse.Make(rq)));
        return Done(Give(message, outputs));
    }
}

// The response of an AUF Sub-AIM to the Request of A-User Control (PGM-UCF, Mode RS).
public static class AufResponse
{
    public static JsonObject Make(JsonObject request)
    {
        var r = Auc.Make(Auc.Auf, Auc.Response, PgmAim.Session.Of(request), Auc.IdOf(request));
        r["Outcome"] = "achieved";
        return r;
    }
}

// PGM-AUF-V1.0 - A-User Formation. The composite AIM: from the Final Response of Basic Knowledge and the A-User State it forms the Portable Avatar - the speech, the face and the body of
// the A-User - and the Process Actions that are not the Persona's own. It gives them to A-User Control and to nothing else. Inside, in this order: Personal Status Demultiplexing,
// Final Response Demultiplexing, Animation Object Generation, Text-To-Speech (the synthesiser given), Entity Face Description, Entity Body Description, and the multiplexing of the Portable Avatar.
public sealed class AufAim : PgmAim
{
    private readonly string _request, _model, _speechModel, _final, _state, _response, _actions, _avatarIdPort, _actionIn, _actionIn3, _nun1, _nun2, _domainIn, _domainOut, _context;
    private readonly Dictionary<string, JsonObject> _plannedActions = [];   // the Actions given by Planning, by keyword: formed when A-User Control directs it to proceed
    private readonly PsdAim _psd; private readonly FrdAim _frd; private readonly BplAim _bpl; private readonly AogAim _aog; private readonly EfdAim _efd; private readonly EbdAim _ebd;
    private readonly ISpeechSynthesiser _voice;
    private readonly string _avatarId;
    private JsonObject? _pendingRequest, _pendingFinal, _avatarModel, _aUserState, _speechModelObject;
    // Each formation forms one Final Response (its Port is required): what it carries - the Text, the Communicative Functions, the Actions - and, if A-User Control asks for no
    // speech (FormationControl Speech not_requested), without the Text.
    private string _actionsFormedFor = "", _processActionsGivenFor = "";

    // What the last formation planned and animated (for a report): the Communicative Functions with their Behaviours and times, the Face and Body Animation Objects.
    public JsonObject? LastPlan { get; private set; }
    public JsonObject? LastFaceAnimation { get; private set; }
    public JsonObject? LastBodyAnimation { get; private set; }
    public double? LastSpeechSeconds { get; private set; }
    public List<string> Trace { get; } = new();   // what A-User Formation formed, in order (for a report)

    public AufAim(string instanceId, AimPortReader ports, PsdAim psd, FrdAim frd, BplAim bpl, AogAim aog, EfdAim efd, EbdAim ebd, ISpeechSynthesiser voice, string avatarId = "a-user-avatar") : base(instanceId, ports)
    {
        (_psd, _frd, _bpl, _aog, _efd, _ebd, _voice, _avatarId) = (psd, frd, bpl, aog, efd, ebd, voice, avatarId);
        _request = In(Auc.Auf); _model = In("OSD-B3O-V1.5"); _speechModel = In("AIP-MLO-V1.0"); _final = In("PGM-FRS-V1.0"); _state = In("MMC-EST-V2.5"); _avatarIdPort = In("OSD-IID-V1.5"); _actionIn = In("MMM-ACT-V3.0", 1); _actionIn3 = In("MMM-ACT-V3.0", 2);
        _nun1 = In("OSD-BTO-V1.5", 1); _nun2 = In("OSD-BTO-V1.5", 2);   // what Interpretation in Context and Planning did not understand: the H-User is told it
        _response = Out(Auc.Auf); _actions = Out("MMM-PAT-V3.0");
        _domainIn = In("PGM-DOM-V1.0"); _domainOut = Out("PGM-DOM-V1.0");      // Behaviour Planning's: it asks Domain Access where the Targets are
        _context = In("PGM-CXD-V1.0");      // Behaviour Planning's: the scene descriptors validate the execution of the walk order
    }

    private JsonObject? _lastRequest;

    // THE PORTABLE AVATAR TRAVELS IN THE PROCESS ACTIONS (M3367): it is the Stream of the MM-Animate of the Persona among them - the one the Final Response asks for (the walk), else
    // one added to carry it. The User Agent takes the Portable Avatar from there; A-User Control takes it out before it reads the Process Actions.
    private static JsonObject Carrying(JsonObject? others, JsonObject pav, string mInstance)
    {
        var pat = (JsonObject?)others?.DeepClone() ?? new JsonObject { ["Header"] = "MMM-PAT-V3.0", ["MInstanceID"] = mInstance };
        if (pat["ProcessActions"] is not JsonObject actions) pat["ProcessActions"] = actions = new JsonObject();
        if (actions["MM-Animate"] is not JsonObject animate) actions["MM-Animate"] = animate = new JsonObject { ["Header"] = "MMM-2AP-V3.0", ["Time"] = Time() };
        if (animate["MMAnimatePARQ"] is not JsonObject request) animate["MMAnimatePARQ"] = request = new JsonObject();
        request["RQ4"] = new JsonObject { ["Complement"] = "With", ["Stream"] = pav.DeepClone() };
        return pat;
    }

    // The Portable Avatar that Process Actions carry, or none.
    public static JsonObject? PortableAvatarIn(JsonNode? processActions) => processActions?["ProcessActions"]?["MM-Animate"]?["MMAnimatePARQ"]?["RQ4"]?["Stream"] as JsonObject;

    // The Process Actions without the Portable Avatar: those left to be requested. An MM-Animate that only carried it is left out.
    public static JsonObject WithoutPortableAvatar(JsonObject processActions)
    {
        if (PortableAvatarIn(processActions) is null) return processActions;
        var pat = (JsonObject)processActions.DeepClone();
        var actions = (JsonObject)pat["ProcessActions"]!;
        var request = (JsonObject)actions["MM-Animate"]!["MMAnimatePARQ"]!;
        request.Remove("RQ4");
        if (request.Count == 0) actions.Remove("MM-Animate");
        return pat;
    }
    private (JsonObject? Pending, JsonObject? Last)? _walkHeld;
    private (int Port, JsonObject Text)? _notUnderstood;

    public override async Task<Message> ProcessAsync(Message message)
    {
        // what Domain Access answers, and the scene, are Behaviour Planning's; nothing is formed for them
        var planning = new Dictionary<string, string>();
        foreach (var (key, type) in new[] { (_domainIn, "PGM-DOM-V1.0"), (_context, "PGM-CXD-V1.0") })
            if (message.Ports.TryGetValue(key, out var its) && its.Length > 0) planning[_bpl.InputKey(type)] = its;
        if (planning.Count > 0)
        {
            await _bpl.ProcessAsync(new Message { Ports = planning });
            if (message.Ports.All(p => p.Key == _domainIn || p.Key == _context || string.IsNullOrWhiteSpace(p.Value))) return Give(message, []);
        }
        if (Read(message, _request) is { } rq && Auc.IsRequest(rq)) _pendingRequest = rq;
        if (Read(message, _final) is { } fr) _pendingFinal = fr;
        // WHAT WAS NOT UNDERSTOOD (Interpretation in Context, Planning) is said under the Request A-User Control gave last; Final Response Demultiplexing takes it.
        foreach (var nunKey in new[] { _nun1, _nun2 })
            if (Read(message, nunKey) is { } notUnderstood && TextOf(notUnderstood) is { Length: > 0 }) { _notUnderstood = (nunKey == _nun1 ? 1 : 2, notUnderstood); _pendingFinal = Auc.Words(Session.Of(notUnderstood), ""); }
        if (Read(message, _model) is { } m) _avatarModel = m;
        if (Read(message, _speechModel) is { } sm) _speechModelObject = sm;
        if (Read(message, _state) is { } st) _aUserState = st;
        if (Read(message, _actionIn) is { } given && (string?)given["Action"] is { Length: > 0 } keyword) _plannedActions[keyword] = given;
        // THE ACTION OF EXECUTION (2026-12-17): a walk the Harmoniser lets through (the Action MM-Animate of MMM-TEC V3.0) is formed at once, under the Request A-User Control gave last:
        // the animation Portable Avatar is the Stream of the MM-Animate the User Agent is asked to perform.
        if (Read(message, _actionIn3) is { } executed && (string?)executed["Action"] is "MM-Animate" && (_pendingRequest ?? _lastRequest) is { } basis)
        {
            _plannedActions["MM-Animate"] = executed;
            _walkHeld = (_pendingRequest, _lastRequest);   // the Request of the dialogue that waits stays as it is: the walk is formed under a Request of its own
            var walk = Auc.Make(Auc.Auf, Auc.Request, Session.Of(basis));
            walk["FormationControl"] = new JsonObject { ["Speech"] = "not_requested", ["Face"] = "optional", ["Body"] = "required", ["Avatar"] = "required" };
            walk["ActionControl"] = new JsonArray(new JsonObject { ["Action"] = "MM-Animate", ["Control"] = "proceed" });
            _pendingRequest = walk;
        }
        // A-User Control directs the formation of an Action Planning gave: ActionControl proceed. No Final Response goes with it: the Action alone is formed.
        var directed = (_pendingRequest?["ActionControl"] as JsonArray)?.OfType<JsonObject>()
            .Select(c => (string?)c["Control"] == "proceed" ? (string?)c["Action"] : null).FirstOrDefault(k => k is not null && _plannedActions.ContainsKey(k));
        // WORDS OF THE DIALOGUE (the read-back, a Workflow's MM-Send) come with no Request of Basic Knowledge to answer: they are formed under the Request A-User Control gave last.
        if (_pendingRequest is null && _lastRequest is not null && _pendingFinal is not null && string.IsNullOrEmpty((string?)_pendingFinal["AUCBKNRequestID"])) _pendingRequest = _lastRequest;
        if (_pendingRequest is null || (_pendingFinal is null && directed is null)) return Give(message, []);
        var request = _pendingRequest;
        var final = _pendingFinal;
        if (final is null)
        {
            final = new JsonObject { ["Header"] = "PGM-FRS-V1.0" };
            Session.Of(request).Stamp(final);
            final["FinalResponseID"] = Auc.IdOf(request);
        }
        _pendingRequest = null; _pendingFinal = null; _lastRequest = request;
        if (_walkHeld is { } held) { (_pendingRequest, _lastRequest) = held; _walkHeld = null; }
        var finalId = (string?)final["FinalResponseID"] ?? "";
        var speechWanted = (string?)request["FormationControl"]?["Speech"] != "not_requested";
        var formActions = _actionsFormedFor != finalId;
        if (formActions) _actionsFormedFor = finalId;
        _aog.WalkTarget = (string?)final["ProcessActions"]?["ProcessActions"]?["MM-Animate"]?["MMAnimatePARQ"]?["RQ3"]?["MLocationID"];

        Dictionary<string, string> With(PgmAim a, params (string Key, JsonNode? Value)[] ports) =>
            ports.Where(p => p.Value is not null).ToDictionary(p => p.Key, p => p.Value!.ToJsonString());
        JsonObject? Take(Message m, PgmAim a, string dataType, int n = 1) => Read(m, a.OutputKey(dataType, n));

        // 1. Personal Status Demultiplexing
        var psd = await _psd.ProcessAsync(new Message
        {
            Ports = With(_psd, (_psd.InputKey("MMC-EST-V2.5"), _aUserState), (_psd.InputKey(Auc.Auf), request))
        });
        // 2. Final Response Demultiplexing
        var missed = _notUnderstood; _notUnderstood = null;
        var frd = await _frd.ProcessAsync(new Message { Ports = With(_frd, (_frd.InputKey(Auc.Auf), request), (_frd.InputKey("PGM-FRS-V1.0"), final), (_frd.InputKey("OSD-BTO-V1.5", missed?.Port ?? 1), missed?.Text)) });
        var others = _processActionsGivenFor == finalId ? null : Take(frd, _frd, "MMM-PAT-V3.0");
        if (others is not null) _processActionsGivenFor = finalId;
        // N-56: the words of an MU-Actuate to a human (a Text Object With the Process Action, RQ8) become the Speech Object it renders: Text-To-Speech, the Speech Object's ID
        // the Nil Item of the Process Action.
        if (others?["ProcessActions"]?["MU-Actuate"]?["MUActuatePARQ"] is JsonObject told && told["RQ8"]?["Text"] is JsonObject toldText && TextOf(toldText) is { Length: > 0 } toldWords)
        {
            var spoken = await _voice.SynthesiseAsync(toldWords);
            spoken["BasicSpeechObjectID"] = (string?)told["RQ1"]?["ItemID"] ?? NewId("spk");
            spoken["DescrMetadata"] = toldWords.Length <= 2048 ? toldWords : toldWords[..2048];   // the words the speech says: the User Agent shows them to the human; it reads no trace of the Module
            told["RQ8"] = new JsonObject { ["Complement"] = "With", ["SpeechObject"] = spoken };
            Trace.Add($"formed {finalId}: words to the human \"{toldWords}\" as the Speech Object {spoken["BasicSpeechObjectID"]}");
        }
        // 3. Text-To-Speech
        var textObject = speechWanted ? Take(frd, _frd, "OSD-BTO-V1.5") ?? final["Text"] as JsonObject : null;
        var words = TextOf(textObject) ?? "";
        var speech = words.Length > 0 ? await _voice.SynthesiseAsync(words) : null;
        Trace.Add($"formed {finalId}: speech {(speechWanted ? "\"" + words + "\"" : "not requested")}, actions {(formActions ? "formed" : "not formed")}");
        LastSpeechSeconds = Communicative.SecondsOf(speech);
        // 4. Behaviour Planning: a Behaviour and its times on the Machine Speech for every Communicative Function (none at Level 0)
        var functions = speechWanted ? Take(frd, _frd, Communicative.Header) : null;
        // it is told of a walk once, when its animation is formed; with no functions it still asks where the place is, and says how the walk before went
        _bpl.WalkTarget = formActions ? _aog.WalkTarget : null;
        var bpl = await _bpl.ProcessAsync(new Message
        {
            Ports = With(_bpl, (_bpl.InputKey(Auc.Auf), request), (_bpl.InputKey(Communicative.Header), functions), (_bpl.InputKey("OSD-BTO-V1.5"), functions is null ? null : textObject),
                (_bpl.InputKey("OSD-BSO-V1.5"), functions is null ? null : speech), (_bpl.InputKey("OSD-B3O-V1.5"), functions is null ? null : _avatarModel))
        });
        var plan = Take(bpl, _bpl, Communicative.Header);
        LastPlan = plan;
        // 5. Animation Object Generation
        var aog = await _aog.ProcessAsync(new Message
        {
            Ports = With(_aog, (_aog.InputKey(Auc.Auf), request), (_aog.InputKey("MMM-ACT-V3.0"), formActions ? Take(frd, _frd, "MMM-ACT-V3.0") : null), (_aog.InputKey("MMM-ACT-V3.0", 2), directed is not null ? _plannedActions[directed] : null), (_aog.InputKey(Communicative.Header), plan))
        });
        var faceMotion = Take(aog, _aog, "PAF-AMO-V1.6", 1); var bodyMotion = Take(aog, _aog, "PAF-AMO-V1.6", 2);
        LastFaceAnimation = faceMotion; LastBodyAnimation = bodyMotion;
        // 6. Entity Face Description, 7. Entity Body Description
        var efd = await _efd.ProcessAsync(new Message
        {
            Ports = With(_efd, (_efd.InputKey(Auc.Auf), request), (_efd.InputKey("PGM-FRS-V1.0"), final), (_efd.InputKey("OSD-BSO-V1.5"), speech),
                (_efd.InputKey("PAF-AMO-V1.6"), faceMotion), (_efd.InputKey("MMC-FPS-V2.5"), Take(psd, _psd, "MMC-FPS-V2.5")))
        });
        var ebd = await _ebd.ProcessAsync(new Message
        {
            Ports = With(_ebd, (_ebd.InputKey(Auc.Auf), request), (_ebd.InputKey("PGM-FRS-V1.0"), final), (_ebd.InputKey("MMC-BPS-V2.5"), Take(psd, _psd, "MMC-BPS-V2.5")),
                (_ebd.InputKey("PAF-AMO-V1.6"), bodyMotion))
        });

        // 8. Portable Avatar Multiplexing
        var session = Session.Of(request);
        var pav = new JsonObject { ["Header"] = "PAF-PAV-V1.6" };
        pav["MInstanceID"] = session.MInstance;
        pav["PortableAvatarID"] = NewId("pav");
        pav["PortableAvatarTime"] = Time();
        pav["AvatarOrAvatarID"] = new JsonArray(_avatarModel is not null ? _avatarModel.DeepClone() : JsonValue.Create(_avatarId));
        if (_speechModelObject is not null) pav["MLModelOrMLModelID"] = new JsonArray(_speechModelObject.DeepClone());
        // the words of the speech are in the Speech Object (DescrMetadata): the User Agent shows them; it reads no trace of the Module
        if (speech is not null) { if (words.Length > 0) speech["DescrMetadata"] = words.Length <= 2048 ? words : words[..2048]; pav["SPOOrSPOID"] = new JsonArray(speech); }
        if (Take(efd, _efd, "PAF-FDO-V1.6") is { } fdo) pav["FaceDescriptorsObject"] = fdo;
        if (Take(ebd, _ebd, "PAF-BDO-V1.6") is { } bdo) pav["BodyDescriptorsObject"] = bdo;
        // with speech, the speech and every face and body item carry their time, on one time base (PAF V1.6 Portable Avatar)
        if (speech is not null)
        {
            var said = (JsonObject)pav["SPOOrSPOID"]![0]!;
            if (said["BasicSpeechObjectTime"] is null) said["BasicSpeechObjectTime"] = Time();
            foreach (var list in new[] { pav["FaceDescriptorsObject"]?["FaceDescriptorsData"], pav["BodyDescriptorsObject"]?["BodyDescriptorsData"] })
                foreach (var item in (list as JsonArray ?? []).OfType<JsonObject>())
                    if (item["Time"] is null) item["Time"] = said["BasicSpeechObjectTime"]!.DeepClone();
        }

        var response = AufResponse.Make(request);
        response["RenderState"] = "rendered";
        response["PortableAvatarID"] = (string)pav["PortableAvatarID"]!;
        response["ElementOutcomes"] = new JsonObject
        {
            ["SpeechSynthesis"] = new JsonObject { ["Outcome"] = speech is null ? "not_requested" : "success" },
            ["FaceDescription"] = new JsonObject { ["Outcome"] = pav.ContainsKey("FaceDescriptorsObject") ? "success" : "not_requested" },
            ["BodyDescription"] = new JsonObject { ["Outcome"] = pav.ContainsKey("BodyDescriptorsObject") ? "success" : "not_requested" },
            ["AvatarSynthesis"] = new JsonObject { ["Outcome"] = "success" }
        };
        if (Read(aog, _aog.OutputKey(Auc.Auf)) is { } animated && animated["ActionStatus"] is JsonNode status) response["ActionStatus"] = status.DeepClone();
        // The report on each Communicative Function, from Behaviour Planning.
        if (Read(bpl, _bpl.OutputKey(Auc.Auf)) is { } planned)
        {
            // the walk ordered before, as the scene shows it, ahead of the status of the animations formed now
            if (planned["ActionStatus"] is JsonArray walked)
            {
                response["ActionStatus"] = new JsonArray([.. walked.Concat(response["ActionStatus"] as JsonArray ?? []).Select(s => s?.DeepClone())]);
                Trace.Add($"the walk ordered before, by the scene: {(string?)walked[0]?["Status"]}");
            }
            if (planned["FunctionStatus"] is JsonNode fs) response["FunctionStatus"] = fs.DeepClone();
            if ((string?)planned["Outcome"] == "achieved_differently") { response["Outcome"] = "achieved_differently"; response["Reason"] = planned["Reason"]?.DeepClone(); }
        }

        return Give(message, [(_response, response), (_actions, Carrying(others, pav, session.MInstance)), (_domainOut, Take(bpl, _bpl, "PGM-DOM-V1.0"))]);
    }
}
