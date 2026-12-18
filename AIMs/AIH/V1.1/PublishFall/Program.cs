using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using AIF.Store;
using Mpai.Aih.FlFall;
using Mpai.Aih.Nnm;

// Publish-Fall: the Fall detection AIM in an MPAI Store Service.
//   Mpai.Aih.PublishFall --store http://127.0.0.1:5020 --admin-key-file <Root>\admin-key.txt --work <folder> [--name "Health Back End"]
// --work holds what the Back End keeps: its key (back-end.key), who it is (implementer.json) and, in implementations\, the package and the model the L3 names. The Store reads the
// package from there (--Packages of the Store must contain --work) and a Controller on this machine reads the model from there.
// Registration happens once: the Back End is registered as a machine, gives the Store the identity of its key, and MPAI approves it with the admin key.
var a = args.ToList();
string Opt(string n, string d = "") { var i = a.IndexOf(n); return i >= 0 && i + 1 < a.Count ? a[i + 1] : d; }
var store = Opt("--store", "http://127.0.0.1:5020").TrimEnd('/');
var work = Path.GetFullPath(Opt("--work", @"C:\Thalia\Store\packages\health-back-end"));
var adminKey = File.ReadAllText(Opt("--admin-key-file")).Trim();
var name = Opt("--name", "Health Back End");
Directory.CreateDirectory(work);
var key = ImplementerKey.LoadOrCreate(Path.Combine(work, "back-end.key"));
using var http = new HttpClient { BaseAddress = new Uri(store + "/") };

var idFile = Path.Combine(work, "implementer.json");
string id;
if (File.Exists(idFile)) id = (string)JsonNode.Parse(File.ReadAllText(idFile))!["implementerId"]!;
else
{
    using var reg = await http.PostAsync("MPAI/Store/Implementer", new StringContent(new JsonObject { ["kind"] = "Machine", ["name"] = name, ["organisation"] = "MPAI", ["email"] = "" }.ToJsonString(), Encoding.UTF8, "application/json"));
    var body = await reg.Content.ReadAsStringAsync();
    if (reg.StatusCode != HttpStatusCode.Created) throw new InvalidOperationException("Registration: " + body);
    var json = JsonNode.Parse(body)!;
    id = (string)json["implementerId"]!; var code = (string)json["registrationCode"]!;
    using var bind = await http.PostAsync($"MPAI/Store/Implementer/{id}/key", new StringContent(new JsonObject { ["code"] = code, ["cii"] = key.Cii(id, DateTimeOffset.UtcNow) }.ToJsonString(), Encoding.UTF8, "application/json"));
    if (!bind.IsSuccessStatusCode) throw new InvalidOperationException("Key: " + await bind.Content.ReadAsStringAsync());
    using var approve = new HttpRequestMessage(HttpMethod.Post, $"MPAI/Store/Implementer/{id}/approve");
    approve.Headers.Add("MPAI-Admin", adminKey);
    using var ok = await http.SendAsync(approve);
    if (!ok.IsSuccessStatusCode) throw new InvalidOperationException("Approval: " + await ok.Content.ReadAsStringAsync());
    File.WriteAllText(idFile, new JsonObject { ["implementerId"] = id, ["name"] = name }.ToJsonString());
    Console.WriteLine($"Registered and approved: Implementer {id}.");
}

// The initial fall network: a network that has learned nothing (random weights, the same for everybody who takes this AIM), 32-256-128-64-1.
var model = new JsonObject
{
    ["Header"] = "AIP-MLO-V1.0", ["MLModelObjectID"] = "fall-0",
    ["MLModelData"] = new JsonArray(new JsonObject { ["Data"] = Convert.ToBase64String(Mlp.Init(new Random(20261218)).SelectMany(BitConverter.GetBytes).ToArray()) }),
    ["DescrMetadata"] = "The initial fall detection network (32-256-128-64-1) of the Health Secure Platform demonstration: it has learned nothing; a Health Front End trains it on windows of health data."
};
const string description = "Fall detection. This AIM wraps a neural network that says, for windows of inertial-sensor features (32 features each, in the Data items of the Health Data), whether a fall happened: " +
    "AIH Data in, the AIH Data resulting from the processing out (its Risk is Red if a window is a fall), and the network, trained on the windows that carry a label, at the ML Model Object output.";
var publisher = new ModelAimPublisher(store, id, key, Path.Combine(work, "implementations"));
Console.WriteLine("Published: " + publisher.Upload(model, null, description));
