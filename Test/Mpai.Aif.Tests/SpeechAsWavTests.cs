using System;
using System.Text.Json.Nodes;
using Mpai.Core;
using Mpai.Ua;
using Mpai.Rca;
using AIF.Controller;
using Mpai.Aif.Api;
using Mpai.Providers;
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

    // N-99 (2026-12-22): what the clients cannot give is answered with no data and the Qualifier of what they have, a WAV file; what they can give is not.
    [Theory]
    [InlineData("""{ "BasicSpeechDataQualifier": { "Formats": { "TransportFormats": { "FileFormat": "MP3" } } } }""", true)]
    [InlineData("""{ "BasicSpeechDataQualifier": { "Formats": { "ContentFormats": { "RawData": { "PCM": { "SamplingFrequency": 48000, "Precision": 16 } } } } } }""", true)]
    [InlineData("""{ "BasicSpeechDataQualifier": { "Formats": { "ContentFormats": { "RawData": { "PCM": { "SamplingFrequency": 16000, "Precision": 24 } } } } } }""", true)]
    [InlineData("""{ "BasicSpeechDataQualifier": { "Formats": { "ContentFormats": { "OtherContentFormats": "Opus" } } } }""", true)]
    [InlineData(AsksWav, false)]
    [InlineData(AsksPcm, false)]
    [InlineData("""{ "BasicSpeechDataQualifier": { "Formats": { "TransportFormats": { "FileFormat": "wav" } } } }""", false)]
    [InlineData("""{ "BasicSpeechObjectData": [ { "DataURI": "https://example.org/a.wav" } ] }""", false)]
    [InlineData(null, false)]
    [InlineData("not json", false)]
    public void WhatCannotBeGivenIsAnsweredWithTheQualifierOfAWavFile(string? wanted, bool offered)
    {
        var offer = SpeechWav.Offer(wanted);
        Assert.Equal(offered, offer is not null);
        if (offer is null) return;
        var o = JsonNode.Parse(offer)!.AsObject();
        Assert.True(o["Data"] is null || ((string?)o["Data"] ?? "").Length == 0);
        Assert.Equal("WAV", (string?)o["SpeechQualifier"]?["Format"]?["TransportFormats"]?["FileFormat"]);
    }

    // The workflow interpreter, given that answer, asks again naming the WAV file, and the speech then given is the datum of the step.
    [Fact]
    public async Task TheWorkflowAsksAgainForWhatIsOffered()
    {
        var asked = new List<string?>();
        var devices = new DeviceRegistry().RegisterAcquire("OSD-BSO-V1.5", (_, wanted) =>
        {
            asked.Add(wanted);
            if (SpeechWav.Offer(wanted) is { } offer) return Task.FromResult<string?>(offer);
            var speech = MpaiJson.ToJson(BasicSpeechObject.FromData(new byte[320], new SpeechQualifier
            {
                SpeechQualifierID = "q",
                Format = new SpeechFormat { ContentFormats = new SpeechContentFormats { RawData = new Pcm { SamplingFrequency = 16000, Precision = 16 } } }
            }));
            return Task.FromResult<string?>(SpeechWav.AsksForWav(wanted) ? SpeechWav.AsWav(speech) : speech);
        });
        string? presented = null;
        devices.RegisterPresent("screen", data => { presented = data.GetValueOrDefault("OSD-BSO-V1.5"); return Task.CompletedTask; });
        var said = new List<string>();
        const string text = """
            workflow SpeechAsOffered over 1MAS-APP-V1.1-I01

            on Start:

                acquire Speech (OSD-BSO-V1.5) = { "BasicSpeechDataQualifier": { "Formats": { "TransportFormats": { "FileFormat": "MP3" } } } }

                present Speech

            on Stop:
            """;
        var workflow = new Mpai.Wdl.WorkflowReader().Read(text);
        using var api = new Mpai.Aif.Api.ControllerApi(Repository.Amds, Path.Combine(Repository.Root, "AIMs", "aim-settings.json"), _ => new CompositeProvider());
        await new WorkflowInterpreter(api.Async(), devices, line => said.Add(line)).RunAsync(workflow, CancellationToken.None);

        Assert.Equal(2, asked.Count);
        Assert.Contains("MP3", asked[0]);
        Assert.True(SpeechWav.AsksForWav(asked[1]), asked[1]);
        Assert.Contains(said, l => l.Contains("asked again, as offered"));
        Assert.NotNull(presented);
        Assert.Equal("WAV", (string?)JsonNode.Parse(presented!)?["SpeechQualifier"]?["Format"]?["TransportFormats"]?["FileFormat"]);
    }
}
