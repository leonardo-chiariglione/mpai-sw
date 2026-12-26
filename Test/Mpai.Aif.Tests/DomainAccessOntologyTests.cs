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
                return Task.FromResult(new JsonObject { ["instruction"] = user.Contains("go to", StringComparison.OrdinalIgnoreCase) || user.Contains("send", StringComparison.OrdinalIgnoreCase) }.ToJsonString());
            // the Action asked for, from what Domain Access says can be asked for
            if (schema["properties"]?["action"] is not null)
                return Task.FromResult(user.Contains("meeting notice", StringComparison.OrdinalIgnoreCase)
                    ? new JsonObject { ["action"] = "SendAMeetingNotice", ["guests"] = "leonardo@cedeo.net", ["start"] = "2026-12-17T22:00:00Z", ["hours"] = "One", ["secretary"] = "you", ["title"] = "MMM meeting", ["message"] = "Some unspecified message" }.ToJsonString()
                    : new JsonObject { ["action"] = "none" }.ToJsonString());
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
            [DacAim.OntologiesSetting] = Path.Combine("Services", "ontologies"), [InterpretationAim.AsksDomainAccessSetting] = "1", [InterpretationAim.FixedOrdersSetting] = "1"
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
        Assert.Contains(rig.Seen, s => s.Aim == "1PGM-IIC-V1.0-I01" && s.Direction == "Output" && s.DataType == "MMC-ONQ-V2.5" && s.Verdict == "valid");
        Assert.Contains(rig.Seen, s => s.Aim == "1PGM-DAC-V1.0-I01" && s.Direction == "Output" && s.DataType == "MMC-ONQ-V2.5" && s.Verdict == "valid");
        Assert.Contains(rig.Seen, s => s.Aim == "1PGM-IIC-V1.0-I01" && s.Direction == "Output" && s.DataType == "OSD-BTO-V1.5" && s.Verdict == "valid");
        var told = rig.At("PAF-PAV-V1.6").Select(p => SpokenWordsOf((JsonObject)p)).Where(w => w is not null).ToList();
        Console.WriteLine("test: the A-User says: " + string.Join(" | ", told));
        Assert.Contains(told, w => w!.Contains("I do not know how to do that") && w.Contains("meeting room"));
        Assert.DoesNotContain(rig.Seen, s => s.Verdict != "valid" && s.Direction != "");
    }

    [Fact]
    public async Task A_sentence_that_asks_for_nothing_is_still_passed_on_to_be_answered()
    {
        var rig = await Said("where are you");
        Assert.DoesNotContain(rig.Seen, s => s.Aim == "1PGM-AUF-V1.0-I01" && s.Direction == "Input" && s.DataType == "OSD-BTO-V1.5");   // nothing is told as not understood
        Assert.Contains(rig.Seen, s => s.Aim == "1PGM-IIC-V1.0-I01" && s.Direction == "Output" && s.DataType == "MMC-TEE-V2.5" && s.Verdict == "valid");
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

    // THE ACTIONS EVERY DOMAIN SHARES ARE IN THE MMM ONTOLOGY (N-88, 2026-12-19): going to a place or a Thing is written there once, and in no ontology of a domain.
    [Fact]
    public void GoToAThing_is_in_the_MMM_ontology_and_in_no_other()
    {
        var index = Index();
        var go = Assert.Single(index.Terms, t => t.Id == "GoToAThing");
        Assert.Equal("https://ontologies.mpai.community/MMM4/V3.0/mmm#GoToAThing", go.Iri);
        Assert.Single(index.Askable, a => a.Term.Id == "GoToAThing");
        Assert.Contains("the place of to is place", index.ActionOf(go)!.Needs);
        Assert.Empty(index.Unreadable);
    }

    // What a saying of the ontologies names is offered alone; a sentence that names no Action is offered all that can be asked for.
    [Fact]
    public void A_saying_of_an_Action_is_offered_that_Action_only()
    {
        var index = Index();
        Assert.Equal(["LetThePassengerOut"], index.AskableFor("I want to get out").Select(a => a.Term.Id));
        Assert.Equal(index.Askable.Select(a => a.Term.Id), index.AskableFor("go to the coffee machine").Select(a => a.Term.Id));
        Assert.Contains(index.AskableFor("send an MMM meeting notice to leonardo@cedeo.net"), a => a.Term.Id == "SendAMeetingNotice");
    }

    // The automobile ontology has no Action for going to a Thing; an A-User of that domain (the HCI A-User of a CAV reads AUTO and MMM) finds the shared one, and Planning, with what it reads for
    // that domain, plans the walk to the taxi from where the State says the taxi is.
    [Fact]
    public async Task A_domain_with_no_such_Action_of_its_own_finds_it_in_the_MMM_ontology_and_the_taxi_is_walked_to()
    {
        var folder = Path.Combine(Path.GetTempPath(), "n88-" + Guid.NewGuid().ToString("N"));
        try
        {
            void Give(string domain, string version, string file)
            {
                var into = Directory.CreateDirectory(Path.Combine(folder, domain, version)).FullName;
                File.Copy(Path.Combine(Repository.Root, "Services", "ontologies", domain, version, file), Path.Combine(into, file));
            }
            Give("AUTO", "V0.1", "automobile.vocabulary.json");
            Assert.DoesNotContain(OntologyIndex.Load(folder).Terms, t => t.Id == "GoToAThing");      // AUTO has none of its own
            Give("MMM4", "V3.0", "mmm.vocabulary.json");
            // Domain Access gives it, as an Action that can be asked for, to a Query about the taxi
            var rig = new PgmRig(new ScriptedModel(), null, new Dictionary<string, string> { [DacAim.OntologiesSetting] = folder });
            var dac = (DacAim)rig.Aims["1PGM-DAC-V1.0-I01"];
            var rq = new JsonObject
            {
                ["Header"] = "MMC-ONQ-V2.5", ["Mode"] = "RQ", ["MInstance"] = "m", ["UEnvironment"] = "u", ["SessionID"] = "s", ["OntologyQueryID"] = "q3", ["OntologyQueryTime"] = PgmAim.Time(),
                ["Part"] = "ActionsAndProcessActions", ["Query"] = "go to the taxi"
            };
            var answer = await dac.ProcessAsync(new Message { Ports = new Dictionary<string, string> { [dac.InputKey("MMC-ONQ-V2.5", 1)] = rq.ToJsonString() } });
            var rs = (JsonObject)JsonNode.Parse(answer.Ports[dac.OutputKey("MMC-ONQ-V2.5", 1)])!;
            Assert.Equal("valid", PgmRig.Check(rs));
            var entry = Assert.Single(rs["Entries"]!.AsArray().OfType<JsonObject>(), e => ((string)e["Term"]!).EndsWith("#GoToAThing"));
            Assert.Contains("MMM4", (string)entry["Term"]!);
            Assert.Contains(OntologyIndex.AskedForBy + "to (", (string)entry["Meaning"]!);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

        JsonObject Rel(string s, string r, string o) => new() { ["Relation"] = new JsonObject { ["Subject"] = s, ["Relation"] = r, ["Object"] = o } };
        var (facts, me, human) = PlnAim.Facts(new JsonObject { ["Relations"] = new JsonArray(Rel("Anna", PlnAim.At, "Square"), Rel("Anna", PlnAim.Serves, "Pete"), Rel("taxi", PlnAim.PlaceOf, "TaxiRank-Bay1")) });
        JsonObject Goal(string to) => new() { ["Objectives"] = new JsonArray(new JsonObject { ["ObjectiveID"] = "O1", ["Description"] = "go to the " + to, ["ActionType"] = "act",
            ["IntentPayload"] = new JsonObject { ["Action"] = "GoToAThing", ["Parameters"] = new JsonObject { ["to"] = to } }.ToJsonString() }) };
        var planner = new Planning(Path.Combine(Repository.Root, "Services", "ontologies", "AUTO", "V0.1", "planning"));
        var plan = planner.Plan(Goal("taxi"), facts, me!, human!);
        Assert.Equal(["perform (MMM-PAT-V3.0) MM-Animate At \"TaxiRank-Bay1\""], plan.Lines.Select(l => l.Trim()));
        // where a thing is comes from the State only: a thing it does not place is not walked to
        Assert.Null(planner.Plan(Goal("coffee machine"), facts, me!, human!).Workflow);
    }

    // "Anna, send an MMM meeting notice to ..., start time at 22 UTC for one hour, you will serve as secretary" (2026-12-17): Translation matches it to the Action the ontology says may be asked for,
    // Planning plans it, the A-User reads it back, and on the yes Execution sends the Process CreateMeeting what to create.
    [Fact]
    public async Task A_meeting_notice_is_read_back_and_on_a_yes_CreateMeeting_is_asked_for_it()
    {
        var rig = new PgmRig(new StandInModel(), null, new Dictionary<string, string>
        {
            [DacAim.OntologiesSetting] = Path.Combine("Services", "ontologies"), [InterpretationAim.AsksDomainAccessSetting] = "1", [InterpretationAim.FixedOrdersSetting] = "1", [BknAim.OrdersSetting] = BknAim.PlanOrders, [BknAim.InstructionsSetting] = "1", [ExeAim.ProcessesSetting] = "CreateMeeting"
        });
        ((StgAim)rig.Aims["1PGM-STG-V1.0-I01"]).Initial = new JsonObject
        {
            ["Header"] = "MMC-STT-V2.5", ["MInstance"] = "mi", ["UEnvironment"] = "ue", ["SessionID"] = "s1", ["StateID"] = "state0",
            ["Relations"] = new JsonArray(new JsonObject { ["Relation"] = new JsonObject { ["Subject"] = "Leo", ["Relation"] = "https://ontologies.mpai.community/MMM4/V3.0/mmm#serves", ["Object"] = "Pete" } })
        };
        rig.Write("PGM-HCM-V1.0", PgmRig.HumanCommand());
        await rig.RunAsync();
        rig.Write("string", JsonValue.Create("pete")!);
        rig.Write("MMC-TDO-V2.5", Tdo("Anna, send an MMM meeting notice to leonardo@cedeo.net, start time at 22 UTC for one hour, you will serve as secretary"), 1);
        await rig.RunAsync();
        var rba = (ReadbackAim)rig.Aims["1PGM-RBA-V1.0-I01"];
        Console.WriteLine("test: read back: " + rba.Said);
        Assert.Equal("I will create the meeting and send the notice to leonardo@cedeo.net. It starts at 2026-12-17T22:00:00Z. It lasts 1 hour(s). I will serve as Secretary. Shall I?", rba.Said.Trim());
        Assert.True(rba.Waiting);
        // Basic Knowledge does not answer what Translation took: the read-back is the only thing said
        var told = rig.At("PAF-PAV-V1.6").Select(p => SpokenWordsOf((JsonObject)p)).Where(w => w is not null).ToList();
        Console.WriteLine("test: said: " + string.Join(" | ", told));
        Assert.Single(told);
        var wkf = (string?)rba.Proposed?["WDL"] ?? "";
        Console.WriteLine("test: workflow: " + wkf.Replace("\n", " / "));
        Assert.Contains("create;guests=leonardo@cedeo.net;start=2026-12-17T22:00:00Z;hours=1;secretary=me", wkf);
        Assert.DoesNotContain("?title", wkf);
        Assert.DoesNotContain("None", wkf);
        Assert.DoesNotContain("MMM meeting", wkf);      // not a title: the words of the request itself
        Assert.DoesNotContain("title=", wkf);
        Assert.Contains("MM-Send \"CreateMeeting\"", wkf);
        // the yes: Execution asks the M-Instance (the Process Action MM-Send, to CreateMeeting)
        rig.AnswerProcessActions = true;
        rig.Write("MMC-TDO-V2.5", Tdo("yes"), 1);
        await rig.RunAsync();
        var acts = rig.At("MMM-ACT-V3.0").Concat(rig.At("MMM-PAC-V3.0")).OfType<JsonObject>().Select(p => p.ToJsonString()).ToList();
        Assert.Contains(acts, a => a.Contains("\"Action\":\"MM-Send\""));      // Execution asks the User Agent for it; what it carries is the line of the Workflow checked above
        Assert.Empty(rig.At("PAF-PAV-V1.6").Select(p => SpokenWordsOf((JsonObject)p)).Where(w => w is not null && w.Contains("create;")));
    }
}
