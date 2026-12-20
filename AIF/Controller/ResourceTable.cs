namespace AIF.Controller;

// THE RESOURCES OF A CONTROLLER (Basic API 3.8 and 4.2): MPAI_AIFU_Resource_GetGlobal / _SetGlobal (key, min, max, requested) and _GetMODULE / _SetMODULE (MODULE_ID, key, ...); the AIM face
// has the same four. A key is a resource the deployment declares with the most this Controller can give of it (Declare). A Set asks for a value between a minimum and a maximum: the Controller
// grants the requested value within them, and no more than it can give; where it cannot give the minimum, the outcome is FAILED and nothing is changed. A key never declared is NOT_FOUND.
// The values are numbers in the unit the deployment uses for the key.
public sealed class ResourceTable
{
    private readonly object gate = new();
    private readonly Dictionary<string, double> capacity = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> global = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Module, string Key), double> module = new();

    public void Declare(string key, double canGive) { lock (gate) capacity[key] = canGive; }

    public (AifError Error, double Value) GetGlobal(string key)
    {
        lock (gate)
            return !capacity.TryGetValue(key, out var most) ? (AifError.NotFound, 0)
                 : (AifError.OK, global.GetValueOrDefault(key, most));
    }

    public (AifError Error, double Value) SetGlobal(string key, double min, double max, double requested)
    {
        lock (gate)
        {
            if (!capacity.TryGetValue(key, out var most)) return (AifError.NotFound, 0);
            var granted = Grant(most, min, max, requested);
            if (granted is null) return (AifError.Failed, global.GetValueOrDefault(key, most));
            global[key] = granted.Value;
            return (AifError.OK, granted.Value);
        }
    }

    public (AifError Error, double Value) GetModule(string moduleInstance, string key)
    {
        lock (gate)
            return !capacity.TryGetValue(key, out var most) ? (AifError.NotFound, 0)
                 : (AifError.OK, module.TryGetValue((moduleInstance, key), out var own) ? own : global.GetValueOrDefault(key, most));
    }

    public (AifError Error, double Value) SetModule(string moduleInstance, string key, double min, double max, double requested)
    {
        lock (gate)
        {
            if (!capacity.TryGetValue(key, out var most)) return (AifError.NotFound, 0);
            var granted = Grant(most, min, max, requested);
            if (granted is null) return (AifError.Failed, module.TryGetValue((moduleInstance, key), out var own) ? own : global.GetValueOrDefault(key, most));
            module[(moduleInstance, key)] = granted.Value;
            return (AifError.OK, granted.Value);
        }
    }

    // What a stopped Module held is given back.
    public void Forget(string moduleInstance)
    {
        lock (gate) foreach (var k in module.Keys.Where(k => k.Module == moduleInstance).ToList()) module.Remove(k);
    }

    private static double? Grant(double canGive, double min, double max, double requested)
    {
        if (min > max || min > canGive) return null;
        return Math.Min(Math.Clamp(requested, min, max), canGive);
    }
}
