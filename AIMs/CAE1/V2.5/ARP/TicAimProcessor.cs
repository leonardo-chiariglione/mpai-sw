using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using AIF.Controller;
using Mpai.Osd.Speech;

namespace Mpai.Cae.Usc.Arp;

// CAE-TIC-V2.5, Tape Irregularity Classification: the Irregularity File of the Audio Analysis (with the Audio Files of its irregularities) and that of the Video Analysis (with the
// Irregularity Images) in; the Irregularity File of the SELECTED irregularities and their Irregularity Images out - to Tape Audio Restoration and to Packaging.
//
// It classifies each irregularity (its IrregularityType, the codes of the Irregularity File page) and selects the relevant ones: those it can classify. A type an irregularity already has
// is kept (so are its properties: the speed and equalisation standards Tape Audio Restoration needs). The rules, A STAND-IN for a trained classifier, go by what the definitions say
// each type is and what the AIM can see:
//   - seen by the film (Source v or b): sot, Start of tape, if it is within two seconds of the start of the Audio-Visual File (the Offset says where in the Preservation Audio File);
//     eot, End of tape, if it is within two seconds of its end (the length of the film is a parameter: without it there is no eot); otherwise sp, a splice (a change of tape, which is
//     what a change of brightness of the film is).
//   - heard only (Source a), by what its Audio File holds: a dropout of a second or more is pps, play, pause and stop (a silence between recordings); a shorter dropout or a click is da,
//     damaged tape. A step in level cannot say whether it is a variation of the speed or of the equalisation standard (ssv, esv) or a signal backward (sb): it is not classified.
// THE TRAINED CLASSIFIER (TapeIrregularityModel, an ONNX model the Controller gave under the Setting "TicModel"; trained on SIMULATED impairments of music, not on real tapes) decides what is heard
// only (Source a) when the AIM has the model and the Audio File of the irregularity: dropout/click (da), dirt (di), play, pause and stop (pps), a change of speed (ssv) or equalisation (esv)
// standard, a signal backward (sb), wow and flutter (wf) or none of them (not selected); an answer with a probability under MinProbability (0.8) is not an answer: the rules decide then, and where they find nothing the model's answer is taken (ModelWhenRulesSilent, N-12). The rules above
// remain for what the film shows, for an AIM that was given no model (or no Audio File for an irregularity) and for what the model is not sure of.
// An irregularity it cannot classify is not relevant, and is not given. It gives the file again only if it is not what it gave last (the loop with the analyses ends).
public sealed class TicAimProcessor(string instanceId, string audioFilesKey, string audioIrregularityKey, string imagesKey, string videoIrregularityKey, string irregularityKey, string outImagesKey, double? filmEndSeconds = null, TapeIrregularityModel? model = null, double minProbability = 0.8, bool modelWhenRulesSilent = false) : IAimProcessor
{
    public string InstanceId { get; } = instanceId;
    public double MinProbability { get; } = minProbability;
    // WHEN THE RULES FIND NOTHING (N-12, 2026-11-29): the model's answer is taken even under MinProbability - the rules cannot hear ssv, esv, sb or wf, so falling back to them there
    // loses what the model heard. Where the rules do find something (a dropout, a click), they decide as before.
    public bool ModelWhenRulesSilent { get; } = modelWhenRulesSilent;

    private IReadOnlyList<Irregularity> _audio = [], _video = [];
    private int? _offset;                                                           // milliseconds
    private readonly Dictionary<string, Audio> _clips = new();
    private readonly Dictionary<string, byte[]> _images = new();
    private string _lastSignature = "";

    private static string? Get(Message m, string key) => m.Ports.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v : null;

    public Task<Message> ProcessAsync(Message message)
    {
        try
        {
            if (Get(message, audioFilesKey) is string files) foreach (var item in AudioObject.Read(files)) if (item.Id is not null) _clips[item.Id] = item.Audio;
            if (Get(message, imagesKey) is string images) foreach (var (id, png) in VisualObject.Images(images)) if (id is not null) _images[id] = png;
            if (Get(message, audioIrregularityKey) is string a) { var (list, offset) = IrregularityFile.Read(a); _audio = list; _offset = offset ?? _offset; }
            if (Get(message, videoIrregularityKey) is string v) { var (list, offset) = IrregularityFile.Read(v); _video = list; _offset = offset ?? _offset; }
            if (_audio.Count == 0 && _video.Count == 0) return Task.FromResult(new Message { MessageId = message.MessageId, MessageType = "IrregularityFile", DataType = "CAE-IRR-V2.5" });

            var selected = MeasureAll(IrregularityFile.Union(_audio.Concat(_video)).Select(Classify).ToList()).Where(i => i.Type is not null).ToList();
            var signature = IrregularityFile.Signature(selected) + "#" + string.Join(",", selected.Where(i => _images.ContainsKey(i.Id)).Select(i => i.Id));
            if (selected.Count == 0 || signature == _lastSignature) return Task.FromResult(new Message { MessageId = message.MessageId, MessageType = "IrregularityFile", DataType = "CAE-IRR-V2.5" });
            _lastSignature = signature;

            var irr = IrregularityFile.Make(selected, _offset, null, i => _images.ContainsKey(i.Id) ? "urn:mpai:cae:vap:image:" + i.Id : null);
            var ports = new Dictionary<string, string> { [irregularityKey] = irr };
            var pictured = selected.Where(i => _images.ContainsKey(i.Id)).Select(i => (i.Id, _images[i.Id])).ToList();
            if (pictured.Count > 0) ports[outImagesKey] = VisualObject.Make("tic-" + Guid.NewGuid().ToString("N")[..12], pictured);
            return Task.FromResult(new Message { MessageId = message.MessageId, MessageType = "IrregularityFile", DataType = "CAE-IRR-V2.5", Payload = irr, Ports = ports });
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidOperationException)
        {
            return Task.FromResult(Message.Error(message.MessageId, InstanceId, "CAE-TIC-V2.5: " + ex.Message));
        }
    }

    // THE SPEEDS OF A CHANGE OF SPEED (2026-11-30). An irregularity classified ssv is given the properties Tape Audio Restoration corrects with: the speed the tape was read at and the one
    // it was written at after the instant. What the Audio File says is how many octaves the sound moves there (AudioAnalysis.OctaveShift): the RATIO of the two speeds. The speed of the
    // reading is not in the audio: the tape is taken as read at 7.5 ips (DigitisationSpeed, the speed it was recorded at before the instant), and the speed of the writing follows from the
    // ratio - only the ratio changes the audio. An ssv whose shift cannot be measured is not selected (there is nothing to correct it with).
    public const double DigitisationSpeed = 7.5;
    // A CHANGE AND A CHANGE BACK (N-76, 2026-12-06). The shift an instant has is the ratio of the speed of writing AFTER it to the speed of writing BEFORE it - not to the speed of
    // the reading. So the changes are measured in the order of the tape, each from the speed of writing the one before left (at the start: the speed of the reading, or the speed an ssv
    // already given says - the one the Audio Analysis gives for a tape wrong from its start, N-76). Before: each was measured from 7.5 ips, and the change back of a tape written at 7.5,
    // then 3.75, then 7.5 again was given "written at 15" (the shift is one octave down) - Tape Audio Restoration then slowed the last section to half, which was wrong (it was right as it was).
    private List<Irregularity> MeasureAll(List<Irregularity> irregularities)
    {
        var current = DigitisationSpeed;
        var measured = new List<Irregularity>(irregularities.Count);
        foreach (var i in irregularities.OrderBy(i => i.Start))
        {
            var (m, written) = Measure(i, current);
            measured.Add(m);
            if (written is double w) current = w;
        }
        return measured;
    }

    private (Irregularity Irregularity, double? Written) Measure(Irregularity i, double before)
    {
        if (i.Type != "ssv") return (i, null);
        if (i.Properties is not null) return (i, i.Properties["WritingSpeedStandard"]?.GetValue<double>());
        if (!_clips.TryGetValue(i.Id, out var clip)) return (i with { Type = null }, null);
        var clipStart = Math.Max(0, i.Start - AapAimProcessor.Margin);
        var octaves = AudioAnalysis.OctaveShift(clip, (i.Start + i.End) / 2 - clipStart);
        if (octaves == 0) return (i with { Type = null }, null);
        var written = before / Math.Pow(2, octaves);
        if (!Tape.Speeds.Contains(written)) return (i with { Type = null }, null);
        return (i with { Properties = new System.Text.Json.Nodes.JsonObject { ["ReadingSpeedStandard"] = DigitisationSpeed, ["WritingSpeedStandard"] = written } }, written);
    }

    private Irregularity Classify(Irregularity i)
    {
        if (i.Type is not null) return i;
        if (i.Source is "v" or "b")
        {
            var filmStart = (_offset ?? 0) / 1000.0;
            if (_offset is not null && i.Start <= filmStart + 2.0) return i with { Type = "sot" };
            if (filmEndSeconds is double end && i.End >= end - 2.0) return i with { Type = "eot" };
            return i with { Type = "sp" };
        }
        if (!_clips.TryGetValue(i.Id, out var clip)) return i;
        (string Class, double Probability)? heard = null;
        if (model is not null)
        {
            var h = model.Classify(clip, i.Start, i.End, Math.Max(0, i.Start - AapAimProcessor.Margin));
            heard = (h.Class, h.Probability);
            if (h.Probability >= MinProbability) return h.Class != "none" ? i with { Type = h.Class } : i;
            // The model is not sure (a probability under MinProbability: on the simulated test clips it answers 75 % of them at 0.8 and is right 96 % of those times): the rules decide.
        }
        var kinds = AudioAnalysis.Detect(clip);
        if (kinds.Any(k => k.Kind == "dropout" && k.End - k.Start >= 1.0)) return i with { Type = "pps" };
        if (kinds.Any(k => k.Kind is "dropout" or "click")) return i with { Type = "da" };
        if (ModelWhenRulesSilent && heard is { } m && m.Class != "none") return i with { Type = m.Class };
        return i;
    }
}
