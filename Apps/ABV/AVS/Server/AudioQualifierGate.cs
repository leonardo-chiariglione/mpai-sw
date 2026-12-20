using System.Text.Json.Nodes;

// The sound a page sends is 16-bit PCM frames. Frames are accepted only after the page has sent the Audio Qualifier (TFA-AUQ-V1.5) that describes them,
// and only when that Qualifier is the one this server can read: Speech, PCM, 16 kHz, 16-bit integer samples. A frame has no header of its own.
internal static class AudioQualifierGate
{
    public const double Rate = 16000;

    // Returns null when the Qualifier is accepted, else the reason it is refused.
    public static string? Check(JsonNode? q)
    {
        if ((string?)q?["Header"] != "TFA-AUQ-V1.5") return "the audio Qualifier is missing or is not TFA-AUQ-V1.5";
        if (string.IsNullOrEmpty((string?)q["AudioQualifierID"])) return "the audio Qualifier has no ID";
        if ((string?)q["SubTypes"] != "Speech") return "the audio Qualifier is not Speech";
        var raw = q["Formats"]?["ContentFormat"]?["RawData"];
        var pcm = raw?["SampleSpace"]?["PCM"];
        if ((string?)raw?["SampleSpace"]?["Header"] != "TFA-PCM-V1.5" || pcm is null) return "the audio Qualifier does not say PCM";
        if ((double?)pcm["SamplingFrequency"] != Rate) return "the sampling frequency is not 16000 Hz";
        if ((double?)pcm["SamplePrecision"] != 16) return "the sample precision is not 16 bits";
        if ((string?)raw?["TransformSpace"]?["Precision"] != "integer16") return "the precision is not integer16";
        return null;
    }
}
