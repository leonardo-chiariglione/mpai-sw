using System.Text.Json.Nodes;
using AIF.Controller;
using Mpai.Core;
using Mpai.Core.OSD;
using Mpai.Mmc.Edp;

namespace Mpai.Aif.Tests;

// N-70 (night 2026-12-04): THE CAV TELLS THE PASSENGER, UNASKED, THE ROUTES PROPOSED AND THE STATE OF THE TRIP. Its Route Selection Planning gives its Domain Knowledge again at each change;
// in Human-CAV Interaction that Domain Knowledge reaches Entity Dialogue Processing also straight from the Module's boundary (a second Topology line into EDP's MMC-DKN input), with
// nothing said. Judged on EDP of the HCI L3 (1MMC-EDP-V2.5-I01), with no language model answering (the facts are then said as they are): the first Domain Knowledge is not news;
// what is added or changed is said once - the Routes proposed, "on our way", "arrived" - and the same knowledge again says nothing; Domain Knowledge retrieved for what the person said
// (items with a Relevance) is not news; and the Topology of the HCI L3 has the line.
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
public class EdpNewsTests
{
    private const string Edp = "1MMC-EDP-V2.5-I01";

    private static JsonObject Knowledge(params (string Id, string Text)[] extra)
    {
        var items = new JsonArray(
            new JsonObject { ["ItemID"] = "WP-1", ["Name"] = "Park", ["Text"] = "Park is a place on the map of the car: the car can take the passenger there." },
            new JsonObject { ["ItemID"] = "Places", ["Text"] = "The places the car can take the passenger to: Park, Station." });
        foreach (var (id, text) in extra) items.Add(new JsonObject { ["ItemID"] = id, ["Text"] = text });
        return new JsonObject { ["Header"] = "MMC-DKN-V2.5", ["DomainKnowledgeID"] = "DKN-MAP-1", ["Domain"] = "A connected autonomous vehicle.", ["Items"] = items };
    }

    private static (EdpAimProcessor Edp, string In, string Out) New()
    {
        var store = new AIF.Store.AmdStore(Repository.Amds); store.Scan();
        var ports = AimPortReader.Load(store, Edp);
        // a language model that does not answer: EDP says the facts as they are
        var edp = new EdpAimProcessor(Edp, new OllamaClient("none", "http://127.0.0.1:9"), ports);
        return (edp, ports.Input("MMC-DKN-V2.5"), ports.Output("OSD-BTO-V1.5"));
    }

    private static async Task<string?> Said(EdpAimProcessor edp, string port, string outPort, JsonObject knowledge)
    {
        var r = await edp.ProcessAsync(new Message { MessageId = Guid.NewGuid().ToString("N"), MessageType = "data", Ports = new() { [port] = knowledge.ToJsonString() } });
        Assert.False(r.IsError, string.Join(" ", r.Ports.Values));
        return r.Ports.TryGetValue(outPort, out var t) ? MpaiJson.FromJson<BasicTextObject>(t)?.GetText() : null;
    }

    [Fact]
    public async Task WhatIsNewInTheDomainKnowledgeIsSaidOnceUnasked()
    {
        var (edp, dkn, text) = New();
        Assert.Null(await Said(edp, dkn, text, Knowledge()));                                                   // the first time: nothing is new
        Assert.Null(await Said(edp, dkn, text, Knowledge()));                                                   // the same again: nothing

        var routes = Knowledge(("R-1", "Route R-1, proposed to the Park, the quickest: 150 m, about 20 s."), ("R-2", "Route R-2, proposed to the Park, another way: 190 m, about 26 s."));
        var proposed = await Said(edp, dkn, text, routes);
        Assert.NotNull(proposed);
        Assert.Contains("150 m, about 20 s", proposed);
        Assert.Contains("190 m, about 26 s", proposed);
        Assert.DoesNotContain("Places", proposed);                                                             // what did not change is not said again
        Assert.Null(await Said(edp, dkn, text, routes));                                                       // once per change, not at every frame

        var onTheWay = await Said(edp, dkn, text, Knowledge(("RouteNow", "Where we are: we are on our way to the Park (Route R-1).")));
        Assert.Equal("Where we are: we are on our way to the Park (Route R-1).", onTheWay);                    // the Routes gone is not news
        var arrived = await Said(edp, dkn, text, Knowledge(("RouteNow", "The car has arrived at the Park.")));
        Assert.Equal("The car has arrived at the Park.", arrived);
    }

    [Fact]
    public async Task KnowledgeRetrievedForWhatWasSaidIsNotNews()
    {
        var (edp, dkn, text) = New();
        Assert.Null(await Said(edp, dkn, text, Knowledge()));
        var retrieved = Knowledge(("RouteNow", "The car has arrived at the Park."));
        foreach (var i in retrieved["Items"]!.AsArray()) i!["Relevance"] = 1.0;
        Assert.Null(await Said(edp, dkn, text, retrieved));
    }

    [Fact]
    public void TheDomainKnowledgeOfTheModuleAlsoEntersEdpInHumanCavInteraction()
    {
        var l3 = JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Amds, "1CAV-HCI-V2.0-I01.json")))!;
        var lines = l3["Topology"]!.AsArray().Select(t => ((string?)t!["Output"]!["AIMInstID"], (string?)t["Output"]!["DataType"], (string?)t["Input"]!["AIMInstID"], (string?)t["Input"]!["DataType"])).ToList();
        Assert.Contains(("", "MMC-DKN-V2.5", Edp, "MMC-DKN-V2.5"), lines);                                     // from the boundary, unasked
        Assert.Contains(("1MMC-DKR-V2.5-I02", "MMC-DKN-V2.5", Edp, "MMC-DKN-V2.5"), lines);                    // and retrieved for what the passenger said
    }
}
