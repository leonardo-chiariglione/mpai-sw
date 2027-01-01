using System.Text.RegularExpressions;
using Mpai.Mmc.Edp;
using Mpai.Pgm;
using Xunit;
using Xunit.Abstractions;

namespace Mpai.Aif.Tests;

// The MMM mall (M3373): the Salesclerk and the Manager, both A-Users.
public class ShopDialogueTests(ITestOutputHelper output)
{
    private static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "AllApps", "MMM", "Mall", "shop.json"))) d = d.Parent;
        return d!.FullName;
    }
    private static List<ShopDialogue.Pair> Pairs() => ShopDialogue.PairsOf(File.ReadAllText(Path.Combine(Root(), "AllApps", "MMM", "Mall", "shop.json")));

    private static string Text(ShopDialogue.Turn t) => string.Join(" ", t.Lines.Select(l => $"{l.Who}: {l.Text}"));
    private static string Acts(ShopDialogue.Turn t) => string.Join(" ", t.Acts.Select(a => a.Kind + (a.Item is null ? "" : "=" + a.Item) + (a.Items is null ? "" : "=" + string.Join("+", a.Items)) + (a.Price == 0 ? "" : "@" + a.Price)));

    // The sample conversation of M3373, with no language model.
    [Fact]
    public async Task TheSampleConversationOfM3373()
    {
        var shop = new ShopDialogue(Pairs());
        var s = new ShopDialogue.State();
        Assert.Contains("virtual salesclerk", Text(shop.Greet(s)));
        async Task Say(string said, string words, string acts = "")
        {
            var t = await shop.HeardAsync(said, s);
            output.WriteLine($"{said}\n    {Text(t)}   [{Acts(t)}]");
            Assert.Matches(words, Text(t));
            Assert.Equal(acts, Acts(t));
        }
        await Say("I need sunglasses. My eyes get tired.", "drive");
        await Say("Mostly driving, in the afternoon.", "Alba.*Cima", "show=Alba+Cima");
        await Say("Let me try the first one.", "Alba on you", "wear=Alba");
        await Say("I want to see myself from over there.", "distance", "view=far");
        await Say("They look a bit small on me.", "narrow frame.*wider", "show=Alba+Cima");
        await Say("Do they protect from ultraviolet light?", "do not have that information");
        await Say("Can I change the light in here?", "may now change", "grant");
        await Say("Make it like a late afternoon.", "There you are", "light");
        await Say("Good, I like the first ones. Can you give me 20% off?", "regular purchases");
        await Say("Then I think I will leave it.", "Before you go.*Pete", "manager");
        await Say("I drive every day, two hours. Can you do a better price?", "Pete: For a new customer I can do Alba at 105");
        await Say("Agreed. I will take them.", "Alba is 105: make a transaction of");
        Assert.False(s.Sold);
        var paid = shop.Paid(105, s);
        Assert.Contains("Alba is yours for 105", Text(paid));
        Assert.Equal("sell=Alba@105", Acts(paid));
    }

    // The same things said in other ways.
    [Theory]
    [InlineData("I am looking for some shades", "What will you mostly use them for", "")]
    [InlineData("What would you recommend for cycling?", "Cima", "show=Cima")]
    [InlineData("Have you got anything with brown lenses?", "Bora", "show=Bora")]
    [InlineData("I have a narrow face, what suits me?", "Alba.*Duna", "show=Alba+Duna")]
    [InlineData("Show me something polarised under 130", "Alba", "show=Alba")]
    [InlineData("Could I try Duna?", "Duna on you", "show=Duna wear=Duna")]
    [InlineData("How much are they?", "Alba is 120.*Bora is 90", "")]
    [InlineData("That is too expensive for me", "regular purchases", "")]
    [InlineData("Is there a reduction if I take them?", "regular purchases", "")]
    [InlineData("May I speak to whoever is in charge here?", "Pete", "manager")]
    [InlineData("Anna, could you call your boss?", "Pete", "manager")]
    [InlineData("Is there a warranty?", "do not have that information", "")]
    [InlineData("I'd like to see how it looks in daylight", "There you are", "grant light")]
    [InlineData("Make the walls less reflective", "There you are", "grant light")]
    [InlineData("I'll think about it", "Before you go", "manager")]
    [InlineData("Are you a real person?", "virtual", "")]
    [InlineData("I'll leave it, it is too expensive", "regular purchases.*Before you go", "manager")]
    [InlineData("with antiglare lenses", "polarised lenses.*Alba.*Cima", "show=Alba+Cima")]
    [InlineData("I want anti-glare glasses", "polarised lenses.*Alba.*Cima", "show=Alba+Cima")]
    [InlineData("Do you have something against the glare?", "polarised lenses.*Alba.*Cima", "show=Alba+Cima")]
    [InlineData("my budget is below 100", "At 100 or less.*Bora", "show=Bora")]
    [InlineData("My budget is 115", "At 115 or less.*Bora.*Duna", "show=Bora+Duna")]
    [InlineData("I can spend only 100", "At 100 or less.*Bora", "show=Bora")]
    [InlineData("100 at most", "At 100 or less.*Bora", "show=Bora")]
    [InlineData("I can't afford more than 50 euros, 50 at most", "nothing at 50.*Bora", "show=Bora")]
    [InlineData("ok, then i give up", "Before you go.*Pete", "manager")]
    [InlineData("Forget it", "Before you go.*Pete", "manager")]
    [InlineData("I won't buy them", "Before you go.*Pete", "manager")]
    [InlineData("can i see me with my glasses on?", "distance", "view=far")]
    public async Task OtherWaysOfSayingIt(string said, string words, string acts)
    {
        var shop = new ShopDialogue(Pairs());
        var s = new ShopDialogue.State();
        var t = await shop.HeardAsync(said, s);
        output.WriteLine($"{said}\n    {Text(t)}   [{Acts(t)}]");
        Assert.Matches(words, Text(t));
        Assert.Equal(acts, Acts(t));
    }

    [Fact]
    public async Task ItRemembersAndDoesNotInsist()
    {
        var shop = new ShopDialogue(Pairs());
        var s = new ShopDialogue.State();
        await shop.HeardAsync("show me something for town", s);
        await shop.HeardAsync("try the second one", s);
        Assert.Equal("Bora", s.Worn);
        await shop.HeardAsync("now the green ones, let me try them", s);
        Assert.Equal("Duna", s.Worn);
        await shop.HeardAsync("put on the pair I had before", s);
        Assert.Equal("Bora", s.Worn);
        Assert.Contains("Bora and Duna", Text(await shop.HeardAsync("which ones have I tried?", s)));
        await shop.HeardAsync("I don't like them", s);
        Assert.Contains("will not insist", Text(await shop.HeardAsync("no, these are not my style either", s)));
        Assert.False(s.Sold);
    }

    // "HOW MUCH ARE THEY?" (2027-01-01): what was spoken of before says which
    [Theory]
    [InlineData("show me Alba and Duna", "How much are they?", "Alba is 120 and Duna is 110.")]
    [InlineData("show me Alba and Duna|show me the second one|tell me about Cima|how much is the Bora?", "How much are they?", "Alba is 120, Duna is 110, Cima is 140 and Bora is 90.")]
    [InlineData("show me Alba and Duna|tell me about Cima|how much is the Bora?", "How much are they?", "Alba is 120, Duna is 110, Cima is 140 and Bora is 90.")]
    [InlineData("show me your glasses|tell me about Cima", "How much are they?", "Alba is 120, Bora is 90, Cima is 140 and Duna is 110.")]
    [InlineData("show me the Bora model", "How much are they?", "Bora is 90.")]
    [InlineData("show me Duna|tell me about Cima", "How much are they?", "Cima is 140.")]
    [InlineData("show me Alba and Duna|try Duna", "How much are they?", "Duna is 110.")]
    [InlineData("show me Duna", "what is the price of all of them?", "Alba is 120, Bora is 90, Cima is 140 and Duna is 110.")]
    [InlineData("show me Alba and Duna", "how much is Duna?", "Duna is 110.")]
    [InlineData("", "how much are they?", "Alba is 120, Bora is 90, Cima is 140 and Duna is 110.")]
    public async Task ThePriceIsOfWhatWasSpokenOf(string before, string asked, string answer)
    {
        var shop = new ShopDialogue(Pairs());
        var s = new ShopDialogue.State();
        foreach (var said in before.Split('|', StringSplitOptions.RemoveEmptyEntries)) await shop.HeardAsync(said, s);
        Assert.Equal("Anna: " + answer, Text(await shop.HeardAsync(asked, s)));
    }

    [Fact]
    public async Task OneWhoInsistsOnADiscountIsSentToTheManager()
    {
        var shop = new ShopDialogue(Pairs());
        var s = new ShopDialogue.State();
        await shop.HeardAsync("try Duna", s);
        Assert.Contains("regular purchases", Text(await shop.HeardAsync("you should make me a discount", s)));
        Assert.Matches("call the manager.*Pete", Text(await shop.HeardAsync("no, you should really make me a discount", s)));
        Assert.Contains("Pete: For a new customer", Text(await shop.HeardAsync("can you make me a discount?", s)));
    }

    [Fact]
    public async Task APairIsSoldWhenItIsPaid()
    {
        var shop = new ShopDialogue(Pairs());
        var s = new ShopDialogue.State();
        await shop.HeardAsync("try Duna", s);
        Assert.Contains("make a transaction of", Text(await shop.HeardAsync("I will make a transaction of that amount", s)));
        Assert.Contains("10 more", Text(shop.Paid(100, s)));
        Assert.False(s.Sold);
        Assert.Contains("Duna is yours for 110", Text(shop.Paid(10, s)));
        Assert.True(s.Sold);
    }

    // the dialogue of 28 December in which the deal was not closed
    [Theory]
    [InlineData("ok, Bora looks good enough|ok, i buy it")]
    [InlineData("I want the Bora subglasses.")]
    [InlineData("I want to Bora sunglasses")]
    [InlineData("ok, i buy it|Bora")]
    [InlineData("I'll go for Bora")]
    public async Task OneWhoWantsToBuyIsSold(string said)
    {
        var shop = new ShopDialogue(Pairs());
        var s = new ShopDialogue.State();
        await shop.HeardAsync("do you have sunglasses? I am interested in a cheap model", s);
        ShopDialogue.Turn t = null!;
        foreach (var one in said.Split('|')) t = await shop.HeardAsync(one, s);
        Assert.Contains("Bora is 90: make a transaction of 90 to MMM mall", Text(t));
    }

    [Theory]
    [InlineData("do you have  a cheaper one?")]
    [InlineData("Is there anything less expensive?")]
    [InlineData("show me a cheaper pair")]
    public async Task ACheaperPairIsNotADiscount(string said)
    {
        var shop = new ShopDialogue(Pairs());
        var s = new ShopDialogue.State();
        await shop.HeardAsync("try Duna", s);
        var t = await shop.HeardAsync(said, s);
        Assert.Matches("cheaper than Duna: Bora", Text(t));
        Assert.DoesNotContain("discount", Text(t));
        await shop.HeardAsync("try Bora", s);
        Assert.Contains("least expensive", Text(await shop.HeardAsync(said, s)));
        Assert.Contains("regular purchases", Text(await shop.HeardAsync("can you make it cheaper?", s)));
    }

    [Fact]
    public async Task ACheapModelIsOneAndCanBeBoughtAtOnce()
    {
        var shop = new ShopDialogue(Pairs());
        var s = new ShopDialogue.State();
        await shop.HeardAsync("i am looking for sunglasses, but my budget is low", s);
        Assert.Equal("show=Bora", Acts(await shop.HeardAsync("show me a cheap model", s)));
        Assert.Contains("Bora is 90: make a transaction", Text(await shop.HeardAsync("ok i buy it", s)));
    }

    [Fact]
    public async Task AskedWhichTheSalesclerkNamesThem()
    {
        var shop = new ShopDialogue(Pairs());
        var s = new ShopDialogue.State();
        await shop.HeardAsync("show me something for town", s);
        Assert.Contains("Which one: Alba at 120 or Bora at 90 or Duna at 110?", Text(await shop.HeardAsync("ok i buy it", s)));
        Assert.Contains("Bora is 90: make a transaction", Text(await shop.HeardAsync("the second", s)));
    }

    // 2026-12-28: one who asks to see pairs is shown them, not asked what they are for
    [Fact]
    public async Task WhoAsksToSeeIsShownNotQuestioned()
    {
        var shop = new ShopDialogue(Pairs());
        var s = new ShopDialogue.State();
        var first = await shop.HeardAsync("Hi, i would like to buy sunglasses", s);
        Assert.Equal("show=Alba+Bora+Cima+Duna", Acts(first));
        Assert.Equal("show=Bora", Acts(await shop.HeardAsync("a cheap model would do", s)));
        Assert.Contains("Here is Bora", Text(await shop.HeardAsync("show it", s)));
        foreach (var said in new[] { "show me your glasses", "I am looking for sunglasses, show me some", "can I try some?" })
            Assert.StartsWith("show=", Acts(await shop.HeardAsync(said, new ShopDialogue.State())));
    }

    // 2026-12-28: the pair asked for is the pair shown
    [Theory]
    [InlineData("show me the Bora model", "show=Bora")]
    [InlineData("I want to see Cima", "show=Cima")]
    [InlineData("show me Alba and Duna", "show=Alba+Duna")]
    [InlineData("show me the second one", "show=Bora")]
    [InlineData("can I see Duna on me?", "wear=Duna")]
    public async Task TheNamedPairIsShown(string said, string acts)
    {
        var shop = new ShopDialogue(Pairs());
        var s = new ShopDialogue.State();
        await shop.HeardAsync("show me your glasses", s);
        Assert.Equal(acts, Acts(await shop.HeardAsync(said, s)));
    }

    // 2026-12-28: the pair bought is sent to the address said, once, and only when it is paid
    [Fact]
    public async Task ThePaidPairIsSentToTheAddress()
    {
        var shop = new ShopDialogue(Pairs());
        var s = new ShopDialogue.State();
        await shop.HeardAsync("show me your glasses", s);
        await shop.HeardAsync("I will take the Bora", s);
        Assert.Contains("not paid yet", Text(await shop.HeardAsync("send the Bora sunglasses to 12 Rose Street, Turin", s)));
        shop.Paid(90, s);
        Assert.Contains("To which address", Text(await shop.HeardAsync("send me the Bora", s)));
        Assert.Contains("not Alba", Text(await shop.HeardAsync("send the Alba to 12 Rose Street", s)));
        var sent = await shop.HeardAsync("send the Bora sunglasses to this universe address: 12 Rose Street, Turin.", s);
        Assert.Equal("send", Assert.Single(sent.Acts).Kind);
        Assert.Equal("12 Rose Street, Turin", sent.Acts[0].To);
        Assert.Contains("already been sent", Text(await shop.HeardAsync("send it to 1 Main Road", s)));
    }

    // 2026-12-28: the dialogue of the mall, and other ways of asking
    [Theory]
    [InlineData("no, send the sunglasses to 12 Rose Street, Turin")]
    [InlineData("ok, now please send them to 12 Rose Street, Turin")]
    [InlineData("I want the sunglasses sent to 12 Rose Street, Turin")]
    [InlineData("have it delivered to 12 Rose Street, Turin")]
    public async Task TheSendOrderIsUnderstoodHoweverLedIn(string said)
    {
        var shop = new ShopDialogue(Pairs());
        var s = new ShopDialogue.State();
        await shop.HeardAsync("how much is the Bora?", s);
        await shop.HeardAsync("ok, i buy it. I want it sent to a location in the universe", s);
        Assert.Contains("To which address", Text(shop.Paid(90, s)));
        var sent = await shop.HeardAsync(said, s);
        Assert.Equal("12 Rose Street, Turin", Assert.Single(sent.Acts).To);
    }

    // 2026-12-28, found while trying the examples of the web page: all the glasses are all of them, and the one before is the one worn before
    [Fact]
    public async Task AllTheGlassesAndTheOneBefore()
    {
        var shop = new ShopDialogue(Pairs());
        var s = new ShopDialogue.State();
        await shop.HeardAsync("show me the Bora", s);
        Assert.Equal("show=Alba+Bora+Cima+Duna", Acts(await shop.HeardAsync("show me your glasses", s)));
        await shop.HeardAsync("let me try the Alba", s);
        await shop.HeardAsync("try the Cima", s);
        Assert.Equal("show=Alba", Acts(await shop.HeardAsync("show me the one before", s)));
    }

    // 2026-12-28: every Process reports to a physical or a legal person, and the mall's salesclerk is the mall's, not a visitor's
    [Fact]
    public void EveryProcessReportsToAPerson()
    {
        var m = new Mpai.Mmm.MInstance(Repository.Schemas);
        m.AddService("MallShop", legalPerson: Mpai.Mmm.MInstance.MallCo);
        m.AddService("TaxiService");
        m.AddService("Secretary-of-a-meeting");
        m.AddAUser("Anna-MallShop", Mpai.Mmm.MInstance.MallCo, "Anna-MallShop-Persona", "catalogue/Medical_Female_01.glb", "MVS");
        Assert.Equal("MMMMallCo", m.ReportsTo("MallShop"));
        Assert.Equal("MMMTaxiCo", m.ReportsTo("TaxiService"));
        Assert.Equal("MPAI", m.ReportsTo("Secretary-of-a-meeting"));
        Assert.Equal("MMMMallCo", m.ReportsTo("Anna-MallShop"));
        Assert.Null(m.HumanOf("Anna-MallShop"));
        var again = new Mpai.Mmm.MInstance(Repository.Schemas);
        again.RestoreState(m.SaveState());
        Assert.Equal("MMMMallCo", again.ReportsTo("Anna-MallShop"));
        Assert.True(again.IsAUser("Anna-MallShop"));
    }

    // the MMM carries the delivery out: the shop renders the pair at the address
    [Fact]
    public void TheShopRendersThePairAtTheAddress()
    {
        var m = new Mpai.Mmm.MInstance(Repository.Schemas);
        m.AddService("MallShop");
        m.AddThing("Pair-Bora", "MallShop");
        var done = m.Perform("MallShop", new Mpai.Mmm.ProcessActionRequest { SourceProcessID = "MallShop", Action = "MU-Actuate", Complements = new Mpai.Mmm.Complements { Nil = "Pair-Bora", At = "12 Rose Street, Turin" } });
        Assert.Equal(201, done.Http);
        Assert.Equal("12 Rose Street, Turin", m.Get("RItem-Pair-Bora")?.Location);
    }

    [Fact]
    public void AnInventedPriceOrPromiseIsNotSaid()
    {
        var shop = new ShopDialogue(Pairs());
        Assert.False(shop.Kept("I can give you 15% off."));
        Assert.False(shop.Kept("They block all UV rays."));
        Assert.False(shop.Kept("Yours for 75."));
        Assert.True(shop.Kept("Alba is 120 and it is light."));
    }

    // Open conversation, with the language model of this machine (run on its own: it needs Ollama).
    [Fact]
    public async Task OpenConversationWithOllama()
    {
        var model = new OllamaModel(Environment.GetEnvironmentVariable("SHOP_MODEL") ?? "llama3.2:3b");
        var shop = new ShopDialogue(Pairs(), model.AnswerAsync);
        var s = new ShopDialogue.State();
        shop.Greet(s);
        foreach (var said in new[] { "My partner says my old ones make me look like a policeman.", "I am going to Norway next month, would that change anything?", "Which of the two would you choose yourself?" })
        {
            var t = await shop.HeardAsync(said, s);
            output.WriteLine($"{said}\n    {Text(t)}");
            Assert.NotEmpty(t.Lines);
            Assert.All(t.Lines, l => Assert.True(shop.Kept(l.Text)));
        }
    }
}
