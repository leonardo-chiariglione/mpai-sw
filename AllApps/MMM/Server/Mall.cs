using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Mpai.Mmc.Edp;
using Mpai.Pgm;

namespace Mpai.Mmm.Server;

// MMM MALL (M3373): the eyewear shop. What a visitor says in it is heard by the salesclerk (Anna) and the manager (Pete), A-Users whose dialogue is EDP's (ShopDialogue);
// the answer is what they say, spoken, and what happens in the shop. One visit for each visitor: going in again starts a new one.
public sealed class Mall(string repo, ILanguageModel? model, SummaryServices? voice)
{
    private readonly ShopDialogue shop = new(ShopDialogue.PairsOf(File.ReadAllText(Path.Combine(repo, "AllApps", "MMM", "Mall", "shop.json"))), model is null ? null : model.AnswerAsync);
    private readonly ConcurrentDictionary<string, (ShopDialogue.State State, SemaphoreSlim Turn)> visits = new();

    public async Task<JsonObject> HeardAsync(string visitor, string said)
    {
        if (said.Length == 0 || !visits.ContainsKey(visitor)) visits[visitor] = (new ShopDialogue.State(), new SemaphoreSlim(1, 1));
        return await TurnAsync(visitor, said, async state => said.Length == 0 ? shop.Greet(state) : await shop.HeardAsync(said, state));
    }

    // The visitor's Transaction to the shop has been made: what was paid.
    public async Task<JsonObject> PaidAsync(string visitor, int amount)
    {
        visits.GetOrAdd(visitor, _ => (new ShopDialogue.State(), new SemaphoreSlim(1, 1)));
        return await TurnAsync(visitor, $"(paid {amount})", state => Task.FromResult(shop.Paid(amount, state)));
    }

    private async Task<JsonObject> TurnAsync(string visitor, string said, Func<ShopDialogue.State, Task<ShopDialogue.Turn>> what)
    {
        var (state, turn) = visits[visitor];
        await turn.WaitAsync();
        try
        {
            var t = await what(state);
            var lines = new JsonArray();
            foreach (var line in t.Lines)
            {
                var one = new JsonObject { ["who"] = line.Who, ["text"] = line.Text };
                if (voice is not null)
                    try { one["wav"] = Convert.ToBase64String(DoorUseCase.Wav(line.Who == ShopDialogue.Manager ? await voice.SynthesiseMaleAsync(line.Text) : await voice.SynthesiseAsync(line.Text, "en"))); }
                    catch (Exception e) { Console.WriteLine($"Mall voice: {e.Message}"); }
                lines.Add(one);
                Console.WriteLine($"Mall - {visitor}: {said} -> {line.Who}: {line.Text}");
            }
            var acts = new JsonArray(t.Acts.Select(a => (JsonNode)new JsonObject
            {
                ["kind"] = a.Kind, ["item"] = a.Item, ["items"] = a.Items is null ? null : new JsonArray(a.Items.Select(i => (JsonNode)i).ToArray()),
                ["price"] = a.Price, ["intensity"] = a.Intensity, ["spectrum"] = a.Spectrum, ["walls"] = a.Walls, ["to"] = a.To,
            }).ToArray());
            return new JsonObject { ["lines"] = lines, ["acts"] = acts };
        }
        finally { turn.Release(); }
    }
}
