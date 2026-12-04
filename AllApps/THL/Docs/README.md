# Thalia

Thalia is the environment, designed for MPAI-AIF and MPAI-MAS, in which a User finds, obtains, runs and stops MPAI Apps (MPAI-THL; M3323). This is its reference implementation. `Thalia-server.bat` (on the server machine only; it is not in the repository - other computers run executables of Thalia) builds what changed and opens it

`Thalia-demo.bat` is Thalia with its three places to look for an App all answering: the Apps on this machine, the Apps in the MPAI Store and the Apps of an MPAI as a Service instance. It starts the instance of this machine (it takes about a minute to load its models) and Thalia with a Store and data of its own (`%LOCALAPPDATA%\Thalia-demo`), whose shelf is given every App that comes with the software; your own Thalia, Store and Apps are not touched. Thalia comes up on Home, which shows the functions a User can perform; Find an App searches the three places at once.
full screen; "Return to Windows" brings the desktop back.

## What it does today

| Function | What you can do | Requirements of M3323 |
|---|---|---|
| **Find an App** | Search the Apps of this machine and of MPAI as a Service, with what each App's Module needs (AIMs, resources, whether this machine can run it) | APP-2, APP-3 |
| **Run, pause, resume, stop** | Run an App here or on MPAI as a Service in the same way. A local App can be paused (every AIM of its Module completes what it is doing and waits) and resumed | APP-6, GEN-3 |
| **Obtain an App** | The **Store** view lists the Apps of the MPAI Store. For each, Thalia shows what its Module needs, the AIMs it uses, **what each AIM obtains and under which licence** (a non-commercial licence or personal data is said before you accept), and whether this machine can run it. Nothing is kept until you accept. Thalia obtains the App; the Controller obtains the Module | APP-4, APP-5 |
| **Update and remove** | The Store says when an App has a newer version; Update replaces the version held. Remove removes the App only: its Module stays with the Controller, because another App may use it. Apps that come with Thalia are not removed | APP-8 |
| **Devices** | Choose the microphone, the camera and the screen, see whether each works (a microphone level, a camera picture, a window on that screen) and give the choice to every App Thalia starts | APP-7 |
| **Settings** | The address of the MPAI as a Service instance and of the Store, each tested before it is kept; where Thalia looks by default; where your things are kept | APP-1 |

Not done yet, and shown as "coming": **Make your own Module** (the AIM life cycle, AIM-1 to AIM-9: its open points are in the discussion of M3323) and **Talk to Thalia**. Remote placement (APP-9), consents (GEN-4) and attestation
(GEN-5) are not in this version.

## How it is made

- `Core` is Thalia: its screen (`wwwroot/launcher.html`), the catalogue, the Store side (`Store.cs`), starting and stopping Apps. It reaches a Controller only through the Controller-User Agent API (GEN-1): to start a local
  App's Controller, and to ask it to pause and resume (`MasServer.ExclusiveControl`: a Controller that serves one User acts on the Module; a shared MPAI as a Service instance still only changes a label).
- `Controller` is the local Controller of one running App. Besides the Apps of MPAI-MMC and MPAI-OSD it builds the Modules of CAE-USC (AES, SME, SRS, EES, ARP, EAE) and of CUI-CPP (2026-11-24).
- `Core\OwnClients.cs`: the Apps that bring their own Controller and client - ASM, CAS, CPS, TMA, the LTP demonstration, the ABV server of VMS, the door server of AUA (A-User opens the door). Thalia starts them as their launchers of AllApps do
  (the Controller on a port Thalia chooses, the client told where it is with --controller) and stops them all when the User stops the App or closes its window. ASM keeps its scenes and sounds in
  ONE folder with the ASM started by its launcher (2026-12-03): `%LOCALAPPDATA%\MPAI\ASM\module-storage`, the ASM Controller's default (before, Thalia's folder of the User, `ASM\module-storage`).
- `Store\Service` (the MPAI Store) keeps the Apps as packages (`AppShelf.cs`): app.json, the Workflow, the icon. A version is never overwritten. `Store\Service\Submit-Apps.ps1` publishes Apps.
- What the User obtains is in `%LOCALAPPDATA%\Thalia` (`Apps`, `installed.json`, `Store`, `preferences.json`); `--Data` names another folder.
- The Store runs on this machine when it is needed (port 5020); Thalia gives its Store the Apps that come with it, once.

## Signing in to MPAI as a Service (the distributed Thalia; decisions of 2026-12-02, built 2026-12-03/04)

- The distributed Thalia (Remote Profile: it runs only what the Service serves) is used by a registered person. The **email is the identity**; ONE password serves every Thalia App.
  New account: the Service sends a code to the email (its mailbox, `mail.json`); the account exists when the code comes back. Forgotten password: a code by email, then a new password.
  Wrong passwords make the guesser's computer wait longer each time, then 6 hours; a code by email lets the person in earlier ("It says to wait").
- Thalia gives the email and the password to the Service once, **over https only** (`ServiceAccount.cs`), and holds the **session** (12 hours). The password is kept in Thalia's profile of the person,
  encrypted by Windows, so that Thalia signs in by itself at its next start - once: a password the Service refuses is not tried again by itself.
- **A session that ends** (its 12 hours, or the Service restarted) is renewed by Thalia itself: when the Service refuses a request for it, and every 10 minutes when Thalia checks it.
- **What is done in the person's name.** The conference (`/Conference`) and the private storage (`/Private`) need the session. An App's run on the Service carries it too: Thalia gives the
  App client (`RcaWeb.Host`) the file `service-session.txt`, which follows every sign-in, renewal and sign-out, and the client passes it on as `MPAI-Session`; the Service records the person with
  the Controller session. The Service requires it for an App's run only with `"RequireSession": true` in its configuration - not by default, because the browser clients of the participants'
  package (made before 2026-12-04) send no session and would be refused.
- **Settings** shows what the Service keeps for the person (`GET /Private`: App by App, the size, the quota) and deletes one thing or everything of an App. Sign out ends the session, forgets the
  password and stops the Apps that were running.

## The MMM Conference (2026-12-04, N-72 and N-73)

- **One conference at a time.** It is the run `local:TEC` of the desktop's Thalia (`AllApps\MMM\Run\Run-Meeting.ps1 -Stay`). A second Run - on the desktop, or asked through MPAI as a Service - is
  not built: the answer says that a conference is already running, who convened it and until when (also for a meeting started outside Thalia, with `MMM meeting.bat`). Stop is offered only to its chair.
- **From the distributed Thalia.** MPAI as a Service offers MMM Conference (`TEC` in `mas-server-AI.json`). In a Remote Thalia, Run shows the same form as on the desktop (guests, hours, how the guests
  reach it, the Secretary) and asks the Service (`POST /MPAI/AIFU/Conference`, header `MPAI-Session`). The chair is the person signed in - the email of the session, never one given in the request.
  The Service hands the request to the Thalia of its desktop **over loopback**: that Thalia writes `service-link.json` (its address on localhost and a new key) in its folder of the User at each start, and its
  route `/api/service/conference` answers only this machine and only with that key. It is not opened to the network.
- **The invitations.** Asked by the Service, the desktop's Thalia runs the meeting with `-Mail file -Outcome conference-now.json`: the script composes the emails and does not send them. When the world
  is up, the Service sends them from its mailbox (`mail.json`, `Apps\MAS\Service\Set-Mail.ps1`) with Reply-To the chair. Without `mail.json` they are written to the Service's outbox and the chair is told
  they were NOT sent. Outlook is used only by the desktop's own Thalia, as before.
- The Remote Thalia's card shows the address, until when, and who was emailed. Desktop off, or its Thalia not running: said at once; nothing is kept for later.

## Tests

`powershell -ExecutionPolicy Bypass -File AllApps\THL\Test\Test-Thalia.ps1` starts its own Thalia and Store in a temporary folder and checks 28 things without a person (the Store, obtain, update, remove, run, pause, resume, settings);
`-NoRun` leaves out running an App (it takes a minute or two). `dotnet test Test\Mpai.Aif.Tests --filter ThaliaStoreTests` tests the Apps shelf of the Store.
`powershell -ExecutionPolicy Bypass -File AllApps\THL\Test\Test-ThaliaApps.ps1` checks, one App at a time, that Thalia starts AES, SME, SRS, EES, ARP, EAE, CPP, ASM, CAS, CPS, TMA, LTP, VMS and AUA and that each does its
job (with files, on the Controller Thalia started), then that stopping it stops all it started (42 checks; about 10 minutes).
