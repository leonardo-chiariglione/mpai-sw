using System;
using System.Collections.Generic;
using System.IO;

// THE APPS THAT BRING THEIR OWN CONTROLLER AND THEIR OWN CLIENT (N-49, 2026-11-24). Their Module is built by a Controller program of the App (ASM, CAS, CPS, TMA), or the App is one
// program (LTP) or a server with its page (VMS); their client is a window or a program of their own, not the browser client of Thalia. Thalia starts them as their launcher of AllApps
// does - the language model first where they need one, then the Controller (here on a port Thalia chooses), then the client told where the Controller is (--controller) - and
// stops them all when the User stops the App or closes its window. The launchers of AllApps are unchanged.
//   ControllerExe    the App's Controller program, given --listen http://127.0.0.1:<port>; null: the App has none apart
//   ClientFile/Args  the App's client; {controller} is the Controller's address, {root} the folder of the software, {port} a port Thalia chose (an App that is a server),
//                    {data} the folder of this User's Thalia (where an App keeps what the User makes with it: ASM's scenes and sounds, apart from those of the launcher's ASM)
//   Page             where the User opens the App, for an App that is a server ({port}); null: the client is a window
//   MasArgs          for an App with no Controller program apart: what its client is also given to run on the instance of MPAI as a Service ({controller}); null: not on MAS
static class OwnClients
{
    //   Tailnet          for an App that is a server others reach (AVS): the port at which Thalia offers it on the Tailscale network (tailscale serve), for as long as it runs
    //   PagePort         the fixed port of the App's page, where the App chooses it (TEC: the MMM world on 7099); null: {port}
    //   Detached         the client is a launcher that ends once the App is up (TEC's Run-Meeting.ps1 -Stay): its end does not end the App
    //   StopFile/Args    what Thalia runs when the User stops the App, for an App whose processes are not Thalia's (TEC: _stop-mmm.ps1)
    public sealed record Own(string? ControllerExe, string? ControllerProject, string ClientFile, string ClientArgs, bool LanguageModel, string? Page = null, Dictionary<string, string>? Env = null, string? ClientBuilt = null, string ControllerArgs = "", string? MasArgs = null, int? Tailnet = null,
                             int? PagePort = null, bool Detached = false, string? StopFile = null, string? StopArgs = null);

    public static Own? Of(string id, string root)
    {
        string P(string relative) => Path.Combine(root, relative);
        string Asking(string script) => $"-NoProfile -ExecutionPolicy Bypass -File \"{P(script)}\" -Controller {{controller}}";      // the App's own script, under the App (Run)
        return id switch
        {
            // the window of ASM (the User Agent) on the ASM Controller
            "ASM" => new(P(@"Apps\CAE\ASM\Controller\bin\Debug\net10.0\AsmController.exe"), @"Apps\CAE\ASM\Controller\AsmController.csproj",
                         P(@"Apps\CAE\ASM\Ua\bin\Debug\net10.0-windows10.0.19041.0\AsmUa.exe"), "--controller {controller}", true),
                         // N-65 (2026-12-03): no --storage of its own - the ASM Thalia starts and the one of ASM.bat keep their scenes in ONE folder, the Controller's default
                         // (%LOCALAPPDATA%\MPAI\ASM\module-storage); before, Thalia's was {data}\ASM\module-storage and a scene saved in one was not known to the other.
            // CAS, CPS, TMA: the App's own questions (camera and microphone, or the files), as its launcher asks them, then its program on the Controller
            "CAS" => new(P(@"Apps\MMC\CAS\Controller\bin\Debug\net10.0\CasController.exe"), @"Apps\MMC\CAS\Controller\CasController.csproj",
                         "powershell", Asking(@"Apps\MMC\CAS\Run\_cas.ps1"), true),
            "CPS" => new(P(@"Apps\MMC\CPS\Controller\bin\Debug\net10.0\CpsController.exe"), @"Apps\MMC\CPS\Controller\CpsController.csproj",
                         "powershell", Asking(@"Apps\MMC\CPS\Run\_cps.ps1"), true),
            // HMC-CEC (2026-11-25, N-50 e): as CPS, with the Controller of HMC
            "CEC" => new(P(@"Apps\HMC\CEC\Controller\bin\Debug\net10.0\HmcController.exe"), @"Apps\HMC\CEC\Controller\HmcController.csproj",
                         "powershell", Asking(@"Apps\HMC\CEC\Run\_cec.ps1"), true),
            // CAV-HCI (2026-11-25): the passenger's window (camera, microphone, the avatar of the car) on the HCI Controller, as AllApps\CAV\HCI.bat starts them
            "HCI" => new(P(@"Apps\CAV\HCIApps\Controller\bin\Debug\net10.0\HciController.exe"), @"Apps\CAV\HCIApps\Controller\HciController.csproj",
                         P(@"Apps\CAV\HCIApps\HciApp\src\bin\Debug\net10.0-windows10.0.19041.0\HciApp.exe"), "--controller {controller}", false),
            "TMA" => new(P(@"Apps\OSD\TMA\Controller\bin\Debug\net10.0\TmaController.exe"), @"Apps\OSD\TMA\Controller\TmaController.csproj",
                         "powershell", Asking(@"Apps\OSD\TMA\Run\_tma.ps1"), false),
            // ARP, EES, EAE (2026-11-25): their workflows take files and give files through devices of their own (the tape, the selectors, the room's capture) that the browser client has
            // not; their launcher asks for the files with dialogs, as AllApps\CAE does, and runs the App on the Controller - Thalia's local one, or the MPAI as a Service instance
            "ARP" or "EES" or "EAE" => new(P(@"AllApps\THL\Controller\bin\Debug\net10.0\ThaliaController.exe"), @"AllApps\THL\Controller\ThaliaController.csproj",
                         "powershell", $"-NoProfile -ExecutionPolicy Bypass -File \"{P(@"AllApps\_support\_usc.ps1")}\" -App {id} -Controller {{controller}}", false,
                         ControllerArgs: $"--app {id}"),
            // the Live Theatrical Performance demonstration: one program (its User Agent and its Controller), as XRV\LTP-demo.bat runs it
            "LTP" => new(null, null, "dotnet", $"run --no-build --project \"{P(@"Apps\XRV\LTP\TwoMetaverses")}\" -- --live", false,
                         ClientBuilt: P(@"Apps\XRV\LTP\TwoMetaverses\bin\Debug\net10.0\XrvTwoMetaverses.dll"), MasArgs: "--controller {controller}"),
            // the Virtual Meeting Secretary: the ABV server of this PC, and its page
            "VMS" => new(null, null, "dotnet", $"run -c Release --project \"{P(@"Apps\ABV\AVS\Server")}\"", false, Page: "https://localhost:{page}/",
                         Env: new() { ["ABV_PORT"] = "{port}" }),
            // Organise a videoconference (ABV, 2026-11-30): the Avatar Videoconference Server of this PC and its page, the organiser's - named as registered with Thalia, with the key
            // that makes the page the chair's; offered on the Tailscale network at port 8444 while it runs; the minutes kept in Downloads\MPAI ABV at the end
            "AVS" => new(null, null, "dotnet", $"run -c Release --project \"{P(@"Apps\ABV\AVS\Server")}\"", false, Page: "http://localhost:{port}/?name={nameq}&chair={key}",
                         Env: new() { ["ABV_PORT"] = "{port}", ["ABV_CHAIR_KEY"] = "{key}", ["ABV_ORGANISER"] = "{name}", ["ABV_MINUTES_DIR"] = @"{downloads}\MPAI ABV" }, Tailnet: 8444),
            // MMM Conference (MMM, 2026-11-30): the MMM meeting as AllApps\MMM\MMM meeting.bat holds it, with the settings of the last meeting and no emails, offered on the Tailscale
            // network by its script; the chair's view on this PC; stopped as "Stop the MMM meeting.bat" stops it
            "TEC" => new(null, null, "powershell", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{P(@"AllApps\MMM\Run\Run-Meeting.ps1")}\" -Stay {{meeting}}", false,
                         Page: "http://127.0.0.1:7099/viewer/?world=1&mic=1", PagePort: 7099, Detached: true,
                         StopFile: "powershell", StopArgs: $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{P(@"AllApps\MMM\Run\_stop-mmm.ps1")}\""),
            // A-User opens the door (PGM-AUA): the MMM server of the room with its door, the Host User (the A-User App) and the Visitor, and its page; the language model of Basic Knowledge first
            "AUA" => new(null, null, "dotnet", $"run --project \"{P(@"AllApps\MMM\Server\Mpai.Mmm.Server.csproj")}\" -- http://127.0.0.1:{{port}} --door --llm llama3.2:3b", true, Page: "http://127.0.0.1:{port}/viewer/door.html?from=thalia",
                         MasArgs: "--controller {controller}"),
            _ => null
        };
    }
}
