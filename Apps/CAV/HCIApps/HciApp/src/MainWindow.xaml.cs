using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

using Mpai.Core;
using Mpai.Core.OSD;
using Mpai.UaKit;            // AvatarUaHost, MachineVoice, StandardDevices
using Mpai.Aif.Api;          // AvatarUtterance
using Mpai.Ua;               // WorkflowInterpreter, DeviceRegistry
using Mpai.Wdl;              // WorkflowReader
using Mpai.Mas.Client;       // RemoteControllerApi: the Controller API of a Controller that is a program of its own

namespace HciApp;

// Human-CAV Interaction User Agent. It does not follow its own steps: it executes the Workflow Description of the App
// (Apps/CAV/HCI/CAV-HCI.orch) with the interpreter of the User Agent, handing it the Controller API of the App's Controller (HciController,
// a program of its own). The workflow says what is asked and said and in what order - Start, the ride question, the identification, the
// conversation, the pause and Continue. This window supplies only the devices that serve the Data Types - the cabin microphone (the audio
// scene, OSD-BAO), the camera (the face, OSD-BVO), the cabin LiDAR (OSD-BLO; none in this cabin, so an empty one), the screen and the
// avatar - and the button the workflow's 'await' names. Closing the window stops the workflow; its On Stop asks the Controller to stop
// the Module.
//
// Until 2026-12-07 (N-80) this window called StartFlow and Advance itself and held the whole dialogue in code; CAV-HCI.orch was never run.
public partial class MainWindow : Window
{
    private const string BAO = "OSD-BAO-V1.5";
    private const string BVO = "OSD-BVO-V1.5";
    private const string BLO = "OSD-BLO-V1.5";
    private const string IID = "OSD-IID-V1.5";
    private const string PAV = "PAF-PAV-V1.6";   // Portable Avatar: speech, face and body
    private const string MachineName = "CAV";

    private static readonly string AmdDir    = Mpai.Core.MpaiPaths.Amds;
    private static readonly string AssetsDir = Mpai.Core.MpaiPaths.Assets;

    // The workflow of the App: the one source, read where the repository keeps it.
    private static string WorkflowPath => Path.Combine(Mpai.Core.MpaiPaths.Root, "Apps", "CAV", "HCI", "CAV-HCI.orch");
    private static readonly string TracePath = Path.Combine(AppContext.BaseDirectory, "hci-trace.log");

    private AvatarUaHost?            _avatar;
    private MachineVoice?            _voice;
    private IControllerApi?          _north;
    private CancellationTokenSource? _stopping;
    private Task?                    _running;
    private bool                     _closing;

    public MainWindow() { InitializeComponent(); Loaded += OnLoaded; }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            SetStatus("loading...");
            _avatar = new AvatarUaHost(Web, Dispatcher, AmdDir, AssetsDir);
            await _avatar.InitAsync(faceName: "CAV");
            _voice = new MachineVoice(_avatar, MachineName, () => new RemoteControllerApi(Program.ControllerUrl), Program.Record);
            var workflow = new WorkflowReader().Read(File.ReadAllText(WorkflowPath));
            _north = new RemoteControllerApi(Program.ControllerUrl);   // the Controller is a program of its own (HciController)

            _stopping = new CancellationTokenSource();
            SetStatus("Ready.");
            var interpreter = new WorkflowInterpreter(_north.Async(), Devices(), Trace);
            _running = interpreter.RunAsync(workflow, _stopping.Token);
            try { await _running; }
            catch (OperationCanceledException) { }
            if (!_closing) SetStatus("Ended. Close the window.");
        }
        catch (Exception fatal) { Program.Record("workflow", fatal); SetStatus("stopped: " + fatal.Message); }
    }

    // Closing ends the workflow first (its On Stop asks the Controller to stop the Module), then the window closes.
    protected override async void OnClosing(CancelEventArgs e)
    {
        if (_closing || _running is null || _running.IsCompleted) { base.OnClosing(e); return; }
        e.Cancel = true;
        _closing = true;
        _avatar?.Silence();
        _stopping?.Cancel();
        try { await Task.WhenAny(_running, Task.Delay(TimeSpan.FromSeconds(10))); } catch { }
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        try { _voice?.Dispose(); } catch { }
        try { (_north as IDisposable)?.Dispose(); } catch { }
        base.OnClosed(e);
    }

    // The interpreter's trace goes to a file beside the program, not to the person: the person is told by the prompts.
    private static void Trace(string line)
    {
        try { File.AppendAllText(TracePath, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + line + Environment.NewLine); } catch { }
    }

    private void SetStatus(string s) => Dispatcher.Invoke(() => StatusText.Text = s);

    // ---- the devices of this User Agent ---------------------------------------------------------------------------

    private DeviceRegistry Devices()
    {
        var devices = new DeviceRegistry();
        var stop = _stopping!.Token;

        // THE AUDIO SCENE OF THE CABIN (OSD-BAO), from the microphone: six seconds, as the window took before. The Module's front end
        // tells speech from other sound; the User Agent captures sound.
        devices.RegisterAcquire(BAO, async (_, _) =>
        {
            Dispatcher.Invoke(() => VoiceStatus.Text = "listening...");
            var audio = await Task.Run(() => _avatar!.CaptureAudio(6.0));
            Dispatcher.Invoke(() => VoiceStatus.Text = "");
            return audio is null ? null : MpaiJson.ToJson(audio);
        });

        // THE FACE (OSD-BVO), a frame from the camera.
        devices.RegisterAcquire(BVO, async (_, _) =>
        {
            Dispatcher.Invoke(() => FaceStatus.Text = "camera...");
            var face = await StandardDevices.FaceAsync();
            Dispatcher.Invoke(() => FaceStatus.Text = face is null ? "no face" : "");
            return face;
        });

        // THE CABIN LIDAR (OSD-BLO): this cabin has none, so the Object is empty.
        devices.RegisterAcquire(BLO, (_, _) => Task.FromResult<string?>(MpaiJson.ToJson(new BasicLiDARObject
            { BasicLiDARObjectID = Guid.NewGuid().ToString("N"), BasicLiDARData = new List<object>() })));

        // THE AVATAR MODEL (OSD-B3O) this window holds and draws.
        devices.RegisterAcquire("OSD-B3O-V1.5", (_, _) => Task.FromResult<string?>(StandardDevices.AvatarModel()));

        // THE BUTTON the workflow's 'await' names ("Start", "Continue"); pressed, the workflow goes on. Closing the window ends the wait.
        devices.Await = async word =>
        {
            var pressed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            RoutedEventHandler onPress = (_, _) => pressed.TrySetResult();
            using var onStop = stop.Register(() => pressed.TrySetResult());
            await Dispatcher.InvokeAsync(() => { StartButton.Content = word; StartButton.Click += onPress; StartButton.IsEnabled = true; });
            try { await pressed.Task; }
            finally { await Dispatcher.InvokeAsync(() => { StartButton.Click -= onPress; StartButton.IsEnabled = false; }); }
        };

        // THE SCREEN: a prompt is shown and said.
        devices.RegisterPresent("screen", async data =>
        {
            if (!data.TryGetValue("Prompt", out var words)) return;
            Dispatcher.Invoke(() => InstructionText.Text = words);
            if (_voice is not null) await _voice.SayAsync(words);
        });

        // THE PASSENGER RECOGNISED (OSD-IID): the label of the most likely person, shown.
        devices.RegisterPresent("identity", data =>
        {
            if (!data.TryGetValue(IID, out var iid)) return Task.CompletedTask;
            string? label = null;
            try { label = System.Text.Json.Nodes.JsonNode.Parse(iid)?["InstanceIdentifierData"]?[0]?["InstanceLabel"]?.GetValue<string>(); } catch { }
            if (string.IsNullOrWhiteSpace(label)) return Task.CompletedTask;
            Dispatcher.Invoke(() =>
            {
                ResultText.Text = label;
                ResultText.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x4C, 0xC2, 0x7A));
                ResultBorder.Visibility = Visibility.Visible;
            });
            return Task.CompletedTask;
        });

        // THE AVATAR: the machine's Portable Avatar, presented; the step ends when she has finished speaking.
        devices.RegisterPresent("avatar", async data =>
        {
            if (!data.TryGetValue(PAV, out var pav)) return;
            if (AvatarUtterance.FromPortableAvatar(pav) is { } utterance) await _voice!.PresentAsync(utterance);
            else if (AvatarUtterance.TextOfPortableAvatar(pav) is { Length: > 0 } words) await _voice!.SayAsync(words);
        });

        return devices;
    }
}
