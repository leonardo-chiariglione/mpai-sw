using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;

using Mpai.Core;
using Mpai.Core.OSD;

namespace Mpai.RcaWeb.Asm;

// WHAT THE PAGE OF AUDIO SCENE MANAGEMENT READS IN WHAT THE MODULE GIVES, AND THE PICTURE IT DRAWS OF IT. The reading is that of the Windows window of ASM
// (Apps/CAE/ASM/Ua/MainWindow.xaml.cs and SceneView.cs): the same Data Types, read the same way. It decides nothing: x is to the right of the listener, y ahead, in metres.
public static class AsmScene
{
    public sealed record Sound(string Name, double X, double Y, double Z, double Yaw);
    public sealed record Room(double CentreX, double CentreY, double Width, double Depth, double Height);

    public static string TextOf(string json)
    {
        try { return MpaiJson.FromJson<BasicTextObject>(json)?.GetText() ?? ""; }
        catch { return ""; }
    }

    // The room of the scene, from its Closed Space: a box, by the corners the Audio Scene Descriptors give.
    public static Room? RoomOf(string json)
    {
        JsonObject? box = null;
        void Walk(JsonNode? node)
        {
            if (box is not null) return;
            switch (node)
            {
                case JsonObject o:
                    if (o["RightParallelepiped"] is JsonObject r && r["CartPositions"] is JsonArray) { box = r; return; }
                    foreach (var kv in o) Walk(kv.Value);
                    break;
                case JsonArray array:
                    foreach (var element in array) Walk(element);
                    break;
            }
        }
        try
        {
            Walk(JsonNode.Parse(json));
            if (box?["CartPositions"] is not JsonArray c || c.Count < 4) return null;
            double V(int i, int k) => c[i]![k]!.GetValue<double>();
            double w = Math.Abs(V(1, 0) - V(0, 0)), d = Math.Abs(V(2, 1) - V(0, 1)), h = Math.Abs(V(3, 2) - V(0, 2));
            return new Room((V(0, 0) + V(1, 0)) / 2, (V(0, 1) + V(2, 1)) / 2, w, d, h);
        }
        catch (Exception) { return null; }
    }

    // The sounds of the Audio Scene, with where they are.
    public static List<Sound> SoundsOf(string json)
    {
        var found = new List<Sound>();
        void Walk(JsonNode? node)
        {
            switch (node)
            {
                case JsonObject o:
                    if (o["AudioObjectSpaceTime"]?["SpatialAttitude1"] is JsonObject attitude && attitude["Position"]?["CartPosition"] is JsonArray p && p.Count >= 3
                        && (o["AObjectIDOrAObject"] as JsonArray)?.FirstOrDefault()?["BasicAudioObjectID"]?.GetValue<string>() is { } name)
                    {
                        var yaw = attitude["Orientation"]?["Orientation"] is JsonArray a && a.Count >= 3 ? a[2]!.GetValue<double>() : 180;
                        found.Add(new Sound(name, p[0]!.GetValue<double>(), p[1]!.GetValue<double>(), p[2]!.GetValue<double>(), yaw));
                    }
                    foreach (var kv in o) Walk(kv.Value);
                    break;
                case JsonArray array:
                    foreach (var element in array) Walk(element);
                    break;
            }
        }
        try { Walk(JsonNode.Parse(json)); } catch (Exception) { }
        return found;
    }

    // The speech segments of the Speech Scene Descriptors, with where they are.
    public static List<Sound> SpeechSoundsOf(string json)
    {
        var found = new List<Sound>();
        static string? IdOf(JsonObject o)
        {
            if (o["ObjectId"] is JsonValue v && v.TryGetValue<string>(out var id) && id.Length > 0) return id;
            if (o["ObjectIDOrObject"] is JsonArray { Count: > 0 } first)
                return first[0] is JsonValue fv && fv.TryGetValue<string>(out var s) ? s : (first[0]?["BasicSpeechObjectID"] ?? first[0]?["SpeechObjectID"])?.GetValue<string>();
            return (o["BasicObject"]?["BasicSpeechObjectID"] ?? o["SpeechObject"]?["SpeechObjectID"])?.GetValue<string>();
        }
        void Walk(JsonNode? node)
        {
            switch (node)
            {
                case JsonObject o:
                    foreach (var kv in o)
                        if (kv.Key.EndsWith("SpaceTime", StringComparison.Ordinal) && kv.Value?["SpatialAttitude1"] is JsonObject attitude && attitude["Position"]?["CartPosition"] is JsonArray p && p.Count >= 3
                            && IdOf(o) is { } name)
                        {
                            var yaw = attitude["Orientation"]?["Orientation"] is JsonArray a && a.Count >= 3 ? a[2]!.GetValue<double>() : 180;
                            found.Add(new Sound(name, p[0]!.GetValue<double>(), p[1]!.GetValue<double>(), p[2]!.GetValue<double>(), yaw));
                        }
                    foreach (var kv in o) Walk(kv.Value);
                    break;
                case JsonArray array:
                    foreach (var element in array) Walk(element);
                    break;
            }
        }
        try { Walk(JsonNode.Parse(json)); } catch (Exception) { }
        return found.GroupBy(x => x.Name).Select(g => g.First()).ToList();
    }

    // Where the scene says the listener is (its UserPoV); null when it says nothing.
    public static (double X, double Y, double Yaw)? ListenerOf(string json)
    {
        try
        {
            var pov = JsonNode.Parse(json)?["UserPoV"];
            return pov?["CartPosition"] is JsonArray c && c.Count >= 2 ? (c[0]!.GetValue<double>(), c[1]!.GetValue<double>(), pov["Orientation"] is JsonArray o && o.Count >= 3 ? o[2]!.GetValue<double>() : 0) : null;
        }
        catch (Exception) { return null; }
    }

    // The Audio Scene Descriptors with the one sound that is named: the others are left out, the room and the listener stay.
    public static string OnlyMember(string json, string name)
    {
        try
        {
            var root = JsonNode.Parse(json);
            void Walk(JsonNode? node)
            {
                switch (node)
                {
                    case JsonObject o: foreach (var kv in o.ToList()) Walk(kv.Value); break;
                    case JsonArray array:
                        foreach (var element in array.ToList())
                            if (element is JsonObject m && m["AudioObjectSpaceTime"] is not null && (m["AObjectIDOrAObject"] as JsonArray)?.FirstOrDefault()?["BasicAudioObjectID"]?.GetValue<string>() is { } id)
                            { if (id != name) array.Remove(element); }
                            else Walk(element);
                        break;
                }
            }
            Walk(root);
            return root!.ToJsonString();
        }
        catch (Exception) { return json; }
    }

    // The scene is heard with the speech as the Module now holds it (a translation replaces the speech under its name).
    public static string WithSpeech(string json, IReadOnlyDictionary<string, byte[]> speech)
    {
        if (speech.Count == 0) return json;
        try
        {
            var root = JsonNode.Parse(json);
            void Walk(JsonNode? node)
            {
                switch (node)
                {
                    case JsonObject o:
                        if (o["AObjectIDOrAObject"] is JsonArray { Count: > 0 } held && held[0] is JsonObject basic && basic["BasicAudioObjectID"]?.GetValue<string>() is { } id && basic["Data"] is not null && speech.TryGetValue(id, out var wav))
                            basic["Data"] = JsonValue.Create(Convert.ToBase64String(wav));
                        foreach (var kv in o.ToList()) Walk(kv.Value);
                        break;
                    case JsonArray array: foreach (var element in array.ToList()) Walk(element); break;
                }
            }
            Walk(root);
            return root!.ToJsonString();
        }
        catch (Exception) { return json; }
    }

    // The name the Module keeps a loaded Object under, from its report.
    public static string? StoredNameOf(string json)
    {
        try
        {
            return ((JsonNode.Parse(json)?["UserCommandRS"]?["Actions"] as JsonArray)?.OfType<JsonObject>()
                .FirstOrDefault(a => (string?)a["Action"] == "AcquiredObject" && (string?)a["Outcome"] == "Done")?["ObjectID"])?.GetValue<string>();
        }
        catch (Exception) { return null; }
    }

    // What is said when the Module has answered a command that acquires a sound or a speech segment; null if the report is not about that command.
    public static string? LoadSaid(string json, string id, string name)
    {
        try
        {
            var report = JsonNode.Parse(json) as JsonObject;
            if (report?["UserCommandRS"] is not JsonObject rs) return null;
            if ((string?)report["UserCommandID"] is { } rid && rid != id && (string?)rs["UserCommandID"] != id) return null;
            if ((string?)rs["Outcome"] == "Done" || (string?)rs["Outcome"] == "Succeeded") return $"Loaded {name}.";
            var reasons = (rs["Actions"] as JsonArray)?.OfType<JsonObject>().Select(a => (string?)a["Reason"]).Where(r => !string.IsNullOrWhiteSpace(r)).Distinct().ToList() ?? [];
            return $"I could not load {name}" + (reasons.Count > 0 ? ": " + string.Join("; ", reasons).TrimEnd('.') : "") + ".";
        }
        catch (Exception) { return null; }
    }

    // ---- the picture, from above ----------------------------------------------------------------------------------------------------------------
    public const double Size = 600;                 // the side of the picture, in its own units
    public const double Arrow = 46;                 // the length of the listener's arrow, in the same units
    private static readonly string[] Colours = ["#0033b3", "#b00020", "#08752b", "#c25e00", "#6a1b9a", "#00707a", "#7a5c00", "#37474f"];

    // The picture holds at least 4 m round the listener, more if a sound or the room goes farther. Units of the picture per metre.
    public static (double Scale, double Reach) Fit(IReadOnlyList<Sound> sounds, Room? room, (double X, double Y, double Yaw) listener)
    {
        var roomReach = room is { } r ? Math.Max(Math.Abs(r.CentreX) + r.Width / 2, Math.Abs(r.CentreY) + r.Depth / 2) + 1 : 0;
        var reach = Math.Max(Math.Max(4.0, roomReach), sounds.Select(s => Math.Max(Math.Abs(s.X), Math.Abs(s.Y))).DefaultIfEmpty(0).Max() + 1);
        reach = Math.Max(reach, Math.Max(Math.Abs(listener.X), Math.Abs(listener.Y)) + 1);
        return (Size / 2 / reach * 0.94, reach);
    }

    private static string N(double v) => Math.Round(v, 2).ToString("0.##", CultureInfo.InvariantCulture);

    public static string Draw(IReadOnlyList<Sound> sounds, Room? room, (double X, double Y, double Yaw) listener)
    {
        var (scale, reach) = Fit(sounds, room, listener);
        double X(double x) => Size / 2 + x * scale; double Y(double y) => Size / 2 - y * scale;
        var s = new StringBuilder();
        void Line(double x1, double y1, double x2, double y2, string colour, double width) => s.Append($"<line x1='{N(x1)}' y1='{N(y1)}' x2='{N(x2)}' y2='{N(y2)}' stroke='{colour}' stroke-width='{N(width)}'/>");
        void Text(string words, double x, double y, double size, string colour, string anchor = "start", bool bold = false) =>
            s.Append($"<text x='{N(x)}' y='{N(y)}' font-size='{N(size)}' fill='{colour}' text-anchor='{anchor}'{(bold ? " font-weight='700'" : "")}>{WebUtility.HtmlEncode(words)}</text>");

        // the grid goes on beyond the square the scene is fitted in, so that it fills a picture that is wider or taller than that
        const double Beyond = 2 * Size;
        s.Append($"<rect x='{N(-Beyond)}' y='{N(-Beyond)}' width='{N(Size + 2 * Beyond)}' height='{N(Size + 2 * Beyond)}' fill='#fff'/>");
        var lines = (int)((Size / 2 + Beyond) / scale);
        for (var m = -lines; m <= lines; m++)
        {
            Line(X(m), -Beyond, X(m), Size + Beyond, m == 0 ? "#6b6b6b" : "#d8d8d8", m == 0 ? 1.5 : 1);
            Line(-Beyond, Y(m), Size + Beyond, Y(m), m == 0 ? "#6b6b6b" : "#d8d8d8", m == 0 ? 1.5 : 1);
            if (m != 0 && m % 2 == 0) { Text(m.ToString(CultureInfo.InvariantCulture), X(m), Y(0) + 15, 13, "#333", "middle"); Text(m.ToString(CultureInfo.InvariantCulture), X(0) + 6, Y(m) + 4, 13, "#333"); }
        }
        if (room is { } rm)
        {
            s.Append($"<rect x='{N(X(rm.CentreX - rm.Width / 2))}' y='{N(Y(rm.CentreY + rm.Depth / 2))}' width='{N(rm.Width * scale)}' height='{N(rm.Depth * scale)}' fill='rgba(0,51,179,.07)' stroke='#0033b3' stroke-width='4'/>");
            Text($"{N(rm.Width)} x {N(rm.Depth)} m, ceiling {N(rm.Height)} m", X(rm.CentreX - rm.Width / 2) + 8, Y(rm.CentreY + rm.Depth / 2) + 20, 17, "#0033b3", bold: true);
        }
        Text("ahead", X(0) + 8, 16, 15, "#333");
        Text("right", Size - 6, Y(0) - 6, 15, "#333", "end");

        // the listener: a head with a nose where it looks, and an arrow that is held to turn it (yaw in degrees, 0 ahead, counter-clockwise)
        var a = listener.Yaw * Math.PI / 180;
        double lx = X(listener.X), ly = Y(listener.Y), tx = lx - Math.Sin(a) * Arrow, ty = ly - Math.Cos(a) * Arrow;
        Line(lx, ly, tx, ty, "#000", 4);
        s.Append($"<circle cx='{N(tx)}' cy='{N(ty)}' r='8' fill='#000'/>");
        s.Append($"<circle cx='{N(lx)}' cy='{N(ly)}' r='14' fill='#ffd75e' stroke='#000' stroke-width='3'/>");
        Text("you", lx, ly + 32, 15, "#000", "middle", true);

        for (var i = 0; i < sounds.Count; i++)
        {
            var o = sounds[i]; var colour = Colours[i % Colours.Length];
            double x = X(o.X), y = Y(o.Y), b = o.Yaw * Math.PI / 180;
            Line(x, y, x - Math.Sin(b) * 24, y - Math.Cos(b) * 24, colour, 3);
            s.Append($"<circle cx='{N(x)}' cy='{N(y)}' r='13' fill='{colour}'/>");
            Text(o.Name, x + 18, y - 4, 17, colour, bold: true);
            Text($"{N(o.X)}, {N(o.Y)}, {N(o.Z)}", x + 18, y + 14, 13, "#222");
        }
        if (sounds.Count == 0) Text("No sounds yet: press Load a sound", Size / 2, Size - 14, 17, "#333", "middle");
        return s.ToString();
    }
}
