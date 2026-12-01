using System;
using System.Collections.Generic;
using System.Linq;

using Mpai.Core.OSD;

namespace Mpai.Core;

// THE ANSWERS OF SEVERAL AIMS TO ONE USER COMMAND, ONE RESPONSE under the one UserCommandID: the actions of each, in the order the answers are given. Where several AIMs answer
// one action (the same Action on the same Object), what one did stands over what the others could not: the action is the ones that were Done if any, else the first. An action that an AIM declines (it names no Object, or it says it is not supported: it is another AIM's) is not heard when another did that action. The same
// action twice with the same outcome is said once. The Outcome is what the actions say, as in any response; the lists of ListedObjects are one list.
public static class UserCommandMerge
{
    // WHOSE ANSWER IS TO BE TOLD where none did it: the one of the Editing AIM the action belongs to. The others say "not mine" in their words - the thing is not kept, it is another Editing AIM's,
    // there is no Scene of their kind open - and that is not told. An Audio Scene is not a Speech Scene: the reason that speaks of Audio is the owner's of an audio action.
    private static int Rank(ReportAction a)
    {
        var reason = a.Reason ?? "";
        if (a.Outcome == "NotSupported" || reason.Contains("Editing's", StringComparison.Ordinal) || reason.Contains("keeps no", StringComparison.Ordinal) || reason.Contains("translated by", StringComparison.Ordinal)
            || reason.Contains("Speech Scene is open", StringComparison.Ordinal) || reason.Contains("Speech Object is open", StringComparison.Ordinal) || reason.Contains("Multimodal Scene is open", StringComparison.Ordinal)) return 3;
        return reason.Contains("Audio", StringComparison.Ordinal) ? 1 : 2;
    }

    // complete: every AIM that answers commands has answered (false: the answers that came before the gathering gave up waiting).
    public static UserCommand Merge(string id, IReadOnlyList<UserCommand> answers, bool complete = true)
    {
        var first = answers.FirstOrDefault();
        var actions = new List<ReportAction>();
        foreach (var group in answers.SelectMany(a => a.UserCommandRS?.Actions ?? []).GroupBy(a => (a.Action, a.ObjectID)))
        {
            // ONLY "NOT MINE", BEFORE ALL HAVE ANSWERED (2026-11-25): an action every AIM that answered declines as another's, when the one it belongs to has not answered yet (a translation
            // takes seconds), is no failure to tell: it is left out, and the owner's answer, when it comes, is told. When all have answered, no AIM has the thing: that is told.
            if (!complete && !group.Any(a => a.Outcome == "Done") && group.All(a => Rank(a) == 3)) continue;
            var chosen = group.Any(a => a.Outcome == "Done") ? group.Where(a => a.Outcome == "Done") : group.OrderBy(Rank).Take(1);   // none did it: the reason of the one that keeps the thing and could not, not of those that keep none
            actions.AddRange(chosen.DistinctBy(a => (a.Outcome, a.ResultID, a.Reason)));
        }
        // An AIM that declines a whole action - one that names no Object (an AIM that has nothing to do with it says so) - is not heard when another AIM did that action.
        actions.RemoveAll(a => (a.ObjectID is null && a.Outcome != "Done" || a.Outcome == "NotSupported") && actions.Any(d => d.Action == a.Action && d.Outcome == "Done"));
        // ONE REASON FOR AN ACTION NOT DONE (2026-12-01, the grammar test: 52 answers joined the refusals of two AIMs, "speech is translated by Speech Object Editing; no such Basic Speech
        // Object"). The AIMs that say "not mine" often name the Scene, not the Object, so their answer is in a group of its own: for each Action, a "not mine" is not told when another AIM
        // did the Action or gave a reason of its own; when all said "not mine", one is told - the one about the Object ("no such ..."), else the first.
        foreach (var action in actions.Select(a => a.Action).Distinct().ToList())
        {
            var same = actions.Where(a => a.Action == action).ToList();
            if (same.Count < 2) continue;
            if (same.Any(a => a.Outcome == "Done" || Rank(a) < 3)) { actions.RemoveAll(a => a.Action == action && a.Outcome != "Done" && Rank(a) == 3); continue; }
            var keep = same.FirstOrDefault(a => (a.Reason ?? "").StartsWith("no such", StringComparison.Ordinal)) ?? same[0];
            actions.RemoveAll(a => a.Action == action && !ReferenceEquals(a, keep));
        }
        // NOTHING OF THAT NAME (2026-12-01): when every AIM that keeps a kind of Object says it has no such Object ("no such Basic Audio Object; no such Basic Speech Object"), there is
        // nothing of that name at all: said once, as that.
        foreach (var action in actions.Select(a => a.Action).Distinct().ToList())
        {
            var same = actions.Where(a => a.Action == action).ToList();
            if (same.Count < 2 || same.Any(a => a.Outcome == "Done") || !same.All(a => (a.Reason ?? "").StartsWith("no such", StringComparison.Ordinal))) continue;
            var objectId = same.Select(a => a.ObjectID).FirstOrDefault(o => o is not null);
            actions.RemoveAll(a => a.Action == action);
            actions.Add(new ReportAction { Action = action, ObjectID = objectId, Outcome = "Failed", Reason = "nothing of that name is kept" });
        }
        var listed = answers.SelectMany(a => a.UserCommandRS?.ListedObjects ?? []).ToList();
        return new UserCommand
        {
            MInstanceID = first?.MInstanceID, UEnvironmentID = first?.UEnvironmentID,
            UserCommandID = id, UserCommandTime = first?.UserCommandTime ?? SimpleTime.At(DateTimeOffset.UtcNow),
            UserCommandRS = new UserCommandRS
            {
                ReportTime = SimpleTime.At(DateTimeOffset.UtcNow),
                Outcome = actions.Count == 0 ? "Ignored" : actions.All(a => a.Outcome == "Done") ? "Done" : actions.Any(a => a.Outcome == "Done") ? "Partly" : "Failed",
                Actions = actions,
                ListedObjects = listed.Count > 0 ? listed : null
            }
        };
    }
}
