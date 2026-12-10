using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Channels;

using Mpai.Mmm.Client;

namespace Mpai.Mmm.Server;

// AN ORDER IS A WORKFLOW (M3357; 2026-12-10, the user: "build it"). The language model does one thing: it says which steps the sentence asks for. The workflow of those steps is then
// written, in the extension of the WDL of M3357, and run here with no model: each action looks at the state of the world first (is the door already open? am I already outside?), does
// what is needed and says what it found or did. A sentence that asks for something not among these steps is given, as before, to the A-User Module.
public sealed partial class AUserAgent
{
    private static readonly string[] Steps = ["stand_outside", "ring_bell", "wait_for_door", "tell_identity_if_asked", "open_door", "ask_who", "report_visitor", "other"];

    // What the A-User hears and sees while its workflows wait: a bell, a voice. Each running workflow has a queue of its own.
    private readonly record struct Heard_(string Kind, string Words);
    private readonly ConcurrentDictionary<Channel<Heard_>, byte> waiting = new();
    private CancellationTokenSource? orderNow, orderStanding;

    // THE H-USER AS IT IS CALLED in the M-Instance (the name given at registration: "Pete"); with none given, the User's own ID.
    private string HUserName() =>
        m.HumanProcessOf(User) is { } hUser ? (string?)m.InfoOf(hUser)?["HUserName"] ?? hUser : "my H-User";

    private bool Publish(string kind, string words)
    {
        foreach (var queue in waiting.Keys) queue.Writer.TryWrite(new Heard_(kind, words));
        return !waiting.IsEmpty;
    }

    private void StopWorkflows() { orderNow?.Cancel(); orderStanding?.Cancel(); orderNow = orderStanding = null; }

    // THE SENTENCE INTO STEPS: the only part a language model does.
    public async Task<(bool OnBell, IReadOnlyList<string> Steps)?> StepsOfAsync(string order)
    {
        // ONE ANSWER FOR EACH CLAUSE OF THE ORDER: the sentence is cut at its commas and its "and"/"then", and the model only says what each clause asks. It can neither add a step
        // nor reword the order (llama3.2:3b did both when asked for the steps of the whole sentence).
        var parts = Regex.Split(order, @"[,;.!]+|\b(?:and|then)\b", RegexOptions.IgnoreCase).Select(p => p.Trim()).Where(p => p.Length > 0).Take(8).ToList();
        if (parts.Count == 0) return null;
        var labels = new JsonArray(Steps.Concat(["wait_for_bell", "only_a_condition"]).Select(l => (JsonNode)l).ToArray());
        var properties = new JsonObject();
        for (var i = 0; i < parts.Count; i++) properties[$"part{i + 1}"] = new JsonObject { ["type"] = "string", ["enum"] = labels.DeepClone() };
        var schema = new JsonObject { ["type"] = "object", ["properties"] = properties, ["required"] = new JsonArray(properties.Select(p => (JsonNode)p.Key).ToArray()) };
        const string system = "A User gives an order to another User who serves it, in their apartment. The order is given to you whole and then in parts. For each part, say what it asks: "
            + "stand_outside: leave the apartment, go out, stand or wait in front of the entrance door; "
            + "ring_bell: ring or press the doorbell; "
            + "wait_for_door: wait until the door OPENS (only when the part speaks of the door opening); "
            + "tell_identity_if_asked: say YOUR OWN name to somebody (the part says 'your identity', 'your name' or 'who you are'); "
            + "open_door: open the door, answer the door, let somebody in; "
            + "ask_who: ask or find out who the visitor is; "
            + "report_visitor: tell ME, who gives the order, something about the visitor (the part says 'tell me' or 'let me know': 'tell me its name' is report_visitor); "
            + "wait_for_bell: when or if the bell rings, somebody rings or somebody comes; "
            + "only_a_condition: a part that asks nothing by itself, such as 'if you are asked' or 'if they want it'; "
            + "other: anything that is none of these (cooking, singing, fetching, any other task). "
            + "Examples of parts: 'wait by the doorstep' is stand_outside; 'step outside' is stand_outside; 'if there is a ring at the door answer it' is wait_for_bell; "
            + "'once it opens' is wait_for_door; 'stay there' is stand_outside; 'tell me his name' is report_visitor; 'give your name' is tell_identity_if_asked; 'make me a coffee' is other; 'water the plants' is other.";
        var user = $"The order: {order}\n" + string.Join("\n", parts.Select((p, i) => $"part{i + 1}: {p}"));
        try
        {
            var answer = JsonNode.Parse(await model.AnswerAsync(system, user, schema)) as JsonObject;
            var said = Enumerable.Range(1, parts.Count).Select(i => (string?)answer?[$"part{i}"] ?? "other").ToList();
            // WHO IS MEANT AND WHAT IS WAITED FOR, from the grammar of the part itself: "tell me its identity" is about another, told to the human (own identity needs "you" or "your");
            // waiting for the door is waiting for it to open ("wait there" is staying outside).
            for (var i = 0; i < said.Count; i++)
            {
                var part = " " + parts[i].ToLowerInvariant() + " ";
                if (said[i] == "tell_identity_if_asked" && !Regex.IsMatch(part, @"\byou(r|rs)?\b")) said[i] = "report_visitor";
                if (said[i] == "wait_for_door" && !Regex.IsMatch(part, @"\bopen")) said[i] = "stand_outside";
                // going out is only for a part that speaks of out or of the door: the model took "sing me a song" for it, and an A-User never does what was not ordered
                if (said[i] == "stand_outside" && !Regex.IsMatch(part, @"\b(out|outside|leave|exit|door|doorstep|entrance|there)\b")) said[i] = "other";
            }
            var steps = said.Where(l => l is not ("wait_for_bell" or "only_a_condition")).Distinct().ToList();
            if (steps.Count == 0 || steps.Any(l => l == "other" || !Steps.Contains(l))) return null;
            return (said.Contains("wait_for_bell"), steps);
        }
        catch (Exception e) { Console.WriteLine($"A-User {User}: the order was not turned into steps: {e.Message}"); return null; }
    }

    // THE WORKFLOW OF THE STEPS (M3357), with the Items and M-Locations of the A-User's home.
    public static string WorkflowOf(bool onBell, IReadOnlyList<string> steps, string aUser, string human, string door, string hall)
    {
        var outside = hall + "-Doorstep";
        var lines = new List<string>();
        var needs = new SortedSet<string>(StringComparer.Ordinal);
        void Add(params string[] l) => lines.AddRange(l);
        if (onBell) Add("wait for Event \"bell\"");
        foreach (var step in steps)
            switch (step)
            {
                case "stand_outside":
                    needs.Add($"MM-Animate on {outside}"); needs.Add($"Property Change on {door}");
                    Add($"perform MM-Animate Persona at \"{outside}\"", $"perform Property Change \"{door}\" OpenState Closed");
                    break;
                case "ring_bell":
                    needs.Add($"MM-Add on {hall}"); needs.Add($"MM-Animate on {outside}");
                    Add($"perform MM-Animate Persona at \"{outside}\"", $"perform MM-Add Bell at \"{hall}\"");
                    break;
                case "wait_for_door": Add("wait for Event \"door opened\" for 90s"); break;
                case "tell_identity_if_asked":
                    Add("loop until Stop or 90s {", "wait for Event \"voice\" for 90s as Heard", "branch on Heard contains \"who\" {", $"say \"I am {aUser}.\"", "end", "}", "}");
                    break;
                case "open_door":
                    needs.Add($"MM-Animate on {hall}"); needs.Add($"Property Change on {door}");
                    Add($"perform MM-Animate Persona at \"{hall}\"", $"perform Property Change \"{door}\" OpenState Open");
                    break;
                case "ask_who":
                    Add("say \"Who are you?\"", "wait for Event \"voice\" for 30s as Answer", "perform Interpret Answer as Identity");
                    break;
                case "report_visitor":
                    needs.Add($"MM-Send to {human}");
                    if (!steps.Contains("ask_who")) Add("say \"Who are you?\"", "wait for Event \"voice\" for 30s as Answer", "perform Interpret Answer as Identity");
                    Add($"perform MM-Send To \"{human}\" With \"The visitor is {{Identity}}.\"");
                    break;
            }
        return $"workflow Order uses A-User-Orders for {aUser} from {human}\nneeds {string.Join(", ", needs)}\non Start:\n" + string.Join("\n", lines.Select(l => "    " + l)) + "\n";
    }

    // THE READ-BACK: what the A-User will do, said to its human before it does it.
    private static string ReadBack(bool onBell, IReadOnlyList<string> steps)
    {
        var parts = steps.Select(s => s switch
        {
            "stand_outside" => "go out, close the door behind me and stand in front of it",
            "ring_bell" => "ring the bell",
            "wait_for_door" => "wait for the door to open",
            "tell_identity_if_asked" => "say who I am if I am asked",
            "open_door" => "open the door",
            "ask_who" => "ask the visitor who it is",
            "report_visitor" => "tell you who it is",
            _ => s
        }).ToList();
        var all = parts.Count == 1 ? parts[0] : string.Join(", ", parts[..^1]) + " and " + parts[^1];
        return onBell ? $"All right: when the bell rings, I will {all}." : $"All right: I will {all}.";
    }

    // True when the order is made of these steps: it is then run here.
    private async Task<bool> RunOrderAsync(string text)
    {
        if (BehindNearestFrontDoor() is not { } hall || (string?)FrontDoorOf(hall)?["id"] is not { } door) return false;
        if (await StepsOfAsync(text) is not { } order) return false;
        var human = HUserName();                // an order is a User's: the H-User by its name, never the person in the Universe
        var workflow = WorkflowOf(order.OnBell, order.Steps, User.Split('-')[0], human, door, hall);
        Console.WriteLine($"A-User {User}: the workflow of \"{text}\":\n{workflow}");
        Say("A-User", ReadBack(order.OnBell, order.Steps));
        lastCommand = text; Active();
        var cancel = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        if (order.OnBell) { orderStanding?.Cancel(); orderStanding = cancel; }
        else { orderNow = cancel; Interlocked.Increment(ref performing); }
        var queue = Channel.CreateUnbounded<Heard_>();
        waiting[queue] = 0;
        var everyTime = Regex.IsMatch(text, @"\b(whenever|every time)\b", RegexOptions.IgnoreCase);
        _ = Task.Run(async () =>
        {
            try
            {
                do
                {
                    await RunWorkflowAsync(workflow, door, hall, queue.Reader, cancel.Token);
                    if (order.OnBell && !everyTime && OrderFile is not null && File.Exists(OrderFile)) File.Delete(OrderFile);   // done: not taken up again
                } while (everyTime && !cancel.IsCancellationRequested);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { Say("A-User", $"I could not finish the order: {e.Message}"); }
            finally
            {
                waiting.TryRemove(queue, out _);
                if (!order.OnBell) { Active(); Interlocked.Decrement(ref performing); }
            }
        });
        return true;
    }

    // THE INTERPRETER: the lines of the workflow, in order; a line it does not know ends the workflow and is said.
    private async Task RunWorkflowAsync(string workflow, string door, string hall, ChannelReader<Heard_> events, CancellationToken cancel)
    {
        var lines = workflow.Split('\n').Select(l => l.Trim()).SkipWhile(l => l != "on Start:").Skip(1).Where(l => l.Length > 0).ToList();
        var data = new Dictionary<string, string>(StringComparer.Ordinal);
        await BlockAsync(0, lines.Count);

        int Closing(int open)
        {
            for (int i = open, depth = 0; i < lines.Count; i++)
            {
                if (lines[i].EndsWith('{')) depth++;
                else if (lines[i] == "}" && --depth == 0) return i;
            }
            throw new InvalidOperationException("a block is not closed");
        }

        // false: the workflow has ended ("end", or something that cannot be done)
        async Task<bool> BlockAsync(int from, int to, DateTime? until = null)
        {
            for (var i = from; i < to; i++)
            {
                cancel.ThrowIfCancellationRequested();
                var line = lines[i];
                Match x;
                if (line == "end") return false;
                if ((x = Regex.Match(line, @"^say ""(.*)""$")).Success)
                {
                    while (events.TryRead(out _)) { }      // what was heard before the question is not its answer
                    await SayAloudAsync(Fill(x.Groups[1].Value));
                }
                else if ((x = Regex.Match(line, @"^wait for Event ""(.+?)""(?: for (\d+)s)?(?: as (\w+))?$")).Success)
                {
                    var name = x.Groups[1].Value;
                    var seconds = x.Groups[2].Success ? int.Parse(x.Groups[2].Value) : (int?)null;
                    if (name == "door opened")
                    {
                        if (IsOpen(door, hall)) { Say("A-User", $"{Capital(NameOfDoor(door))} is already open."); continue; }
                        for (var t = 0; !IsOpen(door, hall); t++)
                        {
                            if (t >= (seconds ?? 90) * 2) { Say("A-User", "Nobody opened the door."); return false; }
                            await Task.Delay(500, cancel);
                        }
                        Say("A-User", $"{Capital(NameOfDoor(door))} has opened.");
                        continue;
                    }
                    var left = until is { } u ? u - DateTime.UtcNow : seconds is { } s ? TimeSpan.FromSeconds(s) : Timeout.InfiniteTimeSpan;
                    if (left != Timeout.InfiniteTimeSpan && left < TimeSpan.Zero) left = TimeSpan.Zero;
                    var got = await HeardAsync(events, name, left, cancel);
                    if (x.Groups[3].Success) data[x.Groups[3].Value] = got ?? "";
                    if (got is null && name == "voice" && until is null) Say("A-User", "I heard no answer.");
                }
                else if ((x = Regex.Match(line, @"^branch on (\w+) contains ""(.*)"" \{$")).Success)
                {
                    var close = Closing(i);
                    // what the other said, without who said it ("Anna: Who are you?")
                    var heardWords = data.GetValueOrDefault(x.Groups[1].Value, "");
                    var words = heardWords[(heardWords.IndexOf(':') + 1)..];
                    if (words.Contains(x.Groups[2].Value, StringComparison.OrdinalIgnoreCase) && !await BlockAsync(i + 1, close, until)) return false;
                    i = close;
                }
                else if ((x = Regex.Match(line, @"^loop until Stop or (\d+)s \{$")).Success)
                {
                    var close = Closing(i);
                    var end = DateTime.UtcNow.AddSeconds(int.Parse(x.Groups[1].Value));
                    while (DateTime.UtcNow < end) if (!await BlockAsync(i + 1, close, end)) return false;
                    i = close;
                }
                else if (line.StartsWith("perform ", StringComparison.Ordinal))
                {
                    if (!await PerformStepAsync(line[8..])) return false;
                }
                else if (line != "}") { Say("A-User", $"I do not know how to do this: {line}"); return false; }
            }
            return true;
        }

        string Fill(string text) => Regex.Replace(text, @"\{(\w+)\}", x => data.GetValueOrDefault(x.Groups[1].Value, ""));

        async Task<bool> PerformStepAsync(string what)
        {
            Acted();
            Interlocked.Increment(ref performing);
            try
            {
                Match x;
                if ((x = Regex.Match(what, @"^MM-Animate Persona at ""(.+)""$")).Success) return await GoAsync(x.Groups[1].Value, door, hall);
                if ((x = Regex.Match(what, @"^Property Change ""(.+)"" OpenState (Open|Closed)$")).Success) return await SetDoorAsync(x.Groups[1].Value, hall, x.Groups[2].Value);
                if ((x = Regex.Match(what, @"^MM-Add Bell at ""(.+)""$")).Success) return await RingAsync(x.Groups[1].Value);
                if ((x = Regex.Match(what, @"^Interpret (\w+) as (\w+)$")).Success) { data[x.Groups[2].Value] = IdentityIn(data.GetValueOrDefault(x.Groups[1].Value, "")); return true; }
                if ((x = Regex.Match(what, @"^MM-Send To ""(.+)"" With ""(.*)""$")).Success)
                {
                    if (data.TryGetValue("Identity", out var who) && who.Length == 0) { Say("A-User", "I cannot tell you who it is: nobody answered."); return false; }
                    var message = Fill(x.Groups[2].Value);
                    var r = await me.PerformAsync("MM-Send", Uc2.C($"MSG-{User}-{++made}", to: m.HumanProcessOf(User), with: [Uc2.Message($"MSG-{User}-{made}", message)]));
                    Say("A-User", r.Http is >= 200 and < 300 ? message : $"I could not send you \"{message}\": {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
                    return r.Http is >= 200 and < 300;
                }
                Say("A-User", $"I do not know how to do this: {what}");
                return false;
            }
            finally { Active(); Interlocked.Decrement(ref performing); }
        }
    }

    private static async Task<string?> HeardAsync(ChannelReader<Heard_> events, string kind, TimeSpan time, CancellationToken cancel)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        if (time != Timeout.InfiniteTimeSpan) limit.CancelAfter(time);
        try { while (true) { var e = await events.ReadAsync(limit.Token); if (e.Kind == kind) return e.Words; } }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { return null; }
    }

    // "Leo: I am Leo." - who the visitor says it is; when no name can be taken from the words, the words themselves.
    public static string IdentityIn(string heard)
    {
        var words = heard[(heard.IndexOf(':') + 1)..].Trim().TrimEnd('.', '!');
        if (words.Length == 0) return "";
        var x = Regex.Match(words, @"\b(?:I am|I'm|my name is|this is|it is|it's)\s+([\p{L}][\p{L}' -]*)", RegexOptions.IgnoreCase);
        return x.Success ? x.Groups[1].Value.Trim() : $"someone who says \"{words}\"";
    }

    private bool IsOpen(string door, string hall) => m.ClosedBetween(hall + "-Doorstep", hall).All(d => d != door);
    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    // GO THERE: outside the front door, or up to it from inside. Where it already is, it says so and does not walk.
    private async Task<bool> GoAsync(string place, string door, string hall)
    {
        var at = Where();
        var outsideWanted = place.EndsWith("-Doorstep", StringComparison.Ordinal);
        if (at is null) { Say("A-User", "I am nowhere yet."); return false; }
        if (outsideWanted && at == place) { Say("A-User", "I am already in front of the front door, outside."); return true; }
        if (!outsideWanted)
        {
            await ApproachAsync(door);
            return Where() is { } now && RoomOf(now) == hall || Fail("I could not go to the front door.");
        }
        foreach (var shut in m.ClosedBetween(at, place))
            if (!await SetDoorAsync(shut, hall, "Open")) return false;
        await MayWalkAsync(place);
        var stream = new JsonObject { ["Header"] = "PAF-PAV-V1.6", ["MInstanceID"] = m.ID, ["PortableAvatarID"] = $"pav-walk-{User}-{++made}" };
        var r = await me.PerformAsync("MM-Animate", Uc2.C(Persona, at: place, with: [stream, DoorUseCase.Attitude($"SA-walk-{User}-{made}", 0, 0, 0)]));
        if (r.Http is < 200 or >= 300) return Fail($"I could not go out: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
        await AnimatedAsync(Persona);
        Say("A-User", "I am outside, in front of the front door.");
        return true;
    }

    private bool Fail(string words) { Say("A-User", words); return false; }

    // OPEN OR CLOSE A DOOR: nothing is done when it is already so, and that is said when it was to be opened.
    private async Task<bool> SetDoorAsync(string door, string hall, string state)
    {
        var open = IsOpen(door, hall);
        if (state == "Open" && open) { Say("A-User", $"{Capital(NameOfDoor(door))} is already open."); return true; }
        if (state == "Closed" && !open) return true;
        await ApproachAsync(door);
        await MayChangeAsync(door);
        var r = await me.PerformAsync("Property Change", Uc2.C(door, with: [OpenState(door, state)]));
        if (r.Http is < 200 or >= 300) return Fail($"I could not {(state == "Open" ? "open" : "close")} {NameOfDoor(door)}: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
        Say("A-User", $"I have {(state == "Open" ? "opened" : "closed")} {NameOfDoor(door)}.");
        return true;
    }

    private async Task<bool> RingAsync(string hall)
    {
        var sound = DoorUseCase.AudioObject($"Bell-{User}-{DateTime.UtcNow:yyyyMMddHHmmss}-{++made}", DoorUseCase.Bell(), "a doorbell");
        var id = (string)sound["AudioObjectID"]!;
        await TurnToDoorAsync();
        await MayAddAsync(hall);
        var r = await me.PerformAsync("MM-Add", Uc2.C(id, at: hall, with: [sound, DoorUseCase.Attitude($"SA-{id}", 0, 0, 0)]));
        if (r.Http is < 200 or >= 300) return Fail($"I could not ring the bell: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}");
        Say("A-User", "I have rung the bell.");
        return true;
    }

    // WHAT IS SAID ALOUD, to whoever is there: in the M-Instance, and on the human's panel.
    private async Task SayAloudAsync(string words)
    {
        JsonObject avatar = [];
        try { avatar["SPOOrSPOID"] = new JsonArray(await voice.SynthesiseAsync(words)); }
        catch (Exception e) { Console.WriteLine($"A-User {User}: no voice now: {e.Message}"); }
        Say("A-User", words);
        meeting = true;
        await AloudAsync(words, avatar);
    }
}
