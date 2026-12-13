using System;
using System.IO;
using System.Threading.Tasks;

using Mpai.Aif.Api;     // AvatarUtterance
using Mpai.Core;
using Mpai.PhysicalLayer;

namespace Mpai.Mmc.Voice;

// THE SPEECH OF THE ANSWER: the Portable Avatar that the Module gives carries the answer as a Text Object and as a Speech Object, which the Module's own Text-To-Speech made. This User Agent
// plays that speech on the Loudspeaker Unit of the Physical Layer, and keeps it as a WAV file when asked. It starts no Module and names none: the Controller runs the one Module of the App.
// This file is shared by the Apps of Conversation with Personal Status, of Conversation About a Scene and of Communicating Entities in Context.
internal sealed class AnswerSpeech
{
    private readonly LoudspeakerUnit loudspeaker = new();

    // The speech of the Portable Avatar is played, and written to wavFile when it is given. True when the Portable Avatar carried speech.
    public async Task<bool> PlayAsync(string portableAvatar, string? wavFile = null, bool play = true)
    {
        var wav = AvatarUtterance.FromPortableAvatar(portableAvatar)?.MachineSpeechWav;
        if (wav is null || wav.Length == 0) return false;
        if (wavFile is not null) File.WriteAllBytes(wavFile, wav);
        if (!play) return true;
        try
        {
            var speech = BasicSpeechObject.FromData(wav, new SpeechQualifier
            {
                SpeechQualifierID = Guid.NewGuid().ToString(),
                Format = new SpeechFormat { TransportFormats = new SpeechTransportFormats { FileFormat = SpeechFileFormat.Wav } },
                Attributes = new SpeechAttributes { Source = SpeechSource.Synthetic }
            });
            await loudspeaker.DeliverAsync(speech);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { Console.Error.WriteLine("The answer could not be played: " + ex.Message); }
        return true;
    }
}
