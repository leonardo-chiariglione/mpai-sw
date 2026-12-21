using System;
using System.Text.Json.Nodes;
using Mpai.Core;
using Mpai.Ua;
using Xunit;

namespace Mpai.Aif.Tests;

// UA-7: the Qualifier asked for is the Qualifier given. Speech a workflow asks for as a WAV file is given as one, and its Speech Qualifier says so.
public class SpeechAsWavTests
{
    private const string AsksWav = """{ "BasicSpeechDataQualifier": { "Formats": { "TransportFormats": { "FileFormat": "WAV" } } } }""";
    private const string AsksPcm = """{ "BasicSpeechDataQualifier": { "Formats": { "ContentFormats": { "RawData": { "PCM": { "SamplingFrequency": 16000, "Precision": 16 } } } } } }""";

    [Fact]
    public void ASpeechObjectAskedForAsWavIsGivenAsWav()
    {
        Assert.True(SpeechWav.AsksForWav(AsksWav));
        Assert.False(SpeechWav.AsksForWav(AsksPcm));
        Assert.False(SpeechWav.AsksForWav(null));
        Assert.False(SpeechWav.AsksForWav("not json"));

        var pcm = new byte[3200];
        for (var i = 0; i < pcm.Length; i += 2) BitConverter.GetBytes((short)(i % 200)).CopyTo(pcm, i);
        var raw = MpaiJson.ToJson(BasicSpeechObject.FromData(pcm, new SpeechQualifier
        {
            SpeechQualifierID = "q",
            Format = new SpeechFormat { ContentFormats = new SpeechContentFormats { RawData = new Pcm { SamplingFrequency = 16000, Precision = 16 } } },
            Attributes = new SpeechAttributes { Source = SpeechSource.Real }
        }));
        var wav = JsonNode.Parse(SpeechWav.AsWav(raw))!.AsObject();
        Assert.Equal("WAV", (string?)wav["SpeechQualifier"]?["Format"]?["TransportFormats"]?["FileFormat"]);
        Assert.Null(wav["SpeechQualifier"]?["Format"]?["ContentFormats"]);
        var file = Convert.FromBase64String((string)wav["Data"]!);
        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(file, 0, 4));
        Assert.Equal(pcm.Length + 44, file.Length);
        // what is already a file stays as it is, and the WAV plays as the same speech
        Assert.Equal(wav.ToJsonString(), JsonNode.Parse(SpeechWav.AsWav(wav.ToJsonString()))!.ToJsonString());
        Assert.NotNull(SpeechWav.ToWav(wav.ToJsonString()));
    }
}
