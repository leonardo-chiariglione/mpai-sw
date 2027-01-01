using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Mpai.Mmm.Client;
using Mpai.Pgm;

namespace Mpai.Mmm.Server;

// WHAT AN A-USER DOES WITH A SENTENCE (M3369, 2026-12-27). Interpretation in Context reads it (OrderReader); here its Propositions are carried out, in the order its relations say: what the A-User
// does with its own body or a door is said back and done on yes, one after the other; the rest is given to its A-User Module. Nothing here reads words to find an order.
public sealed partial class AUserAgent
{
    // The reader of its human, shared with the human's own User; one of its own when none is given.
    public OrderReader? Reader { get; set; }
    private OrderReader? ownReader;

    // One step of a sentence: what this A-User does itself, or words for its Module (Said is null).
    private sealed record Step(string Text, OrderReader.Said? Said = null, bool Ordered = false);      // Ordered: part of an order, which the Module says back, does, or says it cannot do
    private Queue<Step> joined = new();                                   // the steps still to be taken
    private int following;
    private string lastOrder = "";                                       // the last order as its human said it: what a lesson is about
    private (Func<Task> Act, string What)? proposed;                      // said back, waiting for a yes
    private string Self => User.Split('-')[0];
    private string HName => HUserName() is { } n && n != "my H-User" ? n.Split(' ')[0] : "";

    // THE MEANS OF EACH GOING, as the sentence says it (C1 to C4): kept with the words given to the Module, for when it asks for the going.
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, List<(string Target, string? Means)>> goingsOf = new();
    private List<(string Target, string? Means)> goings = [];
    private static string? MeansOf(string action) => action.StartsWith("walk", StringComparison.Ordinal) ? "Foot" : action.StartsWith("ride", StringComparison.Ordinal) ? "Ride" : null;
    private string? MeansTo(string place) =>
        goings.Where(g => g.Target.Contains(place, StringComparison.OrdinalIgnoreCase)).Select(g => (string?)(g.Means ?? "")).LastOrDefault() is { } said ? said.Length > 0 ? said : null : goings.LastOrDefault().Means;

    public Task CommandAsync(string text) => CommandAsync(text.Trim(), true);

    private async Task<OrderReader.Reading?> ReadAsync(string text)
    {
        var users = (m.HumanOf(User) is { } human ? m.AUsersOf(human).Select(u => u.Split('-')[0]) : []).Append(Self).Append(HName).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase);
        try { return await (Reader ?? (ownReader ??= new OrderReader(repo, model))).ReadAsync(text, HName.Length > 0 ? HName : "me", users, Self); }
        catch (Exception e) { Console.WriteLine($"A-User {User}: the sentence was not read: {e.Message}"); return null; }
    }

    // The sentence without the names it is addressed by.
    private string Bare(string text, OrderReader.Reading? read)
    {
        var names = (read?.To ?? []).Append(Self).Distinct().Select(Regex.Escape);
        var bare = Regex.Replace(text, $@"^(?:(?:please\s*,?\s*)?(?:{string.Join("|", names)})\b\s*(?:[,:]|\band\b|&)?\s*(?:and\s+)?)+", "", RegexOptions.IgnoreCase);
        bare = Regex.Replace(bare, $@"(?:\s*(?:,|\band\b)\s*(?:{string.Join("|", names)}))+\s*([.!?]?)\s*$", "$1", RegexOptions.IgnoreCase);      // and those said at the end
        return bare.Length > 0 ? bare : text;
    }

    private async Task CommandAsync(string text, bool said)
    {
        if (text.Length == 0) return;
        if (said) Say("You", text);
        var read = await ReadAsync(text);
        var bare = Bare(text, read);
        try
        {
            // a yes or a no; and a no with more words, which rejects and corrects (F3)
            if (read?.Function is "confirm") { await TakeAsync(new(bare)); return; }
            if (read?.Function is "disconfirm")
            {
                joined.Clear();
                if (pending is not null || !read.Propositions.Any(p => p.IsAction)) { await TakeAsync(new(bare)); return; }
                var rejects = proposed is null && asking;      // what the Module said back is rejected to the Module; what is said instead follows its answer
                proposed = null; asking = false;
                if (!rejects) { await FirstAsync(read, bare); return; }
                asking = true;
                await TakeAsync(new("no"));
                notDone = false;
                joined = new Queue<Step>(await StepsOfAsync(read, bare));
                return;
            }
            // WHERE IT IS, AND WHERE ITS HUMAN IS, is asked of MMM Item PoV and MMM Geometry (N-103, RULES.md W1), not worked out by the Module
            if (read is { IsOrder: false, Propositions: [{ Action: "where" } asked, ..] } && (string.Equals(asked.User, Self, StringComparison.OrdinalIgnoreCase) || string.Equals(asked.User, HName, StringComparison.OrdinalIgnoreCase)))
            {
                var own = string.Equals(asked.User, Self, StringComparison.OrdinalIgnoreCase);
                var persona = own ? Persona : m.HumanProcessOf(User) is { } human ? (string?)m.InfoOf(human)?["Persona"] : null;
                Say("A-User", persona is null ? "You are nowhere in the world." : await SpatialServices.WhereAsync(inside, m, User, persona, own ? "I am" : "You are", own ? "the CAV" : "your CAV"));
                return;
            }
            if (read is null || !read.IsOrder) { await TakeAsync(new(bare)); return; }
            lastOrder = bare;
            await FirstAsync(read, bare);
        }
        finally { Follow(); }
    }

    // The steps of an order: the first is taken now, the others each when the one before is done.
    private async Task FirstAsync(OrderReader.Reading read, string bare)
    {
        var steps = await StepsOfAsync(read, bare);
        notDone = false;
        asking = false;      // a new order takes the place of a question left without an answer
        joined = new Queue<Step>(steps.Skip(1));
        if (steps.Count > 0) await TakeAsync(steps[0]);
    }

    private async Task<List<Step>> StepsOfAsync(OrderReader.Reading read, string bare)
    {
        var mine = read.Propositions.Select((p, i) => (Said: p, At: i)).Where(p => p.Said.IsAction && string.Equals(p.Said.User, Self, StringComparison.OrdinalIgnoreCase)).ToList();
        if (mine.Count == 0) return read.Propositions.Any(p => p.IsAction) ? [] : [new(bare, null, true)];
        // first what is first (B1, B4), whatever the order in which it is said
        for (var turn = 0; turn < mine.Count; turn++)
            foreach (var r in read.Relations.Where(r => r.Type == Understanding.Before))
            {
                var (a, b) = (mine.FindIndex(x => x.At == r.First), mine.FindIndex(x => x.At == r.Second));
                if (a <= b || a < 0 || b < 0) continue;
                var moved = mine[a]; mine.RemoveAt(a); mine.Insert(b, moved);
            }
        var alone = read.Propositions.All(p => !p.IsAction || string.Equals(p.User, Self, StringComparison.OrdinalIgnoreCase));
        // WHAT WAITS FOR SOMETHING TO HAPPEN IS ONE ORDER, whole, kept by the Module until it does (B2, B5)
        if (read.Waits(Self))
        {
            var words = alone ? bare : string.Join(", ", read.Relations.Where(r => r.Type == Understanding.Condition && mine.Any(x => x.At == r.Second)).Select(r => read.Propositions[r.First].Words).Distinct())
                + ", " + string.Join(" and ", mine.Select(x => x.Said.Words));
            return [Given(words, mine.Select(x => x.Said))];
        }
        // WHAT IS SAID NOT TO BE DONE IS NOT DONE (H4)
        var not = mine.Where(x => x.Said.Negative).Select(x => x.Said).ToList();
        mine.RemoveAll(x => x.Said.Negative);
        if (mine.Count == 0) { Say("A-User", $"All right: I will not {string.Join(" or ", not.Select(x => x.Words.StartsWith("do not ", StringComparison.Ordinal) ? x.Words[7..] : x.Words))}."); return []; }
        leavesOpen = not.Any(x => x.Action == "close");
        var steps = new List<Step>();
        var others = new List<OrderReader.Said>();
        void Flush() { if (others.Count > 0) steps.Add(Given(string.Join(" and ", others.Select(o => o.Words)), others)); others.Clear(); }
        foreach (var (p, _) in mine) if (await OwnItAsync(p)) { Flush(); steps.Add(new(p.Words, p)); } else others.Add(p);
        Flush();
        return steps;

        Step Given(string words, IEnumerable<OrderReader.Said> of)
        {
            var going = of.Where(p => MeansOf(p.Action) is not null || p.Action is "go to" or "leave").Select(p => (p.Target, MeansOf(p.Action))).ToList();
            if (going.Count > 0) goingsOf[words] = going;
            return new(words, null, true);
        }
    }
    private bool leavesOpen;      // "leave without closing the door" (H4)

    // EACH STEP IS CHECKED BEFORE THE NEXT (N-104): the world is asked whether the step did what it says. A step that is not so is said not to have been done, and what was to follow it is not taken.
    private StepCheck Check => check ??= new StepCheck(inside, m, User, Persona);
    private StepCheck? check;
    private volatile bool notDone;                                        // a step of the order in hand was not done
    // WHAT THE MODULE CANNOT DO IS A STEP NOT DONE: given a step, it asks ("Shall I?"), acts, or says that it is already so; any other answer is that it will not be done.
    private volatile bool toBeTaken;
    private void Answered(string words)
    {
        if (toBeTaken && !words.TrimEnd().EndsWith('?') && !OrderVocabulary.Languages.Any(l => words.Contains(OrderVocabulary.Reply(l.Language, "AlreadySo"), StringComparison.OrdinalIgnoreCase))) notDone = true;
        toBeTaken = false;
    }
    private bool NotDone(string words) { notDone = true; Say("A-User", InWords(words)); return false; }
    private async Task<bool> ShownAsync(string step, Task<string?> wrong) => await wrong is not { } why || NotDone($"I could not {step}: {why}.");

    private static string Spot(string target) => Regex.Replace(target, @"^\S+'s\s+", "").ToLowerInvariant();
    private string Who(string target) => string.Equals(target, HName, StringComparison.OrdinalIgnoreCase) ? "me" : Spot(target);

    // What this A-User does itself and not its Module: with its body, a door to close, and going to a thing or a person it sees.
    private async Task<bool> OwnItAsync(OrderReader.Said p) => BoardingSaid(p.Words) || (aboard ??= await CarriedByAsync()) is not null && (p.Action is "leave" || MeansOf(p.Action) is not null || p.Action is "go to") || p.Action switch
    {
        "wait" => p.Target.Length == 0 && !Regex.IsMatch(p.Words, @"\b(until|till|while|for (?!a\b))", RegexOptions.IgnoreCase),
        "stop" or "sit" or "sit in" or "stand up" or "close" or "turn to" or "turn left" or "turn right" or "turn around" or "stand between" or "stand behind" => true,
        "leave" => leavesOpen && await FrontDoorHereAsync() is not null,
        "stand in front of" => !Regex.IsMatch(p.Target, @"\bdoor\b") && await ObjectAsync(Who(p.Target)) is not null || p.Target is "table",
        "go close to" or "walk close to" => await ObjectAsync(Who(p.Target)) is not null,
        // to go to a door is the Module's, with what follows it ("go to the front door and ring the bell" is one order); already at it, that is said here
        "go to" or "walk to" => await OwnSeatAsync(p.Target) is not null || await ObjectAsync(Who(p.Target)) is { } it && (!it.Door || it.Within),
        _ => p.Action.StartsWith("make ", StringComparison.Ordinal) && p.Action.Contains(" step")
    };

    private void Follow()
    {
        if (joined.Count == 0 || Interlocked.Exchange(ref following, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            try
            {
                while (!stop.IsCancellationRequested && joined.Count > 0)
                {
                    await Task.Delay(500);
                    if (notDone)
                    {
                        var rest = joined.Select(s => s.Text).ToList();
                        joined.Clear();
                        Say("A-User", $"I have not done the rest: {string.Join(", then ", rest)}.");
                        break;
                    }
                    if (proposed is not null || asking || !Idle) continue;      // asking: what the Module said it would do waits for its yes or no (2027-01-01: "walk to the studio and sit there", not answered for a few seconds, went on to the sitting, and the yes was for that alone: Pete did not walk)
                    lock (orders) if (pumping || orders.Count > 0) continue;      // its first step still waits
                    if (joined.TryDequeue(out var next)) await TakeAsync(next);
                }
            }
            catch (Exception e) { joined.Clear(); Say("A-User", $"I could not take that order: {e.Message}"); }
            finally { Volatile.Write(ref following, 0); }
        });
    }

    private async Task Doing(Func<Task> act)
    {
        var free = Idle;      // nothing of its Module was in hand: when its own step is done, nothing is waited for (2026-12-27: "I am still on your last order", said after it was done)
        Interlocked.Increment(ref performing); Interlocked.Increment(ref acting);
        try { await act(); }
        finally { Interlocked.Decrement(ref acting); Interlocked.Decrement(ref performing); if (free) Interlocked.Exchange(ref active, 0); else Active(); }
    }

    // Said back, and done on yes (F2).
    private void Propose(string what, Func<Task> act) { proposed = (act, what); Say("A-User", $"I will {what}. Shall I?"); }

    private async Task TakeAsync(Step step)
    {
        var text = step.Text;
        if (step.Said is null && proposed is { } waiting && OrderGoal.Answer(text) is { } yes)
        {
            proposed = null; asking = false;
            if (yes) await Doing(waiting.Act); else Say("A-User", "All right: I will not.");
            return;
        }
        proposed = null;
        // ONE ORDER AT A TIME, ALSO WHAT IT DOES ITSELF (2027-01-01: told "come here" while walking to the library, it was put in the studio in the middle of its walk, and neither was done): what moves it waits
        // for the step that is being done; "stop" does not.
        if (step.Said is { } later && later.Action is not ("stop" or "wait") && Volatile.Read(ref acting) > 0)
        {
            lock (orders) { orders.Enqueue(step); Say("A-User", "I am still on your last order; this one comes next."); Pump(); }
            return;
        }
        if (step.Said is { } said && await OwnAsync(said)) return;
        // WHICH EVENT (2026-12-25): a question about the events of a building is asked of Domain Access by the A-User itself, and it says the answer
        if (Spatial.EventsQuestion(text) is { } building)
        {
            Say("A-User", await SpatialServices.AskAsync(inside, m, User, "events " + building) ?? "Nobody answers about the events now.");
            return;
        }
        // A CORRECTION IS NOT AN ORDER (N-82, Teaching.cs): it is translated, said back and kept only if accepted.
        try { if (await TaughtAsync(text)) return; }
        catch (Exception e) { pending = null; Say("A-User", $"I could not take that as a correction ({e.Message}). Nothing is kept."); return; }
        // the yes or no to what the A-User said it would do does not wait behind the order it answers
        if (OrderGoal.Answer(text) is not null) { await GiveAsync(text); return; }      // (2026-12-17: not held back while the waiting orders are given: the yes to an order given from the queue waited behind that very order, for five minutes)
        // ONE ORDER AT A TIME (2026-12-08: an order given while the last was being worked out replaced it, and the actions of both came out mixed). While the A-User is at work the
        // next order waits; "stop" drops what is in hand and what waits.
        lock (orders)
        {
            if (pumping || !Idle) { if (AIF.Controller.TurnTrace.Enabled) Console.WriteLine($"A-User {User} [busy] pumping={pumping} thinking={thinking} performing={performing} accepted={acceptedOf}/{commands} quiet={Environment.TickCount64 - Interlocked.Read(ref active)} ms"); orders.Enqueue(step); Say("A-User", "I am still on your last order; this one comes next."); Pump(); return; }
            pumping = true;
        }
        toBeTaken = step.Ordered;
        try { await ObeyAsync(text); }
        finally { lock (orders) { pumping = false; if (orders.Count > 0) Pump(); } }
    }

    // One of its own steps: what is already so is said (E1), the rest is said back. False when it is the Module's after all.
    private async Task<bool> OwnAsync(OrderReader.Said p)
    {
        var (action, target) = (p.Action, Who(p.Target));
        if (BoardingSaid(p.Words)) { Propose("get on board the CAV", BoardAsync); return true; }
        if (aboard is not null && (action is "leave" or "go to" || MeansOf(action) is not null))
        {
            // out of the car first; what else was ordered is then the Module's or its own, as always
            var isOut = await LeaveCavAsync(action == "leave");
            if (action == "leave") { if (isOut) Say("A-User", "I am out of the CAV."); return true; }
            if (!await OwnItAsync(p)) return false;
        }
        var shown = target == "me" ? "you" : (await ItemsAsync()).Any(t => IsNamed(t, p.Target)) ? p.Target : "the " + target;
        switch (action)
        {
            case "stop":
                // what is dropped is what was ordered before; what is said after "stop" is still done
                await StopOrderAsync();
                return true;
            case "wait": Say("A-User", "All right: I am waiting."); return true;
            case "sit" or "sit in":
                // BESIDE SOMEBODY (2027-01-01: told "sit down next to me" from the foyer, with its human in the auditorium, it asked where): the room is that of whom it is to sit beside
                var whom = await BesideWhomAsync(p.Words);
                if (whom is { } beside_)
                {
                    if (beside_.At.In is not { } theirs || !(await PlanAsync()).Any(r => (string?)r["Room"] == RoomOf(theirs) && r["Seats"] is JsonArray { Count: > 0 })) { NotDone($"There are no seats where {(beside_.Name == "you" ? "you are" : beside_.Name + " is")}."); return true; }
                    if (await SeatedAsync() is not null && await SelfAsync() is { } own && own.From(beside_.At.X, beside_.At.Y) <= Adjoining) { Say("A-User", $"I am already sitting next to {beside_.Name}."); return true; }
                    Propose($"sit down next to {beside_.Name}", async () =>
                    {
                        try { if (await ToPlaceAsync(RoomOf(theirs), false)) await SitAsync(p.Words.ToLowerInvariant()); }
                        catch (Exception e) { NotDone($"I could not sit: {e.Message}"); }
                    });
                    return true;
                }
                if (await SeatedAsync() is { } seat && (target.Length == 0 || await SittingRoomAsync(target) is not { } wanted || wanted == RoomOf(seat))) { Say("A-User", "I am already sitting."); return true; }
                var sitsIn = target.Length > 0 ? await SittingRoomAsync(target) : null;
                Propose(Regex.Replace(p.Words, @"\b(me|my)\b", x => x.Value.ToLowerInvariant() == "me" ? "you" : "your", RegexOptions.IgnoreCase), async () =>
                {
                    try { if (sitsIn is null || await ToPlaceAsync(sitsIn, false)) await SitAsync(p.Words.ToLowerInvariant()); }
                    catch (Exception e) { NotDone($"I could not sit: {e.Message}"); }
                });
                return true;
            case "leave":
                if (await FrontDoorHereAsync() is not { } hall) return false;
                Propose("go out and leave the door open", async () => { if (await ToPlaceAsync(hall + "-Doorstep", false) && (FrontDoorOf(hall)?["id"] is not { } left || await ShownAsync("leave the door open", Check.PropertyAsync((string)left!, "OpenState", "Open")))) Say("A-User", "I am outside, and the door is open."); });
                return true;
            case "stand up":
                if (await SeatedAsync() is not { } from) { Say("A-User", "I am already standing."); return true; }
                Propose("stand up", () => StandUpAsync(from));
                return true;
            case "turn left" or "turn right" or "turn around" or "turn to":
                var toward = action == "turn to" ? target : action[5..];
                var (heading, facing, _, _) = await TowardAsync(toward);
                if (heading is null) NotDone($"I see nothing called {p.Target} to turn to.");
                else if (action == "turn to" && Math.Abs(((heading.Value - facing) % 360 + 540) % 360 - 180) < 20) Say("A-User", $"I am already facing {shown}.");
                else Propose(action == "turn to" ? $"turn to {shown}" : action, () => TurnAsync(toward, shown));
                return true;
            case "close":
                var door = Regex.IsMatch(target, @"\bdoor$") ? await DoorSaidAsync(target) : null;
                if (door is null) NotDone(Regex.IsMatch(target, @"\bdoor$") ? $"I see no {target}." : $"I cannot close the {target}.");
                else if (!IsOpen((string)door["id"]!)) Say("A-User", $"The {target} is already closed.");
                else Propose($"close the {target}", () => CloseAsync(door));
                return true;
            case "stand in front of" or "stand behind" or "stand between":
                if (await BesideAsync(action, p.Target) is not { } spot) { NotDone($"I see nothing called {p.Target} here."); return true; }
                var where = action == "stand between" ? p.Target : shown;
                Propose($"{action} {where}", () => PlaceAsync(spot, false, $"I am {(action == "stand between" ? "between" : action[6..])} {where}."));
                return true;
            case "go to" or "walk to" when await OwnSeatAsync(p.Target) is { } kept:
                if (await WhereAsync() == kept) { Say("A-User", "I am already in my seat."); return true; }
                Propose($"{(action == "walk to" ? "walk" : "go")} to my {target}", async () => { if (await ToPlaceAsync(m.Get(kept)?.Location ?? kept, action == "walk to") && await SitAsync("", kept)) lastSeat = kept; });
                return true;
            case "go to" or "walk to" or "go close to" or "walk close to":
                if (await ObjectAsync(target) is not { } it) return false;
                var (near, foot) = (action.Contains("close"), action.StartsWith("walk", StringComparison.Ordinal));
                if (it.Within) { Say("A-User", $"I am already {(it.Door ? "at" : "close to")} {shown}."); return true; }
                Propose($"{(foot ? "walk" : "go")} {(near ? "close to" : "to")} {shown}", () => NearAsync((it, shown, foot)));
                return true;
        }
        if (Regex.Match(action, @"^make (\d+) steps? (back|forward|left|right|(?:away from|towards) .+)$") is { Success: true } pace)
        {
            var (count, way) = (int.Parse(pace.Groups[1].Value), pace.Groups[2].Value);
            Propose($"make {Paced(count, way)}", () => PaceAsync(count, way));
            return true;
        }
        return false;
    }

    // Beside whom the words say to sit: its human ("me", or its name) or a Persona of that name, and where that one is; null when they say nobody ("by the door").
    private async Task<(string Name, Pov At)?> BesideWhomAsync(string words)
    {
        if (Regex.Match(words, @"\b(?:next to|beside|close to|near|by|with) (?<who>\p{L}+)", RegexOptions.IgnoreCase) is not { Success: true } q) return null;
        var who = q.Groups["who"].Value;
        if (who.Equals("me", StringComparison.OrdinalIgnoreCase) || who.Equals(HName, StringComparison.OrdinalIgnoreCase)) return await HumanAsync() is { } human ? ("you", human) : null;
        if (who.Equals(Self, StringComparison.OrdinalIgnoreCase) || (await ItemsAsync()).FirstOrDefault(t => IsNamed(t, who)) is not { } other) return null;
        return await PovOfAsync(other.ID) is { } at ? (char.ToUpperInvariant(who[0]) + who[1..], at) : null;
    }
    private const double Adjoining = 1.5;      // metres: the seat beside another
    // THE SEATS FROM THE NEAREST ON: one at the side comes before one in front or behind as near, since beside is at the side.
    public static IEnumerable<JsonObject> FromBeside(IEnumerable<JsonObject> seats, double x, double y, double yaw)
    {
        var a = yaw * Math.PI / 180;
        double Away(JsonObject q) { var (dx, dy) = ((double)q["x"]! - x, (double)q["y"]! - y); return Math.Abs(Math.Cos(a) * dx + Math.Sin(a) * dy) + 2 * Math.Abs(-Math.Sin(a) * dx + Math.Cos(a) * dy); }
        return seats.OrderBy(Away);
    }

    // The room behind the front door of the home it is in; null when it is in none.
    private async Task<string?> FrontDoorHereAsync() => await WhereAsync() is { } at && !RoomOf(at).EndsWith("-Doorstep", StringComparison.Ordinal) && HomeOf(RoomOf(at)) is { } home
        ? (string?)(await PlanAsync()).FirstOrDefault(r => (string?)r["Building"] == home && (string?)r["Door"]?["from"] == "MVS")?["Room"] : null;

    // Its own seat of a meeting room ("your seat", "your seat in the MMM room"): the one given to it, or the last it had there.
    private async Task<string?> OwnSeatAsync(string target) => Regex.IsMatch(target, $@"^{Regex.Escape(Self)}'s seat\b", RegexOptions.IgnoreCase) ? (await SeatOfTheAUserAsync())?.Seat ?? lastSeat : null;

    private async Task<string?> SeatedAsync() => await WhereAsync() is { } at && Regex.IsMatch(at, @"-S\d+$") ? at : null;
    private async Task<string?> RoomNamedAsync(string words)
    {
        var rooms = (await PlanAsync()).Where(r => string.Equals((string?)r["Name"], words, StringComparison.OrdinalIgnoreCase) || (string?)r["Kind"] == words).ToList();
        // "THE MEETING ROOM" (N-108: there are eleven): that of its own seat, or of the meeting that is on
        if (rooms.Count == 0 && string.Equals(words, "meeting room", StringComparison.OrdinalIgnoreCase)) return (string?)(await SeatOfTheAUserAsync())?.Room["id"];
        var home = await WhereAsync() is { } at ? HomeOf(at) : null;
        return (string?)(rooms.FirstOrDefault(r => (string?)r["Building"] == home) ?? rooms.FirstOrDefault())?["Room"];
    }

    // The room to sit in: the one named; else, where a building is named ("the theatre"), its room that has seats.
    private async Task<string?> SittingRoomAsync(string words) => await RoomNamedAsync(words)
        ?? (string?)(await PlanAsync()).FirstOrDefault(r => r["Seats"] is JsonArray { Count: > 0 } && (string?)r["BuildingName"] is { Length: > 0 } b && words.Contains(b, StringComparison.OrdinalIgnoreCase))?["Room"];

    // Up from the seat, one step in front of it, in the room it is in.
    private async Task StandUpAsync(string seat)
    {
        if (await SelfAsync() is not { } self) { NotDone("I do not know where I am."); return; }
        var yaw = self.Yaw;
        var a = yaw * Math.PI / 180;
        var room = RoomOf(seat);
        var centre = World.CentreOf(World.Load(repo), room);
        // beside the seat, not onto what is before it
        var to = await FreeAsync(room, self.X + Math.Cos(a) * 0.8, self.Y + Math.Sin(a) * 0.8);
        await MoveAsync(room, to.X - centre.X, to.Y - centre.Y, yaw, "I am standing.", "stand up");
    }

    // THE FRONT OF A THING (D2, D3): a vehicle's and a person's is where it faces; one with no front has as its front the side towards the person who speaks. Where to stand, and facing what.
    private async Task<(string Place, double X, double Y, double Yaw)?> BesideAsync(string action, string target)
    {
        if (action == "stand between")
        {
            var items = await ItemsAsync();
            var two = new List<Pov>();
            foreach (var n in target.Split(" and "))
                if (items.FirstOrDefault(t => Who(n) == "me" ? t.Kind == "Persona" && t.Holder == m.HumanProcessOf(User) : IsNamed(t, n.Trim())) is { } one && await PovOfAsync(one.ID) is { In: not null } where) two.Add(where);
            if (two.Count != 2) return null;
            double x1 = two[0].X, y1 = two[0].Y, x2 = two[1].X, y2 = two[1].Y;
            // half-way, facing across the line between the two
            return (RoomOf(two[0].In!), (x1 + x2) / 2, (y1 + y2) / 2, MInstance.Heading(-(y2 - y1), x2 - x1));
        }
        var what = Who(target);
        var speaker = await HumanAsync() is { } h ? (h.X, h.Y) : ((double X, double Y)?)null;
        double fx, fy, x, y, stand; string place;
        if (what == "table")
        {
            // the table of the room is what its seats are round
            if (await WhereAsync() is not { } at) return null;
            var room = (await PlanAsync()).FirstOrDefault(r => (string?)r["Room"] == RoomOf(at));
            if (room?["Seats"] is not JsonArray { Count: >= 4 } seats || (string?)room["Kind"] != "meeting") return null;
            (place, x, y) = ((string)room["Room"]!, seats.Average(s => (double)s!["x"]!), seats.Average(s => (double)s!["y"]!));
            var (cx, cy) = (x, y);
            stand = seats.Max(s => Math.Sqrt(Math.Pow((double)s!["x"]! - cx, 2) + Math.Pow((double)s["y"]! - cy, 2))) + 0.8;
            (fx, fy) = (0, 0);
        }
        else
        {
            if (await ObjectAsync(what) is not { } it) return null;
            (place, x, y, stand) = (it.Place, it.X, it.Y, it.Stand + 0.4);
            var a = it.Yaw * Math.PI / 180;
            (fx, fy) = it.Faces ? (-Math.Sin(a), Math.Cos(a)) : (0, 0);
        }
        if (fx == 0 && fy == 0)
        {
            var (px, py) = speaker ?? (x, y - 1);
            var far = Math.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
            (fx, fy) = far < 0.05 ? (0, -1) : ((px - x) / far, (py - y) / far);
        }
        if (action == "stand behind") (fx, fy) = (-fx, -fy);
        return (place, x + fx * stand, y + fy * stand, MInstance.Heading(-fx, -fy));
    }

    private async Task PlaceAsync((string Place, double X, double Y, double Yaw) spot, bool onFoot, string done)
    {
        if (!await ToPlaceAsync(spot.Place, onFoot)) return;
        var centre = World.CentreOf(World.Load(repo), spot.Place);
        await MoveAsync(spot.Place, spot.X - centre.X, spot.Y - centre.Y, spot.Yaw, done, "go there");
    }

    // Into the place where something is, through the doors on the way, when it is another than the one it is in.
    private async Task<bool> ToPlaceAsync(string place, bool onFoot) =>
        await WhereAsync() is not { } at || RoomOf(at) == place || await GoAsync(at, place, onFoot, new JsonObject { ["Header"] = "PAF-PAV-V1.6", ["MInstanceID"] = m.ID, ["PortableAvatarID"] = $"pav-to-{User}-{++made}" });

    private async Task MoveAsync(string place, double x, double y, double yaw, string done, string what)
    {
        await MayWalkAsync(place);
        var middle = World.CentreOf(World.Load(repo), place);
        var free = await FreeAsync(place, middle.X + x, middle.Y + y);      // W59
        (x, y) = (free.X - middle.X, free.Y - middle.Y);
        var r = await me.PerformAsync("MM-Move", Uc2.C(Persona, to: place, with: [DoorUseCase.Attitude($"SA-own-{User}-{++made}", x, y, yaw > 180 ? yaw - 360 : yaw)]));
        if (r.Http is < 200 or >= 300) { NotDone($"I could not {what}: {r.Response.PaStatus.Detail ?? r.Response.PaStatus.Code}"); return; }
        var centre = World.CentreOf(World.Load(repo), place);
        if (await ShownAsync(what, Check.AtAsync(place, centre.X + x, centre.Y + y, yaw))) Say("A-User", done);
    }
}
