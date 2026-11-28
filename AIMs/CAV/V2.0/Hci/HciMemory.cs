using System.Text;
using System.Text.Json.Nodes;

using AIF.Controller;
using AIF.SharedStorage;

namespace Mpai.Cav.Hci;

// HCI MEMORY (CAV-HMM-V2.0; specified 2026-11-28 from slide 37 of the CAV Reference Model; the author: "record passenger requests in HCI Data", "it should leave HCI memory
// as AMS Memory"). The record of the dialogue of Human-CAV Interaction, as AMS Memory is the record of the AMS: each HCI Data (MMC-HMD-V2.5) Entity Dialogue Processing gives -
// what the passenger said, what the CAV answered, their Personal Status, the Passenger Request of the turn - is kept in the Shared Storage of the Module, under hci-data/,
// where who the Shared Storage lets may read it, and given out of HCI on its HCI Data Port.
public sealed class HciMemory(string instanceId, ISharedStorage? storage, AimPortReader? ports = null) : IAimProcessor, IAimRunner
{
    private readonly string inPort = ports?.InputOrDefault(Type, "") ?? "", outPort = ports?.OutputOrDefault(Type, "") ?? "";
    public const string Type = "MMC-HMD-V2.5", Prefix = "hci-data/";
    private long kept;
    private bool failed;

    public string InstanceId { get; } = instanceId;
    // Run turn by turn (HCI advanced one turn at a time, as its tests do): the HCI Data of the turn, kept and given out.
    public Task<Message> ProcessAsync(Message message)
    {
        var outputs = new Dictionary<string, string>();
        if (inPort.Length > 0 && message.Ports.TryGetValue(inPort, out var json) && !string.IsNullOrWhiteSpace(json))
        {
            Keep(json);
            if (outPort.Length > 0) outputs[outPort] = json;
        }
        return Task.FromResult(new Message { MessageId = message.MessageId, MessageType = message.MessageType, Ports = outputs });
    }

    public async Task RunAsync(IAimPorts ports, AimContext context)
    {
        while (await ports.SelectAsync(-1, (Type, 1)) is { } port)
        {
            if (await ports.ReadAsync(port.DataType, 1, 0) is not { } m) continue;
            if (Keep(m.Json) is { } why) context.Report("HCI Data not kept: " + why);
            await ports.WriteAsync(Type, 1, m.Json);
        }
    }

    // The HCI Data in the Shared Storage; why not, if it could not be.
    private string? Keep(string json)
    {
        if (storage is null || failed) return null;
        try { storage.MPAI_AIFM_SharedStorage_Put($"{Prefix}{++kept:D8}", Encoding.UTF8.GetBytes(json)); return null; }
        catch (Exception e) { failed = true; return e.Message; }
    }
}
