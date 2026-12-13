using System.Text.Json.Nodes;

using AIF.Controller;

using Mpai.Cav.Ams;
using Mpai.Cav.Ess;
using Mpai.Cav.Map;
using Mpai.Cav.Recordings;
using Mpai.Mmc.Dkr;
using Mpai.Mmc.Edp;

namespace Mpai.Aif.Tests;

// N-70 (night 2026-12-05): WHY THE CAV DID NOT SET OFF, OR PROPOSED NOTHING, IN CaoTests.Step5TheOtherCases. Route Selection Planning acts on the items of the CAV's Domain Knowledge
// that what the passenger said names (Relevance 1). Judged on the AIM alone, the knowledge retrieved by Domain Knowledge Retrieval's own engine from the CAV-TEC Domain Type layer and the
// map's Domain Instance layer, the CAV placed by Full Environment Description on perfect perception (no model):
//   - "Yes." after the Routes were proposed sets the CAV off on the first Route; "Yes." with nothing proposed does nothing;
//   - "The North Station." said alone, the CAV standing, proposes the Routes to it;
//   - a new proposal forgets the Route chosen among the earlier ones.
// And Entity Dialogue Processing's news: the names of the facts (the place) are found, so that a sentence that leaves them out is not said.
[Trait("Group", "Fast")]
public class AmsAgreementTests
{
    private static readonly RoadMap Map = RoadMap.Grid(3).Named(CavDialogueTests.Places);
    private static readonly JsonObject DomainType = (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Root, "Apps", "CAV", "CAO", "Access", "CavTecDomainKnowledgeOntology.json")))!;

    private static string Retrieved(string said) => DkrAimProcessor.Retrieve(DkrAimProcessor.Merge(DomainType, RouteSelectionPlanning.Knowledge(Map)), said).ToJsonString();

    // The AIM on 30 frames of the CAV standing at the start; each line said after the frame given.
    private static async Task<DrivePorts> Run(params (int AfterFrame, string Says)[] lines)
    {
        var sim = new Simulation(Map, Map.FastestRoute("W00", "W21")!, [], seed: 7);
        var feds = await StandingFeds(sim, 30);
        var inputs = new List<(TimeSpan, string, int, string)> { (TimeSpan.Zero, AmsTypes.Map, 1, Map.ToOfflineMapObject(0)) };
        inputs.AddRange(feds.Select(f => (f.At + TimeSpan.FromTicks(2), f.DataType, f.PortNumber, f.Json)));
        foreach (var (after, says) in lines) inputs.Add((feds[after].At + TimeSpan.FromTicks(3), RouteSelectionPlanning.KnowledgeType, 1, Retrieved(says)));
        var ports = new DrivePorts(inputs);
        await new RouteSelectionPlanning(AmsProvider.Rsp).RunAsync(ports, AimContext.None);
        return ports;
    }

    // What FED gives on perfect perception, the CAV standing (as AmsStage1Tests.Feds, without driving).
    private static async Task<List<(TimeSpan At, string DataType, int PortNumber, string Json)>> StandingFeds(Simulation sim, int steps)
    {
        var inputs = new List<(TimeSpan, string, int, string)> { (TimeSpan.Zero, AmsTypes.Map, 1, sim.Map.ToOfflineMapObject(0)) };
        for (var i = 0; i < steps; i++)
        {
            var sensed = sim.Sense(camera: false);
            inputs.Add((TimeSpan.FromSeconds(sim.Time) + TimeSpan.FromTicks(1), AmsTypes.Bed, 1, TruthBed.Of(sim, sensed)));
            sim.Advance(0.0);
        }
        var ports = new DrivePorts(inputs);
        await new FullEnvironmentDescription(AmsProvider.Fed).RunAsync(ports, AimContext.None);
        return ports.Written.Where(f => f.DataType == AmsTypes.Fed).ToList();
    }

    private static List<string> Proposed(DrivePorts p) =>
        p.Written.Where(w => w.DataType == AmsTypes.Hci).Select(w => JsonNode.Parse(w.Json)!["AMSMessage"]?["RouteList"]).OfType<JsonArray>()
                 .Select(l => string.Join(" ", l.Select(r => (string?)r!["RouteSegments"]!.AsArray().Last()!["WayPoint2ID"]))).ToList();

    private static List<string> Driven(DrivePorts p) => p.Written.Where(w => w.DataType == AmsTypes.Route).Select(w => (string)JsonNode.Parse(w.Json)!["RouteID"]!).ToList();

    [Fact]
    public async Task APlainYesAfterTheRoutesWereProposedSetsTheCavOff()
    {
        var p = await Run((2, "Take me to the central station."), (10, "Yes."));
        Assert.Single(Proposed(p));
        Assert.Contains("W21", Proposed(p)[0]);
        Assert.Equal(new[] { "RTE0001" }, Driven(p));
    }

    [Fact]
    public async Task AYesWithNothingProposedDoesNothing()
    {
        var p = await Run((2, "Yes."), (10, "Yes, please."));
        Assert.Empty(Proposed(p));
        Assert.Empty(Driven(p));
    }

    [Fact]
    public async Task APlaceNamedAloneWhileStandingIsProposed()
    {
        // "the station" names no place: nothing proposed; "The North Station." alone: the Routes to it; said again, not proposed again
        var p = await Run((2, "Then take me to the station."), (6, "The North Station."), (12, "The North Station."));
        Assert.Single(Proposed(p));
        Assert.Contains("W02", Proposed(p)[0]);
        Assert.Empty(Driven(p));
    }

    [Fact]
    public async Task ANewProposalForgetsTheRouteChosenBefore()
    {
        // the second Route chosen to the station, then another place asked for, then yes: the first Route to the hospital, not "no Route RTE0002 proposed"
        var p = await Run((2, "Take me to the central station."), (6, "The second one."), (10, "Take me to the hospital instead."), (16, "Yes, let's go."));
        Assert.Equal(2, Proposed(p).Count);
        Assert.Contains("W20", Proposed(p)[1]);
        Assert.Equal(new[] { "RTE0003" }, Driven(p));
    }

    [Fact]
    public void TheNamesOfTheNewsAreFound()
    {
        Assert.Equal(new[] { "Central", "Station" }, EdpAimProcessor.NamesIn("The car has arrived at the Central Station."));
        Assert.Equal(new[] { "Central", "Station", "Route" }, EdpAimProcessor.NamesIn("Where we are: we are on our way to the Central Station (Route RTE0001)."));
        Assert.Empty(EdpAimProcessor.NamesIn("The car has stopped; the trip is abandoned."));
    }
}
