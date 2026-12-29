using System.Net.WebSockets;
using System.Text.Json.Nodes;

using AIF.Controller;
using Mpai.Core;
using Mpai.Mmm;
using Mpai.Mmm.Client;

// A STAND-IN FOR A HUMAN PASSENGER (2026-11-28, M3329). An H-User - as a human's Thalia would be - that registers, walks its Persona to a taxi, finds the CAV Process that drives it (the
// Process the Taxi Service gave the Right to move the taxi) and says what a human would, through the Process Actions the viewer uses for a microphone: UM-Capture of the speech, Identify,
// MM-Send of the Speech Object to that Process, and the speech's data over its stream. What the taxi answers - Messages "Taxi-<User>-<n>" with its words and its speech - is printed, and
// its speech saved as WAV files in Downloads\MMM taxi dialogue.
//
//   dotnet run --project Test\MmmPassenger -- --mmm http://127.0.0.1:7198 --who Anna --taxi Taxi-1 "Please take me to the Proving Ground." "Yes, let's go."
static string Arg(string[] args, string name, string fallback) { var i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
var root = Root();
var mmm = new Uri(Arg(args, "--mmm", "http://127.0.0.1:7198"));
var who = Arg(args, "--who", "Anna");
var taxi = Arg(args, "--taxi", "Taxi-1");
string[] valued = ["--mmm", "--who", "--taxi", "--credential", "--persona", "--linger"];
// --linger <s>: a pause at the open door, in the seat before saying "aboard", and at the arrival before getting out - time to look at it in a viewer
var linger = TimeSpan.FromSeconds(double.Parse(Arg(args, "--linger", "0"), System.Globalization.CultureInfo.InvariantCulture));          // the options that take a value (--call, --no-fare do not)
var lines = args.Where((a, i) => !a.StartsWith("--", StringComparison.Ordinal) && (i == 0 || !valued.Contains(args[i - 1]))).ToList();
if (lines.Count == 0) lines = ["Please take me to the Proving Ground.", "Yes, let's go."];
var outDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "MMM taxi dialogue");
Directory.CreateDirectory(outDir);

using var http = new HttpClient { BaseAddress = mmm };
var profile = new JsonObject
{
    ["Header"] = "MMM-PPR-V3.0", ["MInstanceID"] = "MI1", ["humanID"] = $"{who}-human", ["PersonalProfileID"] = $"Profile-{who}-human",
    ["PersonalProfile"] = new JsonObject
    {
        ["Credential"] = Arg(args, "--credential", "secret1"), ["AccountLevel"] = "Participant",
        ["Data"] = new JsonArray(new JsonObject { ["FirstName"] = who, ["LastName"] = "Passenger", ["Organisation"] = "Test", ["Email"] = $"{who.ToLowerInvariant()}@example.com" }),
        ["Processes"] = new JsonArray(new JsonObject { ["ProcessIDOrProcess"] = new JsonArray(new JsonObject { ["ProcessID"] = who }), ["PersonaIDOrPersona"] = new JsonArray(new JsonObject { ["PersonaID"] = $"{who}-Persona", ["PersonaChoice"] = Arg(args, "--persona", "Female_Adult_05") }) })
    }
};
var reg = await new MmmClient(http, $"{who}-human").PerformAsync("Register", new Complements { With = [profile] });
if (!reg.Tokens.TryGetValue(who, out var token)) { Console.WriteLine($"Register: {reg.Http} {reg.Response.PaStatus?.Detail}"); return 1; }
var user = new MmmClient(http, who, token);

// --ground <CAV> <test> (2026-11-29): a visitor of the Proving Ground - its Persona on the Entrance Plaza - asks the Proving Ground's operator for the CAVs (as the viewer's CAVs button
// does), sends the CAV chosen "test <test>" and prints what it says until it tells the result.
var groundAt = Array.IndexOf(args, "--ground");
if (groundAt >= 0 && groundAt + 2 < args.Length)
{
    var (cavName, testName) = (args[groundAt + 1], args[groundAt + 2]);
    var onPlaza = await user.PerformAsync("MM-Add", Uc2.C($"{who}-Persona", at: ProvingGround.ID, with: Uc2.SpatialAttitude($"SA-{who}", -290, -10)));
    Console.WriteLine($"{who}: Persona on the Entrance Plaza of the Proving Ground ({onPlaza.Http}).");
    // what the Persona sees on the Proving Ground (MM-Capture, as the viewer does): the CAVs' vehicles, when they are there
    async Task<HashSet<string>> SeenAsync()
    {
        var r = await user.PerformAsync("MM-Capture", Uc2.C(at: ProvingGround.ID, with: new JsonObject
        {
            ["Header"] = "OSD-OPV-V1.5", ["PointOfViewID"] = $"POV-{who}", ["CartPosition"] = new JsonArray(-290.0, -10.0, 1.6), ["Orientation"] = new JsonArray(0.0, 0.0, 0.0)
        }));
        return ((r.Response.Complements?.With?[0]?["ItemValueOrRef"]?[0]?["Things"] as JsonArray)?.OfType<JsonObject>().Select(t => (string?)t["ID"]).OfType<string>() ?? []).ToHashSet();
    }
    for (var i = 0; i < 60; i++)
    {

        if (i % 10 == 0)          // also when the vehicles are there: a CAV whose program ended is brought back by the operator
        {
            using var call = new HttpRequestMessage(HttpMethod.Post, "/viewer/ground/cavs"); call.Headers.Authorization = new("Bearer", token);
            Console.WriteLine($"The CAVs: {await (await http.SendAsync(call)).Content.ReadAsStringAsync()}");
        }
        var onGround = await SeenAsync();
        if (new[] { "Alpha", "Beta", "Gamma" }.All(n => onGround.Contains($"CAV-{n}-Vehicle"))) { Console.WriteLine("Alpha, Beta and Gamma are on the Entrance Plaza."); await Task.Delay(5000); break; }
        await Task.Delay(3000);
    }
    var seenGround = (await user.InboxAsync()).Select(m => m.ID).ToHashSet();
    var asked = $"Ground-Test-{who}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
    var sent = await user.PerformAsync("MM-Send", Uc2.C(asked, to: $"CAV-{cavName}", with: [Taxis.Message(asked, $"test {testName}")]));
    Console.WriteLine($"{who} asks CAV-{cavName} for the test {testName}: {sent.Http} {sent.Response.PaStatus?.Detail}");
    for (var i = 0; i < 1200; i++)           // 20 minutes at most
    {
        foreach (var (id, from) in await user.InboxAsync())
        {
            if (!seenGround.Add(id) || !id.StartsWith($"Ground-{who}-", StringComparison.Ordinal) || (await user.ReadAsync(id)).Item is not { } item) continue;
            var said = JsonNode.Parse(Taxis.TextOf(item["ItemValueOrRef"]?[0] as JsonObject ?? item));
            Console.WriteLine($"{DateTime.Now:HH:mm:ss} {from}: {said?["Say"]}");
            if (said?["Done"]?.GetValue<bool>() == true) return 0;
        }
        await Task.Delay(1000);
    }
    Console.WriteLine("No result in 20 minutes."); return 1;
}

// the Persona, next to the taxi
var t = (await user.ReadAsync(taxi)).Item;
var at = t?.ToJsonString() ?? "";
var add = await user.PerformAsync("MM-Add", Uc2.C($"{who}-Persona", at: "MVS", with: Uc2.SpatialAttitude($"SA-{who}", -18, -24)));
Console.WriteLine($"{who}: Persona at the taxi rank ({add.Http}).");

// the CAV that drives the taxi: the Process holding the Right to move it; with --call, the taxi operator is asked for a driver if there is none (as the viewer's Taxi button does)
async Task<string?> DriverAsync()
{
    using var rq = new HttpRequestMessage(HttpMethod.Get, $"/api/v3.0/items/{taxi}/rights"); rq.Headers.Authorization = new("Bearer", token);
    var holders = JsonNode.Parse(await (await http.SendAsync(rq)).Content.ReadAsStringAsync()) as JsonArray ?? [];
    return holders.OfType<JsonObject>().FirstOrDefault(h => (string?)h["processID"] != Taxis.Service && h["rights"]!.ToJsonString().Contains($"Taxi-Hire-{taxi}-"))?["processID"]?.GetValue<string>();
}
var driver = await DriverAsync();
if (driver is null && args.Contains("--call"))
{
    using var call = new HttpRequestMessage(HttpMethod.Post, "/viewer/taxi/call"); call.Headers.Authorization = new("Bearer", token);
    Console.WriteLine($"No driver: the taxi operator is called - {await (await http.SendAsync(call)).Content.ReadAsStringAsync()}");
    for (var i = 0; i < 60 && driver is null; i++) { await Task.Delay(3000); driver = await DriverAsync(); }
}
if (driver is null) { Console.WriteLine($"{taxi} has no driver: no CAV has hired it."); return 1; }
Console.WriteLine($"{taxi} is driven by {driver}.");

// the fare, paid to the Taxi Service from the User's Wallet (Transact) - unless --no-fare, to see the taxi refuse
async Task<string> WalletAsync() { var w = (await user.ReadAsync(MInstance.WalletOf(who))).Item; return w?["ItemValueOrRef"]?[0]?["Value"]?[0]?["Amount"]?.ToString() ?? "no Wallet"; }
Console.WriteLine($"{who}'s Wallet: {await WalletAsync()} {MInstance.Currency}");
if (!args.Contains("--no-fare"))
{
    var pay = await user.PerformAsync("Transact", Uc2.C(with: [Taxis.FareTransaction($"Fare-{who}-{taxi}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}", who)]));
    Console.WriteLine($"{who} pays the fare of {Taxis.Fare} {MInstance.Currency}: {pay.Http} {pay.Response.PaStatus?.Detail}; the Wallet now {await WalletAsync()} {MInstance.Currency}");
}

var heard = 0; var n = 0;
// WHAT THE TAXI SAYS (2026-11-29): the Messages "Taxi-<who>-<run>-<n>" of its CAV Process, taken from the inbox as they arrive (a new driver numbers them anew)
var told = (await user.InboxAsync()).Select(m => m.ID).ToHashSet();
async Task<(int Http, JsonNode? Item)> NextReplyAsync()
{
    foreach (var (id, from) in await user.InboxAsync())
        if (from == driver && id.StartsWith($"Taxi-{who}-", StringComparison.Ordinal) && told.Add(id)) return await user.ReadAsync(id);
    return (404, null);
}
// GETTING IN (2026-11-28, the author: "make my persona get in"): as the viewer does - the Persona to the door, "open the door" to the CAV, the Right to carry the Persona given to
// it for the ride, the Persona onto the seat, "aboard <Persona> <M-Location>". The taxi's place is what MM-Capture of the Square shows; the Square's frame is world.json's "square".
var persona = $"{who}-Persona";
var world = JsonNode.Parse(File.ReadAllText(Path.Combine(root, "AllApps", "MMM", "Viewer", "world", "world.json")))!;
var (sqx, sqy) = ((double)world["square"]!["x"]!, (double)world["square"]!["y"]!);
// the Proving Ground's frame, for a taxi that has carried the Persona there
var pg = ProvingGround.Environment(world.AsObject());
var origins = new Dictionary<string, (double X, double Y)> { ["MVS"] = (sqx, sqy) };
if (pg is not null) origins[ProvingGround.ID] = ((double)pg["x"]!, (double)pg["y"]!);
async Task<JsonObject[]> ThingsAsync(string at)
{
    var r = await user.PerformAsync("MM-Capture", Uc2.C(at: at, with: new JsonObject { ["Header"] = "OSD-OPV-V1.5", ["PointOfViewID"] = $"POV-{who}", ["CartPosition"] = new JsonArray(0.0, 0.0, 1.6), ["Orientation"] = new JsonArray(0.0, 0.0, 0.0) }));
    return (r.Response.Complements?.With?[0]?["ItemValueOrRef"]?[0]?["Things"] as JsonArray)?.OfType<JsonObject>().ToArray() ?? [];
}
async Task<(double X, double Y, double Yaw)?> TaxiAsync()
{
    var r = await user.PerformAsync("MM-Capture", Uc2.C(at: "MVS", with: new JsonObject { ["Header"] = "OSD-OPV-V1.5", ["PointOfViewID"] = $"POV-{who}", ["CartPosition"] = new JsonArray(0.0, 0.0, 1.6), ["Orientation"] = new JsonArray(0.0, 0.0, 0.0) }));
    var th = (r.Response.Complements?.With?[0]?["ItemValueOrRef"]?[0]?["Things"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(x => (string?)x["ID"] == taxi);
    return th is null ? null : ((double)th["X"]!, (double)th["Y"]!, (double?)th["Yaw"] ?? 0);
}
async Task<int> PlaceAsync(string id, (double X, double Y) p, double yaw, string at = "MVS")
{
    yaw = (yaw % 360 + 540) % 360 - 180; if (yaw <= -180) yaw += 360;                       // in (-180, 180], as OSD-OSA wants
    var o = origins[at];
    var sa = Uc2.SpatialAttitude(id, Math.Round(p.X - o.X, 3), Math.Round(p.Y - o.Y, 3)); sa["Orientation"]!["Orientation"] = new JsonArray(Math.Round(yaw, 2), 0.0, 0.0);
    return (await user.PerformAsync("MM-Move", Uc2.C(persona, from: at, to: at, with: sa))).Http;
}
JsonObject Ride(string verb) => Uc2.Rights($"Ride-{verb}-{persona}-{driver}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}", verb, "Granted", Taxis.RideID(persona));
if (await TaxiAsync() is { } tp)
{
    Console.WriteLine($"{who} walks to the door of {taxi}: {await PlaceAsync($"SA-{who}-door", Taxis.Beside(tp.X, tp.Y, tp.Yaw, Taxis.Door), tp.Yaw + 90)}");
    var o = await user.PerformAsync("MM-Send", Uc2.C($"Door-{who}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}", to: driver, with: [Taxis.Message($"Door-{who}", "open the door")]));
    await Task.Delay(1500 + (int)linger.TotalMilliseconds);
    var open = (string?)(await ThingsAsync("MVS")).FirstOrDefault(x => (string?)x["ID"] == taxi)?["Properties"]?["OpenState"];      // as MM-Capture shows it, as the viewer reads it
    var give = await user.PerformAsync("Rights Change", Uc2.C(driver, with: [Taxis.RidePA(persona), Ride("May")]));
    var sit = await PlaceAsync($"SA-{who}-seat", Taxis.Beside(tp.X, tp.Y, tp.Yaw, Taxis.Seat), tp.Yaw);
    await Task.Delay(linger);
    var on = await user.PerformAsync("MM-Send", Uc2.C($"Aboard-{who}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}", to: driver, with: [Taxis.Message($"Aboard-{who}", $"aboard {persona} MVS")]));
    Console.WriteLine($"{who} asks for the door ({o.Http}; the door: {open ?? "?"}), gives {driver} the Right for the ride ({give.Http}), sits in ({sit}), is on board ({on.Http})");
    // what the taxi says about its door and the welcome are not answers to what the passenger will say: read before it speaks
    for (var w = 0; w < 30; w++)
    {
        var (h, item) = await NextReplyAsync();
        if (h == 200 && item is not null)
        {
            heard++;
            var say = (string?)JsonNode.Parse(item["ItemValueOrRef"]?[0]?["MessageData"]?[0]?["MessageData"]?.GetValue<string>() ?? "{}")?["Say"];
            Console.WriteLine($"  {taxi} says: \"{say}\"");
            if (say?.StartsWith("Welcome aboard") == true) break;
            continue;
        }
        await Task.Delay(500);
    }
}
foreach (var line in lines)
{
    var pcm = Speak(root, line);
    var id = $"Speech-{who}-{++n}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
    var q = new JsonObject
    {
        ["Header"] = "TFA-SPQ-V1.5", ["MInstanceID"] = "MI1", ["SpeechQualifierID"] = id + "-Q", ["SubTypes"] = new JsonObject(),
        ["Formats"] = new JsonObject { ["ContentFormats"] = new JsonObject { ["RawData"] = new JsonObject { ["Header"] = "TFA-PCM-V1.5", ["PCM"] = new JsonObject { ["SamplingFrequency"] = 16000, ["SamplePrecision"] = 16 } } }, ["TransportFormats"] = new JsonObject { ["StreamFormat"] = "WebSocket" } },
        ["Attributes"] = new JsonObject { ["Source"] = "Real", ["Device"] = new JsonObject { ["DeviceRole"] = "Capture", ["DeviceType"] = "Microphone", ["CaptureConfiguration"] = new JsonObject { ["ChannelCount"] = 1, ["SamplingMode"] = "Mono" } } }
    };
    var c = await user.PerformAsync("UM-Capture", Uc2.C(id, at: $"ULoc-{who}", with: q));
    var i2 = await user.PerformAsync("Identify", Uc2.C(id, with: q.DeepClone()));
    var s = await user.PerformAsync("MM-Send", Uc2.C($"Say-{id}", to: driver, with: new JsonObject { ["Header"] = "OSD-BSO-V1.5", ["MInstanceID"] = "MI1", ["BasicSpeechObjectID"] = id }));
    Console.WriteLine($"{who} says \"{line}\" (UM-Capture {c.Http}, Identify {i2.Http}, MM-Send {s.Http})");
    using (var ws = new ClientWebSocket())
    {
        await ws.ConnectAsync(new UriBuilder(mmm) { Scheme = "ws", Path = $"/ws/v3.0/speech/{id}", Query = "token=" + Uri.EscapeDataString(token) }.Uri, default);
        for (var k = 0; k < pcm.Length; k += 2048) await ws.SendAsync(pcm.AsMemory(k, Math.Min(2048, pcm.Length - k)), WebSocketMessageType.Binary, true, default);
        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "said", default);
    }
    // what the taxi answers, until it has said something after this line
    var waited = DateTime.UtcNow; var got = false; var last = DateTime.UtcNow;       // until the taxi has been quiet for 10 s: what is said next answers all it said, not its first words only
    while (DateTime.UtcNow - waited < TimeSpan.FromMinutes(3))
    {
        var (h, item) = await NextReplyAsync();
        if (h == 200 && item is not null)
        {
            heard++; got = true; last = DateTime.UtcNow;
            var data = item["ItemValueOrRef"]?[0]?["MessageData"]?[0]?["MessageData"]?.GetValue<string>();
            var reply = data is null ? null : JsonNode.Parse(data);
            var say = (string?)reply?["Say"]; var speech = (string?)reply?["Speech"];
            Console.WriteLine($"  {taxi} says: \"{say}\"{(speech is null ? " (no speech)" : $" (speech {Convert.FromBase64String(speech).Length / 32000.0:0.0} s)")}");
            if (speech is not null) File.WriteAllBytes(Path.Combine(outDir, $"Taxi-{who}-{heard}.wav"), Wav(Convert.FromBase64String(speech)));
            continue;
        }
        if (got && DateTime.UtcNow - last > TimeSpan.FromSeconds(10)) break;
        await Task.Delay(500);
    }
    if (!got) Console.WriteLine($"  {taxi} said nothing within 3 minutes.");
    await Task.Delay(1500);
}
// THE RIDE AND THE ARRIVAL: where the Persona is carried, every 5 s; when the taxi says it has arrived, the Right taken back, the Persona out beside the door, "out"
var rode = DateTime.UtcNow; var checks = 0; var maxOff = 0.0; var seen = new List<string>();
while (DateTime.UtcNow - rode < TimeSpan.FromMinutes(15))
{
    var (h, item) = await NextReplyAsync();
    if (h == 200 && item is not null)
    {
        heard++;
        var reply = JsonNode.Parse(item["ItemValueOrRef"]?[0]?["MessageData"]?[0]?["MessageData"]?.GetValue<string>() ?? "{}");
        Console.WriteLine($"  {taxi} says: \"{(string?)reply?["Say"]}\"");
        if (reply?["Arrived"]?.GetValue<bool>() == true)
        {
            // where the Persona was carried: the M-Location whose MM-Capture shows it, and the taxi there (2026-11-29, N-52: it steps out beside the door, as the viewer's getOut)
            string? loc = null; JsonObject? seated = null, cab = null;
            foreach (var l in origins.Keys)
            {
                var things = await ThingsAsync(l);
                if (things.FirstOrDefault(x => (string?)x["ID"] == persona) is { } me) { loc = l; seated = me; cab = things.FirstOrDefault(x => (string?)x["ID"] == taxi); break; }
            }
            Console.WriteLine($"{persona} was carried to {loc ?? "?"}: at ({(double?)seated?["X"]:0.0}, {(double?)seated?["Y"]:0.0}); {taxi} at ({(double?)cab?["X"]:0.0}, {(double?)cab?["Y"]:0.0}, yaw {(double?)cab?["Yaw"]:0})");
            var door = (string?)cab?["Properties"]?["OpenState"];
            await Task.Delay(linger);
            var back = await user.PerformAsync("Rights Change", Uc2.C(driver, with: [Taxis.RidePA(persona), Ride("May Not")]));
            var step = -1;
            if (loc is not null && cab is not null)
            {
                var (tx, ty, tyaw) = ((double)cab["X"]!, (double)cab["Y"]!, (double?)cab["Yaw"] ?? 0);
                step = await PlaceAsync($"SA-{who}-out", Taxis.Beside(tx, ty, tyaw, Taxis.Door), tyaw + 90, loc);
            }
            var out1 = await user.PerformAsync("MM-Send", Uc2.C($"Out-{who}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}", to: driver, with: [Taxis.Message($"Out-{who}", "out")]));
            Console.WriteLine($"{who} sees the door {door ?? "?"}, takes the Right back ({back.Http}), steps out beside the door ({step}) and says out ({out1.Http})");
            // the door closes and the taxi goes back to its bay, Free
            for (var k = 0; k < 30; k++)
            {
                await Task.Delay(1000);
                var bay = (await ThingsAsync("MVS")).FirstOrDefault(x => (string?)x["ID"] == taxi); var ti = bay?["Properties"];
                if ((string?)ti?["Occupancy"] == "Free") { Console.WriteLine($"{taxi} after {k + 1} s: door {(string?)ti?["OpenState"]}, {(string?)ti?["Occupancy"]}, at the rank {Where(bay)}"); break; }
                if (k == 29) Console.WriteLine($"{taxi} not back at the rank, Free, within 30 s: {bay?["Properties"]?.ToJsonString() ?? "not seen at the Square"}");
            }
            var after = (await ThingsAsync(loc ?? "MVS")).FirstOrDefault(x => (string?)x["ID"] == persona);
            Console.WriteLine($"{persona} after the ride: at {loc} ({(double?)after?["X"]:0.0}, {(double?)after?["Y"]:0.0})");
            break;
        }
        continue;
    }
    // every 10 s: where the taxi and the Persona are, and how far the Persona is from the seat
    if ((DateTime.UtcNow - rode).TotalSeconds >= checks * 10)
    {
        checks++;
        foreach (var l in origins.Keys)
        {
            var things = await ThingsAsync(l);
            var me = things.FirstOrDefault(x => (string?)x["ID"] == persona); var cab = things.FirstOrDefault(x => (string?)x["ID"] == taxi);
            if (me is null || cab is null) continue;
            var seat = Taxis.Beside((double)cab["X"]!, (double)cab["Y"]!, (double?)cab["Yaw"] ?? 0, Taxis.Seat);
            var off = Math.Sqrt(Math.Pow((double)me["X"]! - seat.X, 2) + Math.Pow((double)me["Y"]! - seat.Y, 2));
            maxOff = Math.Max(maxOff, off); if (!seen.Contains(l)) seen.Add(l);
            Console.WriteLine($"  {(DateTime.UtcNow - rode).TotalSeconds,5:0} s  {taxi} in {l} at ({(double)cab["X"]!:0.0}, {(double)cab["Y"]!:0.0}); {persona} {off:0.00} m from the seat");
            break;
        }
    }
    await Task.Delay(1000);
}
Console.WriteLine($"The ride: {persona} seen in {string.Join(", ", seen)}; at most {maxOff:0.00} m from the seat.");
return 0;

static string Where(JsonObject? t) => t is null ? "not seen" : $"({(double)t["X"]!:0.0}, {(double)t["Y"]!:0.0})";

static string Root()
{
    for (var dir = AppContext.BaseDirectory; dir is not null; dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar)))
        if (Directory.Exists(Path.Combine(dir, "AIMs", "AMDs")) && Directory.Exists(Path.Combine(dir, "Services", "schemas"))) return dir;
    throw new DirectoryNotFoundException("the repository is not above this program");
}

// What a human would say, in a Piper voice, as 16 kHz, 16-bit mono PCM - as a microphone gives it.
static byte[] Speak(string root, string text)
{
    var all = JsonNode.Parse(File.ReadAllText(Path.Combine(root, "AIMs", "aim-settings.json")))!;
    var plain = (all["1MMC-TTS-V2.5-I01"] as JsonObject ?? new JsonObject()).ToDictionary(p => p.Key, p => (string)p.Value!);
    var settings = new Dictionary<string, string>(ModelFiles.SettingsOf(root, "1MMC-TTS-V2.5-I01", plain));
    settings["VoiceModel"] = settings["Voice:en-US"]; settings["VoiceConfig"] = settings["VoiceConfig:en-US"];
    foreach (var k in settings.Keys.Where(k => k.StartsWith("Voice:") || k.StartsWith("VoiceConfig:")).ToList()) settings.Remove(k);
    var wav = Mpai.Aims.Tts.TtsFactory.Create(settings).ProcessAsync(BasicTextObject.FromText(text)).GetAwaiter().GetResult().Data;
    var rate = BitConverter.ToInt32(wav, 24); byte[] pcm = [];
    for (var pos = 12; pos + 8 <= wav.Length;)
    {
        var id = System.Text.Encoding.ASCII.GetString(wav, pos, 4); var length = BitConverter.ToInt32(wav, pos + 4);
        if (id == "data") { pcm = wav[(pos + 8)..Math.Min(wav.Length, pos + 8 + length)]; break; }
        pos += 8 + length + (length & 1);
    }
    var n = pcm.Length / 2; var m = (int)((long)n * 16000 / rate); var o = new byte[m * 2];
    for (var i = 0; i < m; i++) { var x = (double)i * rate / 16000; var k = (int)x; var f = x - k; var v = k + 1 < n ? BitConverter.ToInt16(pcm, k * 2) * (1 - f) + BitConverter.ToInt16(pcm, (k + 1) * 2) * f : BitConverter.ToInt16(pcm, Math.Min(k, n - 1) * 2); BitConverter.TryWriteBytes(o.AsSpan(i * 2), (short)Math.Round(v)); }
    return o;
}

static byte[] Wav(byte[] pcm)
{
    using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
    w.Write("RIFF"u8); w.Write(36 + pcm.Length); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(16000); w.Write(32000); w.Write((short)2); w.Write((short)16);
    w.Write("data"u8); w.Write(pcm.Length); w.Write(pcm); w.Flush(); return ms.ToArray();
}
