using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using AIF.Controller;
using AIF.SharedStorage;
using AIF.Store;

namespace Mpai.Aif.Api;

// A MODULE OF ONE AIM, RUN BY A CONTROLLER OF ITS OWN (MPAI-AIF V3.0, CTR-1: one Controller runs one Module; AIM-1: a Port is reached by its Data Type and Port Number). The AI Module a
// meeting asks for - the JSON Interface of a participant, the Text-to-Speech that speaks a summary - is started by the Controller from its L3 (AIMs/AMDs), and the server, which is the User
// Agent here, gives it data and takes data at its boundary Ports only, with the MODULE_ID the Controller returned. The code that implements the AIM comes from the provider the caller gives.
public sealed class AimModule : IDisposable
{
    private readonly ControllerApi api;
    private readonly int id;
    private readonly string folder;
    private readonly SemaphoreSlim one = new(1, 1);          // an exchange at a time: the Module is run an exchange at a time

    public string Aim { get; }

    // aim: the AIM Instance Identifier of the L3; settings: what the Controller hands the AIM; make: the implementation, given the Metadata store, the AIM name and its settings.
    // subAims: the AIMs the L3 of a Composite is made of: the Controller starts each of them, and the code of each comes from the same provider.
    public AimModule(string repo, string aim, IReadOnlyDictionary<string, string> settings, Func<AmdStore, string, IReadOnlyDictionary<string, string>, IAimProcessor> make, IReadOnlyList<string>? subAims = null)
    {
        Aim = aim;
        folder = Path.Combine(Path.GetTempPath(), "mpai-mmm-modules", aim + "-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        foreach (var name in new[] { aim }.Concat(subAims ?? []))
            File.Copy(Path.Combine(repo, "AIMs", "AMDs", name + ".json"), Path.Combine(folder, name + ".json"), overwrite: true);
        var settingsFile = Path.Combine(folder, "settings.json");
        File.WriteAllText(settingsFile, new JsonObject { [aim] = JsonSerializer(settings) }.ToJsonString());
        api = new ControllerApi(folder, settingsFile, store => new Provider(new HashSet<string>([aim, .. subAims ?? []]), store, make));
        var error = api.StartFlow(aim, out id);
        if (error != AifError.OK)
        {
            var why = api.Controller.LastRefusal;
            api.Dispose();
            throw new InvalidOperationException($"{aim} did not start: {error}{(string.IsNullOrEmpty(why) ? "" : ": " + why)}");
        }
    }

    private static JsonObject JsonSerializer(IReadOnlyDictionary<string, string> settings)
    {
        var o = new JsonObject();
        foreach (var (k, v) in settings) o[k] = v;
        return o;
    }

    // One exchange: the data given at the Input Ports (Data Type, Port Number), the data the Module gave at its Output Ports.
    public async Task<IReadOnlyList<ControllerApi.Datum>> AdvanceAsync(params ControllerApi.Datum[] inputs)
    {
        await one.WaitAsync();
        try
        {
            var result = await Task.Run(() => api.Advance(id, inputs));
            if (result.Error != AifError.OK) throw new InvalidOperationException($"{Aim}: {result.Error}");
            return result.Outputs;
        }
        finally { one.Release(); }
    }

    // A Module that runs continuously: data is written at an Input Port as it comes and read at an Output Port as it is given (the Controller's input and output of a Port).
    public void Write(string dataType, int portNumber, string json)
    {
        var error = api.InputWrite(id, dataType, portNumber, json);
        if (error != AifError.OK) throw new InvalidOperationException($"{Aim}: {error}");
    }

    // What the Module gave at an Output Port, or null when it gave nothing within the time.
    public string? Read(string dataType, int portNumber, int timeoutMs)
    {
        var read = api.OutputRead(id, dataType, portNumber, timeoutMs);
        return read.Error == AifError.OK ? read.Json : null;
    }

    public void Dispose()
    {
        try { api.StopFlow(id); } catch { /* stopping a Module that already stopped */ }
        api.Dispose();
        try { Directory.Delete(folder, recursive: true); } catch { /* the folder is a scratch folder */ }
    }

    private sealed class Provider(HashSet<string> aims, AmdStore store, Func<AmdStore, string, IReadOnlyDictionary<string, string>, IAimProcessor> make) : IAimProvider
    {
        public bool CanCreate(string aimName) => aims.Contains(aimName);
        public IAimProcessor Create(string aimName, IReadOnlyDictionary<string, string> settings, ISharedStorage? storage) => make(store, aimName, settings);
    }
}
