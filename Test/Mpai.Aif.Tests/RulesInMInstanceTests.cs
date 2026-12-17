using System.Text.Json.Nodes;

namespace Mpai.Aif.Tests;

// THE RULES OF AN M-INSTANCE (2026-12-17): the M-Instance holds them as an Item every User may read; the Rules that supersede others are the ones in force.
public class RulesInMInstanceTests
{
    [Fact]
    public void TheMInstanceStartsWithItsRulesAndHoldsThemPublicly()
    {
        var m = new Mpai.Mmm.MInstance(Repository.Schemas);
        Assert.Null(m.RulesInForce);
        m.LoadRules(Repository.Root);
        var rules = m.RulesInForce;
        Assert.NotNull(rules);
        Assert.Equal("MMM-RUL-V3.0", (string?)rules!["Header"]);
        var id = (string)rules["RulesID"]!;
        Assert.Contains(m.List("MMM-RUL"), r => r.ID == id);
        Assert.True(m.Get(id)!.Public);
        // loaded again: nothing is added
        m.LoadRules(Repository.Root);
        Assert.Single(m.List("MMM-RUL"));
    }

    [Fact]
    public void RulesThatSupersedeOthersAreTheOnesInForce()
    {
        var m = new Mpai.Mmm.MInstance(Repository.Schemas);
        m.LoadRules(Repository.Root);
        var first = (string)m.RulesInForce!["RulesID"]!;
        m.SetRules(new JsonObject { ["Header"] = "MMM-RUL-V3.0", ["RulesID"] = "rules-2", ["SupersededRulesID"] = first, ["RuleData"] = new JsonArray() });
        Assert.Equal("rules-2", (string?)m.RulesInForce!["RulesID"]);
        Assert.Equal(2, m.List("MMM-RUL").Count);
    }
}
