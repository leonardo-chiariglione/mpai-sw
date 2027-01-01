// NOTICE (third-party models and data). This source file is released under the BSD 3-Clause licence of this repository.
// The models and the databases it uses, and the data derived from them, are not part of it: each has its own licence, and some
// restrict use (for example to non-commercial research). Read THIRD-PARTY-NOTICES.md and the Terms of the AccessSources of the AIM.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Mpai.Mmc.Edp;

// THE DIALOGUE OF A SALESCLERK AND OF THE SHOP'S MANAGER (M3373, the MMM mall): both are A-Users. Orders, requests and matters of policy are read by rules (D1 to D11);
// a sentence the rules do not read is put to the language model, which may say only what the shop's data say. With no model the clerk says it has not understood.
public sealed class ShopDialogue
{
    public sealed record Pair(string Name, string Frame, string Lenses, string GoodFor, int Price, int Lowest, string Colour, bool Polarised, string Width, string[] Uses);
    public sealed record Line(string Who, string Text);
    // What happens in the shop: show (Items), wear / takeoff (Item), view ("far"/"near"), grant, light (Intensity, Spectrum, Walls), manager, sell (Item, Price).
    public sealed record Act(string Kind, string? Item = null, string[]? Items = null, int Price = 0, double? Intensity = null, string? Spectrum = null, double? Walls = null, string? To = null);
    public sealed record Turn(IReadOnlyList<Line> Lines, IReadOnlyList<Act> Acts);

    public sealed class State
    {
        public bool Greeted, ManagerThere, Sold, Granted, Offered, AskedUse;
        public string? Use, Worn, Before, Talked;
        public int Refusals, Offer, Bargains, Received, Price;
        public string? Due, OfferedFor, SentTo;
        public bool ToBeSent;
        public bool AskedWhich, AskedTry;
        public double Intensity = 1.0, Walls = 0.5;
        public string Spectrum = "daylight";
        public List<string> Shown = [], Tried = [];
        public List<string> Spoken = [];      // every pair shown or named in the visit
        public string? Priced;                // the one pair whose price was the last thing asked
        public List<Line> Said = [];
    }

    public const string Clerk = "Anna", Manager = "Pete", Buyer = "Buyer";
    public IReadOnlyList<Pair> Pairs { get; }
    private readonly Func<string, string, JsonObject, Task<string>>? model;
    public ShopDialogue(IReadOnlyList<Pair> pairs, Func<string, string, JsonObject, Task<string>>? model = null) { Pairs = pairs; this.model = model; }

    public static List<Pair> PairsOf(string json) =>
        JsonNode.Parse(json)!["Pairs"]!.Deserialize<List<Pair>>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    public Turn Greet(State s)
    {
        var t = new Build(s);
        if (!s.Greeted) { s.Greeted = true; t.Say(Clerk, "Good morning, welcome to MMM mall. I am Anna, the virtual salesclerk. What are you looking for?"); }
        return t.Done();
    }

    public async Task<Turn> HeardAsync(string said, State s)
    {
        var text = said.Trim();
        var to = Regex.Match(text, @"^(anna|pete)\b[\s,:]*", RegexOptions.IgnoreCase);
        if (to.Success) text = text[to.Length..];
        var t = new Build(s);
        s.Greeted = true;
        s.Said.Add(new Line(Buyer, said.Trim()));
        if (to.Success && to.Groups[1].Value.Equals("pete", StringComparison.OrdinalIgnoreCase) && !s.ManagerThere) CallManager(t);
        if (!Sending(text, t) && !Read(text.ToLowerInvariant().Replace('’', '\''), t)) await AskModel(text, t);
        return t.Done();
    }

    // THE BUYER'S TRANSACTION HAS ARRIVED: the pair is the Buyer's once what was received covers its price
    public Turn Paid(int amount, State s)
    {
        var t = new Build(s);
        if (s.Sold) { t.Sell($"I have received {amount}, but your pair is already paid."); return t.Done(); }
        s.Received += amount;
        if (s.Due is null && (s.Worn ?? s.Talked) is { } p) (s.Due, s.Price) = (p, s.Offered && s.OfferedFor == p ? s.Offer : Of(p).Price);
        if (s.Due is null) t.Sell($"I have received {s.Received}. Which pair is it for?");
        else if (s.Received < s.Price) t.Sell($"I have received {s.Received}. {s.Due} is {s.Price}: {s.Price - s.Received} more and it is yours.");
        else { s.Sold = true; t.Acts.Add(new Act("sell", s.Due, Price: s.Price)); t.Sell($"Thank you. {s.Due} is yours for {s.Price}." + (s.ToBeSent ? " To which address shall I send it? Say: send it to, and the address." : "")); }
        return t.Done();
    }

    // SENDING THE PAIR BOUGHT TO AN ADDRESS IN THE UNIVERSE (2026-12-28: "send the Bora sunglasses to this universe address..."): only a pair that is paid leaves the shop.
    // The address is kept as it is said.
    private bool Sending(string text, Build b)
    {
        // however it is led in and however it is asked (2026-12-28: "no, send the sunglasses to 12 Rose Street" was not understood)
        var order = Regex.Match(text, @"^\W*(?:(?:no|yes|ok|okay|and|now|then|so|good|fine|well|great|thanks|thank you|anna|pete)\b[\s,.;:!-]*)*"
            + @"(?:(?:please\s+|(?:can|could|will|would) you\s+(?:please\s+)?|i (?:want|would like) you to\s+|i'd like you to\s+)?(?:send|ship|deliver|mail)\s+(.+)$"
            + @"|(?:i (?:want|would like|need)|i'd like|have|get)\s+(.*?)\s*\b(?:sent|shipped|delivered|mailed)\b(.*)$)", RegexOptions.IgnoreCase);
        if (!order.Success) return false;
        var said = order.Groups[1].Success ? order.Groups[1].Value : $"{order.Groups[2].Value} {order.Groups[3].Value}";
        var parts = Regex.Split(said, @"\bto\b", RegexOptions.IgnoreCase);
        var what = parts[0].ToLowerInvariant();
        var named = Pairs.FirstOrDefault(p => Has(what, $@"\b{p.Name.ToLowerInvariant()}\b"));
        if (named is null && !Has(what, @"\b(it|them|these|glasses|sunglasses|pair|model|purchase)\b")) return false;
        var address = parts.Length < 2 ? "" : string.Join("to", parts[1..]);
        address = Regex.Replace(address.Trim(), @"^(?:(?:this|the|my|following)\s+)*(?:(?:universe|real[- ]world)\s+)?(?:address\b)?\s*(?:is\b)?[\s:,]*", "", RegexOptions.IgnoreCase).Trim().TrimEnd('.', '!', '?').Trim();
        if (Regex.IsMatch(address, @"^(?:(?:a|an|some|another|any)\s+(?:location|place|address)\b.*|(?:the\s+)?universe)$", RegexOptions.IgnoreCase)) address = "";      // no address yet: it is asked for
        var s = b.S;
        var pair = named?.Name ?? s.Due;
        if (!s.Sold) b.Sell(pair is null ? "There is no paid pair to send yet. Which pair would you like?" : $"{pair} is not paid yet: make a transaction of {(s.Due == pair ? s.Price : Of(pair).Price)} to MMM mall, then I can send it.");
        else if (pair != s.Due) b.Sell($"The pair you bought is {s.Due}, not {pair}.");
        else if (s.SentTo is not null) b.Sell($"{s.Due} has already been sent to {s.SentTo}.");
        else if (address.Length == 0) b.Sell($"To which address shall I send {s.Due}? Say: send it to, and the address.");
        else
        {
            s.SentTo = address;
            if (s.Worn == s.Due) s.Worn = null;
            b.Acts.Add(new Act("send", s.Due, To: address));
            b.Sell($"Thank you. {s.Due} is on its way to {address}.");
        }
        return true;
    }

    private sealed class Build(State s)
    {
        public State S = s;
        private readonly List<Line> lines = [];
        public readonly List<Act> Acts = [];
        public void Say(string who, string words) { var l = new Line(who, words); lines.Add(l); S.Said.Add(l); }
        public void Sell(string words) => Say(S.ManagerThere ? Manager : Clerk, words);
        public Turn Done() => new(lines, Acts);
    }

    private static bool Has(string t, string pattern) => Regex.IsMatch(t, pattern);
    private Pair Of(string name) => Pairs.First(p => p.Name == name);
    private static string And(IEnumerable<string> a) { var l = a.ToList(); return l.Count < 2 ? string.Concat(l) : string.Join(", ", l.Take(l.Count - 1)) + " and " + l[^1]; }
    private static string Describe(Pair p) => $"{p.Name}: {p.Frame.ToLowerInvariant()}, {p.Lenses.ToLowerInvariant()} lenses, {p.Price}";

    // A CHOICE AMONG THE PAIRS OFFERED, HOWEVER IT IS SAID (rule W32, 2026-12-29: "take the cheaper one" was answered with the discount policy): "the ..." or a verb of choosing, and what
    // tells the pair from the others. "a cheaper one" or "do you have..." asks for others and is no choice.
    private const string Choice = @"^\W*(?:(?:yes|ok|okay|good|fine|then|so|please|anna|pete)\b[\s,.!]*)*(?=the\b|i\b|let|take|buy|choose|have|go|give)"
        + @"(?:(?:i(?:'ll| will| want(?: to)?| would like(?: to)?|'d like(?: to)?)|let'?s|let me)\s+)?(?:(?:take|buy|choose|have|go with|go for|give me)\s+)?(?:the\s+)?"
        + @"(?:first|second|third|fourth|last|other|cheaper|cheapest|less expensive|least expensive|dearer|dearest|more expensive|most expensive|grey|gray|brown|orange|green|poli?ari[sz]ed)"
        + @"(?:\s+(?:one|pair|model|glasses|sunglasses))?(?:[\s,]+please)?\W*$";

    // Which pair is meant: by name, by its place among those shown, by colour, "the other one", "the one before", "them".
    private Pair? Meant(string t, State s)
    {
        foreach (var p in Pairs) if (Has(t, $@"\b{p.Name.ToLowerInvariant()}\b")) return p;
        var nth = Regex.Match(t, @"\b(first|second|third|fourth|last)\b");
        if (nth.Success && s.Shown.Count > 0)
        {
            var i = nth.Value switch { "first" => 0, "second" => 1, "third" => 2, "fourth" => 3, _ => s.Shown.Count - 1 };
            if (i < s.Shown.Count) return Of(s.Shown[i]);
        }
        // of two offered and nothing worn, "the other one" is the one not spoken of
        if (s.Worn is null && s.Shown.Count == 2 && s.Talked is { } last && s.Shown.Contains(last) && Has(t, @"\bthe other\b")) return Of(s.Shown.First(n => n != last));
        // by what it costs or does, among those offered
        var among = (s.Shown.Count > 0 ? s.Shown.Select(Of) : Pairs).ToList();
        if (Has(t, @"\bthe (cheaper|cheapest|less expensive|least expensive)\b")) return among.MinBy(p => p.Price);
        if (Has(t, @"\bthe (dearer|dearest|more expensive|most expensive)\b")) return among.MaxBy(p => p.Price);
        if (Has(t, @"\bthe poli?ari[sz]ed\b") && among.Count(p => p.Polarised) == 1) return among.First(p => p.Polarised);
        var colour = Regex.Match(t, @"\b(grey|gray|brown|orange|green)\b");
        if (colour.Success) return Pairs.FirstOrDefault(p => p.Colour == colour.Value.Replace("gray", "grey"));
        if (Has(t, @"\b(before|previous|earlier)\b") && s.Before is not null) return Of(s.Before);
        if (Has(t, @"\b(other|another)\b.*\b(one|pair)\b") && s.Worn is not null) return s.Shown.Where(n => n != s.Worn).Select(Of).FirstOrDefault();
        if (Has(t, @"\b(them|these|those|it|this one|that one|the pair)\b")) return s.Worn is not null ? Of(s.Worn) : s.Talked is not null ? Of(s.Talked) : null;
        return null;
    }

    private void Show(Build t, IEnumerable<Pair> pairs, string words)
    {
        var names = pairs.Select(p => p.Name).ToArray();
        t.S.Shown = [.. names];
        t.S.Spoken = [.. t.S.Spoken.Union(names)];
        t.S.Talked = names.Length == 1 ? names[0] : t.S.Talked;
        t.Acts.Add(new Act("show", Items: names));
        t.Sell(words);
    }

    private void Wear(Build t, Pair p)
    {
        var s = t.S;
        if (s.Worn == p.Name) { t.Sell($"You are already wearing {p.Name}."); return; }
        if (s.Worn is not null) s.Before = s.Worn;
        s.Worn = s.Talked = p.Name;
        if (!s.Tried.Contains(p.Name)) s.Tried.Add(p.Name);
        if (!s.Shown.Contains(p.Name)) { s.Shown.Add(p.Name); t.Acts.Add(new Act("show", Items: [.. s.Shown])); }
        t.Acts.Add(new Act("wear", p.Name));
        t.Sell($"Here is {p.Name} on you.");
    }

    private void CallManager(Build t)
    {
        var s = t.S;
        if (s.ManagerThere) { t.Say(Manager, "I am here. How can I help?"); return; }
        t.Say(Clerk, "Let me call the manager.");
        s.ManagerThere = true;
        t.Acts.Add(new Act("manager"));
        var p = s.Worn ?? s.Talked;
        t.Say(Manager, p is null ? "Good afternoon, I am Pete, the manager. How can I help you?" : $"Good afternoon, I am Pete, the manager. I hear you like {p}. How can I help you?");
    }

    private void Grant(Build t)
    {
        if (t.S.Granted) return;
        t.S.Granted = true;
        t.Acts.Add(new Act("grant"));
        t.Say(Clerk, "You may now change the lighting and the walls of the shop.");
    }

    private bool Light(string t, Build b)
    {
        var s = b.S;
        if (!Has(t, @"\b(light|lights|lighting|lamps?|walls?|bright\w*|dark\w*|dim\w*|afternoon|noon|evening|morning|sunset|sunny|sunshine|cloudy|overcast|warm\w*|cool\w*|cold\w*|blue\w*|red\w*|yellow\w*|daylight|neon|reflect\w*|glossy|matte|shiny)\b")) return false;
        var about = Has(t, @"\b(light|lights|lighting|lamps?|walls?|daylight)\b");
        var change = Has(t, @"\b(make|set|turn|change|try|put|switch|more|less|can i|could i|may i|let me|i want|i would like|i'd like)\b") || about;
        if (!change && !s.Granted) return false;
        if (Has(t, @"\b(lenses|frame|glasses|pair)\b") && !about) return false;
        double? intensity = null, walls = null; string? spectrum = null;
        if (Has(t, @"\b(afternoon|sunset|evening)\b")) { spectrum = "warm"; intensity = 0.8; }
        if (Has(t, @"\b(noon|sunny|sunshine|bright sun)\b")) { spectrum = "daylight"; intensity = 1.6; }
        if (Has(t, @"\b(cloudy|overcast|dull)\b")) { spectrum = "cool"; intensity = 0.6; }
        if (Has(t, @"\b(warm\w*|red\w*|yellow\w*)\b")) spectrum = "warm";
        if (Has(t, @"\b(cool\w*|cold\w*|blue\w*|neon)\b")) spectrum = "cool";
        if (Has(t, @"\b(daylight|white light|neutral|normal)\b")) spectrum = "daylight";
        var wall = Has(t, @"\bwalls?\b|\breflect");
        var up = Has(t, @"\b(brighter|more light|stronger|lighter|glossy|shiny|more reflect\w*|bright)\b");
        var down = Has(t, @"\b(darker|dim\w*|less light|weaker|matte|less reflect\w*|dark)\b");
        if (wall) { if (up) walls = Math.Min(1, s.Walls + 0.25); if (down) walls = Math.Max(0, s.Walls - 0.25); }
        else { if (up) intensity = Math.Min(2, s.Intensity + 0.4); if (down) intensity = Math.Max(0.2, s.Intensity - 0.4); }
        var asked = intensity is not null || walls is not null || spectrum is not null;
        if (!asked && !about) return false;
        Grant(b);
        if (!asked) { b.Say(Clerk, "Tell me what to try: brighter or darker, warm, cool or daylight, and walls that reflect more or less."); return true; }
        s.Intensity = intensity ?? s.Intensity; s.Walls = walls ?? s.Walls; s.Spectrum = spectrum ?? s.Spectrum;
        b.Acts.Add(new Act("light", Intensity: s.Intensity, Spectrum: s.Spectrum, Walls: s.Walls));
        b.Say(Clerk, "There you are.");
        return true;
    }

    // The rules. False: the sentence is not one they read.
    private bool Read(string t, Build b)
    {
        var s = b.S;
        var named = Meant(t, s);
        // a pair spoken of is the one "it" means afterwards (2026-12-28: "Bora looks good enough" - "I buy it" - "Which pair would you like?")
        var byName = Pairs.FirstOrDefault(p => Has(t, $@"\b{p.Name.ToLowerInvariant()}\b"));
        if (byName is not null) { s.Talked = byName.Name; if (!s.Spoken.Contains(byName.Name)) s.Spoken.Add(byName.Name); }
        var priced = s.Priced; s.Priced = null;
        var answersWhich = s.AskedWhich; s.AskedWhich = false;
        var answersTry = s.AskedTry; s.AskedTry = false;
        var chooses = named is not null && Has(t, Choice);
        // the choice is done with no further question: the pair chosen is tried when that was asked, otherwise bought
        if (chooses && answersTry && !Has(t, @"\b(buy)\b")) { Wear(b, named!); return true; }

        if (Has(t, @"\b(leave (it|them)|i('ll| will|'m going to| am going to)? (leave|go(?! (for|with)\b))\b|good ?bye|bye\b|not (buying|today|interested)|i('ll| will) think (about it|it over)|some other time|another time|no,? thank|give up\b|forget (it|about it)\b|never ?mind\b|no deal\b|i('ll| will) pass\b|i (won'?t|will not|am not going to) (buy|take)\b|not worth it\b)"))
        {
            // leaving because of the price: the policy is stated, and the manager is called (D8, D9)
            if (!s.Sold && !s.ManagerThere && Has(t, @"\b(expensive|price|dear|pricey|discount)\b")) b.Say(Clerk, "I am sorry: we give discounts only for regular purchases.");
            if (s.Sold) b.Sell("Goodbye, and enjoy your glasses.");
            else if (!s.ManagerThere) { b.Say(Clerk, "Before you go, let me call the manager."); s.ManagerThere = true; b.Acts.Add(new Act("manager")); b.Say(Manager, s.Worn is { } w ? $"Good afternoon, I am Pete, the manager. I hear you like {w}. Is something holding you back?" : "Good afternoon, I am Pete, the manager. Is there something you did not find?"); }
            else b.Say(Manager, "Of course. Thank you for your visit, and come back when you like.");
            return true;
        }

        // A CHEAPER PAIR IS ANOTHER PAIR, NOT A DISCOUNT (2026-12-28: "do you have a cheaper one?" was answered with the discount policy)
        if (Has(t, @"\b(cheaper|less expensive) (one|ones|pair|model|glasses|sunglasses)\b|\b(something|anything|any|what|which|do you have|have you got|show)\b[^.?!]*\b(cheaper|less expensive)\b")
            && !chooses && !Has(t, @"\b(discount|price|make (it|them)|give me a|take|buy)\b"))
        {
            var than = (s.Worn ?? s.Talked) is { } held ? Of(held) : s.Shown.Count > 0 ? s.Shown.Select(Of).MinBy(p => p.Price)! : Pairs.MaxBy(p => p.Price)!;
            var less = Pairs.Where(p => p.Price < than.Price).OrderByDescending(p => s.Use is not null && p.Uses.Contains(s.Use)).ThenByDescending(p => p.Price).ToList();
            if (less.Count == 0) b.Sell($"{than.Name}, at {than.Price}, is the least expensive we have.");
            else Show(b, less, $"Yes, cheaper than {than.Name}: {string.Join("; ", less.Select(Describe))}.");
            return true;
        }

        if (!chooses && Has(t, @"\b(discount|cheaper|reduction|better price|lower (the )?price|reduce the price|money off|too (expensive|much|dear|pricey)|\d+ ?(%|percent|per cent) off)\b"))
        {
            var p = s.Worn ?? s.Talked;
            // one who insists after the policy is about to leave without buying (2026-12-28: "anna never calls the manager")
            if (!s.ManagerThere && ++s.Bargains > 1) { CallManager(b); return true; }
            if (!s.ManagerThere) { b.Say(Clerk, "I am sorry: we give discounts only for regular purchases."); if (p is not null) b.Say(Clerk, $"At {Of(p).Price} you get {Of(p).Lenses.ToLowerInvariant()} lenses, good for {Of(p).GoodFor.ToLowerInvariant()}."); return true; }
            if (p is null) { b.Say(Manager, "Tell me first which pair you have in mind."); return true; }
            var pair = Of(p);
            if (s.Offered) b.Say(Manager, $"{s.Offer} is as low as I can go.");
            else { s.Offered = true; s.OfferedFor = p; s.Offer = Math.Max(pair.Lowest, (int)(pair.Price * 0.875)); b.Say(Manager, $"For a new customer I can do {p} at {s.Offer} instead of {pair.Price}: this once, as our discounts are for regular purchases."); }
            return true;
        }
        if (Has(t, @"\b(manager|boss|person in charge|in charge here|your superior)\b")) { CallManager(b); return true; }

        // buying, and saying yes to a price
        var buys = Has(t, @"\b(i('ll| will)? (take|buy)\b|i('ll| will) have|i want to (buy|take)|i would like to (buy|take)|i'd like to (buy|take)|let me (buy|pay)|i('ll| will) (make (a |the )?(transaction|payment)|pay)\b|wrap (them|it) up|sold)\b") && !Has(t, @"\b(not|n't|never|leave|look|walk|photo)\b");
        var agrees = s.Offered && Has(t, @"^\W*(yes|ok|okay|agreed|deal|fine|all right|alright|great|perfect|good)\b");
        // wanting a pair that is named is buying it, and so is naming it when asked which one
        var wants = (byName is not null || (answersWhich && named is not null)) && (answersWhich || Has(t, @"\b(i want|i would like|i'd like|i'll go for|i will go for|i choose|i'm taking|i am taking|give me)\b"))
            && !Has(t, @"\b(try|wear|see|know|look at|about|show|compare|light|on me|not|don't)\b");
        var again = !s.Sold && s.Due is not null && byName?.Name == s.Due && Has(t, @"^\W*(the )?\w+\W*$");     // the pair agreed, named again
        if (buys || wants || chooses || again || agrees || Has(t, @"^\W*(agreed|deal)\b"))
        {
            var p = named?.Name ?? s.Worn ?? s.Talked;
            if (p is null && s.Shown.Count == 0) { s.AskedWhich = true; Show(b, Pairs, $"With pleasure. These are our pairs: {string.Join("; ", Pairs.Select(Describe))}."); return true; }
            if (p is null) { s.AskedWhich = true; b.Sell($"With pleasure. Which one: {string.Join(" or ", s.Shown.Select(n => $"{n} at {Of(n).Price}"))}?"); return true; }
            if (s.Sold) { b.Sell("They are already yours."); return true; }
            var price = s.Offered && s.OfferedFor == p ? s.Offer : Of(p).Price;
            // a pair is sold when it is paid (M3373: "the Buyer makes the Transaction")
            (s.Due, s.Price) = (p, price);
            s.ToBeSent |= Has(t, @"\b(send|sent|ship|shipped|deliver|delivered)\b");
            b.Sell($"Thank you. {p} is {price}: make a transaction of {price} to MMM mall and it is yours.");
            return true;
        }


        if (Has(t, @"\b(see (myself|me\b|how (i|they) look)|look at (myself|me)|from (over there|a distance|afar|far)|step back|further (away|back)|a mirror)\b")) { b.Acts.Add(new Act("view", "far")); b.Say(Clerk, s.Worn is null ? "Here you are, seen from a distance. You are not wearing a pair yet." : $"Here you are with {s.Worn}, seen from a distance."); return true; }
        if (Has(t, @"\b(come back|closer|normal view|(back to|through|with) my own eyes)\b")) { b.Acts.Add(new Act("view", "near")); b.Say(Clerk, "Back to your own eyes."); return true; }

        if (Has(t, @"\b(take (them|it|these) off|take off|remove)\b")) { if (s.Worn is null) b.Sell("You are not wearing any."); else { s.Before = s.Worn; s.Worn = null; b.Acts.Add(new Act("takeoff", s.Before)); b.Sell("Taken off."); } return true; }

        if (Has(t, @"\b(how much|price|cost|costs|expensive is)\b"))
        {
            // "HOW MUCH ARE THEY?" (2027-01-01: after several pairs had been spoken of, it was answered with the price of the last one shown): the pairs shown together; of one pair spoken of alone, that one -
            // and, when its price has just been said, all those spoken of in the visit
            var several = Has(t, @"\b(they|them|these|those|all|each|every|both)\b") && byName is null && s.Worn is null;
            var pick = Has(t, @"\b(all|each|every)\b") && byName is null ? Pairs.ToList()
                : several && priced is not null && s.Spoken.Count > 1 ? s.Spoken.Select(Of).ToList()
                : several && s.Shown.Count > 1 ? s.Shown.Select(Of).ToList()
                : several && s.Talked is { } latest ? [Of(latest)]
                : named is not null ? [named] : s.Worn is { } worn ? [Of(worn)] : s.Shown.Count > 0 ? s.Shown.Select(Of).ToList() : Pairs.ToList();
            if (pick.Count == 1) s.Priced = pick[0].Name;
            b.Sell(And(pick.Select(p => $"{p.Name} is {(s.Offered && p.Name == (s.Worn ?? s.Talked) ? s.Offer : p.Price)}")) + ".");
            return true;
        }

        // facts the data do not hold: never invented (D6)
        if (Has(t, @"\b(uv|ultra ?violet|weigh\w*|warranty|guarantee|return\w*|refund|delivery|deliver|made in|brand|scratch\w*|unbreakable|prescription|photochromic|delivered|sizes? in (mm|millimet))\b")) { b.Sell(s.ManagerThere ? "I do not have that information. I would rather not guess." : "I do not have that information. I can ask the manager."); return true; }

        if (Has(t, @"\b(what|which)\b.*\b(tried|wearing|wore|seen|shown|did you show)\b")) { b.Sell(s.Tried.Count == 0 ? "You have not tried any pair yet." : $"You have tried {And(s.Tried)}." + (s.Worn is null ? "" : $" You are wearing {s.Worn}.")); return true; }

        if (Has(t, @"\b(try|wear|put (on|them|it)|have a go|let me have)\b") && !Has(t, @"\b(light|wall|lighting)\b"))
        {
            var p = named ?? (s.Shown.Count == 1 ? Of(s.Shown[0]) : null);
            if (p is null && s.Shown.Count == 0) Show(b, Pairs, $"Gladly. These are our pairs: {And(Pairs.Select(p => p.Name))}. Which one would you like to try?");
            else if (p is null) b.Sell($"Which one: {And(s.Shown)}?");
            s.AskedTry = p is null;
            if (p is null) return true;
            Wear(b, p);
            return true;
        }

        if (Light(t, b)) return true;

        // doubts (D5) and refusals (D7)
        var small = Has(t, @"\b(small|narrow|tight)\b") && !Has(t, @"\b(face|my head)\b");
        var big = Has(t, @"\b(big|wide|large|loose)\b") && !Has(t, @"\b(face|my head)\b");
        if ((small || big) && (s.Worn ?? s.Talked) is { } on && Has(t, @"\b(look|looks|feel|feels|are|is|seem|seems|too|bit)\b"))
        {
            var mine = Of(on);
            var alt = Pairs.Where(p => p.Name != on && p.Width == (small ? "wide" : "narrow")).OrderByDescending(p => s.Use is not null && p.Uses.Contains(s.Use)).FirstOrDefault();
            if (alt is null) { b.Sell("I have no pair that would be better in that respect."); return true; }
            Show(b, [mine, alt], $"{on} is a {mine.Width} frame. {alt.Name} is {(small ? "wider" : "narrower")}{(mine.Polarised && !alt.Polarised ? ", but its lenses are not polarised, so it would help less with glare" : "")}.");
            return true;
        }
        if (Has(t, @"\b(don'?t like|do not like|not my (style|taste)|not (really )?convinced|ugly|no good|not for me)\b"))
        {
            s.Refusals++;
            if (s.Refusals >= 2) { b.Sell("I understand, I will not insist. Tell me if you would like to see anything else."); return true; }
            var rest = Pairs.Where(p => !s.Shown.Contains(p.Name)).ToList();
            if (rest.Count == 0) rest = Pairs.Where(p => p.Name != s.Worn).ToList();
            Show(b, rest.Take(2), $"Then have a look at {And(rest.Take(2).Select(p => p.Name))}.");
            return true;
        }

        // THE PAIR ASKED FOR IS THE PAIR SHOWN (2026-12-28: "show me the Bora model" was answered with all four)
        if (Has(t, @"\b(show|see|look at|have a look)\b"))
        {
            var asked = Pairs.Where(p => Has(t, $@"\b{p.Name.ToLowerInvariant()}\b")).ToList();
            if (asked.Count == 0 && named is not null && Has(t, @"\b(first|second|third|fourth|last|it|that one|this one|before|previous|earlier)\b")) asked = [named];
            if (asked.Count == 1 && Has(t, @"\bon me\b")) { Wear(b, asked[0]); return true; }
            if (asked.Count > 0) { Show(b, asked, asked.Count == 1 ? $"Here is {Describe(asked[0])}." : $"Here are {string.Join("; ", asked.Select(Describe))}."); return true; }
        }

        // the need, and what to show for it (D2, D3)
        var use = Has(t, @"\b(driv\w*|car|road)\b") ? "driving" : Has(t, @"\b(cycl\w*|bik\w*|sport\w*|running|run|hik\w*)\b") ? "sport" : Has(t, @"\b(read\w*|garden|terrace|books?)\b") ? "reading" : Has(t, @"\b(town|city|walking|everyday|every day|shopping|fashion|style)\b") ? "town" : null;
        var face = Has(t, @"\b(narrow|small|thin)\b.*\b(face|head)\b|\b(face|head)\b.*\b(narrow|small|thin)\b") ? "narrow" : Has(t, @"\b(wide|broad|big|large|round)\b.*\b(face|head)\b|\b(face|head)\b.*\b(wide|broad|big|large)\b") ? "wide" : null;
        // what one can spend, however it is said (2026-12-28: "my budget is below 100" was answered "I do not know")
        var limit = Regex.Match(t, @"\b(?:under|below|less than|at most|no more than|up to|max(?:imum)?(?: of)?|budget(?: is| of)?|(?:spend|afford|i have)(?: only| about)?)\s+(\d{2,})\b|\b(\d{2,})\b(?=[^.?!]{0,15}\b(?:at most|max|maximum|or less|budget)\b)");
        var most = limit.Success ? int.Parse(limit.Groups[1].Success ? limit.Groups[1].Value : limit.Groups[2].Value) : (int?)null;
        var colour = Regex.Match(t, @"\b(grey|gray|brown|orange|green)\b");
        // lenses against glare are the polarised ones (2026-12-28: "with antiglare lenses" was answered "I do not know")
        var glare = Has(t, @"\b(anti[- ]?(glare|reflex|reflective|reflection)|glare[- ]?(free|proof)|(no|without|less|against|cuts?|reduc\w+|stops?|block\w*)( the)? glare)\b");
        var kind = glare || Has(t, @"\bpolari[sz]ed\b") || colour.Success || face is not null || limit.Success || Has(t, @"\b(metal|acetate|round|wraparound|sporty|cheap\w*)\b");
        var asks = Has(t, @"\b(show|see|have|got|any|which|what|recommend|suggest|advise|other|another|more|need|want|looking for|like|prefer|something|(would|will) do)\b") || Has(t, @"^\W*(and |but )?with\b");
        if (use is not null || (kind && asks) || most is not null)
        {
            s.Use = use ?? s.Use;
            var fit = Pairs.Where(p => (use is null || p.Uses.Contains(use))
                && (!glare || p.Polarised)
                && (!Has(t, @"\bpolari[sz]ed\b") || p.Polarised == !Has(t, @"\b(not|non|without|no)\b.{0,6}polari"))
                && (!colour.Success || p.Colour == colour.Value.Replace("gray", "grey"))
                && (face is null || p.Width == face)
                && (most is null || p.Price <= most)
                && (!Has(t, @"\bmetal\b") || p.Frame.Contains("metal", StringComparison.OrdinalIgnoreCase))
                && (!Has(t, @"\bacetate\b") || p.Frame.Contains("acetate", StringComparison.OrdinalIgnoreCase))
                && (!Has(t, @"\bround\b") || face is not null || p.Frame.Contains("round", StringComparison.OrdinalIgnoreCase))
                && (!Has(t, @"\b(wraparound|sporty)\b") || p.Frame.Contains("sporty", StringComparison.OrdinalIgnoreCase))).ToList();
            if (Has(t, @"\bcheap")) fit = fit.OrderBy(p => p.Price).Take(Has(t, @"\bcheapest\b|\b(a|one|the)\b[^.?!]*\b(model|one|pair)\b") ? 1 : 2).ToList();      // "a cheap model" is one
            if (fit.Count == 0 && most is not null && Pairs.Min(p => p.Price) > most) { var low = Pairs.MinBy(p => p.Price)!; Show(b, [low], $"I have nothing at {most} or less. The least expensive is {Describe(low)}."); return true; }
            // what it was wanted for, said before, still counts when only the price is said now
            var none = "";
            if (most is not null && use is null && s.Use is { } wanted && fit.Count > 0)
            {
                var suits = fit.Where(p => p.Uses.Contains(wanted)).ToList();
                if (suits.Count > 0) fit = suits; else none = $"None for {wanted} costs {most} or less. ";
            }
            if (fit.Count == 0) { b.Sell("I have no pair like that. " + And(Pairs.Select(p => p.Name)) + " are what we have."); return true; }
            var why = use switch { "driving" => "For driving I would look at these: polarised lenses cut the glare of the road.", "sport" => "For sport I would look at this.", "reading" => "For reading outdoors I would look at this.", "town" => "For town I would look at these.", _ => glare ? "Against glare you need polarised lenses." : most is not null ? $"{none}At {most} or less I have this." : "This is what I have for that." };
            Show(b, fit, $"{why} {string.Join("; ", fit.Select(Describe))}.");
            return true;
        }
        if (Has(t, @"\b(eyes?|glare|tired|squint|sun hurts|too much sun)\b")) { s.AskedUse = true; b.Sell("Does that happen mostly when you drive, or at other times?"); return true; }
        if (Has(t, @"\b(sun ?glasses|glasses|shades|pair)\b") && Has(t, @"\b(need|want|looking|buy|get|find|would like|i'd like)\b") && !Has(t, @"\b(show|see)\b") && s.Shown.Count == 0) { s.AskedUse = true; b.Sell("With pleasure. What will you mostly use them for: driving, sport, reading, or walking in town?"); return true; }
        if (Has(t, @"\b(show|what do you have|what have you got|see (some|your|the|more|others)|other (ones|pairs)|all of them|everything)\b"))
        {
            var list = !Has(t, @"\b(others?|more|else)\b") ? Pairs.ToList() : Pairs.Where(p => !s.Shown.Contains(p.Name)).ToList();
            if (list.Count == 0) list = Pairs.ToList();
            Show(b, list, $"Here are {And(list.Select(p => p.Name))}.");
            return true;
        }
        if (named is not null && Has(t, @"\b(about|tell|what is|describe|details?)\b")) { s.Talked = named.Name; b.Sell($"{Describe(named)}. Good for {named.GoodFor.ToLowerInvariant()}."); return true; }

        if (Has(t, @"^\W*(hello|hi|good (morning|afternoon|evening|day))\b\W*(anna|pete)?\W*$")) { b.Sell("Good morning. What are you looking for?"); return true; }
        if (Has(t, @"^\W*(thank you|thanks)\b\W*(anna|pete)?\W*$")) { b.Sell("You are welcome."); return true; }
        if (Has(t, @"\b(are you (a )?(real|human|person|robot|machine|virtual))")) { b.Sell("I am a virtual assistant, not a human."); return true; }
        return false;
    }

    // Open conversation (D6): the model answers from the shop's data and what has been said; an answer that brings in a price or a fact the data do not hold is not said.
    private async Task AskModel(string text, Build b)
    {
        var s = b.S;
        var who = s.ManagerThere ? Manager : Clerk;
        const string unknown = "I am not sure I understand. Could you say it in another way?";
        if (model is null) { b.Sell(unknown); return; }
        var data = string.Join("\n", Pairs.Select(p => $"- {p.Name}: frame {p.Frame}; lenses {p.Lenses}; good for {p.GoodFor}; price {p.Price}"));
        var system = $"You are {who}, {(s.ManagerThere ? "the manager" : "the salesclerk")} of an eyewear shop, talking with a customer. The shop sells only these sunglasses:\n{data}\n" +
            "Rules: answer in at most two short sentences. Say about a pair only what is written above; if the customer asks something else, say you do not know. Never offer a discount or another price. " +
            "If the need of the customer is not clear, ask one question." + (s.Worn is null ? "" : $" The customer is wearing {s.Worn}.");
        var talk = string.Join("\n", s.Said.TakeLast(10).Select(l => $"{(l.Who == Buyer ? "Customer" : l.Who)}: {l.Text}"));
        var schema = new JsonObject { ["type"] = "object", ["properties"] = new JsonObject { ["say"] = new JsonObject { ["type"] = "string" } }, ["required"] = new JsonArray("say") };
        string words;
        try { words = ((string?)JsonNode.Parse(await model(system, $"{talk}\n\nThe customer has just said: \"{text}\"\nYour answer:", schema))?["say"] ?? "").Trim(); }
        catch (Exception e) when (e is not OperationCanceledException) { b.Sell(unknown); return; }
        words = Regex.Replace(words, $@"^({Clerk}|{Manager})\s*:\s*", "");
        b.Sell(words.Length > 0 && Kept(words) ? words : unknown);
    }

    public bool Kept(string words) =>
        !Regex.IsMatch(words, @"discount|% ?off|percent|\bUV\b|ultraviolet|warrant|guarantee|refund|free of charge|for free", RegexOptions.IgnoreCase)
        && Regex.Matches(words, @"\b\d{2,}\b").All(m => Pairs.Any(p => p.Price.ToString() == m.Value));
}
