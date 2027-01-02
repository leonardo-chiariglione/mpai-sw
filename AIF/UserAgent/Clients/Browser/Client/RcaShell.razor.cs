using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

using Mpai.Core;
using Mpai.Core.OSD;
using Mpai.Rca;
using Mpai.Ua;
using Mpai.RcaWeb.Mas;
using Mpai.RcaWeb.Media;
using AIF.Controller;
using Mpai.Aif.Api;
using Mpai.Mas.Client;
using Mpai.Wdl;

namespace Mpai.RcaWeb;

// THE REMOTE CLIENT APPLICATION, IN A BROWSER. It holds no App: it runs
// MPAI-MAS, the client's own workflow, and MPAI-MAS runs the App the person
// chooses. Its sources and presenters are the desktop RCA's, with the browser
// doing the capturing and the rendering.
public partial class RcaShell : ComponentBase, IAsyncDisposable
{
    // The Controller Instances kept for the Apps are released when the page goes (MPAI-MAS V1.1, API 4.2).
    public async ValueTask DisposeAsync()
    {
        foreach (var north in _controllers.Values) if (north is IAsyncDisposable release) await release.DisposeAsync();
        _controllers.Clear();
    }

    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime Js   { get; set; } = default!;
    [Inject] private NavigationManager Nav { get; set; } = default!;

    // WHICH COLLECTION, AND WHICH APP, THE ADDRESS NAMES: .../c/Language uses the
    // Language collection; .../app/AMQ opens AMQ directly, without MPAI-MAS.
    private string? collection, directApp;
    private WebAppDirectory Directory() => new(Http, collection);

    protected override void OnInitialized()
    {
        var parts = new Uri(Nav.Uri).AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i + 1 < parts.Length; i++)
        {
            if (parts[i] == "c")   collection = Uri.UnescapeDataString(parts[i + 1]);
            if (parts[i] == "app") directApp  = Uri.UnescapeDataString(parts[i + 1]);
        }
    }

    // WHAT THE PAGE SAYS AT ITS TOP is what the App says of itself (app.json: Name, Demo, Interaction; Start is the first line in the pane).
    private WebAppDirectory.Descriptor? intro;
    private List<string> accessManual = [];

    // MY DESCRIPTORS (2027-01-02): Register for access and Qualify for access say that they can be deleted now; here they are
    private int? myDescriptors; private string descriptorsSaid = "";
    private async Task LookAtDescriptors()
    {
        try { myDescriptors = (int?)System.Text.Json.Nodes.JsonNode.Parse(await Http.GetStringAsync("api/descriptors"))?["count"]; } catch (Exception e) { Console.Error.WriteLine(e); myDescriptors = null; }
        Refresh();
    }
    private async Task DeleteDescriptors()
    {
        try
        {
            using var answer = await Http.DeleteAsync("api/descriptors");
            answer.EnsureSuccessStatusCode();
            myDescriptors = 0;
            descriptorsSaid = "Your descriptors have been deleted. To be recognised again, use Register for access.";
        }
        catch (Exception e) { descriptorsSaid = "Your descriptors were not deleted: " + Trouble.Of(e); }
        Refresh();
    }
    private static Microsoft.AspNetCore.Components.RenderFragment Bold(string text) => BoldText.Of(text);
    protected override async Task OnInitializedAsync()
    {
        if (directApp is { Length: > 0 } && directApp is not ("ASM" or "AES" or "SME" or "ARP" or "EAE" or "NPR" or "HBE" or "HFE" or "TMA" or "NNT" or "LIFE" or "MEET" or "SHOW" or "SDR" or "MALL"))
            try { intro = await Directory().DescriptorAsync(directApp); } catch { }
        if (intro is { Start.Length: > 0 }) Instruction = intro.Start;      // what the App says before Start (app.json: Start)
        // HOW TO USE IT beside the steps of Register for access and Qualify for access (2026-12-19): the lines of the App's own descriptor, as the picker shows them
        if (directApp == "SRS") await LoadDamagedAsync();
        if (directApp is "HCI" or "ACR" or "MAC" or "MTS" or "MCA" or "CPS" or "CPP" or "AMQ" or "MQA" or "SRS")
            if (directApp is "ACR" or "MAC") _ = LookAtDescriptors();
            try { accessManual = [.. System.Text.Json.Nodes.JsonNode.Parse(await Http.GetStringAsync("api/appinfo/" + directApp))!["manual"]!.AsArray().Select(x => (string)x!)]; } catch { }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            try { self ??= DotNetObjectReference.Create(this); await Js.InvokeVoidAsync("rca.paneListen", self); } catch { }
        }
        try { await Js.InvokeVoidAsync("rca.paneWords", paneHeard, PaneResponse(), voiceOn, true, modeChosen, needsVoice); } catch { }
    }

    // FINDING AN APP, and its page before it starts.
    private string searchWords = "", searchCategory = "";
    private IReadOnlyList<string> categories = Array.Empty<string>();
    private WebAppDirectory.Descriptor? appPage;

    private string AppTitle    = "";
    private string Instruction = "Choose Voice or Text, then press Start.";
    private string StatusLine  = "";

    private bool started, stopEnabled;
    private CancellationTokenSource? _stopping, _appStopping;
    private bool _cameraAsked, _cameraBlockedSaid;

    // WHAT TO DO WHEN THE BROWSER REFUSES A DEVICE, in words anyone can follow.
    private const string MicrophoneBlocked = Trouble.MicrophoneBlocked;
    private string? endedBecause;
    private const string CameraBlocked =
        "The avatar cannot see your face: your browser has blocked the camera. To allow it, click the padlock to the left " +
        "of the web address and switch Camera to Allow. The conversation goes on without it.";

    // TYPING CLAIMS THE TURN. While the person may speak or type, the microphone
    // listens - and hears the keys. The first character typed ends the listening,
    // so the turn is the typed one.
    private CancellationTokenSource? _typingClaims;

    // VOICE OR TEXT: the person talks to the App by voice only after pressing Voice (here, or in Thalia's pane, which sends the same); until then nothing listens and the microphone is not open.
    // AN `await` STEP: a button with the word the workflow gives; the App goes on when the person presses it (2026-12-06: the first client to implement it).
    private string? awaitWord;
    private bool startPressed;
    private TaskCompletionSource? awaiting;
    private void Awaited() => awaiting?.TrySetResult();

    private bool voiceOn, modeChosen, needsVoice;      // needsVoice: the App waits for the person's voice and the microphone is closed: the Voice button asks to be pressed
        // modeChosen: the person pressed Voice or Text (Start with none chosen is Text)
    private TaskCompletionSource? voiceChanged;

    [JSInvokable] public Task PaneVoice(bool on) => SetVoiceAsync(on);
    // MY COMMAND, in Thalia's pane: given to the step that waits for words; said so when none waits
    private string paneHeard = "";
    [JSInvokable] public void PaneCommand(string words)
    {
        if (typed is not null) { paneHeard = words; typedText = words; SendTyped(); }
        else if (KeepForLater(words)) paneHeard = words;
        else _ = Js.InvokeVoidAsync("rca.paneWords", "", "I am not waiting for a command now.", voiceOn, true, modeChosen, needsVoice);
        Refresh();
    }

    // THE PERSON TALKS TO THE APP UNDER THE LADY ONLY (2027-01-01, the user: "the boxes under the lady are the place to interact, not in the left pane"): in Thalia's pane, My Command takes what is typed,
    // and The Response has what the App answers, what it tells the person to do, and last what it waits for - so that a closed microphone is never spoken to in vain. The boxes of this page that do
    // the same are shown only where the page is not in Thalia (typedhere, in hfe.css).
    private bool instructedLast, thinking;
    // A QUESTION ASKED WHILE THE LAST ONE IS BEING ANSWERED (2027-01-02: it was lost) is kept, and is the next one answered. Only in a conversation or a translation, where the App asks for one sentence
    // after another: elsewhere the words could answer a question of the App that the person has not read yet.
    private readonly Queue<string> later = new();
    private bool KeepForLater(string words)
    {
        if (!started || !thinking || runningApp is not ("MCA" or "CPS" or "MTS") || string.IsNullOrWhiteSpace(words) || later.Count >= 5) return false;
        later.Enqueue(words.Trim());
        return true;
    }
    private int listening;
    private string PaneResponse()
    {
        var waits = !started ? "" : (typed is not null, needsVoice, listening > 0) switch
        {
            (true, true, _) => "Type in My Command and press Enter, or press Voice to speak.",
            (true, _, true) => $"I am listening{With}: speak, or type in My Command and press Enter.",
            (true, _, _)    => "Type in My Command and press Enter.",
            (_, true, _)    => "Press Voice to speak.",
            (_, _, true)    => $"I am listening{With}: speak.",
            _               => thinking ? later.Count == 0 ? "One moment: I am thinking." : $"One moment: I am thinking. Then I answer \"{later.Peek()}\"{(later.Count > 1 ? $" and {later.Count - 1} more" : "")}." : ""
        };
        var said = Shown.Length == 0 ? Instruction : instructedLast && Instruction != Shown ? Shown + "\n\n" + Instruction : Shown;
        var all = waits.Length == 0 ? said : said.Length == 0 ? waits : said + "\n\n" + waits;
        return started && listening > 0 && Silent.Length > 0 ? Silent + "\n\n" + all : all;      // first: the box is small, and what is below is not seen
    }

    // WHICH MICROPHONE, AND WHETHER IT HEARS (2027-01-01, the user: "it responds to text, not to voice"): "I am listening" was said also with a microphone that gave no sound, and the person spoke to nobody.
    private sealed record MicrophoneState(string Label, bool Muted, double Peak, double Needed);
    private string microphone = ""; private int silentFor; private double loudest;
    private string With => microphone.Length > 0 ? $" with the microphone \"{microphone}\"" : "";
    private string Silent => silentFor < 6 ? "" : loudest < 0.002
        ? "NO SOUND comes from this microphone: it may be muted, or not the one you speak into. Choose another under Devices, then start the App again."
        : "I hear only a faint sound, too low to be speech. If you are speaking, come closer, or choose another microphone under Devices, then start the App again.";
    private async Task WatchMicrophone(CancellationToken stop)
    {
        silentFor = 0; loudest = 0;
        try
        {
            await Js.InvokeAsync<MicrophoneState>("rca.microphoneState");
            while (!stop.IsCancellationRequested)
            {
                await Task.Delay(1000, stop);
                var now = await Js.InvokeAsync<MicrophoneState>("rca.microphoneState");
                var (label, was) = (microphone, silentFor);
                microphone = now.Label;
                if (now.Peak >= now.Needed) { silentFor = 0; loudest = 0; } else { silentFor++; loudest = Math.Max(loudest, now.Peak); }
                if (microphone != label || (was < 6) != (silentFor < 6)) Refresh();
            }
        }
        catch (OperationCanceledException) { }
        catch (JSException) { }
    }

    private async Task SetVoiceAsync(bool on)
    {
        if (on)
        {
            Instruct("Voice: your browser may ask to use the microphone - allow it.");
            try { await Js.InvokeVoidAsync("rca.unlock"); }
            catch (Exception ex)
            {
                Status("microphone: " + ex.Message);
                Instruct(Trouble.Microphone(ex));
                voiceOn = false; Refresh(); return;       // the button stays as it was: Voice was not chosen
            }
            voiceOn = true; modeChosen = true;
            Instruct("Voice: she speaks, and listens to you.");
        }
        else
        {
            voiceOn = false; modeChosen = true; _ = Js.InvokeVoidAsync("rca.abandonCapture");
            Instruct("Text: you type, and she writes.");
        }
        voiceChanged?.TrySetResult(); Refresh();
    }

    // One spoken turn, once the person has pressed Voice; null if Text is pressed, or the turn is stopped or abandoned first.
    private async Task<string?> ListenAsync(CancellationToken stop)
    {
        while (!voiceOn)
        {
            needsVoice = true; Refresh();
            voiceChanged = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            try { await Task.WhenAny(voiceChanged.Task, Task.Delay(Timeout.Infinite, stop)); } catch (OperationCanceledException) { }
            needsVoice = false; Refresh();
            if (stop.IsCancellationRequested) return null;
        }
        thinking = false; listening++; Refresh();
        using var watch = CancellationTokenSource.CreateLinkedTokenSource(stop);
        _ = WatchMicrophone(watch.Token);
        try
        {
            var heard = await Js.InvokeAsync<string?>("rca.captureSpeech");
            thinking = !stop.IsCancellationRequested && heard is { Length: > 0 } && heard[0] != '!';
            return heard;
        }
        finally { watch.Cancel(); silentFor = 0; listening--; Refresh(); }
    }
    private readonly Dictionary<string, IAsyncControllerApi> _controllers = new();

    private IReadOnlyList<WebAppDirectory.App> apps = Array.Empty<WebAppDirectory.App>();
    private bool showApps;
    // THE DESKTOP IS WHERE APPS ARE CHOSEN; the plain list of them is still there for an address ending in ?classic.
    private bool classicList => Nav.Uri.Contains("classic", StringComparison.OrdinalIgnoreCase);
    private TaskCompletionSource<string?>? choosing;

    private bool   typing;
    private string typedText = "";
    private TaskCompletionSource<string>? typed;

    private bool   choosingLanguages;
    private string langFrom = "en", langTo = "it";
    private TaskCompletionSource<(string, string)?>? languages;
    private string? _sourceLanguage;

    private bool choosingPicture;
    private TaskCompletionSource<(double X, double Y)?>? pointing;
    private TaskCompletionSource<(string Name, byte[] Data)?>? picture;
    private string? stageImage, stageTitle;

    // A WAV FILE OF SPEECH the person chooses, instead of speaking (an App that asks for speech "via VAD or" a WAV file).
    private bool choosingSpeechFile;
    private TaskCompletionSource<(string Name, byte[] Data)?>? speechFile;

    // READY-MADE SPEECH an App offers by its address (a Speech Object whose data is a DataURI): one button each, while the workflow waits; the one pressed is fetched.
    private readonly List<(string Label, TaskCompletionSource<bool> Pick)> speechExamples = new();

    // AN EMOTION AND ITS DEGREE (MMC-EEM-V2.5): the categories of MPAI-MMC, a list and a slider.
    private static readonly (string Category, string Name)[] Emotions =
    [
        ("ANGER", "Anger"), ("CALMNESS", "Calmness"), ("DISGUST", "Disgust"), ("FEAR", "Fear"), ("HAPPINESS", "Happiness"),
        ("HURT", "Hurt"), ("PRIDE/SHAME", "Pride or shame"), ("RETROSPECTION", "Retrospection"), ("SADNESS", "Sadness")
    ];
    private bool choosingEmotion;
    private (string Category, string Name)[] emotionsOffered = Emotions;
    private bool emotionPicked;            // after a first choice, that choice is offered again
    private string emotionPick = "SADNESS";
    private int emotionDegree = 50;
    private TaskCompletionSource<(string Category, double Degree)?>? emotion;

    // THE EMOTIONS A WORKFLOW OFFERS: an acquire may state an Emotion whose categories are those to choose from and whose Degree is the one to start at; none stated, all of them.
    private static ((string Category, string Name)[] Offered, double? Degree) EmotionsOf(string? wanted)
    {
        try
        {
            if (wanted is not null && System.Text.Json.Nodes.JsonNode.Parse(wanted) is System.Text.Json.Nodes.JsonObject o)
            {
                var offered = o["EmotionCategory"] is System.Text.Json.Nodes.JsonObject c ? Emotions.Where(e => c.ContainsKey(e.Category)).ToArray() : [];
                return (offered.Length > 0 ? offered : Emotions, (double?)o["Degree"]);
            }
        }
        catch (System.Text.Json.JsonException) { }
        return (Emotions, null);
    }

    // SPEECH GIVEN BACK TO HEAR (a Speech Object an App presents): the last one, to play again.
    private string? lastSpeechWav;

    // THE VIDEO ON THE STAGE: the frame's address while a video plays, and what ends it (ended, closed, stopped, error).
    private string? stageVideo;
    private TaskCompletionSource<string>? videoDone;
    private DotNetObjectReference<RcaShell>? self;

    [JSInvokable] public void VideoMessage(string state) => videoDone?.TrySetResult(state);
    private void CloseVideo() => videoDone?.TrySetResult("closed");
    private async Task FullScreenVideo() => await Js.InvokeVoidAsync("rca.fullScreen", "stagevideo");

    // Plays what the URI of a Basic AudioVisual Object designates, and returns when it has played to its end, the person has closed it,
    // it could not be played, or Stop was pressed.
    private async Task PlayVideoAsync(string uri)
    {
        self ??= DotNetObjectReference.Create(this);
        await Js.InvokeVoidAsync("rca.watchVideo", self);
        var id = AudioVisualLink.YouTubeId(uri);
        videoDone = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        stageVideo = id is not null ? $"avatar/stage-video.html?yt={id}" : $"avatar/stage-video.html?src={Uri.EscapeDataString(uri)}";
        stageTitle = "About MPAI";
        Refresh();
        var stop = (_appStopping ?? _stopping)?.Token ?? CancellationToken.None;
        using var reg = stop.Register(() => videoDone.TrySetResult("stopped"));
        var how = await videoDone.Task;
        stageVideo = null; videoDone = null;
        Refresh();
        Status($"video: {how}");
        if (how.StartsWith("error", StringComparison.Ordinal)) await SpeakAsync("I could not play the video.");
    }

    private static readonly (string Code, string Name)[] Languages =
    {
        ("en", "English"),  ("it", "Italiano"), ("es", "Espa\u00f1ol"), ("pt", "Portugu\u00eas"),
        ("fr", "Fran\u00e7ais"), ("de", "Deutsch"),  ("el", "\u0395\u03bb\u03bb\u03b7\u03bd\u03b9\u03ba\u03ac"), ("ja", "\u65e5\u672c\u8a9e"), ("zh", "\u4e2d\u6587")
    };

    // ---- running ------------------------------------------------------------

    // THE CLICK THAT OPENS THE WAY. A browser plays sound and opens the
    // microphone only after the person has done something; Start is that.
    private async Task StartAsync()
    {
        started = true;
        // HUMAN-CAV INTERACTION IS SPOKEN (2026-12-10: its welcome was not said): with no medium chosen in it, it starts in Voice, on this press, so that what the CAV says is heard from the first sentence
        // So are the two access Apps (2026-12-10: in Text their welcome was not said, and Start had to be pressed again)
        if (!modeChosen && directApp is "HCI" or "ACR" or "MAC")
            try { await Js.InvokeVoidAsync("rca.unlock"); voiceOn = true; modeChosen = true; }
            catch (Exception ex) { Instruct(Trouble.Microphone(ex)); }
        if (!modeChosen) { modeChosen = true; voiceOn = false; }        // none chosen: Text
        startPressed = true;                                            // an App whose workflow waits for "Start" has it: one press, not two
        // THE MICROPHONE IS NEVER OPENED BY STARTING AN APP (2026-12-06): the person opens it by pressing Voice, and closes the way to it by pressing Text

        // PRESENT WHILE OPEN, GONE WHEN CLOSED: see rca.presence.
        if (Http.DefaultRequestHeaders.TryGetValues("MPAI-Client", out var ids))
            try { await Js.InvokeVoidAsync("rca.presence", ids.First()); } catch { }
        _stopping = new CancellationTokenSource();
        await RunAppAsync(directApp ?? "MAS");
        started = false;
        Refresh();
    }

    private async Task RunAppAsync(string appId)
    {
        try
        {
            Status($"obtaining {appId}...");
            var directory = Directory();
            var offered   = await directory.ListAsync();
            var app       = offered.FirstOrDefault(a => a.Id == appId);

            // MPAI-MAS is the client's own; every other App comes from the Service.
            var text = appId == "MAS"
                ? await WebAppDirectory.FreshAsync(Http, "mas/MPAI-MAS.orch")
                : await directory.WorkflowAsync(appId);
            var workflow = new WorkflowReader().Read(text);
            if (appId != "MAS") _sourceLanguage = null;

            // AN APP RUNS UNDER A CONTROLLER OF ITS OWN, until it ends.
            if (!_controllers.TryGetValue(appId, out var north))
                _controllers[appId] = north = new RemoteControllerApiAsync(Http) { NewKey = () => Mas.WebCryptoKey.CreateAsync(Js), KeyFromSpki = spki => Mas.WebCryptoKey.FromSpkiAsync(Js, spki) };

            AppTitle = app?.Name ?? (appId == "MAS" ? "" : appId);
            if (appId != "MAS") runningApp = appId;
            stopEnabled = true;
            Status("");      // obtained: the line at the foot of the page no longer says that it is being obtained

            // THE INTERPRETER'S TRACE ("acquire ...", "[C] give ...") IS FOR THE BROWSER CONSOLE: the person is told by the workflow's prompts, not by its steps.
            var interpreter = new WorkflowInterpreter(north, Devices(), t => Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff}  {t}"));

            // STOP ENDS THE APP THAT IS RUNNING, NOT MPAI-MAS.
            using var appStop = appId == "MAS" ? null : new CancellationTokenSource();
            _appStopping = appStop;
            try     { await interpreter.RunAsync(workflow, appStop?.Token ?? _stopping?.Token ?? default); }
            finally
            {
                _appStopping = null;
                // THE APP HAS ENDED: its Controller Instance is deleted (MPAI-MAS V1.1, API 4.2); the next run makes a new one. MPAI-MAS itself stays.
                if (appId != "MAS" && _controllers.Remove(appId, out var ended) && ended is IAsyncDisposable release) await release.DisposeAsync();
                // THE LANGUAGE AN APP WAS GIVEN IS THAT APP'S: what the person says to
                // MPAI-MAS after it is in no language chosen for it.
                if (appId != "MAS") _sourceLanguage = null;
            }

            Status($"{app?.Name ?? appId} finished");
            if (appId is "ACR" or "MAC") { descriptorsSaid = ""; await LookAtDescriptors(); }
        }
        catch (Exception ex)
        {
            Status($"{appId}: {ex.Message}");
            Console.Error.WriteLine(ex);
            endedBecause = "The App stopped: " + Trouble.Of(ex);       // said where the person reads, not only on the status line (2026-12-06: the app seemed to restart, with no word)
        }
        finally
        {
            AppTitle = "";
            // a blocked microphone or camera, or what stopped the App, is still said when the App has ended (2027-01-02: "finished" was all that could be read)
            if (endedBecause is null && Instruction is MicrophoneBlocked or CameraBlocked) endedBecause = Instruction;
            Instruction = endedBecause ?? "";
            endedBecause = null;
            Shown = "";
            later.Clear(); thinking = false;
            lastSpeechWav = null;      // Play again belongs to the run that gave the speech (N-81: it stayed for the next run and after the end, and played the old result)
            // the company panel and its reports belong to the run of Company Performance Prediction (N-81: they stayed on screen into the next App)
            choosingCompany = false; report = previousReport = null; reportName = previousName = null; whatIfRun = false; runAgainWord = RunAgain; companyProblem = null;
            typing = false;
            stageImage = null;
            stageVideo = null;
            Refresh();
        }
    }

    // STOP STOPS HER: the token ends what waits for her to finish, and the sound itself is silenced.
    private void Stop()
    {
        (_appStopping ?? _stopping)?.Cancel();
        _ = Js.InvokeVoidAsync("rca.silence");
        _ = Js.InvokeVoidAsync("rca.stopWav");   // the speech an App gave back, playing (N-81: Stop silenced only the avatar; the ASM page does both)
    }

    // How long she takes to say what she says, ended early by Stop.
    private async Task SpeakingTimeAsync(TimeSpan time)
    {
        var stop = (_appStopping ?? _stopping)?.Token ?? CancellationToken.None;
        try { await Task.Delay(time, stop); }
        catch (OperationCanceledException) { await Js.InvokeVoidAsync("rca.silence"); }
    }

    // STOP, AND HOW IT WAS PRESSED: a click has a click count, a key (Enter or
    // Space on the focused button) has none. Said on the status line and the console.
    private void StopClicked(MouseEventArgs e)
    {
        Status($"Stop pressed {(e.Detail == 0 ? "from the keyboard" : "by a click")}, stopping {(_appStopping is not null ? "the App" : "MPAI as a Service")}");
        Stop();
    }

    // ---- sources and presenters --------------------------------------------

    // ---- she speaks: what a workflow prompts, and the words of a Portable Avatar that carries no speech -----------------------

    private const string MasModule = "1MAS-APP-V1.1-I01";

    // The voices that speak: English, French, German, Spanish, Portuguese, Italian, Greek. The Japanese and Chinese voices do not speak yet.
    private static readonly HashSet<string> SpokenLanguages = new(StringComparer.OrdinalIgnoreCase) { "en", "fr", "de", "es", "pt", "it", "el" };

    private static BasicTextObject WordsIn(string words, string? language) =>
        BasicTextObject.FromText(words, language is null || !SpokenLanguages.Contains(language) ? null : new TextQualifier
        {
            TextQualifierID = Guid.NewGuid().ToString(),
            Attributes = new TextAttributes { Language = new Language { LanguageCode = language.ToLowerInvariant(), LanguageFormat = LanguageFormat.Iso639_1 } }
        });

    // The words, said by the launcher's Module (which gives this client its voice), in the language of the text when it has one.
    private async Task SpeakAsync(string words, string? language = null)
    {
        if (!voiceOn) return;           // in Text the avatar writes and does not speak (2026-12-06): what she says is on the page
        try
        {
            await using var north = new RemoteControllerApiAsync(Http) { NewKey = () => Mas.WebCryptoKey.CreateAsync(Js), KeyFromSpki = spki => Mas.WebCryptoKey.FromSpkiAsync(Js, spki) };
            var (started, moduleId) = await north.StartFlowAsync(MasModule);
            if (started != AifError.OK) return;
            var said = await north.AdvanceAsync(moduleId, new List<ControllerApi.Datum>
            {
                new ControllerApi.Datum("OSD-BTO-V1.5", 1, MpaiJson.ToJson(WordsIn(words, language))),
                new ControllerApi.Datum("OSD-B3O-V1.5", 1, AvatarUtterance.AvatarDatum("cav-avatar.glb"))
            });
            await north.StopFlowAsync(moduleId);
            if (!said.Ok || AvatarUtterance.FromPortableAvatar(said.ByType("PAF-PAV-V1.6")) is not { } utterance) return;
            var wav = utterance.MachineSpeechWav;
            await Js.InvokeVoidAsync("rca.present",
                utterance.FaceDescriptors is null ? null : MpaiJson.ToJson(utterance.FaceDescriptors),
                Convert.ToBase64String(wav),
                utterance.BodyDescriptors is null ? null : MpaiJson.ToJson(utterance.BodyDescriptors));
            await SpeakingTimeAsync(TimeSpan.FromSeconds(SpeechPackaging.WavSeconds(wav) + 0.8));
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); }
    }

    // What was said, in words: the speech goes to the launcher's Module, whose recogniser gives the text.
    // What was said, in words, for My Command: recognised beside the App's own use of the speech, which does not wait for it.
    private async Task ShowHeardAsync(byte[] pcm)
    {
        if (await WordsOfAsync(SpeechPackaging.FromPcm16k(pcm, _sourceLanguage)) is { } words && !string.IsNullOrWhiteSpace(words)) { paneHeard = words.Trim(); Refresh(); }
    }
    private async Task<string?> WordsOfAsync(BasicSpeechObject speech)
    {
        try
        {
            await using var north = new RemoteControllerApiAsync(Http) { NewKey = () => Mas.WebCryptoKey.CreateAsync(Js), KeyFromSpki = spki => Mas.WebCryptoKey.FromSpkiAsync(Js, spki) };
            var (started, moduleId) = await north.StartFlowAsync(MasModule);
            if (started != AifError.OK) return null;
            var said = await north.AdvanceAsync(moduleId, new List<ControllerApi.Datum> { new ControllerApi.Datum("OSD-BSO-V1.5", 1, MpaiJson.ToJson(speech)) });
            await north.StopFlowAsync(moduleId);
            if (!said.Ok || said.ByType("OSD-BTO-V1.5") is not { } json) return null;
            return MpaiJson.FromJson<BasicTextObject>(json)?.GetText();
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return null; }
    }
    // A CLICK ON THE PICTURE ON THE STAGE, when a workflow waits for a Point: the pixel of the picture under it.
    private async Task StageClicked(MouseEventArgs e)
    {
        var waiting = pointing;
        if (waiting is null) return;
        var at = await Js.InvokeAsync<double[]?>("rca.imagePoint", "stageimg", e.ClientX, e.ClientY);
        if (at is { Length: 2 }) waiting.TrySetResult((at[0], at[1]));
    }
    // WHAT THE PERSON SAID IN THIS TURN, and in which languages (CEC): the medium, the typed words or the speech, kept for the turn's Selector and the person's Portable Avatar.
    private string turnMedia = "Text";
    private string? turnWords;
    private byte[]? turnSpeech;
    private (string From, string To)? turnLanguages;

    private DeviceRegistry Devices()
    {
        var devices = new DeviceRegistry();
        turnLanguages = null; turnWords = null; turnSpeech = null; turnMedia = "Text";

        // AUDIO, from the microphone (CEC): what the person says, as a Basic Audio Object. Typed words first end the capture.
        devices.RegisterAcquire("OSD-BAO-V1.5", async (viaVad, wanted, abandon) =>
        {
            var stop = (_appStopping ?? _stopping)?.Token ?? CancellationToken.None;
            using var claims = new CancellationTokenSource();
            _typingClaims = claims;
            using var either = CancellationTokenSource.CreateLinkedTokenSource(stop, abandon, claims.Token);
            using var onEnd  = either.Token.Register(() => _ = Js.InvokeVoidAsync("rca.abandonCapture"));
            // THE PASSENGER IS ASKED AND ANSWERS ALOUD (2026-12-10, as in the access Apps): Human-CAV Interaction opens the microphone at each turn by itself, for that turn only
            var forThisTurn = !voiceOn && runningApp == "HCI";
            if (forThisTurn)
                try { await Js.InvokeVoidAsync("rca.unlock"); voiceOn = true; Refresh(); }
                catch (Exception ex) { forThisTurn = false; Instruct(Trouble.Microphone(ex)); }
            var b64 = await ListenAsync(either.Token);
            if (forThisTurn) { voiceOn = false; Refresh(); }
            if (b64 == "!blocked") { Instruct(MicrophoneBlocked); try { await Task.Delay(5000, either.Token); } catch (TaskCanceledException) { } return null; }
            if (either.IsCancellationRequested || string.IsNullOrEmpty(b64)) return null;
            var pcm = Convert.FromBase64String(b64);
            if (pcm.Length == 0) return null;
            turnMedia = "Speech"; turnSpeech = AvatarUtterance.Wav(pcm, 16000);
            if (runningApp != "HCI") _ = ShowHeardAsync(pcm);      // the CAV's own Module says what it heard
            return AvatarUtterance.MicrophoneAudio(pcm, 16000);
        });

        // THE CABIN LIDAR (HCI): there is none in a browser or on this PC, so the Object is empty - as the Windows window of the App gives it
        devices.RegisterAcquire("OSD-BLO-V1.5", (_, _) => Task.FromResult<string?>(MpaiJson.ToJson(new BasicLiDARObject
            { BasicLiDARObjectID = Guid.NewGuid().ToString("N"), BasicLiDARData = new List<object>() })));

        // THE PERSON'S PORTABLE AVATAR (CEC).
        devices.RegisterAcquire("PAF-PAV-V1.6", (_, _) =>
            Task.FromResult<string?>(AvatarUtterance.PersonAvatar("cav-avatar.glb", turnLanguages?.From ?? "en", turnLanguages?.To ?? "en",
                turnMedia == "Text" ? turnWords : null, turnMedia == "Speech" ? turnSpeech : null)));

        // SPEECH, from the microphone, until the person stops speaking. Stop, or
        // text typed first, ends the capture at once.
        devices.RegisterAcquire("OSD-BSO-V1.5", async (viaVad, wanted, abandon) =>
        {
            // WHAT CANNOT BE GIVEN IS NOT SUBSTITUTED (UA-7): speech asked in a format this client has not got is answered with no data and the Qualifier of what it has (a WAV file); the workflow asks again naming it.
            if (SpeechWav.Offer(wanted) is { } offer) return offer;
            // READY-MADE SPEECH, where the workflow gives its address (BasicSpeechObjectData[].DataURI): a button with its name; pressed, the speech is fetched and given.
            if (SpeechWav.Example(wanted) is { } example)
            {
                var pick = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var entry = (example.Label, pick);
                lock (speechExamples) speechExamples.Add(entry);
                Refresh();
                var stopPick = (_appStopping ?? _stopping)?.Token ?? CancellationToken.None;
                using var p1 = stopPick.Register(() => pick.TrySetResult(false));
                using var p2 = abandon.Register(() => pick.TrySetResult(false));
                var pressed = await pick.Task;
                lock (speechExamples) speechExamples.Remove(entry);
                Refresh();
                if (!pressed) return null;
                try
                {
                    // An address relative to the Service (Apps/<id>/Files/...) is a file of the App: fetched through this origin, as the Service is.
                    var relative = !Uri.TryCreate(example.Uri, UriKind.Absolute, out _);
                    using var web = new HttpClient();
                    var fetched = relative ? await Http.GetByteArrayAsync(Directory().FileUrl(example.Uri)) : await web.GetByteArrayAsync(example.Uri);
                    if (SpeechWav.Pcm16kMono(fetched) is not { Length: > 0 } examplePcm) { Instruct($"I could not read the example {example.Label}."); return null; }
                    // THE SECTIONS IT COMES WITH, where the App gives them beside it: they fill the table of damaged sections, should the workflow ask for one.
                    readySections = null;
                    if (relative)
                        try { readySections = DamagedSections.FromSidecar(await Http.GetStringAsync(Directory().FileUrl(DamagedSections.SidecarOf(example.Uri)))); }
                        catch (HttpRequestException) { }
                    // ITS NAME IS KEPT: speech named by the workflow (the Speech Segments for Modelling of a network, a ready-made recording) is that speech.
                    var packaged = SpeechPackaging.FromPcm16k(examplePcm, _sourceLanguage);
                    var named = System.Text.Json.Nodes.JsonNode.Parse(MpaiJson.ToJson(packaged))!.AsObject();
                    named["BasicSpeechObjectID"] = example.Label;
                    // as asked: a WAV file where the workflow asks for one (UA-7)
                    return SpeechWav.AsksForWav(wanted) ? SpeechWav.AsWav(named.ToJsonString()) : named.ToJsonString();
                }
                catch (HttpRequestException) { Instruct($"I could not fetch the example {example.Label}."); return null; }
            }

            // SPEECH FROM A FILE, where the workflow asks for speech as raw 16-bit PCM (its Speech Qualifier: ContentFormats RawData) and gives no address: the person chooses a WAV file, which is given as that PCM; speaking first abandons it.
            if ((wanted ?? "").Contains("\"RawData\"", StringComparison.Ordinal))
            {
                var tcs = new TaskCompletionSource<(string Name, byte[] Data)?>(TaskCreationOptions.RunContinuationsAsynchronously);
                speechFile = tcs; choosingSpeechFile = true;
                await StartTestData("audio");
                var stopFile = (_appStopping ?? _stopping)?.Token ?? CancellationToken.None;
                using var s1 = stopFile.Register(() => tcs.TrySetResult(null));
                using var s2 = abandon.Register(() => tcs.TrySetResult(null));
                var chosen = await tcs.Task;
                choosingSpeechFile = false; Refresh();
                if (chosen is not { } c) return null;
                if (SpeechWav.Pcm16kMono(c.Data) is not { Length: > 0 } fromFile) { Instruct("That is not a WAV file I can read."); return null; }
                return MpaiJson.ToJson(SpeechPackaging.FromPcm16k(fromFile, _sourceLanguage));
            }
            // No instruction of its own here (2026-12-06: it replaced what the lady had just said, which also offered a WAV file and ready-made sentences, with "Speak when you are
            // ready", and what the screen said was not what the lady said): the workflow's prompt is the instruction, written as it is spoken.
            var stop = (_appStopping ?? _stopping)?.Token ?? CancellationToken.None;
            using var claims = new CancellationTokenSource();
            _typingClaims = claims;
            using var either = CancellationTokenSource.CreateLinkedTokenSource(stop, abandon, claims.Token);
            using var onEnd  = either.Token.Register(() => _ = Js.InvokeVoidAsync("rca.abandonCapture"));
            // ACCESS ASKS FOR A SENTENCE AND LISTENS (2026-12-10, the user: "she asks for speech, I say sentence"): Register for access and Qualify for access open the microphone at
            // this step by themselves, for this step only; no Voice button is waited for. A microphone that cannot be opened is said so.
            var forThisStep = !voiceOn && runningApp is "ACR" or "MAC";
            if (forThisStep)
                try { await Js.InvokeVoidAsync("rca.unlock"); voiceOn = true; Refresh(); }
                catch (Exception ex) { forThisStep = false; Instruct(Trouble.Microphone(ex)); }
            var b64 = await ListenAsync(either.Token);
            if (forThisStep) { voiceOn = false; Refresh(); }
            // a refused microphone answers at once: wait before the workflow asks to listen again, or it floods the page
            if (b64 == "!blocked") { Instruct(MicrophoneBlocked); try { await Task.Delay(5000, either.Token); } catch (TaskCanceledException) { } return null; }
            if (either.IsCancellationRequested || string.IsNullOrEmpty(b64)) return null;
            var pcm = Convert.FromBase64String(b64);
            // Access takes the voice, not the words: showing what was said would load speech recognition for nothing (2026-12-10, the user: 40 s to the goodbye)
            if (pcm.Length > 0 && runningApp is not ("ACR" or "MAC")) _ = ShowHeardAsync(pcm);
            if (pcm.Length == 0) return null;
            // A Qualifier asked for is the Qualifier given: speech asked for as a WAV file is given as one (UA-7)
            var heardSpeech = MpaiJson.ToJson(SpeechPackaging.FromPcm16k(pcm, _sourceLanguage));
            return SpeechWav.AsksForWav(wanted) ? SpeechWav.AsWav(heardSpeech) : heardSpeech;
        });

        // THE TABLE OF DAMAGED SECTIONS (Speech Restoration System): from, to and the words said there, filled in from the sections a ready-made recording comes
        // with. It gives the Damaged List; the words are kept for when the workflow asks for them.
        devices.RegisterAcquire("CAE-DLS-V2.5", async (viaVad, wanted, abandon) =>
        {
            var stop = (_appStopping ?? _stopping)?.Token ?? CancellationToken.None;
            if (runningApp == "SRS" && sectionWords is { Count: > 0 } checkedRows) return DamagedSections.DamagedList(checkedRows);      // checked on the page, before the Speech Model was chosen
            sectionRows = (readySections ?? []).Select(r => new SectionRow { From = r.From, To = r.To, Words = r.Words }).ToList();
            if (sectionRows.Count == 0) sectionRows.Add(new SectionRow());
            sectionProblem = null;
            var chosen = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            sectionsChosen = chosen; choosingSections = true;
            Refresh();
            using var c1 = stop.Register(() => chosen.TrySetResult(false));
            using var c2 = abandon.Register(() => chosen.TrySetResult(false));
            var ok = await chosen.Task;
            choosingSections = false; Refresh();
            if (!ok) return null;
            var rows = sectionRows.Select(r => new DamagedSections.Row(r.From, r.To, r.Words)).ToList();
            sectionWords = rows;
            return DamagedSections.DamagedList(rows);
        });

        // COMPANY PERFORMANCE PREDICTION (MPAI-CUI CPP): the company the person chooses - ready-made, of the App's files, or their own file - the horizon and what-if,
        // given to the Module as they are chosen; the Report shows what the Module gives, as it gives it, beside the company chosen before.
        company = new CompanyDevice();
        company.Opened += () => { choosingCompany = true; _ = LoadCompaniesAsync(); Refresh(); };
        devices.RegisterDevice("Company", company);
        devices.RegisterDevice("Report", new CompanyReportDevice(latest => { report = CompanyReport.Of(latest, company.GivesSecondaryRisks); Refresh(); _ = SayReport(); }));

        // TEXT: typed by the person, or the name of an App chosen from the list.
        devices.RegisterAcquire("OSD-BTO-V1.5", async (viaVad, wanted, abandon) =>
        {
            var stop = (_appStopping ?? _stopping)?.Token ?? CancellationToken.None;

            // THE WORDS OF THE TABLE OF DAMAGED SECTIONS, kept when the table gave the Damaged List.
            if ((wanted ?? "").Contains(DamagedSections.WordsMarker, StringComparison.Ordinal) && sectionWords is { Count: > 0 } tableWords)
                return DamagedSections.TextList(tableWords);

            // HOW MANY ARE HERE: a sentence when others use the Service now; else nothing.
            if ((wanted ?? "").Contains("\"State\"", StringComparison.OrdinalIgnoreCase))
            {
                var count = await Directory().ActiveClientsAsync();
                return count is int n && n > 1
                    ? MpaiJson.ToJson(BasicTextObject.FromText($"You are the {Ordinal(n)} concurrent user."))
                    : null;
            }

            // A YES OR A NO, SPOKEN OR TYPED (as in the desktop client): the person is listened to and the text box opens; whichever comes first is
            // given. What is spoken is turned into words by the launcher's Module, which is this client's ears.
            if ((wanted ?? "").Contains("\"Command\"", StringComparison.OrdinalIgnoreCase))
            {
                var typedYesNo = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                typed = typedYesNo; typedText = ""; typing = true;
                Refresh();
                _ = Js.InvokeVoidAsync("rca.focus", "typed");
                using var either = CancellationTokenSource.CreateLinkedTokenSource(stop, abandon);
                using var r4 = either.Token.Register(CancelTyped);
                var heard = Task.Run(async () =>
                {
                    while (!either.IsCancellationRequested)
                    {
                        var b64 = await ListenAsync(either.Token);
                        if (b64 == "!blocked") { Instruct(MicrophoneBlocked); return (string?)null; }
                        if (either.IsCancellationRequested) break;
                        if (string.IsNullOrEmpty(b64)) continue;
                        var pcm = Convert.FromBase64String(b64);
                        if (pcm.Length == 0) continue;
                        var text = await WordsOfAsync(SpeechPackaging.FromPcm16k(pcm, _sourceLanguage));
                        if (!string.IsNullOrWhiteSpace(text)) return text;
                    }
                    return (string?)null;
                });
                var first = await Task.WhenAny(typedYesNo.Task, heard);
                either.Cancel();
                _ = Js.InvokeVoidAsync("rca.abandonCapture");
                CancelTyped();
                var said = await first;
                if (!string.IsNullOrWhiteSpace(said)) paneHeard = said.Trim();      // shown in My Command as it was understood
                return string.IsNullOrWhiteSpace(said) ? null : MpaiJson.ToJson(BasicTextObject.FromText(said.Trim()));
            }
            if (!(wanted ?? "").Contains("AppName", StringComparison.OrdinalIgnoreCase))
            {
                if (later.TryDequeue(out var next))
                {
                    await Task.Delay(1500, stop).ContinueWith(_ => { });      // the answer before is seen for a moment
                    if (stop.IsCancellationRequested) return null;
                    thinking = true; paneHeard = next; turnMedia = "Text"; Refresh();
                    return turnWords = MpaiJson.ToJson(BasicTextObject.FromText(next));
                }
                var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                typed = tcs; typedText = ""; typing = true;
                Refresh();
                _ = Js.InvokeVoidAsync("rca.focus", "typed");
                using var r1 = stop.Register(CancelTyped);
                using var r2 = abandon.Register(CancelTyped);
                var words = await tcs.Task;
                if (string.IsNullOrWhiteSpace(words)) return null;
                turnMedia = "Text";
                return turnWords = MpaiJson.ToJson(BasicTextObject.FromText(words.Trim()));
            }

            // MPAI-MAS IS NOT AN APP, so it is not offered.
            apps = (await Directory().ListAsync())
                   .Where(a => !a.Id.Equals("MAS", StringComparison.OrdinalIgnoreCase)).ToList();
            categories = await Directory().CategoriesAsync();
            searchWords = searchCategory = ""; appPage = null;
            var picked = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            choosing = picked; showApps = true;
            Instruct("Choose an App.");
            using var r3 = stop.Register(() => picked.TrySetResult(null));
            var name = await picked.Task;
            showApps = false; Refresh();
            return name is null ? null : MpaiJson.ToJson(BasicTextObject.FromText(name));
        });

        // AN EMOTION AND ITS DEGREE: chosen from the list of MPAI-MMC and set with the slider.
        devices.RegisterAcquire("MMC-EEM-V2.5", async (_, wanted) =>
        {
            var (offered, degree) = EmotionsOf(wanted);
            emotionsOffered = offered;
            if (offered.All(e => e.Category != emotionPick)) emotionPick = offered[0].Category;
            if (degree is { } start && !emotionPicked) emotionDegree = (int)Math.Round(start * 100);
            var tcs = new TaskCompletionSource<(string, double)?>(TaskCreationOptions.RunContinuationsAsynchronously);
            emotion = tcs; choosingEmotion = true;
            Refresh();
            var stop = (_appStopping ?? _stopping)?.Token ?? CancellationToken.None;
            using var r = stop.Register(() => tcs.TrySetResult(null));
            var picked = await tcs.Task;
            choosingEmotion = false; Refresh();
            if (picked is not { } p) return null;
            return new System.Text.Json.Nodes.JsonObject
            {
                ["Header"] = "MMC-EEM-V2.5",
                ["EmotionCategory"] = new System.Text.Json.Nodes.JsonObject { [p.Item1] = new System.Text.Json.Nodes.JsonObject() },
                ["Degree"] = p.Item2
            }.ToJsonString();
        });

        // THE LANGUAGES, input and output together, as one Language Selector.
        devices.RegisterAcquire("OSD-SEL-V1.5", async (_, _) =>
        {
            // CEC: the languages are chosen once; then each turn's Selector says the medium the person used, with them.
            string TurnSelector((string From, string To) l) => new System.Text.Json.Nodes.JsonObject
                { ["Header"] = "OSD-SEL-V1.5", ["InputMedia"] = turnMedia, ["InputLanguage"] = l.From, ["OutputLanguage"] = l.To }.ToJsonString();
            if (runningApp == "CEC" && turnLanguages is { } kept) return TurnSelector(kept);

            var tcs = new TaskCompletionSource<(string, string)?>(TaskCreationOptions.RunContinuationsAsynchronously);
            languages = tcs; choosingLanguages = true;
            Refresh();
            // Stop while the person is choosing ends the choosing (it was waited for without end: Stop did nothing, 2026-12-04)
            var stop = (_appStopping ?? _stopping)?.Token ?? CancellationToken.None;
            using var stopped = stop.Register(() => tcs.TrySetResult(null));
            var pair = await tcs.Task;
            choosingLanguages = false; Refresh();
            if (pair is not { } p) return null;
            _sourceLanguage = p.Item1;
            if (runningApp == "CEC") { turnLanguages = p; return TurnSelector(p); }
            return MpaiJson.ToJson(BasicSelectorObject.Languages(p.Item1, p.Item2));
        });

        // A VISUAL OBJECT: a Face from the camera; anything else, a picture the
        // person chooses (a browser opens a file only on the person's click).
        devices.RegisterAcquire("OSD-BVO-V1.5", async (_, wanted) =>
        {
            if ((wanted ?? "").Contains("\"Face\"", StringComparison.Ordinal))
            {
                // The first time, the browser asks for the camera: say why. An
                // unanswered request, or Stop, lets the turn go on without the face.
                if (!_cameraAsked) { _cameraAsked = true; Instruct("If your browser asks for the camera, allow it: the avatar then reads your face too."); }
                var stopFace = (_appStopping ?? _stopping)?.Token ?? CancellationToken.None;
                using var faceStopped = stopFace.Register(() => Js.InvokeVoidAsync("rca.abandonFrame"));
                var frame = await Js.InvokeAsync<string?>("rca.captureFrame", 8000);
                if (frame == "!blocked")
                {
                    if (!_cameraBlockedSaid) { _cameraBlockedSaid = true; Instruct(CameraBlocked); }
                    return null;
                }
                return string.IsNullOrEmpty(frame) ? null
                     : MpaiJson.ToJson(BasicVisualObject.FromFile("webcam.jpg", Convert.FromBase64String(frame), "Face"));
            }
            var tcs = new TaskCompletionSource<(string Name, byte[] Data)?>(TaskCreationOptions.RunContinuationsAsynchronously);
            picture = tcs; choosingPicture = true;
            await StartTestData("picture");

            // Stop while the person is choosing ends the choosing: nothing chosen.
            var stop = (_appStopping ?? _stopping)?.Token ?? CancellationToken.None;
            using var stopped = stop.Register(() => tcs.TrySetResult(null));
            var chosen = await tcs.Task;
            choosingPicture = false; Refresh();
            return chosen is not { } c ? null : MpaiJson.ToJson(BasicVisualObject.FromFile(c.Name, c.Data, "Visual Object"));
        });

        // A POINT ON THE PICTURE SHOWN: the person clicks on the stage; the pixel of the picture under the click is the Point (OSD-PNT-V1.5,
        // X and Y in the picture's own pixels). Stop gives nothing.
        devices.RegisterAcquire("OSD-PNT-V1.5", async (_, _, abandon) =>
        {
            var tcs = new TaskCompletionSource<(double X, double Y)?>(TaskCreationOptions.RunContinuationsAsynchronously);
            pointing = tcs; Refresh();
            var stop = (_appStopping ?? _stopping)?.Token ?? CancellationToken.None;
            using var r1 = stop.Register(() => tcs.TrySetResult(null));
            using var r2 = abandon.Register(() => tcs.TrySetResult(null));
            var at = await tcs.Task;
            pointing = null; Refresh();
            if (at is not { } p) return null;
            return string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"{{\"Header\":\"OSD-PNT-V1.5\",\"Coordinates\":{{\"X\":{p.X:0.#},\"Y\":{p.Y:0.#}}}}}");
        });
        devices.Run = async app => await RunAppAsync(app);
        devices.Await = async word =>
        {
            if (word == "Start" && startPressed) { startPressed = false; return; }
            awaitWord = word; awaiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); Refresh();
            var stopWait = (_appStopping ?? _stopping)?.Token ?? CancellationToken.None;
            using var r = stopWait.Register(() => awaiting.TrySetResult());
            await awaiting.Task;
            awaitWord = null; Refresh();
        };

        // THE AVATAR: a Portable Avatar - speech, face and body together - and the
        // time it takes to say it.
        devices.RegisterPresent("avatar", async data =>
        {
            if (!data.TryGetValue("PAF-PAV-V1.6", out var sav)) return;
            if (AvatarUtterance.TextOfPortableAvatar(sav) is { } written) { Show(written); if (!voiceOn) return; }      // her words are written in The Response; in Text they are not spoken
            if (AvatarUtterance.FromPortableAvatar(sav) is not { } utterance)
            {
                // A Portable Avatar that says its words as a Text Object and carries no speech (the answer of
                // Answer to Multimodal Question): the words are shown. (This client plays speech only from
                // a Portable Avatar that carries it.)
                if (AvatarUtterance.TextOfPortableAvatar(sav) is { } words)
                {
                    var language = AvatarUtterance.LanguageOfPortableAvatar(sav);
                    Show(words);
                    if (language is "ja" or "zh")
                        await SpeakAsync($"This text is in {(language == "ja" ? "Japanese" : "Chinese")}, which I cannot read aloud yet. It is on the screen.");
                    else await SpeakAsync(words, language);
                }
                return;
            }
            // in Voice her words are written too: the screen says what she says (N-81: they were heard and not written)
            if (AvatarUtterance.TextOfPortableAvatar(sav) is { Length: > 0 } spokenWords) Show(spokenWords);
            var wav = utterance.MachineSpeechWav;
            await Js.InvokeVoidAsync("rca.present",
                utterance.FaceDescriptors is null ? null : MpaiJson.ToJson(utterance.FaceDescriptors),
                Convert.ToBase64String(wav),
                utterance.BodyDescriptors is null ? null : MpaiJson.ToJson(utterance.BodyDescriptors));
            await SpeakingTimeAsync(TimeSpan.FromSeconds(SpeechPackaging.WavSeconds(wav) + 0.8));
        });

        // THE AVATAR, AS AN INPUT: the model this client holds and draws (the MAS App,
        // Ready Player Me), by its identifier, for the Module to animate.
        devices.RegisterAcquire("OSD-B3O-V1.5", (_, _) =>
            Task.FromResult<string?>(AvatarUtterance.AvatarDatum("cav-avatar.glb")));

        // A Basic AudioVisual Object designates its data by a URI: 'acquire' gives the Object as the workflow states it, 'present' plays it.
        devices.RegisterAcquire("OSD-BMO-V1.5", (_, wanted) => Task.FromResult(wanted));
        devices.RegisterPresent("video", async data =>
        {
            foreach (var kv in data)
            {
                if (!kv.Key.Contains("OSD-BMO", StringComparison.OrdinalIgnoreCase)) continue;
                if (AudioVisualLink.UriOf(kv.Value) is { } uri) await PlayVideoAsync(uri);
            }
        });

        // SPEECH TO HEAR: a Speech Object an App presents by itself (not with a face, which is the avatar's), played, and kept to be played again.
        devices.RegisterPresent("speech", async data =>
        {
            if (!data.TryGetValue("OSD-BSO-V1.5", out var speech) || data.ContainsKey("PAF-FDO-V1.6")) return;
            if (SpeechWav.ToWav(speech) is not { } wav) { Instruct("I could not play the speech I was given."); return; }
            lastSpeechWav = Convert.ToBase64String(wav);
            Refresh();
            await Js.InvokeVoidAsync("rca.playWav", lastSpeechWav);
        });

        // THE STAGE: a picture the person handed over.
        devices.RegisterPresent("stage", data =>
        {
            foreach (var kv in data)
            {
                if (!kv.Key.Contains("OSD-BVO", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    var visual = MpaiJson.FromJson<BasicVisualObject>(kv.Value);
                    if (visual?.Data is not { Length: > 0 }) continue;
                    stageImage = "data:image/*;base64," + Convert.ToBase64String(visual.Data);
                    stageTitle = visual.FileName ?? "Picture";
                    Refresh();
                }
                catch { /* what cannot be shown is still what was given */ }
            }
            return Task.CompletedTask;
        });

        // THE SCREEN: what is displayed or prompted.
        devices.RegisterPresent("screen", async data =>
        {
            foreach (var kv in data)
            {
                // She says it, and the step is done when she has: what follows does not run over her words.
                // WHAT SHE SAYS STAYS WRITTEN (2026-12-06): the line above tells the person what to do next and is replaced by the next step at once (in Text there is no speaking time to read it in)
                if (kv.Key == "Prompt") { Instruct(kv.Value); Show(kv.Value); await SpeakAsync(kv.Value); continue; }
                if (kv.Key.StartsWith("Display:OSD-BTO", StringComparison.OrdinalIgnoreCase) ||
                    kv.Key.Equals("OSD-BTO-V1.5", StringComparison.OrdinalIgnoreCase))
                { Show(Words(kv.Value)); continue; }
                if (kv.Key.StartsWith("Display", StringComparison.OrdinalIgnoreCase)) Show(kv.Value);
            }
        });

        return devices;
    }

    // ---- the page -----------------------------------------------------------

    // CHOOSING OPENS THE APP'S PAGE - what it asks for, what it keeps - and Open
    // starts it: a person consents before the App begins.
    // CHOOSING STARTS THE APP DIRECTLY, as it always did before its page was
    // added; the page itself (ShowDetail's descriptor lookup, Open, Back) stays
    // for when it is wanted again, just not on the path a click takes today.
    private void ChooseApp(string id)
    {
        var waiting = choosing; choosing = null;
        waiting?.TrySetResult(id);
    }

    private void OpenPage()
    {
        if (appPage is null) return;
        var id = appPage.Id; appPage = null;
        var waiting = choosing; choosing = null;
        waiting?.TrySetResult(id);
    }

    private void ClosePage() { appPage = null; Refresh(); }

    private static string PageFacts(WebAppDirectory.Descriptor d) =>
        string.Join("  -  ", new[]
        {
            d.Standard,
            d.Version.Length > 0 ? "version " + d.Version : "",
            d.Languages.Count > 0 ? "languages: " + string.Join(", ", d.Languages) : ""
        }.Where(x => x.Length > 0));

    private async Task SearchAsync()
    {
        try
        {
            var found = searchWords.Trim().Length == 0 && searchCategory.Length == 0
                ? await Directory().ListAsync()
                : await Directory().SearchAsync(searchWords.Trim(), searchCategory);
            apps = found.Where(a => !a.Id.Equals("MAS", StringComparison.OrdinalIgnoreCase)).ToList();
            Status(apps.Count == 0 ? "no App matches" : $"{apps.Count} App(s) found");
        }
        catch (Exception ex) { Status("the search failed: " + ex.Message); }
    }

    private async Task OnSearchKey(KeyboardEventArgs e) { if (e.Key == "Enter") await SearchAsync(); }

    private async Task OnCategory(ChangeEventArgs e) { searchCategory = e.Value?.ToString() ?? ""; await SearchAsync(); }

    private void LanguagesChosen()
    {
        var waiting = languages; languages = null;
        waiting?.TrySetResult((langFrom, langTo));
    }

    private async Task SpeechFileChosen(InputFileChangeEventArgs e)
    {
        using var stream = e.File.OpenReadStream(maxAllowedSize: 50 * 1024 * 1024);
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory);
        var waiting = speechFile; speechFile = null;
        waiting?.TrySetResult((e.File.Name, memory.ToArray()));
    }

    private void PickExample(TaskCompletionSource<bool> pick) => pick.TrySetResult(true);

    // SPEECH RESTORATION SYSTEM: the six damaged recordings of the App, each with its sentence and the words covered by noise (the file beside it says them), and the six Speech Models. The workflow asks for
    // each by its name; the page shows what it is.
    private sealed record SrsPart(string Text, bool Lost);
    private sealed record SrsRecording(int Number, string Id, List<SrsPart> Parts, IReadOnlyList<DamagedSections.Row> Lost);
    private List<SrsRecording> srsDamaged = [];
    private string? srsChosen, srsId, srsWav, srsVoice;      // the damaged recording chosen: what it is called, its name in the workflow (null: a file of the person), its sound
    private (string Name, byte[] Data)? srsOwn; private bool srsRestoring; private string? srsWrong, srsFileWrong;
    private static readonly string[] SrsIds = ["LJ016-0277", "LJ031-0059", "LJ043-0017", "LJ015-0154", "LJ032-0216", "LJ010-0313"];
    private static readonly (string Id, string Name)[] SrsVoices = [("LJ-01min", "1 minute of her speech"), ("LJ-05min", "5 minutes of her speech"),
        ("LJ-15min", "15 minutes of her speech"), ("LJ-30min", "30 minutes of her speech"), ("LJ-60min", "60 minutes of her speech"), ("LJ-00min", "0 minutes (another woman's voice)")];
    private TaskCompletionSource<bool>? SrsPick(string id) { lock (speechExamples) return speechExamples.Where(e => e.Label == id).Select(e => e.Pick).FirstOrDefault(); }

    private async Task LoadDamagedAsync()
    {
        var found = new List<SrsRecording>();
        foreach (var id in SrsIds)
            try
            {
                var beside = await Http.GetStringAsync(Directory().FileUrl($"Apps/SRS/Files/damaged/{id}.json"));
                var said = System.Text.Json.Nodes.JsonNode.Parse(beside)!;
                var text = (string)said["text"]!; var parts = new List<SrsPart>(); var at = 0;
                foreach (var s in said["sections"]!.AsArray())
                {
                    var lost = (string)s!["words"]!; var words = System.Text.RegularExpressions.Regex.Match(text[at..], string.Join("-?", lost.Select(ch => System.Text.RegularExpressions.Regex.Escape(ch.ToString()))), System.Text.RegularExpressions.RegexOptions.IgnoreCase);      // the sentence may divide a word ("ad-renal")
                    if (!words.Success) continue;
                    var k = at + words.Index;
                    if (k > at) parts.Add(new(text[at..k], false));
                    parts.Add(new(words.Value, true)); at = k + words.Length;
                }
                if (at < text.Length) parts.Add(new(text[at..], false));
                found.Add(new(found.Count + 1, id, parts, DamagedSections.FromSidecar(beside) ?? []));
            }
            catch (Exception e) { Console.WriteLine($"[srs] {id}: {e.Message}"); }
        srsDamaged = found; Refresh();
    }

    private async Task<string> DamagedWavAsync(string id) => Convert.ToBase64String(await Http.GetByteArrayAsync(Directory().FileUrl($"Apps/SRS/Files/damaged/{id}.wav")));
    private async Task PlayDamaged(string id) { try { await Js.InvokeVoidAsync("rca.unlock"); await Js.InvokeVoidAsync("rca.playWav", await DamagedWavAsync(id)); } catch (HttpRequestException) { Instruct("That damaged recording could not be fetched."); } }
    private async Task PlayChosenDamaged() { if (srsWav is not null) await Js.InvokeVoidAsync("rca.playWav", srsWav); }
    // THE CHOICES STAY OPEN (2027-01-01, the user: "all damaged recordings are greyed out. only one should"): the recording, the lost words and the Speech Model are chosen on the page, and may be changed until the
    // Speech Model is pressed; then they are given to the workflow, in the order in which it asks for them.
    private async Task ChooseDamaged(SrsRecording d)
    {
        srsFileWrong = null;
        (srsChosen, srsId, srsOwn, lastSpeechWav, srsVoice, srsWrong, sectionProblem) = ($"Damaged recording {d.Number}", d.Id, null, null, null, null, null);
        sectionRows = d.Lost.Select(r => new SectionRow { From = r.From, To = r.To, Words = r.Words }).ToList();
        try { srsWav = await DamagedWavAsync(d.Id); } catch (HttpRequestException) { srsWav = null; }
    }
    private async Task OwnDamaged(InputFileChangeEventArgs e)
    {
        using var stream = e.File.OpenReadStream(maxAllowedSize: 50 * 1024 * 1024); using var memory = new MemoryStream(); await stream.CopyToAsync(memory);
        var data = memory.ToArray();
        if (SpeechWav.Pcm16kMono(data) is not { Length: > 0 }) { srsFileWrong = $"{e.File.Name} is not a WAV file that can be read."; return; }
        srsFileWrong = null;
        (srsChosen, srsId, srsOwn, lastSpeechWav, srsVoice, srsWrong, sectionProblem) = ($"your file {e.File.Name}", null, (e.File.Name, data), null, null, null, null);
        srsWav = Convert.ToBase64String(data); sectionRows = [new SectionRow()];
    }
    // with the App not started yet, the press on a Speech Model starts it (2027-01-01, the user: "I cannot select the speech model" - it waited for Start)
    private bool SrsReady => srsChosen is not null && !srsRestoring;
    private async Task RestoreWith(string model)
    {
        if (!SrsReady) return;
        var rows = sectionRows.Select(r => new DamagedSections.Row(r.From, r.To, r.Words)).ToList();
        if ((sectionProblem = DamagedSections.Problem(rows)) is not null) return;
        (srsVoice, srsWrong, lastSpeechWav, srsRestoring, sectionWords) = (model, null, null, true, rows); Refresh();
        try
        {
            if (!started) _ = StartAsync();
            async Task<bool> Until(Func<bool> there, int seconds)
            {
                for (var i = 0; i < seconds * 20 && started; i++) { if (there()) return true; await Task.Delay(50); }
                return there();
            }
            bool Asked() => srsId is { } id ? SrsPick(id) is not null : speechFile is not null;
            await Until(() => Asked() || typed is not null, 30);
            if (!Asked() && typed is not null) AnswerAsync("yes");      // it had asked whether to go on: a new choice says so
            var given = await Until(Asked, 30);
            if (given && srsId is { } chosen) SrsPick(chosen)!.TrySetResult(true);
            else if (given && srsOwn is { } own) { var waiting = speechFile; speechFile = null; waiting!.TrySetResult(own); }
            given = given && await Until(() => SrsPick(model) is not null, 30);
            if (given) SrsPick(model)!.TrySetResult(true);
            if (!given || !await Until(() => lastSpeechWav is not null, 120)) srsWrong = started ? "The damaged recording could not be restored. Press Stop, then try again." : "The App ended before the damaged recording was restored. Press the Speech Model to try again.";
        }
        finally { srsRestoring = false; Refresh(); }
    }
    private void AnswerAsync(string words) { typedText = words; SendTyped(); }

    // ---- Company Performance Prediction ------------------------------------------------------------------------------------------------------------------------
    private string? runningApp;
    private CompanyDevice? company;
    private bool choosingCompany;
    private List<ReadyMadeCompany> companies = new();
    private string? companyProblem;
    private double horizon = 12;
    private CompanyReport? report, previousReport;
    private string? reportName, previousName;

    private async Task LoadCompaniesAsync()
    {
        try
        {
            companies = ReadyMadeCompany.Index(await Http.GetStringAsync(Directory().FileUrl($"Apps/{runningApp}/Files/companies/index.json")));
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or KeyNotFoundException) { companies = new(); }
        Refresh();
    }

    private async Task PickCompany(ReadyMadeCompany chosen)
    {
        try { var data = await chosen.ReadAsync(f => Http.GetStringAsync(Directory().FileUrl(f))); companyProblem = company?.Give(data, chosen.Name, horizon); }
        catch (HttpRequestException) { companyProblem = $"I could not read {chosen.Name}."; }
        if (companyProblem is null) CompanyGiven();
    }

    // One datum of the person's own company: a file of the Data Type of the row it was chosen in, checked against its schema.
    private async Task OwnDatumChosen(CompanyInput input, InputFileChangeEventArgs e)
    {
        if (company is null) return;
        try
        {
            using var stream = e.File.OpenReadStream(5_000_000);
            using var reader = new System.IO.StreamReader(stream);
            companyProblem = company.GiveOwn(input.DataType, await reader.ReadToEndAsync(), horizon);
        }
        catch (System.IO.IOException) { companyProblem = $"I could not read {e.File.Name}."; }
        if (companyProblem is null && company.OwnMissing.Count == 0) CompanyGiven();
    }

    private void CompanyGiven()
    {
        if (report is not null) { previousReport = report; previousName = reportName; }        // the company before, beside the new one
        report = null; reportName = company?.Name; whatIfRun = false;
        Refresh();
    }

    private void HorizonChosen(ChangeEventArgs e)
    {
        if (double.TryParse(e.Value?.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var m)) { horizon = m; company?.GiveHorizon(m); }
    }

    // RUN AGAIN (2027-01-01, the user changed the revenues, pressed it "but nothing happens"): the new report took the place of the one before, below all the sliders, and nothing said so. The one before
    // stays beside it, they are right under the button, and what has changed is said on the page and in The Response.
    private bool whatIfRun;
    private async Task ApplyWhatIf()
    {
        if (company is null || runAgainWord == Running) return;
        var moved = company.Elements.Where(e => e.Kind != Mpai.Ua.ElementKind.Text && Math.Abs(e.Value - e.Selected) >= 1e-9).Select(e => $"{e.Name} {e.Show(e.Value)}").ToList();
        if (report is not null) { previousReport = report; previousName = reportName; }
        report = null; whatIfRun = moved.Count > 0;
        reportName = company.Name + (moved.Count == 0 ? "" : " with " + string.Join(", ", moved.Take(3)) + (moved.Count > 3 ? $" and {moved.Count - 3} more" : ""));
        runAgainWord = Running;
        company.Apply();
        Refresh();
        await Js.InvokeVoidAsync("rca.showUnder", "cppreports", ".elements .elhead");      // wherever among the sliders the person is, the result comes under the button
        await Task.Delay(8000);
        if (runAgainWord == Running) { runAgainWord = RunAgain; Refresh(); }      // no result came
    }

    // THE RESULT COMES IN LESS THAN A SECOND, so that nothing seems to happen: the button itself says where to look, for a few seconds (2027-01-01, the user's words)
    private const string RunAgain = "Run again with these values", Running = "Running...", SeeBelow = "See the result below";
    private string runAgainWord = RunAgain;
    private async Task SayOnTheButton()
    {
        if (runAgainWord != Running) return;
        runAgainWord = SeeBelow; Refresh();
        await Task.Delay(5000);
        if (runAgainWord == SeeBelow) { runAgainWord = RunAgain; Refresh(); }
    }

    private string? ReportChange => report is null || previousReport is null ? null : Changed("Default within the horizon", previousReport.Default, report.Default) + " "
        + Changed("Discontinuity", previousReport.Discontinuity.FirstOrDefault().Probability, report.Discontinuity.FirstOrDefault().Probability);
    private static string Changed(string what, double? before, double? now) => Pct(before) == Pct(now) ? $"{what}: {Pct(now)}, as before." : $"{what}: from {Pct(before)} to {Pct(now)}.";

    // The parts of a report come one by one: it is said when they have all come (no other for a moment).
    private int reportParts;
    private async Task SayReport()
    {
        var mine = ++reportParts;
        await Task.Delay(700);
        if (mine != reportParts || report is null) return;
        _ = SayOnTheButton();
        Show($"{reportName}. " + (ReportChange ?? $"Default within {horizon:0} months: {Pct(report.Default)}. Discontinuity: {Pct(report.Discontinuity.FirstOrDefault().Probability)}."));
    }

    private void BackToCompany() => company?.BackToCompany();

    // A slider is as long as its positions need: a yes/no two, a share a hundred, an amount several hundred (about 0.6 px a position, at least 48 and at most 240).
    private static int SliderWidth(Mpai.Ua.CompanyElement el) => (int)Math.Clamp(24 + (el.Max - el.Min) / Math.Max(el.Step, 1e-9) * 0.6, 48, 240);

    private static string Num(double v) => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

    private void Moved(Mpai.Ua.CompanyElement element, ChangeEventArgs e)
    {
        if (double.TryParse(e.Value?.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) company?.Move(element, v);
    }

    private static string Pct(double? p) => p is { } x ? (x * 100).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " %" : "-";

    // The table of damaged sections, while the workflow waits for it.
    private sealed class SectionRow { public double From { get; set; } public double To { get; set; } public string Words { get; set; } = ""; }
    private List<SectionRow> sectionRows = new();
    private bool choosingSections;
    private string? sectionProblem;
    private TaskCompletionSource<bool>? sectionsChosen;
    private IReadOnlyList<DamagedSections.Row>? readySections, sectionWords;
    private void AddSection() { var last = sectionRows.LastOrDefault(); sectionRows.Add(new SectionRow { From = last?.To ?? 0, To = (last?.To ?? 0) + 0.5 }); }
    private void RemoveSection(SectionRow row) { if (sectionRows.Count > 1) sectionRows.Remove(row); }
    private void SectionsChosen()
    {
        sectionProblem = DamagedSections.Problem(sectionRows.Select(r => new DamagedSections.Row(r.From, r.To, r.Words)).ToList());
        if (sectionProblem is null) sectionsChosen?.TrySetResult(true);
    }

    private void EmotionChosen()
    {
        var waiting = emotion; emotion = null;
        emotionPicked = true;
        waiting?.TrySetResult((emotionPick, emotionDegree / 100.0));
    }

    private async Task PlayAgain()
    {
        if (lastSpeechWav is not null) await Js.InvokeVoidAsync("rca.playWav", lastSpeechWav);
    }

    // THE PICTURES OF TEST\DATA (2026-11-27): the choosing starts there (the host lists them, to a person on its own machine); where the host has none, only the
    // browser's chooser is shown.
    private sealed record TestDataFolder(string Dir, string[] Folders, string[] Files);
    private TestDataFolder? testData;
    private sealed record PictureRow(string Group, string Subject, string[] Files);
    private PictureRow[]? pictureTable;
    private string testKind = "picture";      // pictures, or WAV files (speech from a file)

    // 2026-11-30: the choosing starts in Test\App\<the App that runs> (the files to try it with), else in Test\Data
    private async Task StartTestData(string kind)
    {
        testKind = kind;
        // 2026-12-07: Multimodal Question Answering lists its pictures in a table, as ASM lists its sounds, with a file of one's own beside
        pictureTable = null;
        if (runningApp == "AMQ" && kind == "picture")
        {
            try { pictureTable = System.Text.Json.JsonSerializer.Deserialize<PictureRow[]>(await Http.GetStringAsync("testdata/pictures"), new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true }); } catch { }
            if (pictureTable is { Length: > 0 }) { testData = null; Refresh(); return; }
            pictureTable = null;
        }
        // 2026-12-05: Read newspapers starts at its pages, Test\Data\Newspapers
        if (runningApp == "SRS") { testData = null; Refresh(); return; }      // no folder of test speech: the App has its own damaged recordings (2027-01-01: 1673.wav was offered)
        if (runningApp == "NPR") { await OpenTestData("Data/Newspapers"); if (testData is not null) return; }
        if (runningApp is { Length: > 0 } a) { await OpenTestData("App/" + a); if (testData is not null) return; }
        await OpenTestData(kind == "audio" ? "Data/Speech" : "Data");
        if (testData is null) await OpenTestData("Data");
    }

    private async Task OpenTestData(string dir)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(await Http.GetStringAsync("testdata/list?dir=" + Uri.EscapeDataString(dir) + "&kind=" + testKind));
            var r = doc.RootElement;
            string[] Of(string p) => r.GetProperty(p).EnumerateArray().Select(x => x.GetString() ?? "").ToArray();
            testData = new TestDataFolder(r.GetProperty("dir").GetString() ?? "", Of("folders"), Of("files"));
        }
        catch { testData = null; }
        Refresh();
    }

    private async Task TestDataPictureChosen(string path)
    {
        var data = await Http.GetByteArrayAsync("testdata/file?path=" + Uri.EscapeDataString(path));
        if (testKind == "audio") { var w = speechFile; speechFile = null; w?.TrySetResult((path[(path.LastIndexOf('/') + 1)..], data)); return; }
        var waiting = picture; picture = null;
        waiting?.TrySetResult((path[(path.LastIndexOf('/') + 1)..], data));
    }

    private async Task PictureChosen(InputFileChangeEventArgs e)
    {
        var file = e.File;
        using var stream = file.OpenReadStream(maxAllowedSize: 20 * 1024 * 1024);
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory);
        var waiting = picture; picture = null;
        waiting?.TrySetResult((file.Name, memory.ToArray()));
    }

    private void OnTypedInput()
    {
        if (typed is not null && !string.IsNullOrEmpty(typedText))
            try { _typingClaims?.Cancel(); } catch { }
    }

    private void OnTypedKey(KeyboardEventArgs e)
    {
        if (e.Key == "Enter" && !e.ShiftKey) SendTyped();
    }

    private void SendTyped()
    {
        if (typed is null && KeepForLater(typedText)) { typedText = ""; Refresh(); return; }
        if (typed is null || string.IsNullOrWhiteSpace(typedText)) return;
        var words = typedText;
        typing = false; thinking = true;
        var waiting = typed; typed = null;
        waiting.TrySetResult(words);
        Refresh();
    }

    // The text box closes without giving anything: the person spoke instead, or pressed Stop.
    private void CancelTyped()
    {
        if (typed is null) return;
        typing = false; typedText = "";
        var waiting = typed; typed = null;
        waiting.TrySetResult("");
        Refresh();
    }

    // "You are the 2nd concurrent user ..." - the ordinal of a count.
    private static string Ordinal(int n) =>
        (n % 100) is 11 or 12 or 13 ? n + "th"
        : (n % 10) switch { 1 => n + "st", 2 => n + "nd", 3 => n + "rd", _ => n + "th" };

    private static string Words(string json)
    {
        try { return MpaiJson.FromJson<BasicTextObject>(json)?.GetText() ?? ""; }
        catch { return ""; }
    }

    private void Instruct(string text) { Instruction = text; instructedLast = true; Refresh(); }

    // WHAT AN APP DISPLAYS STAYS (the author, 2026-11-12): a translation, an answer, has its own place on the page, apart from the line that tells the person
    // what to do. Shared, the next "Speak when you are ready." took its place as soon as the avatar had said it. It stays until the App displays something else, or ends.
    private string Shown = "";
    private void Show(string text) { Shown = text; instructedLast = false; thinking = false; Refresh(); }
    // Each line with the local clock, as the Service's trace and rca.js have it.
    private void Status(string text)   { StatusLine  = text; Refresh(); Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff}  {text}"); }
    private void Refresh() => _ = InvokeAsync(StateHasChanged);
}
