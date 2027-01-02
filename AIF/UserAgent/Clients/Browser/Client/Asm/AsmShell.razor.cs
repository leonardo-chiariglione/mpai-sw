using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

using Mpai.Core;
using Mpai.Core.OSD;
using Mpai.Mas.Client;
using Mpai.RcaWeb.Media;
using Mpai.Ua;
using Mpai.Wdl;

namespace Mpai.RcaWeb.Asm;

// AUDIO SCENE MANAGEMENT, THE USER AGENT, IN A BROWSER (2026-12-04). As the Windows window of ASM (Apps/CAE/ASM/Ua), it runs the Workflow Description ASM-VCI.orch with the
// interpreter of the User Agent against ONE Module, 1CAE-ASM-V1.0-I01, held by the Controller of MPAI as a Service, and supplies only devices, each bound by the workflow to a Port by
// Data Type and Port Number: the microphone or the words typed, the files the person loads, the screen, the avatar, the loudspeaker. It names no AIM and reads no storage.
// DIFFERENCES FROM THE WINDOW: the scene is rendered by the host of this web application (Steam Audio is not in a browser) and played by the browser; it is played through the
// output the browser uses. (What the person did not save is deleted at the start here too, by PurgeAsync: the line that said otherwise was out of date - N-81.)
public partial class AsmShell : ComponentBase, IAsyncDisposable
{
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private bool started, ready, voice, profileShown, speaking, playing;
    // what the first page says: the descriptor of the App (app.json), the same lines as Thalia's list
    private sealed record About(string Name, string What, List<string> Manual);
    private About? about;
    private string heard = "", answer = "Press Start. The first time it takes a minute.", status = "", typed = "";
    private TaskCompletionSource<string?>? naming;
    private CancellationTokenSource? stopping, speakingStop;

    private readonly Giving soundIn = new("CAE-UCM-V1.0"), sceneCommand = new("CAE-UCM-V1.0"), speechCommand = new("CAE-UCM-V1.0"),
                            speechSceneCommand = new("CAE-UCM-V1.0"), sceneIn = new("OSD-ASD-V1.5"), typedIn = new("OSD-BTO-V1.5");
    private DateTime? sentSpeech;                       // one spoken request at a time in the recogniser: the next waits for the words of this one

    // ---- the scene ------------------------------------------------------------------------------------------------------------------------------
    private string? lastScene, sceneName = "stage", picture;
    private List<AsmScene.Sound> audioSounds = [], speechSounds = [];
    private AsmScene.Room? room;
    private (double X, double Y, double Yaw) listener = (0, 0, 0);
    private readonly Dictionary<string, byte[]> speechHeard = new(StringComparer.Ordinal);
    private JsonObject? profile;
    private string? profileAsk;

    private List<AsmScene.Sound> All => [.. audioSounds, .. speechSounds.Where(x => audioSounds.All(y => y.Name != x.Name))];
    private bool Has(string name) => All.Any(s => s.Name == name);
    private string Picture => picture ??= AsmScene.Draw(drag is { } d ? Dragged(d) : All, room, drag is { Kind: not 's' } l ? (l.X, l.Y, l.Yaw) : listener);
    private void Redraw() { picture = null; StateHasChanged(); }

    // IN THALIA her Voice and Text, and her words, are in Thalia's pane: what is shown there follows this page, and what is pressed there comes here.
    private DotNetObjectReference<AsmShell>? self;
    protected override async Task OnInitializedAsync()
    {
        try
        {
            var d = JsonNode.Parse(await Http.GetStringAsync("api/appinfo/ASM"))!;
            about = new About((string?)d["name"] ?? "Audio Scene Management", (string?)d["whatItDoes"] ?? "",
                              [.. (d["manual"]?.AsArray() ?? []).Select(x => (string)x!)]);
        }
        catch { }
    }
    protected override async Task OnAfterRenderAsync(bool first)
    {
        if (first) await Js.InvokeVoidAsync("rca.paneListen", self = DotNetObjectReference.Create(this));
        await Js.InvokeVoidAsync("rca.paneWords", heard, answer, voice, ready);
    }
    [JSInvokable] public void PaneCommand(string words) { if (started) { typed = words; Submit(); StateHasChanged(); } }   // My Command, in Thalia's pane
    [JSInvokable] public async Task PaneVoice(bool on) { if (started) { await SetVoice(on); StateHasChanged(); } }

    // What is added to a saved scene, or taken out of it, is kept with it (its sounds and its speech).
    private void KeepMembers()
    {
        if (listId is not null || sceneName is not { } name || !saved.TryGetValue(name, out var before)) return;
        var now = All.Select(x => x.Name).Distinct().ToList();
        if (now.Count == 0 || before.SequenceEqual(now)) return;
        saved[name] = now; _ = KeepSavedAsync();
    }

    private static string N(double v) => (Math.Round(v, 2) + 0.0).ToString("0.0#", CultureInfo.InvariantCulture);

    // ---- running --------------------------------------------------------------------------------------------------------------------------------
    private async Task StartAsync()
    {
        started = true; answer = "Wait while the audio scene module starts. The first time takes a minute."; status = "Starting...";
        // THE MICROPHONE OPENS ONLY BY VOICE (N-81, 2026-12-07: it was opened here, at Start): SetVoice(true) opens it, and a spoken turn opens it itself.
        if (Http.DefaultRequestHeaders.TryGetValues("MPAI-Client", out var ids))
            try { await Js.InvokeVoidAsync("rca.presence", ids.First()); } catch { }
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            var text = await Http.GetStringAsync("asm/ASM-VCI.orch");
            var workflow = new WorkflowReader().Read(text);
            await using var north = new RemoteControllerApiAsync(Http) { NewKey = () => Mas.WebCryptoKey.CreateAsync(Js), KeyFromSpki = spki => Mas.WebCryptoKey.FromSpkiAsync(Js, spki) };
            stopping = new CancellationTokenSource();
            var interpreter = new WorkflowInterpreter(north, Devices(), Said);
            await interpreter.RunAsync(workflow, stopping.Token);
            answer = "The audio scene module stopped. Press Start to start it again.";
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Console.Error.WriteLine(e); answer = "The audio scene module could not run: " + Trouble.Of(e); }
        ready = false; started = false; status = ""; StateHasChanged();
    }

    private void Said(string line)
    {
        Console.WriteLine("[workflow] " + line);
        if (line.StartsWith("[C] started", StringComparison.Ordinal)) { status = "Clearing what was not saved..."; _ = PurgeAsync(); StateHasChanged(); }
    }

    public async ValueTask DisposeAsync()
    {
        stopping?.Cancel();
        try { await Js.InvokeVoidAsync("rca.silence"); await Js.InvokeVoidAsync("rca.stopScene"); } catch { }
    }

    // ---- the devices ----------------------------------------------------------------------------------------------------------------------------
    private readonly Queue<(bool Page, DateTime At)> owed = new();        // in the order the commands were given: whether the answer owed is to a command of the page (not shown, not said)
    private void Owe(bool page) => owed.Enqueue((page, DateTime.UtcNow));
    private int textsToSpeak, quietSpeech; private bool textSinceSpeech;

    private DeviceRegistry Devices()
    {
        var devices = new DeviceRegistry();
        devices.RegisterDevice("Voice", new Microphone(this));
        devices.RegisterDevice("SoundIn", soundIn).RegisterDevice("SceneIn", sceneIn).RegisterDevice("SceneCommand", sceneCommand)
               .RegisterDevice("SpeechCommand", speechCommand).RegisterDevice("SpeechSceneCommand", speechSceneCommand).RegisterDevice("TypedIn", typedIn);

        // THE WORDS HEARD: those typed are already on the screen; those spoken are shown, and owe one answer. A command typed or given by the page owes its answer from when it is given
        // (Owe): the Ports are read each on its own, so the order in which words and answers arrive does not say whose an answer is.
        devices.RegisterDevice("Heard", new Acting(json =>
        {
            if (sentSpeech is null) return Task.CompletedTask;
            sentSpeech = null;
            var words = AsmScene.TextOf(json);
            if (words.Trim().Length == 0) return Task.CompletedTask;
            Owe(false);
            heard = words; status = "Thinking..."; StateHasChanged();
            return Task.CompletedTask;
        }));

        Task Reply(string json)
        {
            var said = AsmScene.TextOf(json);
            while (owed.Count > 0 && DateTime.UtcNow - owed.Peek().At > TimeSpan.FromSeconds(40)) owed.Dequeue();      // a command that got no answer is not owed one for ever
            var forThePage = owed.Count > 0 && owed.Dequeue().Page;
            Console.WriteLine($"[asm] answer{(forThePage ? " to a command of the page" : "")}: {said}");
            if (forThePage) { quietSpeech++; return Task.CompletedTask; }
            textsToSpeak++; textSinceSpeech = true;
            answer = said; status = "Ready."; StateHasChanged();
            return Task.CompletedTask;
        }

        async Task Speak(string json)
        {
            for (var wait = 0; wait < 20 && !textSinceSpeech && quietSpeech == 0; wait++) await Task.Delay(100);        // the written answer comes by a Port of its own
            var written = textSinceSpeech; textSinceSpeech = false;
            if (!written)
            {
                if (quietSpeech > 0) { quietSpeech--; return; }
                return;
            }
            if (textsToSpeak > 0) textsToSpeak--; else return;
            if (!voice) return;                                  // in Text she writes and does not speak
            var wav = MpaiJson.FromJson<BasicSpeechObject>(json)?.Data;
            if (wav is not { Length: > 0 }) return;
            speaking = true; speakingStop = new CancellationTokenSource();
            try
            {
                await Js.InvokeVoidAsync("rca.abandonCapture");
                await Js.InvokeVoidAsync("rca.present", null, Convert.ToBase64String(wav), null);
                await Task.Delay(TimeSpan.FromSeconds(SpeechPackaging.WavSeconds(wav) + 0.5), speakingStop.Token);
            }
            catch (OperationCanceledException) { }
            finally { speaking = false; }
        }

        devices.RegisterDevice("ReplyText", new Acting(Reply));
        devices.RegisterDevice("ReplySpeech", new Acting(Speak));

        devices.RegisterDevice("Scene", new Acting(json =>
        {
            lastScene = json;
            try { if (JsonNode.Parse(json)?["AudioSceneDescriptorsID"]?.GetValue<string>() is { Length: > 0 } name) sceneName = name; } catch { }
            audioSounds = AsmScene.SoundsOf(json); room = AsmScene.RoomOf(json);
            if (AsmScene.ListenerOf(json) is { } at) listener = at;
            KeepMembers(); Redraw();
            return Task.CompletedTask;
        }));
        devices.RegisterDevice("SpeechScene", new Acting(json =>
        {
            speechSounds = AsmScene.SpeechSoundsOf(json);
            if (AsmScene.ListenerOf(json) is { } at) listener = at;
            KeepMembers(); Redraw();
            return Task.CompletedTask;
        }));
        devices.RegisterDevice("Unused", new Acting(_ => Task.CompletedTask));
        devices.RegisterDevice("SpeechOut", new Acting(json =>
        {
            if (MpaiJson.FromJson<SpeechObject>(json) is { } so)
                foreach (var b in so.BasicSpeechObjects ?? [])
                    if (b.BSObjectIDOrBSObject is { Data: { Length: > 0 } data } basic) speechHeard[basic.BasicSpeechObjectID] = data;
            return Task.CompletedTask;
        }));
        foreach (var reporting in new[] { "SceneReport", "SpeechReport", "SpeechSceneRep", "MultimodalRep" })
            devices.RegisterDevice(reporting, new Acting(async json =>
            {
                if (TakeReport(json)) return;
                if (reporting == "SpeechReport") await SpeechLoadedAsync(json);
            }));
        devices.RegisterDevice("ObjectReport", new Acting(json =>
        {
            if (TakeReport(json) || loading is not { } l || AsmScene.LoadSaid(json, l.Id, l.Name) is not { } said) return Task.CompletedTask;
            loading = null;
            var actual = AsmScene.StoredNameOf(json) ?? l.Name;              // a name that is taken is given another ("pippo 2")
            if (said.StartsWith("Loaded ", StringComparison.Ordinal)) _ = PlaceAtTheCentreAsync(actual, actual != l.Name ? $" It is called {actual}, because {l.Name} is already kept." : "");
            else Tell(said);
            return Task.CompletedTask;
        }));
        devices.RegisterPresent("screen", async data =>
        {
            if (data.TryGetValue("Prompt", out var words)) Tell(words);
            if (data.TryGetValue("OSD-BTO-V1.5", out var written)) await Reply(written);
            if (data.TryGetValue("OSD-BSO-V1.5", out var spoken)) await Speak(spoken);
        });
        return devices;
    }

    private void Tell(string words) { answer = words; StateHasChanged(); }

    // THE REPORTS THAT ARE NOT ABOUT A LOADING: the acoustic profile listed, a translation made, something to be played. True when the report was taken.
    private bool TakeReport(string json)
    {
        try
        {
            if (JsonNode.Parse(json) is not JsonObject report || report["UserCommandRS"] is not JsonObject rs) return false;
            if (listId is { } mine && (string?)report["UserCommandID"] == mine)          // an answer to the lists asked at the start
            {
                heldList.AddRange((rs["ListedObjects"] as JsonArray ?? []).OfType<JsonObject>().Select(o => (JsonObject)o.DeepClone()));
                listReports++; listLastAt = DateTime.UtcNow;
                return true;
            }
            if (rs["ListedObjects"] is JsonArray found && found.OfType<JsonObject>().FirstOrDefault(o => (string?)o["Kind"] == "Acoustic Profile") is { } listed)
            {
                profile = (JsonObject?)listed["AcousticProfile"]?.DeepClone(); profileShown = true; profileAsk = null; StateHasChanged();
                return true;
            }
            if (profileAsk is { } asked && (string?)report["UserCommandID"] == asked)
            {
                profileAsk = null; Tell("The room's acoustics could not be shown: " + ((string?)rs["Outcome"] ?? "no answer") + ".");
                return true;
            }
            if (rs["Actions"] is JsonArray actions)
                foreach (var a in actions.OfType<JsonObject>().Where(a => (string?)a["Outcome"] == "Done"))
                    switch ((string?)a["Action"])
                    {
                        // TRANSLATED: the translation takes the place of the original, which is taken out of the scene.
                        case "TranslatedObjects" when (string?)a["ResultID"] is { Length: > 0 } made:
                            var original = (string?)a["ObjectID"];
                            var was = original is { Length: > 0 } ? All.FirstOrDefault(x => x.Name == original) : null;
                            if (original is { Length: > 0 } && original != made)
                                foreach (var port in new[] { speechSceneCommand, sceneCommand })
                                    port.Give(Command(new UserCommandRQ { RemovedObjects = new ObjectPlacements { Objects = [new ObjectPlacement { ObjectID = new ManagedObject { ObjectID = original } }] } }));
                            _ = PlaceAtTheCentreAsync(made, "", was, original);
                            break;
                        case "NamedScene" when (string?)a["ObjectID"] is { Length: > 0 } kept:
                            if (sceneName is { } before && before != kept) saved.Remove(before);
                            saved[kept] = All.Select(x => x.Name).ToList(); _ = KeepSavedAsync();
                            break;
                        case "ModifiedScene" when profileShown:
                            AskProfile();
                            break;
                        case "DeliveredObject" when (string?)a["ObjectID"] is { Length: > 0 } played:
                            _ = HearAsync(Has(played) ? played : null);
                            break;
                    }
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or InvalidOperationException) { }
        return false;
    }

    // NOTHING IS KEPT FROM ONE SESSION TO THE NEXT UNLESS IT WAS SAVED (as in the window of ASM). The scenes saved, each with the names of what is in it, are kept for the person by
    // the host of this web application; at the start the Module is asked what it holds, and what is not in a saved scene is deleted.
    private Dictionary<string, List<string>> saved = new(StringComparer.Ordinal);
    private string? listId;
    private readonly List<JsonObject> heldList = [];
    private int listReports; private DateTime listLastAt;

    private async Task PurgeAsync()
    {
        try
        {
            saved = new(JsonSerializer.Deserialize<Dictionary<string, List<string>>>(await Http.GetStringAsync("api/asm/saved")) ?? [], StringComparer.Ordinal);
            await Task.Delay(800);
            heldList.Clear(); listReports = 0;
            listId = Guid.NewGuid().ToString("N")[..8];
            string List(string kind) => Command(new UserCommandRQ { ListedObjects = new ObjectListing { Kind = kind } }, listId);
            soundIn.Give(List("All")); sceneCommand.Give(List("Audio Scene")); speechCommand.Give(List("All")); speechSceneCommand.Give(List("All"));
            var from = DateTime.UtcNow;
            while (DateTime.UtcNow - from < TimeSpan.FromSeconds(20) && !(listReports > 0 && DateTime.UtcNow - listLastAt > TimeSpan.FromSeconds(2))) await Task.Delay(250);

            string[] sceneKinds = ["Audio Scene", "Speech Scene", "Multimodal Scene"];
            var members = saved.Values.SelectMany(v => v).ToHashSet(StringComparer.Ordinal);
            static string? Name(JsonObject o) => (string?)o["ObjectID"];
            static string Kind(JsonObject o) => (string?)o["Kind"] ?? "";
            var left = heldList.Where(o => Name(o) is { } n && !saved.ContainsKey(n)).ToList();
            var speechScenes = left.Where(o => Kind(o) == "Speech Scene").Select(Name).OfType<string>().Distinct().ToList();
            var scenes = left.Where(o => sceneKinds.Contains(Kind(o))).Select(Name).OfType<string>().Distinct().Except(speechScenes).ToList();
            var objects = left.Where(o => !sceneKinds.Contains(Kind(o)) && Kind(o) != "Acoustic Profile" && !members.Contains(Name(o)!)).ToList();
            var speeches = objects.Where(o => Kind(o).Contains("Speech", StringComparison.Ordinal)).Select(Name).OfType<string>().Distinct().ToList();
            var sounds = objects.Where(o => !Kind(o).Contains("Speech", StringComparison.Ordinal)).Select(Name).OfType<string>().Distinct().ToList();
            Console.WriteLine($"[asm] not saved, deleted: scenes {string.Join(",", scenes.Concat(speechScenes))}; sounds {string.Join(",", sounds)}; speech {string.Join(",", speeches)} (of {heldList.Count} listed, {listReports} lists)");
            foreach (var (names, port) in new[] { (speechScenes, speechSceneCommand), (scenes, sceneCommand), (sounds, soundIn), (speeches, speechCommand) })
            {
                if (names.Count == 0) continue;
                port.Give(Command(new UserCommandRQ { DeletedObjects = new ObjectPlacements { Objects = names.Select(n => new ObjectPlacement { ObjectID = new ManagedObject { ObjectID = n } }).ToList() } }));
                await Task.Delay(900);
            }
            audioSounds = []; speechSounds = []; room = null; lastScene = null;          // what was deleted is not shown
        }
        catch (Exception e) { Console.Error.WriteLine(e); }
        finally
        {
            listId = null; ready = true; status = "Ready."; answer = "Load a sound, or type what you want and press Enter.";
            Redraw();
        }
    }

    private async Task KeepSavedAsync()
    {
        try { await Http.PostAsync("api/asm/saved", new StringContent(JsonSerializer.Serialize(saved), System.Text.Encoding.UTF8, "application/json")); }
        catch (HttpRequestException e) { Console.Error.WriteLine(e); }
    }

    private static string Command(UserCommandRQ request, string? id = null) => MpaiJson.ToJson(new UserCommand
    {
        UserCommandID = id ?? Guid.NewGuid().ToString("N")[..8], UserCommandTime = SimpleTime.At(DateTimeOffset.UtcNow), UserCommandRQ = request
    });

    private void AskProfile()
    {
        _ = KnownAsync();
        profileAsk = Guid.NewGuid().ToString("N")[..8];
        sceneCommand.Give(Command(new UserCommandRQ { ListedObjects = new ObjectListing { Kind = "Acoustic Profile", ObjectID = sceneName } }, profileAsk));
    }

    // EVERY PROPERTY OF THE ACOUSTIC PROFILE OF A SCENE (CAE-ACP-V1.0), each with its value or "not set": the list of the window of ASM (AcousticPanel.cs).
    private IEnumerable<(string, string)> ProfileRows()
    {
        static JsonNode? First(JsonNode? n) => n is JsonArray { Count: > 0 } a ? a[0] : null;
        static double? Num(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var d) ? d : null;
        static string F(double d) => d.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        static string One(JsonNode? n, string unit = "") => Num(n) is { } d ? F(d) + unit : "not set";
        static string Pairs(JsonNode? time)
        {
            if (time?["Plot"]?["2D"] is not JsonArray pairs) return "not set";
            var shown = pairs.OfType<JsonArray>().Where(q => q.Count >= 2 && Num(q[0]) is not null && Num(q[1]) is not null).Select(q => (Hz: Num(q[0])!.Value, S: Num(q[1])!.Value)).ToList();
            return shown.Count == 0 ? "not set" : shown.Count == 1 ? F(shown[0].S) + " s" : string.Join("; ", shown.Select(x => F(x.S) + " s at " + F(x.Hz) + " Hz"));
        }
        static string Material(JsonNode? m) => (m is JsonValue v && v.TryGetValue<string>(out var id) ? id : (string?)m?["MaterialID"]) is { Length: > 0 } name ? name : "not set";
        static string Wall(JsonObject w) => (string?)w["Face"] is { } f
            ? f + f switch { "Left" => " (west)", "Right" => " (east)", "Front" => " (north)", "Back" => " (south)", _ => "" } + (w["Region"] is not null ? " (part)" : "")
            : w["Polygon"] is not null ? "polygon" : (string?)w["SurfaceID"] ?? "wall";

        var reflectivity = First(profile?["Reflectivity"]); var reverberation = First(profile?["Reverberation"]); var doppler = First(profile?["Doppler"]);
        yield return ("Profile", (string?)profile?["AcousticProfileID"] is { Length: > 0 } p ? p : "not set");
        yield return ("Absorption", One(profile?["Absorption"]));
        yield return ("Diffusion", One(profile?["Diffusion"]));
        foreach (var time in new[] { "RT60", "RT30", "RT20" }) yield return ($"Reverberation time ({time})", Pairs(reverberation?[time]));
        yield return ("Early decay time (EDT)", One(reverberation?["EDT"], " s"));
        yield return ("Early reflection time", One(reflectivity?["EarlyReflectionTime"], " s"));
        yield return ("Late reflection time", One(reflectivity?["LateReflectionTime"], " s"));
        yield return ("Doppler, direct sound", One(doppler?["DirectSoundFactor"]));
        yield return ("Doppler, reflected sound", One(doppler?["IndirectSound"]));
        yield return ("Default material", Material(First(profile?["DefaultMaterial"])));
        if (profile?["Walls"] is JsonArray { Count: > 0 } walls)
            foreach (var wall in walls.OfType<JsonObject>()) yield return ("Wall: " + Wall(wall), Material(First(wall["MaterialIDOrMaterial"])));
        else yield return ("Walls", "not set");
    }

    // The materials and surfaces ASM understands, as its grammar has them: asked of the host once, when the panel is first opened.
    private string materials = "not available", surfaces = "not available";
    private bool knownAsked;

    private async Task KnownAsync()
    {
        if (knownAsked) return;
        knownAsked = true;
        try
        {
            var known = JsonNode.Parse(await Http.GetStringAsync("api/asm/acoustics-known"));
            materials = (string?)known?["materials"] ?? materials; surfaces = (string?)known?["surfaces"] ?? surfaces;
            StateHasChanged();
        }
        catch (Exception e) { knownAsked = false; Console.WriteLine("[asm] no list of materials: " + e.Message); }
    }

    // ---- the words, typed -----------------------------------------------------------------------------------------------------------------------
    private void Key(KeyboardEventArgs e)
    {
        if (e.Key == "Enter") Submit();
    }

    // The arrows, wherever on the page they are pressed: the instruction is brought into the box, and the box is given the keyboard, so that Enter sends it.
    private ElementReference typedBox;
    private async Task ArrowsAsync(KeyboardEventArgs e)
    {
        if (!started || naming is not null || voice || e.Key is not ("ArrowUp" or "ArrowDown")) return;
        Recall(e.Key == "ArrowUp" ? -1 : 1);
        try { await typedBox.FocusAsync(); } catch (Exception) { }
    }

    // THE INSTRUCTIONS TYPED BEFORE (2026-12-05): the up arrow brings back the one before, the down arrow the one after, and past the newest the box is empty again. They are
    // kept by this browser, so they are there after the page is loaded again; the last fifty.
    private const string PastKey = "asm-typed";
    private List<string>? past;
    private int back;                                  // where the arrows are: past.Count is the empty box after the newest

    private List<string> Past()
    {
        if (past is not null) return past;
        try { past = JsonSerializer.Deserialize<List<string>>(((IJSInProcessRuntime)Js).Invoke<string?>("localStorage.getItem", PastKey) ?? "[]") ?? []; }
        catch (Exception) { past = []; }               // a browser that keeps nothing, or something else kept under the name
        back = past.Count;
        return past;
    }

    private void Remember(string words)
    {
        var list = Past();
        if (list.Count == 0 || list[^1] != words) list.Add(words);
        if (list.Count > 50) list.RemoveAt(0);
        back = list.Count;
        try { ((IJSInProcessRuntime)Js).InvokeVoid("localStorage.setItem", PastKey, JsonSerializer.Serialize(list)); } catch (Exception) { }
    }

    private void Recall(int step)
    {
        var list = Past();
        if (list.Count == 0) return;
        back = Math.Clamp(back + step, 0, list.Count);
        typed = back == list.Count ? "" : list[back];
    }

    private static readonly HashSet<string> Orders = ["move", "put", "place", "bring", "take", "turn", "rotate", "translate", "say", "remove", "delete", "erase", "get", "set", "make", "raise", "lower", "save", "open", "load", "play", "stop", "hear", "show", "list", "rename", "call"];
    private void Submit()
    {
        var words = typed.Trim();
        if (words.Length == 0) return;
        typed = "";
        if (naming is { } name)                                            // the name of a sound, not a command
        {
            // AN ORDER IS NOT A NAME (2027-01-02: "move clip777 2 metres to the right" became the name of the sound): said, and the name is still asked for
            if (words.Length > 40 || words.Split(' ', StringSplitOptions.RemoveEmptyEntries) is { Length: >= 3 } said && Orders.Contains(said[0].ToLowerInvariant()))
            { typed = words; Tell("That reads as an order, not as a name. Give the sound a short name first, then tell me what to do with it."); return; }
            name.TrySetResult(words); return;
        }
        Remember(words);
        heard = words; status = ready ? "Thinking..." : "It is answered when the module has started.";
        Owe(false);
        typedIn.Give(MpaiJson.ToJson(BasicTextObject.FromText(words)));
    }

    // A COMMAND THE PAGE GIVES FOR THE PERSON (a sound placed when loaded, a sound dragged): the words a person could say; its answer is not shown or said - what the person sees is the scene.
    private void Quiet(string words) { Console.WriteLine("[asm] command of the page: " + words); Owe(true); typedIn.Give(MpaiJson.ToJson(BasicTextObject.FromText(words))); }

    // ---- loading --------------------------------------------------------------------------------------------------------------------------------
    private (string Id, string Name)? loading, loadingSpeech;
    private const long Largest = 10 * 1024 * 1024;      // on the way to the Service a sound grows about 2.7 times, and one request holds 30 MB

    // THE LIST OF TEST FILES: shown by Load a sound and Load speech, with the person's own files at the end ("Another file"). With no list, only that is offered.
    private string? picking;                            // "sounds" or "speech" while the list is shown
    private List<string> testFiles = [];
    private Dictionary<string, string> testWords = [];      // what is said in each speech file (2027-01-02: "clip777" says nothing)

    private async Task PickAsync(string kind)
    {
        profileShown = false; testFiles = []; picking = kind;
        try { testFiles = JsonSerializer.Deserialize<List<string>>(await Http.GetStringAsync("api/asm/testfiles/" + kind)) ?? []; }
        catch (Exception e) { Console.WriteLine("[asm] no list of test files: " + e.Message); }
        if (kind == "speech" && testWords.Count == 0)
            try { testWords = JsonSerializer.Deserialize<Dictionary<string, string>>(await Http.GetStringAsync("api/asm/testwords")) ?? []; }
            catch (Exception e) { Console.WriteLine("[asm] no words of the speech files: " + e.Message); }
    }

    // "corpus/piano/Some_Piece.ogg" is shown as "piano: Some Piece (OGG)".
    private static string TestName(string file)
    {
        var ext = Path.GetExtension(file).TrimStart('.').ToUpperInvariant();
        var known = ext is "WAV" or "FLAC" or "MP3" or "OGG" or "OGA" or "OPUS";
        var parts = file.Split('/');
        var name = (known ? Path.GetFileNameWithoutExtension(parts[^1]) : parts[^1]).Replace('_', ' ').Trim();
        return (parts.Length > 1 ? parts[^2] + ": " : "") + name + (known && ext != "WAV" ? $" ({ext})" : "");
    }

    private async Task TestFileChosen(string file)
    {
        var kind = picking; picking = null;
        byte[] bytes;
        try { bytes = await Http.GetByteArrayAsync($"api/asm/testfiles/{kind}/{string.Join('/', file.Split('/').Select(Uri.EscapeDataString))}"); }
        catch (Exception) { Tell($"I could not read {file}."); return; }
        if (await NamedAsync(file, bytes, kind == "speech") is not { } f) return;
        if (kind == "speech") GiveSpeech(f); else GiveSound(f, AudioSubType.Music);      // the files of the list of sounds are those of Test\Data\Music
        StateHasChanged();
    }

    // THE NAME SUGGESTED FOR A FILE: a short one that can be typed in an instruction (2026-12-05: whole file names covered the drawing and could not be typed): a composer the file
    // name holds; else the group of the list it is in (piano, guitar, choir); else its first word. A name in the scene already is given a number.
    private static readonly string[] Composers = ["bach", "beethoven", "brahms", "chopin", "debussy", "handel", "haydn", "liszt", "mozart", "schubert", "schumann", "tchaikovsky", "verdi", "vivaldi"];

    private string ShortName(string file)
    {
        var parts = file.Split('/', '\\');
        var words = System.Text.RegularExpressions.Regex.Matches(Path.GetFileNameWithoutExtension(parts[^1]).ToLowerInvariant(), @"\p{L}+").Select(m => m.Value).ToList();
        var name = words.FirstOrDefault(w => Composers.Contains(w)) ?? (parts.Length > 1 ? parts[^2].ToLowerInvariant() : words.FirstOrDefault(w => w.Length > 1)) ?? "sound";
        var free = name;
        for (var n = 2; Has(free); n++) free = $"{name} {n}";
        return free;
    }

    // False, and said, when the bytes are not a sound this page takes.
    private bool Usable(byte[] bytes, bool speech)
    {
        var format = AudioFileFormat.Of(bytes);
        if (bytes.Length >= 44 && (speech ? format == AudioFileFormat.Wav : format is not null)) return true;
        Tell(speech ? "That is not a WAV file." : "That is not a WAV, FLAC, MP3 or OGG file.");
        return false;
    }

    private async Task<(string Name, byte[] Bytes)?> NamedAsync(InputFileChangeEventArgs e, bool speech)
    {
        picking = null;
        byte[] bytes;
        try { using var stream = e.File.OpenReadStream(Largest); var all = new MemoryStream(); await stream.CopyToAsync(all); bytes = all.ToArray(); }
        catch (IOException) { Tell("That file is too large: at most 10 MB."); return null; }
        return await NamedAsync(e.File.Name, bytes, speech);
    }

    // A sound is WAV, FLAC, MP3 or OGG (its Audio Qualifier says which); a speech segment, which the recogniser and the translation read, is WAV.
    private async Task<(string Name, byte[] Bytes)?> NamedAsync(string file, byte[] bytes, bool speech)
    {
        if (!Usable(bytes, speech)) return null;
        naming?.TrySetResult(null);
        var asked = naming = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        typed = ShortName(file);
        Tell("What do I call it? Type the name and press Enter.");
        await Task.Yield();
        StateHasChanged();                                  // the box shows the suggestion, and then it is selected: what is typed replaces it
        await Task.Delay(50);
        _ = Js.InvokeVoidAsync("rca.focus", "asmtyped", true);
        var name = await asked.Task;
        // A request given up for a newer one leaves the box alone: it holds the newer file's name (2026-12-05: it was emptied).
        if (naming == asked) { naming = null; typed = ""; StateHasChanged(); }
        return string.IsNullOrWhiteSpace(name) ? null : (name, bytes);
    }

    private async Task SoundChosen(InputFileChangeEventArgs e)
    {
        if (await NamedAsync(e, false) is { } f) GiveSound(f, AudioSubType.Mixed);        // a file of the person: Audio, what kind is not said
    }

    private void GiveSound((string Name, byte[] Bytes) f, string subType)
    {
        var sound = new BasicAudioObject { BasicAudioObjectID = f.Name, DescrMetadata = f.Name, BasicAudioObjectData = [new InlineAudioData(Convert.ToBase64String(f.Bytes))],
                                           AudioQualifier = AudioFileFormat.QualifierOf(AudioFileFormat.Of(f.Bytes)!, subType) };
        var id = Guid.NewGuid().ToString("N")[..8];
        loading = (id, f.Name);
        soundIn.Give(Command(new UserCommandRQ { AcquiredObject = new ManagedObject { BasicAudioObject = sound } }, id));
        status = $"Sent: {f.Name}.";
    }

    private async Task SpeechChosen(InputFileChangeEventArgs e)
    {
        if (await NamedAsync(e, true) is { } f) GiveSpeech(f);
    }

    private void GiveSpeech((string Name, byte[] Bytes) f)
    {
        int rate = BitConverter.ToInt32(f.Bytes, 24), bits = BitConverter.ToInt16(f.Bytes, 34);
        var speech = new BasicSpeechObject
        {
            BasicSpeechObjectID = f.Name, BasicSpeechObjectTime = SimpleTime.At(DateTimeOffset.UtcNow), DescrMetadata = f.Name, Data = f.Bytes,
            SpeechQualifier = new SpeechQualifier
            {
                SpeechQualifierID = Guid.NewGuid().ToString(),
                Format = new SpeechFormat
                {
                    ContentFormats = new SpeechContentFormats { RawData = new Pcm { SamplingFrequency = rate, Precision = bits } },
                    TransportFormats = new SpeechTransportFormats { FileFormat = SpeechFileFormat.Wav }
                },
                Attributes = new SpeechAttributes { Source = SpeechSource.Real }
            }
        };
        var id = Guid.NewGuid().ToString("N")[..8];
        loadingSpeech = (id, f.Name);
        speechCommand.Give(Command(new UserCommandRQ { AcquiredObject = new ManagedObject { SpeechObject = speech } }, id));
        status = $"Sent: {f.Name}.";
    }

    private Task SpeechLoadedAsync(string json)
    {
        if (loadingSpeech is not { } l || AsmScene.LoadSaid(json, l.Id, l.Name) is not { } said) return Task.CompletedTask;
        loadingSpeech = null;
        var actual = AsmScene.StoredNameOf(json) ?? l.Name;
        if (said.StartsWith("Loaded ", StringComparison.Ordinal)) _ = PlaceAtTheCentreAsync(actual, $" To translate it, say: translate {actual} into French.");
        else Tell(said);
        return Task.CompletedTask;
    }

    // at: where to put it instead of the centre (a translation goes where its original was, facing as it did).
    private async Task PlaceAtTheCentreAsync(string name, string more, AsmScene.Sound? at = null, string? insteadOf = null)
    {
        var where = at is null ? "at the centre" : $"at x {N(at.X)}, y {N(at.Y)}, z {N(at.Z)}";
        for (var attempt = 0; attempt < 3 && !Has(name); attempt++)
        {
            await Task.Delay(attempt == 0 ? 700 : 4000);
            if (Has(name)) break;
            if (attempt == 0) { Quiet("what have i loaded"); await Task.Delay(1500); }      // the interface learns what the Module keeps, then the sound is put
            Quiet($"put {name} {where}");
        }
        if (at is not null && Has(name) && Math.Abs(at.Yaw - 180) > 0.5) { await Task.Delay(1500); Quiet($"turn {name} to {N(at.Yaw)} degrees"); }
        for (var wait = 0; wait < 8 && !Has(name); wait++) await Task.Delay(500);
        var placed = at is null ? $"I put {name} at the centre. Drag it, or tell me where." : $"I put {name} where {insteadOf ?? "the original"} was, {where}.";
        Tell(Has(name) ? placed + more : $"I loaded {name} but could not put it in the scene: tell me where to put it.{more}");
    }

    // ---- hearing --------------------------------------------------------------------------------------------------------------------------------
    private CancellationTokenSource? hearing;

    private async Task HearAsync(string? only)
    {
        hearing?.Cancel();
        var mine = hearing = new CancellationTokenSource();
        var speeches = only is null ? speechSounds.Where(x => speechHeard.ContainsKey(x.Name)).Select(x => x.Name).ToList()
                     : speechHeard.ContainsKey(only) ? [only] : [];
        var scene = only is not null && speeches.Count > 0 ? null : lastScene;
        if (scene is not null && only is null && audioSounds.Count == 0) scene = null;          // nothing of the Audio Scene to render
        if (scene is null && speeches.Count == 0) { Tell("There is nothing in the room to hear yet."); return; }
        playing = true;
        try
        {
            await Js.InvokeVoidAsync("rca.stopScene");
            if (scene is not null)
            {
                if (only is not null) scene = AsmScene.OnlyMember(scene, only);
                scene = AsmScene.WithSpeech(scene, speechHeard);
                status = only is null ? "Rendering the scene..." : $"Rendering {only}..."; StateHasChanged();
                var refused = await Js.InvokeAsync<string>("rca.renderScene", "api/asm/render", scene);
                if (mine.IsCancellationRequested) return;
                if (refused.Length > 0) { status = "The scene could not be heard."; Tell("The scene could not be heard: " + refused); return; }
                status = only is null ? "Playing the scene." : $"Playing {only}."; StateHasChanged();
                await Js.InvokeVoidAsync("rca.playScene");
            }
            foreach (var name in speeches)
            {
                if (mine.IsCancellationRequested) break;
                status = $"Playing the speech {name}."; StateHasChanged();
                await Js.InvokeVoidAsync("rca.playWav", Convert.ToBase64String(speechHeard[name]));
            }
            status = "Ready.";
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Console.Error.WriteLine(e); status = "The scene could not be heard: " + Trouble.Of(e); }
        finally { if (hearing == mine) playing = false; StateHasChanged(); }
    }

    private async Task StopSounds()
    {
        hearing?.Cancel(); speakingStop?.Cancel(); playing = false;
        await Js.InvokeVoidAsync("rca.silence");
        await Js.InvokeVoidAsync("rca.stopScene");
        status = "Ready.";
    }

    private async Task SetVoice(bool on)
    {
        voice = on; status = on ? "Speak when you are ready." : "Type what you want and press Enter.";
        if (on)
        {
            try { await Js.InvokeVoidAsync("rca.unlock"); }
            catch (Exception e) { status = "microphone: " + Trouble.Of(e); }          // typing works without a microphone
            return;
        }
        await Js.InvokeVoidAsync("rca.abandonCapture");
        await Js.InvokeVoidAsync("rca.silence");
        speakingStop?.Cancel();
    }

    // ---- dragging, with the mouse or a finger -----------------------------------------------------------------------------------------------------
    // Kind: 's' a sound, 'l' the listener, 't' the listener's arrow (turning).
    private (char Kind, string Name, double X, double Y, double Z, double Yaw)? drag;

    private List<AsmScene.Sound> Dragged((char Kind, string Name, double X, double Y, double Z, double Yaw) d) =>
        d.Kind != 's' ? All : [.. All.Select(s => s.Name == d.Name ? s with { X = d.X, Y = d.Y } : s)];

    private double[]? PointOf(PointerEventArgs e) => ((IJSInProcessRuntime)Js).Invoke<double[]?>("rca.svgPoint", "asmscene", e.ClientX, e.ClientY, e.PointerId, e.Type);

    private void PointerDown(PointerEventArgs e)
    {
        if (!ready || PointOf(e) is not { Length: 2 } p) return;
        var (scale, _) = AsmScene.Fit(All, room, listener);
        double X(double x) => AsmScene.Size / 2 + x * scale; double Y(double y) => AsmScene.Size / 2 - y * scale;
        bool Near(double x, double y, double within) => Math.Sqrt((p[0] - x) * (p[0] - x) + (p[1] - y) * (p[1] - y)) <= within;
        foreach (var s in All.AsEnumerable().Reverse())
            if (Near(X(s.X), Y(s.Y), 20)) { drag = ('s', s.Name, s.X, s.Y, s.Z, s.Yaw); return; }
        var a = listener.Yaw * Math.PI / 180;
        if (Near(X(listener.X) - Math.Sin(a) * AsmScene.Arrow, Y(listener.Y) - Math.Cos(a) * AsmScene.Arrow, 16)) drag = ('t', "", listener.X, listener.Y, 0, listener.Yaw);
        else if (Near(X(listener.X), Y(listener.Y), 20)) drag = ('l', "", listener.X, listener.Y, 0, listener.Yaw);
    }

    private void PointerMove(PointerEventArgs e)
    {
        if (drag is not { } d || PointOf(e) is not { Length: 2 } p) return;
        var (scale, _) = AsmScene.Fit(All, room, listener);
        double x = (p[0] - AsmScene.Size / 2) / scale, y = (AsmScene.Size / 2 - p[1]) / scale;
        drag = d.Kind == 't' ? d with { Yaw = Math.Atan2(-(x - d.X), y - d.Y) * 180 / Math.PI } : d with { X = Math.Round(x, 1), Y = Math.Round(y, 1) };
        Redraw();
    }

    private void PointerUp(PointerEventArgs e)
    {
        if (drag is not { } d) return;
        drag = null;
        if (d.Kind == 's')
        {
            var before = All.First(s => s.Name == d.Name);
            if (Math.Abs(before.X - d.X) > 0.05 || Math.Abs(before.Y - d.Y) > 0.05) Quiet($"move {d.Name} to x {N(d.X)}, y {N(d.Y)}, z {N(d.Z)}");
        }
        else if (Math.Abs(listener.X - d.X) > 0.05 || Math.Abs(listener.Y - d.Y) > 0.05 || Math.Abs(listener.Yaw - d.Yaw) > 2)
        {
            listener = (d.X, d.Y, d.Yaw);
            Quiet($"move me to x {N(d.X)}, y {N(d.Y)}, facing {Math.Round(d.Yaw).ToString(CultureInfo.InvariantCulture)} degrees");
        }
        Redraw();
    }

    // ---- the devices ----------------------------------------------------------------------------------------------------------------------------
    // A device that gives what the person gave, as they give it, for the life of the workflow.
    private sealed class Giving(string dataType) : IDevice
    {
        private readonly Channel<string> queue = Channel.CreateUnbounded<string>();
        public void Give(string json) => queue.Writer.TryWrite(json);
        public Task DeliverAsync(string type, string json, CancellationToken cancel) => Task.CompletedTask;
        public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken cancel)
        {
            await foreach (var json in queue.Reader.ReadAllAsync(cancel)) yield return (dataType, json);
        }
        public Task SafeStopAsync() => Task.CompletedTask;
    }

    // A device that acts on what the Module gives.
    private sealed class Acting(Func<string, Task> act) : IDevice
    {
        public async Task DeliverAsync(string type, string json, CancellationToken cancel)
        {
            try { await act(json); }
            catch (Exception e) { Console.Error.WriteLine(e); }
        }
        public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken cancel) { await Task.Delay(Timeout.Infinite, cancel); yield break; }
        public Task SafeStopAsync() => Task.CompletedTask;
    }

    // WHAT THE PERSON SAYS, when Voice is on: one utterance at a time, given as a Speech Object; nothing is captured while she speaks or the scene is played.
    private sealed class Microphone(AsmShell page) : IDevice
    {
        public Task DeliverAsync(string type, string json, CancellationToken cancel) => Task.CompletedTask;
        public Task SafeStopAsync() => Task.CompletedTask;
        public async IAsyncEnumerable<(string DataType, string Json)> ReadAsync([EnumeratorCancellation] CancellationToken cancel)
        {
            while (!cancel.IsCancellationRequested)
            {
                var busy = page.sentSpeech is { } at && DateTime.UtcNow - at < TimeSpan.FromSeconds(25);
                if (!page.voice || busy || page.speaking || page.playing || page.naming is not null) { await Task.Delay(300, cancel); continue; }
                var b64 = await page.Js.InvokeAsync<string?>("rca.captureSpeech");
                if (b64 == "!blocked")
                {
                    page.Tell("Your browser has blocked the microphone. Allow it beside the web address, or press Text and type.");
                    await Task.Delay(5000, cancel); continue;
                }
                if (string.IsNullOrEmpty(b64) || !page.voice || page.speaking || page.playing) { await Task.Delay(100, cancel); continue; }
                var pcm = Convert.FromBase64String(b64);
                if (pcm.Length < 0.4 * 16000 * 2) continue;
                page.sentSpeech = DateTime.UtcNow;
                yield return ("OSD-BSO-V1.5", MpaiJson.ToJson(SpeechPackaging.FromPcm16k(pcm, null)));
            }
        }
    }
}
