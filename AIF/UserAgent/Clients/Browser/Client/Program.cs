using Microsoft.JSInterop;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Mpai.RcaWeb;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<RcaShell>("#app");

// The page's own origin: the Host serves this client and forwards /MPAI/AIFU to
// the Service, so every request stays on one origin.
// This client, as the Service counts it: a random identifier, made when the page
// starts and sent with every request. It says nothing about the person.
var clientId = Guid.NewGuid().ToString("N");
Microsoft.JSInterop.IJSRuntime? page = null;
builder.Services.AddScoped(_ =>
{
    var http = new HttpClient(new WhileLoading(() => page))
    {
        BaseAddress = new Uri(builder.HostEnvironment.BaseAddress),
        Timeout     = TimeSpan.FromSeconds(480)      // 180 for the longest answer, and the 5 minutes the Service may take to load
    };
    http.DefaultRequestHeaders.Add("MPAI-Client", clientId);
    return http;
});

// WHAT WOULD OTHERWISE GO UNSEEN: an exception no code awaits is written to the
// console with its stack, so that "Something went wrong" always says what did.
AppDomain.CurrentDomain.UnhandledException += (_, e) => Console.Error.WriteLine("UNHANDLED: " + e.ExceptionObject);
TaskScheduler.UnobservedTaskException += (_, e) => { Console.Error.WriteLine("UNOBSERVED: " + e.Exception); e.SetObserved(); };

var host = builder.Build();

// The page's script is told of each Controller Instance, to delete those left when the page goes.
var js = page = host.Services.GetRequiredService<Microsoft.JSInterop.IJSRuntime>();
Mpai.Mas.Client.RemoteControllerApiAsync.SessionChanged = (path, open) => js.InvokeVoidAsync("rca.session", path, open).AsTask();

await host.RunAsync();
