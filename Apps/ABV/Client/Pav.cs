using System.Text.Json.Nodes;

namespace Mpai.Abv.Client;

// WHAT THE PARTS READ AND PUT IN A PORTABLE AVATAR. Speech travels inside it: a Basic Speech Object with the samples (16 kHz, 16 bit, mono) and their Speech Qualifier.
public static class Pav
{
    // A speech that is starting: its samples travel beside the Portable Avatar, which carries this reference to them.
    public static JsonObject SpeechReference(string id) => new()
    {
        ["Header"] = "OSD-BSO-V1.5", ["BasicSpeechObjectID"] = id, ["DataURI"] = "stream:" + id,
        ["SpeechQualifier"] = new JsonObject { ["Header"] = "TFA-SPQ-V1.5", ["SpeechQualifierID"] = id + "-q" }
    };

    public static JsonObject Speech(string id, byte[] pcm, string language) 
    {
        var speech = Speech(id, pcm);
        speech["SpeechQualifier"]!["Attributes"] = new JsonObject { ["Metadata"] = new JsonObject { ["Language"] = new JsonObject { ["LanguageCode"] = language } } };
        return speech;
    }

    public static JsonObject Speech(string id, byte[] pcm) => new()
    {
        ["Header"] = "OSD-BSO-V1.5", ["BasicSpeechObjectID"] = id, ["Data"] = Convert.ToBase64String(pcm),
        ["SpeechQualifier"] = new JsonObject
        {
            ["Header"] = "TFA-SPQ-V1.5", ["SpeechQualifierID"] = id + "-q",
            ["Format"] = new JsonObject { ["ContentFormats"] = new JsonObject { ["RawData"] = new JsonObject { ["SamplingFrequency"] = 16000, ["SamplePrecision"] = 16, ["Precision"] = 16 } } }
        }
    };

    // A Text Object; the language it is in, and whether it was typed rather than recognised in speech.
    public static JsonObject Text(string text, string language, bool typed)
    {
        var o = JsonNode.Parse(Mpai.Core.MpaiJson.ToJson(Mpai.Core.BasicTextObject.FromText(text)))!.AsObject();
        o["DescrMetadata"] = $"lang={language};{(typed ? "typed" : "spoken")}";
        return o;
    }

    public static string IdOf(JsonObject pav) =>
        pav["AvatarOrAvatarID"] is JsonArray list ? list.OfType<JsonValue>().Select(v => v.TryGetValue<string>(out var s) ? s : null).FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "" : "";

    public static byte[]? SoundOf(JsonObject pav) =>
        pav["SPOOrSPOID"] is JsonArray { Count: > 0 } a && a[0] is JsonObject o && (string?)(o["SpeechObject"] ?? o)["Data"] is { Length: > 0 } data ? Convert.FromBase64String(data) : null;

    public static (string Words, string Language, bool Typed)? TextOf(JsonObject pav)
    {
        if (pav["TextObject"] is not JsonObject t) return null;
        var words = Mpai.Core.MpaiJson.FromJson<Mpai.Core.BasicTextObject>(t.ToJsonString())?.GetText() ?? "";
        var about = (string?)t["DescrMetadata"] ?? "";
        // Typed text says its language in its description; recognised text, in its Qualifier.
        var language = about.StartsWith("lang=", StringComparison.Ordinal) ? about[5..].Split(';')[0]
            : Mpai.Core.MpaiJson.FromJson<Mpai.Core.BasicTextObject>(t.ToJsonString())?.TextQualifier?.Attributes?.Language?.LanguageCode ?? "auto";
        return words.Length == 0 ? null : (words, language, about.EndsWith("typed", StringComparison.Ordinal));
    }
}
