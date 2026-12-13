using System.Text.Json.Nodes;
using AIF.Controller;
using AIF.Store;
using Mpai.Aif.Api;
using Mpai.Core;
using Mpai.Core.OSD;
using Mpai.Mmc.Edp;
using Mpai.Mmc.Jsi;

namespace Mpai.Mmm.Server;

// WHAT THE SECRETARY UNDERSTANDS (DRAFT). The Secretary is a User of the meeting; what a participant says to it is turned into a request by the Voice Command Interface - here its JSON Interface
// (MMC-JSI), the real AIM, as the L3 1MMC-JSI-V2.5-I03 gives it the Application Context of the Secretary: the schema of the User Command of MMM (MMM-UCM-V2.2) and the guide
// (Access/MMM/SecretaryApplicationContext.json). The Secretary carries out the request and says the answer in a few words. One JSON Interface for each participant: it remembers what that
// participant asked before ("in Greek" after a summary). The language model is Ollama's, loaded when somebody first speaks to the Secretary.
public sealed class SecretaryInterpreter(string root, string model = "llama3.2:3b") : IDisposable
{
    public const string Aim = "1MMC-JSI-V2.5-I03", CommandType = "MMM-UCM-V2.2";
    private readonly Lazy<OllamaClient> llm = new(() => new OllamaClient(model, context: 4096));
    // One Module of the JSON Interface for each participant (it remembers what that participant asked before), each started by a Controller of its own (AIF V3.0 CTR-1).
    private readonly Dictionary<string, AimModule> byUser = new();

    public static string CommandSchemaFile(string root) => Path.Combine(root, "Services", "schemas", "MMM4", "V2.2", "data", "UserCommand.json");
    public static string ContextFile(string root) => Path.Combine(root, "Access", "MMM", "SecretaryApplicationContext.json");
    private const string SchemaUri = "https://services.mpai.community/schemas/MMM4/V2.2/data/UserCommand.json";

    private AimModule For(string user)
    {
        lock (byUser)
        {
            if (byUser.TryGetValue(user, out var jsi)) return jsi;
            var configuration = new JsiConfiguration(SchemaUri, CommandSchemaFile(root), SchemaUri, CommandSchemaFile(root), ContextFile(root), Path.Combine(root, "Services", "schemas"), CommandDataType: CommandType);
            StructuredModel structured = (system, turns, schema) => llm.Value.ChatSchemaAsync(system, turns, schema);
            return byUser[user] = new AimModule(root, Aim, new Dictionary<string, string>(),
                (store, name, _) => new JsiAimProcessor(Aim + "/" + user, AimPortReader.Load(store, name), configuration, structured));
        }
    }

    // What the participant said -> the request (UserCommandRQ of an MMM-UCM), or, when no request can be made of it, what the Secretary says instead (the Response Hint).
    public async Task<(JsonObject? Command, string? Hint)> InterpretAsync(string user, string words)
    {
        var given = await For(user).AdvanceAsync(new ControllerApi.Datum("OSD-BTO-V1.5", 1, MpaiJson.ToJson(BasicTextObject.FromText(words))));
        JsonObject? command = given.FirstOrDefault(d => d.DataType == CommandType && d.PortNumber == 1).Json is { } c ? JsonNode.Parse(c) as JsonObject : null;
        string? hint = given.FirstOrDefault(d => d.DataType == "OSD-BTO-V1.5" && d.PortNumber == 1).Json is { } h ? MpaiJson.FromJson<BasicTextObject>(h)?.GetText() : null;
        return (command, hint);
    }

    // The response of the Secretary (an MMM-UCM with a UserCommandRS), given back to the JSON Interface of the participant: the Response Hint it gives is what the Secretary says.
    public async Task<string?> AnswerAsync(string user, JsonObject response)
    {
        var given = await For(user).AdvanceAsync(new ControllerApi.Datum(CommandType, 1, response.ToJsonString()));
        return given.FirstOrDefault(d => d.DataType == "OSD-BTO-V1.5" && d.PortNumber == 1).Json is { } h ? MpaiJson.FromJson<BasicTextObject>(h)?.GetText() : null;
    }

    public void Dispose()
    {
        foreach (var module in byUser.Values) module.Dispose();
        if (llm.IsValueCreated) llm.Value.Dispose();
    }
}
