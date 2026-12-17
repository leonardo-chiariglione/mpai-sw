using System.Diagnostics;
using System.Text.Json.Nodes;

using Mpai.Core;
using Mpai.Core.OSD;
using Mpai.Pgm;

namespace Mpai.Aif.Tests;

// The slice with SPEECH: the human says "go and open the doors" (a voice synthesised by the TTS AIM, to have a speech that is known), the User Agent gives it as a Speech Object,
// Context Description recognises it (Whisper, through the ASR AIM) and the rest goes on as with text. Needs the Whisper and Piper models; skipped where they are absent.
[Trait("Group", "Models")]
[Trait("Blocks", "No")]
public class PgmSpeechSliceTests
{
    // The recogniser CXT is given: the ASR AIM of MMC (Whisper) over the Speech Object.
    private sealed class WhisperRecogniser : ISpeechRecogniser
    {
        private readonly Mpai.Aims.Asr.WhisperAsrAim _asr = Mpai.Aims.Asr.AsrFactory.Create(TestModels.Settings("1MMC-ASR-V2.5-I01"));

        public async Task<string> RecogniseAsync(JsonObject speechObject) =>
            (await _asr.ProcessAsync(MpaiJson.FromJson<BasicSpeechObject>(speechObject.ToJsonString())!)).GetText() ?? "";
    }

}
