using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Mpai.Ua;

// THE SPEECH A PAGE ALREADY HAS (2026-12-31): Speech Objects made of WAV files before the workflow starts, one for each time the workflow acquires speech, in order. A workflow
// asks for one speech in several ways at once - the microphone, a WAV file, one of the ready-made readings - and keeps the first that comes: only the request for a WAV file is
// answered, and only it counts as a turn; the others wait until they are abandoned. Asked for more speech than there is, the turns are over: whenOver is called and nothing given.
public sealed class SpeechTurns(Action whenOver, params string[] speechObjects)
{
    private readonly Queue<string> left = new(speechObjects);

    public async Task<string?> AcquireAsync(bool viaVad, string? wanted, CancellationToken abandon)
    {
        if (!viaVad && SpeechWav.AsksForWav(wanted))
        {
            lock (left) if (left.Count > 0) return left.Dequeue();
            whenOver();
            return null;
        }
        try { await Task.Delay(Timeout.Infinite, abandon); } catch (OperationCanceledException) { }
        return null;
    }
}
