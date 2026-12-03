using System.Text.Json.Nodes;
using AIF.Controller;
using AIF.SharedStorage;
using Mpai.Cae.Ase;
using Mpai.Core;
using Mpai.Core.OSD;

namespace Mpai.Aif.Tests;

// N-69 (night 2026-12-03): THE PERSON NAMES AN ACOUSTIC PROFILE, KEEPS IT AND APPLIES IT TO ANOTHER SCENE - Audio Scene Editing (1CAE-ASE-V1.0-I01) through its Ports, over a Shared Storage.
// Judged: a property of the room set with the identifier "Room" (what the grammar of ASM gives) makes a profile ASM names "Room 1", and the answer says so; "call the acoustic profile
// Hall" (an identifier alone) renames it, and "Room 1" is no longer kept; the list of the profiles shows Hall with its values; a new Scene given Hall has the same room; a name already
// kept is refused, not taken; a profile a Scene uses is not deleted (the answer says which Scene); Hall is still kept by an ASE started again on the same storage.
[Trait("Group", "Fast")]
[Trait("Blocks", "Yes")]
public class AsmProfileNamesTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "asm-profiles-" + Guid.NewGuid().ToString("N"));
    private readonly FileSharedStorage storage;
    private readonly RuledStore priv;
    private readonly AimPortReader ports;

    public AsmProfileNamesTests()
    {
        storage = new FileSharedStorage(root, "CAE-ASM", "ASM-Profiles");
        priv = AsmStorage.PrivateAt(Path.Combine(root, "private"));
        var store = new AIF.Store.AmdStore(Repository.Amds); store.Scan();
        ports = AimPortReader.Load(store, "1CAE-ASE-V1.0-I01");
    }

    public void Dispose() { try { Directory.Delete(root, true); } catch { } }

    private IAimProcessor NewAse() => new AseAimProcessor("1CAE-ASE-V1.0-I01", new AseAim(AsmStorage.Keep(priv, "1CAE-ASE-V1.0-I01", storage)), ports);

    // A User Command with the request given as JSON, and the report of ASE to it.
    private async Task<JsonObject> Say(IAimProcessor ase, string request)
    {
        var command = new JsonObject
        {
            ["UserCommandID"] = Guid.NewGuid().ToString("N")[..8],
            ["UserCommandTime"] = JsonNode.Parse(MpaiJson.ToJson(SimpleTime.At(DateTimeOffset.UtcNow))),
            ["UserCommandRQ"] = JsonNode.Parse(request)
        };
        var o = await ase.ProcessAsync(new Message { MessageId = Guid.NewGuid().ToString(), Ports = new Dictionary<string, string> { [ports.Input("CAE-UCM-V1.0")] = command.ToJsonString() } });
        return (JsonNode.Parse(o.Ports[ports.Output("CAE-UCM-V1.0")])!["UserCommandRS"] as JsonObject)!;
    }

    private static JsonObject Action(JsonObject rs, string action) => rs["Actions"]!.AsArray().OfType<JsonObject>().First(a => (string?)a["Action"] == action);

    private const string Absorption04 = """{ "ModifiedScene": { "AcousticProfile": { "Header": "CAE-ACP-V1.0", "AcousticProfileID": "Room", "Absorption": 0.4 } } }""";
    private static string Named(string name) => $$"""{ "ModifiedScene": { "AcousticProfile": { "Header": "CAE-ACP-V1.0", "AcousticProfileID": "{{name}}" } } }""";

    [Fact]
    public async Task TheProfileIsNamedRoom1ThenHallAndHallGivesAnotherSceneTheSameRoom()
    {
        var ase = NewAse();
        await Say(ase, """{ "NewScene": "first" }""");

        // a property of the room: the profile ASM names itself, said in the answer
        var set = Action(await Say(ase, Absorption04), "ModifiedScene");
        Assert.Equal("Done", (string?)set["Outcome"]);
        Assert.Equal("Room 1", (string?)set["ResultID"]);

        // the person names it
        var named = Action(await Say(ase, Named("Hall")), "ModifiedScene");
        Assert.Equal("Done", (string?)named["Outcome"]);
        Assert.Equal("Hall", (string?)named["ResultID"]);
        var listed = (await Say(ase, """{ "ListedObjects": { "Kind": "Acoustic Profile" } }"""))["ListedObjects"]!.AsArray().OfType<JsonObject>().ToList();
        Assert.Equal(["Hall"], listed.Select(l => (string?)l["ObjectID"]));                                   // "Room 1" is no longer kept
        Assert.Equal(0.4, (double)listed[0]["AcousticProfile"]!["Absorption"]!);

        // a new Scene: Hall applied gives it the same room
        await Say(ase, """{ "NewScene": "second" }""");
        Assert.Equal("Done", (string?)Action(await Say(ase, """{ "ModifiedScene": { "AcousticProfile": "Hall" } }"""), "ModifiedScene")["Outcome"]);
        var room = (await Say(ase, """{ "ListedObjects": { "Kind": "Acoustic Profile", "ObjectID": "second" } }"""))["ListedObjects"]!.AsArray().OfType<JsonObject>().Single();
        Assert.Equal("Hall", (string?)room["AcousticProfile"]!["AcousticProfileID"]);
        Assert.Equal(0.4, (double)room["AcousticProfile"]!["Absorption"]!);

        // a third Scene with a room of its own: "Room 1" again (free now); "Hall" for it is refused, not taken silently
        await Say(ase, """{ "NewScene": "third" }""");
        Assert.Equal("Room 1", (string?)Action(await Say(ase, Absorption04.Replace("0.4", "0.2")), "ModifiedScene")["ResultID"]);
        var taken = Action(await Say(ase, Named("Hall")), "ModifiedScene");
        Assert.Equal("Failed", (string?)taken["Outcome"]);
        Assert.Contains("kept already", (string?)taken["Reason"]);

        // a profile a Scene uses is not deleted: the answer says which
        var delete = Action(await Say(ase, """{ "DeletedObjects": { "Objects": [ { "AcousticProfileID": "Hall" } ] } }"""), "DeletedObjects");
        Assert.Equal("Failed", (string?)delete["Outcome"]);
        Assert.Contains("first", (string?)delete["Reason"]);

        // closed and opened again: Hall is still kept
        var again = NewAse();
        var kept = (await Say(again, """{ "ListedObjects": { "Kind": "Acoustic Profile" } }"""))["ListedObjects"]!.AsArray().OfType<JsonObject>().Select(l => (string?)l["ObjectID"]).ToList();
        Assert.Contains("Hall", kept);
    }
}
