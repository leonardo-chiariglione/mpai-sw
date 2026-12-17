using System.Text.Json.Nodes;

using AIF.Controller;
using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// DOMAIN ACCESS DRAWS UPON THE ONTOLOGIES (2026-12-17). The MMM Life A-User was told "go to the MMM room in the MPAI building" and said nothing: the words are not in the apartment's
// vocabulary, and Domain Access looked nowhere else. It now answers an Ontology Query (MMC-ONQ-V2.5) of Translation, Planning, State Generation, Read-back & Acceptance or Execution from
// all the ontologies it is given (the apartment's, the meeting's, the automobile's), and tells Basic Knowledge what they hold of the words of a Question.
[Trait("Group", "Fast")]
public class DomainAccessOntologyTests
{
    private static OntologyIndex Index() => OntologyIndex.Load(Path.Combine(Repository.Root, "Services", "ontologies"));

    [Fact]
    public void The_ontologies_given_are_all_read_and_the_MMM_room_is_the_meeting_room()
    {
        var index = Index();
        Assert.Empty(index.Unreadable);
        Assert.True(index.Ontologies.Count >= 3, string.Join(", ", index.Ontologies));
        var hit = Assert.Single(index.Find("go to the MMM room in the MPAI building"), h => h.Term.Id == "MeetingRoom");
        Assert.Equal("Place", hit.Term.Kind);
        Assert.Contains("MTG", hit.Term.Ontology);
        Assert.Equal("the MMM room", hit.Named);
        Assert.Contains(index.Find("go to the MMM room in the MPAI building"), h => h.Term.Id == "MPAIBuilding");
    }

    [Fact]
    public void A_word_of_any_ontology_is_found_not_only_that_of_the_App()
    {
        var index = Index();
        Assert.Contains(index.Find("take me for a ride in the taxi"), h => h.Term.Ontology.StartsWith("AUTO"));
        Assert.Contains(index.Find("ring the doorbell"), h => h.Term.Ontology.StartsWith("APT"));
        Assert.Empty(index.Find("zzzz qqqq xxxx"));
    }

    [Fact]
    public void A_folder_that_is_not_there_is_reported_and_never_taken_for_nothing_found()
    {
        var index = OntologyIndex.Load(Path.Combine(Repository.Root, "no-such-ontologies"));
        Assert.Empty(index.Terms);
        Assert.Single(index.Unreadable);
    }

    // The Ontology Query of Translation (Port 1) is answered on Port 1, with a Response the schema accepts that says what was found and where.
    [Fact]
    public async Task Domain_Access_answers_an_Ontology_Query_from_all_the_ontologies()
    {
        var rig = new PgmRig(new ScriptedModel(), null, new Dictionary<string, string> { [DacAim.OntologiesSetting] = Path.Combine("Services", "ontologies") });
        var dac = (DacAim)rig.Aims["1PGM-DAC-V1.0-I01"];
        Assert.True(dac.Ontologies.Terms.Count > 0, "the Domain Access of the Module was given the ontologies");
        var rq = new JsonObject
        {
            ["Header"] = "MMC-ONQ-V2.5", ["Mode"] = "RQ", ["MInstance"] = "m", ["UEnvironment"] = "u", ["SessionID"] = "s", ["OntologyQueryID"] = "q1", ["OntologyQueryTime"] = PgmAim.Time(),
            ["Part"] = "ItemsAndSpace", ["Query"] = "go to the MMM room in the MPAI building"
        };
        Assert.Equal("valid", PgmRig.Check(rq));
        var answer = await dac.ProcessAsync(new Message { Ports = new Dictionary<string, string> { [dac.InputKey("MMC-ONQ-V2.5", 1)] = rq.ToJsonString() } });
        var rs = (JsonObject)JsonNode.Parse(answer.Ports[dac.OutputKey("MMC-ONQ-V2.5", 1)])!;
        Assert.Equal("valid", PgmRig.Check(rs));
        Assert.Equal("RS", (string?)rs["Mode"]);
        Assert.Equal("q1", (string?)rs["RequestID"]);
        Assert.True((bool)rs["Found"]!);
        var entries = rs["Entries"]!.AsArray().OfType<JsonObject>().ToList();
        var room = Assert.Single(entries, e => ((string)e["Term"]!).EndsWith("#MeetingRoom"));
        Assert.Contains("meeting room", (string)room["Meaning"]!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("MTG", (string)room["Meaning"]!);
        // a Request of Planning is answered on Planning's Port, not on Translation's
        var other = await dac.ProcessAsync(new Message { Ports = new Dictionary<string, string> { [dac.InputKey("MMC-ONQ-V2.5", 2)] = rq.ToJsonString() } });
        Assert.True(other.Ports.ContainsKey(dac.OutputKey("MMC-ONQ-V2.5", 2)));
        Assert.False(other.Ports.ContainsKey(dac.OutputKey("MMC-ONQ-V2.5", 1)));
    }

    [Fact]
    public async Task What_is_not_in_any_ontology_is_answered_not_found_and_an_unread_source_is_said()
    {
        var withOntologies = new PgmRig(new ScriptedModel(), null, new Dictionary<string, string> { [DacAim.OntologiesSetting] = Path.Combine("Services", "ontologies") });
        var without = new PgmRig(new ScriptedModel(), null, new Dictionary<string, string> { [DacAim.OntologiesSetting] = "no-such-ontologies" });
        JsonObject Rq(string query) => new()
        {
            ["Header"] = "MMC-ONQ-V2.5", ["Mode"] = "RQ", ["MInstance"] = "m", ["UEnvironment"] = "u", ["SessionID"] = "s", ["OntologyQueryID"] = "q2", ["OntologyQueryTime"] = PgmAim.Time(),
            ["Part"] = "ActionsAndProcessActions", ["Query"] = query
        };
        async Task<JsonObject> Ask(PgmRig rig, string query)
        {
            var dac = (DacAim)rig.Aims["1PGM-DAC-V1.0-I01"];
            var a = await dac.ProcessAsync(new Message { Ports = new Dictionary<string, string> { [dac.InputKey("MMC-ONQ-V2.5", 1)] = Rq(query).ToJsonString() } });
            return (JsonObject)JsonNode.Parse(a.Ports[dac.OutputKey("MMC-ONQ-V2.5", 1)])!;
        }
        var none = await Ask(withOntologies, "zzzz qqqq xxxx");
        Assert.False((bool)none["Found"]!);
        Assert.Null(none["DescrMetadata"]);
        var unread = await Ask(without, "go to the MMM room");
        Assert.False((bool)unread["Found"]!);
        Assert.Contains("No ontology could be read", (string)unread["DescrMetadata"]!);
    }

    // Basic Knowledge's grounding Question names the room: the Answer says it is the meeting room of the meeting ontology, whatever the Domain Knowledge of the App holds.
    [Fact]
    public async Task Grounding_for_Basic_Knowledge_names_the_terms_of_the_ontologies()
    {
        var rig = new PgmRig(new ScriptedModel(), null, new Dictionary<string, string> { [DacAim.OntologiesSetting] = Path.Combine("Services", "ontologies") });
        var dac = (DacAim)rig.Aims["1PGM-DAC-V1.0-I01"];
        var q = new JsonObject
        {
            ["Header"] = "PGM-KDA-V1.0", ["Mode"] = "RQ", ["MInstance"] = "m", ["UEnvironment"] = "u", ["SessionID"] = "s", ["QueryID"] = "k1", ["QueryTime"] = PgmAim.Time(),
            ["Kind"] = "semantic_grounding", ["Question"] = "go to the MMM room in the MPAI building"
        };
        var a = await dac.ProcessAsync(new Message { Ports = new Dictionary<string, string> { [dac.InputKey("PGM-KDA-V1.0")] = q.ToJsonString() } });
        var answer = (JsonObject)JsonNode.Parse(a.Ports[dac.OutputKey("PGM-KDA-V1.0")])!;
        Assert.Equal("answered", (string?)answer["Outcome"]);
        var relations = answer["Answer"]!["Relations"]!.AsArray().OfType<JsonObject>().ToList();
        Assert.Contains(relations, r => ((string)r["Subject"]!).EndsWith("#MeetingRoom") && (string)r["Predicate"]! == DacAim.NamedAs && (string)r["Object"]! == "the MMM room");
        Assert.Contains(answer["SourcesUsed"]!.AsArray(), s => ((string)s!).Contains("MTG"));
    }

    // THE WHOLE WAY (2026-12-17), through the Module: "go to the MMM room in the MPAI building" is no order of the steps Translation knows; it asks Domain Access, which names the meeting room
    // of the meeting ontology; the sentence asks for something to be done, so Translation says it is Not Understood and A-User Formation tells the H-User - it no longer stays silent.
    private sealed class StandInModel : ILanguageModel
    {
        public Task<string> AnswerAsync(string system, string user, JsonObject schema)
        {
            if (schema["properties"]?["instruction"] is not null)
                return Task.FromResult(new JsonObject { ["instruction"] = user.Contains("go to", StringComparison.OrdinalIgnoreCase) }.ToJsonString());
            var answer = new JsonObject();
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(user, @"^(part\d+): ", System.Text.RegularExpressions.RegexOptions.Multiline)) answer[m.Groups[1].Value] = "other";
            return Task.FromResult(answer.ToJsonString());
        }
    }

    // the words the speech of a Portable Avatar says (its DescrMetadata)
    private static string? SpokenWordsOf(JsonObject pav) =>
        pav["SPOOrSPOID"] is JsonArray { Count: > 0 } speeches && speeches[0] is JsonObject speech && (string?)speech["DescrMetadata"] is { Length: > 0 } words ? words : null;

    private static JsonObject Tdo(string text) => new()
    {
        ["Header"] = "MMC-TDO-V2.5", ["TextDescriptorsObjectID"] = "t-" + Guid.NewGuid().ToString("N")[..6], ["MInstanceID"] = "mi", ["UEnvironmentID"] = "ue",
        ["TextDescriptorsData"] = new JsonArray(new JsonObject { ["Data"] = text })
    };

    private static async Task<PgmRig> Said(string sentence)
    {
        var rig = new PgmRig(new StandInModel(), null, new Dictionary<string, string>
        {
            [DacAim.OntologiesSetting] = Path.Combine("Services", "ontologies"), [Mpai.Mmc.Trl.TranslationAim.AsksDomainAccessSetting] = "1"
        });
        rig.Write("PGM-HCM-V1.0", PgmRig.HumanCommand());   // A-User Control has a Request of its own to form the words under
        await rig.RunAsync();
        rig.Write("string", JsonValue.Create("pete")!);
        Console.WriteLine($"test: the H-User says \"{sentence}\"");
        rig.Write("MMC-TDO-V2.5", Tdo(sentence), 1);
        await rig.RunAsync();
        return rig;
    }

    [Fact]
    public async Task An_order_of_no_known_step_is_asked_of_Domain_Access_and_the_H_User_is_told_what_is_not_understood()
    {
        var rig = await Said("go to the MMM room in the MPAI building");
        Assert.Contains(rig.Seen, s => s.Aim == "1MMC-TRL-V2.5-I01" && s.Direction == "Output" && s.DataType == "MMC-ONQ-V2.5" && s.Verdict == "valid");
        Assert.Contains(rig.Seen, s => s.Aim == "1PGM-DAC-V1.0-I01" && s.Direction == "Output" && s.DataType == "MMC-ONQ-V2.5" && s.Verdict == "valid");
        Assert.Contains(rig.Seen, s => s.Aim == "1MMC-TRL-V2.5-I01" && s.Direction == "Output" && s.DataType == "MMC-NUN-V2.5" && s.Verdict == "valid");
        var told = rig.At("PAF-PAV-V1.6").Select(p => SpokenWordsOf((JsonObject)p)).Where(w => w is not null).ToList();
        Console.WriteLine("test: the A-User says: " + string.Join(" | ", told));
        Assert.Contains(told, w => w!.Contains("I do not know how to do that") && w.Contains("meeting room"));
        Assert.DoesNotContain(rig.Seen, s => s.Verdict != "valid" && s.Direction != "");
    }

    [Fact]
    public async Task A_sentence_that_asks_for_nothing_is_still_passed_on_to_be_answered()
    {
        var rig = await Said("where are you");
        Assert.DoesNotContain(rig.Seen, s => s.DataType == "MMC-NUN-V2.5");
        Assert.Contains(rig.Seen, s => s.Aim == "1MMC-TRL-V2.5-I01" && s.Direction == "Output" && s.DataType == "MMC-TDO-V2.5" && s.Verdict == "valid");
    }

    // WHAT AN ACTION NEEDS AND CHANGES (2026-12-17): the ontologies carry the Actions of their domain - the door of an apartment, the Secretary of a meeting, a taxi ride.
    [Fact]
    public void The_Actions_of_the_three_domains_are_read_with_what_they_need_and_change()
    {
        var index = Index();
        Assert.True(index.ActionCount >= 50, index.ActionCount.ToString());
        var raise = index.Terms.Single(t => t.Id == "RaiseHand");
        var info = index.ActionOf(raise)!;
        Assert.Equal("Secretary", info.Performer);
        Assert.Contains("has a seat in the meeting", info.Needs);
        Assert.Contains("has a hand up", info.Adds);
        Assert.Contains("turn-taking", info.PlanKind);
        var close = index.ActionOf(index.Terms.Single(t => t.Id == "AskToCloseTheMeeting"))!;
        Assert.Contains("only the convener can close the meeting", close.Fails);
        var open = index.ActionOf(index.Terms.Single(t => t.Id == "OpenTheTaxiDoor"))!;
        Assert.Contains("Property Change", open.Right);
        Assert.Contains("protocol", open.PlanKind);
        Assert.Contains("search", index.ActionOf(index.Terms.Single(t => t.Id == "WalkTo"))!.PlanKind);
    }

    [Fact]
    public void What_people_say_for_an_Activity_leads_to_the_Action_that_carries_it_out()
    {
        var index = Index();
        var hit = Assert.Single(index.Find("mute me"), h => h.Term.Id == "Muting");
        var meaning = index.Meaning(hit.Term);
        Assert.Contains("It is carried out by the Action", meaning);
        Assert.Contains("switch off the microphone of a participant", meaning);
        Assert.Contains("it needs that", meaning);
    }
}
