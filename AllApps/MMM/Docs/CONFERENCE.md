# A meeting in the MMM world

The MMM as a place that can be seen: the Metaverse Square, the **MPAI building**, a library and a cafe, made of glTF buildings with doors. A human registers with the M-Instance and chooses
a Persona (a Rocketbox avatar of a catalogue of 113: it does not bring its own); its User walks the Persona across the Square, through the MPAI doors, and into the building.

## The MPAI building

- **The atrium** is a public space: anybody may enter, look, talk and ask. At the counter, a lady avatar (a Persona of the Reception Service, the Multimodal Conversation Avatar) welcomes the visitors. *She stands there; her conversation is the next step.*
- **The members' wing** (north): rooms for the member companies. **The offices of MPAI** (east): the President, the Vice-president, the Board members, the Secretariat. **The meeting rooms** (south): one for each group of the list (MMM, AIF, AIH, AIP, CAE, EVC, ISAC, MMC, NNW, PAF, XRV); the MMM meeting room is the first on the right.
- The wings and their rooms are not public: a door is a Right, and whoever has none is refused (403). The chair gives the Rights to the people it invites, for the meeting.

## What the standard calls what here

| In the world | In MMM-TEC |
|---|---|
| The Square | a Location of two dimensions (MVS) |
| The MPAI building, its atrium, its wings and rooms | Locations of three dimensions: a Location Object (the building) with Sub-Locations; the atrium is a public one; rendered by a glTF 3D Model (`AllApps/MMM/Viewer/world/mpai.glb`) |
| A door | a Right: the Right to move one's Persona to the Location behind it (MM-Move). Whoever has none is refused: 403 |
| The meeting | the AVS Service gives the Users the chair invites a seat, the right to the doors (the wing, the room) and the right to speak, **for the meeting**: the Rights carry its period (`RightsTime`): after it the participants have no Right in the room |
| The registration | Register (RGSrvc), as the Register page of MMM-TEC V3.0 says: the human selects Registration and is shown the options (Account Levels *Visitor*, *Participant* and *MPAI Officer*, all free: no Service Pricing Model; the Officer level - the Rights to every place of the building, the offices and the members' rooms included - is offered to the chair and to the people the chair designates, `-Officers`), selects a level, gives its Personal Data (first name, last name, email), and chooses its Persona among the Items the Account makes available (the catalogue; `PersonaChoice`). The Account carries `AccountLevel` and its Items. A Visitor Account has no seat in a meeting; a level not offered, or a Persona not in the catalogue, is refused (422). Nothing is uploaded |
| The acoustics of the meeting room | an Acoustic Profile (CAE3, Scene: reverberation by frequency, early reflections, absorption, diffusion) in the Attributes of the room's Location Qualifier; the client renders the speech of the room with it |
| The Persona walking | MM-Move; the client captures what it sees with MM-Capture |

`AllApps/MMM/World/make_world.py` writes the building and `world.json` (where everything is, the walls, the doors, the seats, the acoustics). `AllApps/MMM/World/make_catalogue.py` makes the catalogue of Personae
(`AllApps/MMM/Viewer/personae/catalogue`, from the Rocketbox repository; not kept in git). `AllApps/MMM/Client/World.cs` makes the Locations from `world.json`.

## Running it

**Through Tailscale (the way for the guests).** `AllApps\MMM\MMM meeting.bat`, or `AllApps\MMM\Run\Run-Meeting.bat -Chair Leonardo -Guests "anna@example.com=Anna,..." -Until 19:00`.
Tailscale tells the server who is asking, so nothing is typed and there is no code: whoever browses on this PC is the chair; a guest the chair listed (their Tailscale login = their name in the
meeting) may go into the meeting room, for the meeting; any other login on the tailnet is a visitor, who may go into the atrium and no further. Nothing that does not come by Tailscale is answered.
Needs: Tailscale on this PC and on each guest's, https certificates enabled for the tailnet (the admin console: DNS, HTTPS certificates: the microphone needs https), each guest invited to the tailnet
(or this machine shared with them). `tailscale serve --bg 7099` puts the server on the tailnet; `tailscale serve reset` takes it off (the script does both).

Each guest: Chrome or Edge on a PC, a headset (no loudspeakers: the room has its own echo), the address; the first time, they choose their Persona; *allow the microphone*.
W/S walk, A/D turn. Across the atrium to the south wing (the meeting rooms); the door to the MMM meeting room opens by itself for the invited; the Persona sits at its seat. Q stands up, E sits.
Closing the browser does not lose the place: coming back, the Persona is where it was.

The chair has a button, bottom left: *End the meeting for everyone* (two clicks). The rights of everybody end, the Personae are sent out to the Square, nobody gets into the wing again.
The meeting ends by itself at its time as well.

**On this PC only**, no Tailscale: `dotnet run --project AllApps/MMM/Server -- http://127.0.0.1:7099 --world --invite Leonardo,Anna,Bruno,Carla --hours 3`, and open
`http://127.0.0.1:7099/viewer/?world=1&mic=1&user=Leonardo`. (`AllApps\MMM\Run\Run-Conference.bat` is the older way for guests outside the network: a meeting code and a Cloudflare tunnel.)

## Accounts: register once, then enter with the password

Nobody enters the world by being named (2026-11-26). Everybody comes to the same address; the first time, a person registers - preferably as a **Participant**, whose Persona stays from one visit
to the next: it chooses an Account Level and gives its data and a password - a **Visitor** its first name, last name and password; a **Participant** or an **Officer** an email and an organisation too
(Officer is taken only by the person on the host PC and the people the chair designates, by email; an Officer whose organisation is MPAI is called an **MPAI Officer**). The person is its Account:
afterwards it enters with its first name, last name and password ("I have an Account"; the browser remembers the names, never the password). The Account carries the email.

**The MMM Manager.** A fourth level, not offered to anybody: one person is the Manager of the M-Instance - the Account whose email is given to the server with `--manager` (`Run-Meeting.ps1 -Manager`,
by default the email of the President in `Registry\people.json`). That Account is the Manager's whatever level was ticked, also an Account opened before; it is called *MMM Manager* and covers
every other level: the Rights of an Officer to every place, and a seat in any meeting without an invitation.

**An invitation is a Rights Change.** The chair invites the emails of the Accounts (`Run-Meeting.ps1 -Guests` takes emails, or the names of a group, turned into their emails; the server's
`--invite-emails`, the chair's first). When the User of an Account with an invited email asks to join, the AVS Service gives it the meeting's Rights - the doors of the wing and of the room, a seat,
for the convener the screen - by Rights Change, for the meeting; the first invited email convenes. The invitation email gives the world's address and the email to register with. The M-Instance keeps only a salted hash of the password, never the password, and the Accounts outlive a restart.
A Persona is chosen from the catalogue when registering - or, for a Visitor, again at each visit: **at the end of a Visitor's visit** (no request from its page for a minute) its Persona is taken
away and offered to whoever registers; its Account stays. An Account opened before passwords existed takes the first password it is given.

**Thalia as the person's User.** In Thalia, Settings, *Your MMM User*: the address of the M-Instance (the personal link the chair sent, or the world's address), the Account Level, the data and the
password (kept encrypted for the Windows user). *Enter the MMM* registers the person the first time, enters afterwards, and opens the world already entered (the page is given the User's token after
`#mmm-token=`, which is never sent to a server, and removes it); the first time, the person chooses its Persona there. `--no-accounts` runs the server as before (a name is enough).

## The world goes on from its last run

The M-Instance of the world starts once; when it closes and starts again, it goes on from where it was (2026-11-26). The server keeps its state in `%LOCALAPPDATA%\MPAI\MMM\MI1-world\state.json`
(`--state <folder>` for another place), written a few seconds after each change and when it closes, so a window closed or a PC switched off loses at most those seconds.

- **Kept:** the Users that registered (their Accounts, Account Levels and chosen Personae), where each Persona is, the Items the Processes placed and their Item Properties (a door left open is open),
  the Rights, the Messages to the Users, the log of the activity. A User that comes back is given a new token, as when its browser was closed.
- **Not kept:** what is momentary (speech and sound on their way, a shared screen, Data captured and not identified, a walk in progress: the Persona is where it was going), and what the Services were
  handling (their inboxes, so that no request is handled twice). The minutes and the seats of a meeting are the meeting's: a new meeting starts them again.
- **The Locations** are those of the world the server starts with (`world.json`): a changed building is seen at once.
- **The settings of the meeting** are kept too (`meeting-settings.json`, by `Run-Meeting.ps1`): what is not given is what the last meeting used - the chair, the host, the guests or the group, the end,
  the Officers, the way to the internet, spoken or written, the language model - and each guest's personal link stays the same. `MMM meeting.bat` asks only spoken or written (Enter: as last time).
  The date of the emails and whether to send them are asked each time.
- **Anew:** `Run-Meeting.ps1 -Fresh` (or the server's `--fresh`) starts the world and the settings as the first time; the old state is kept beside, as `state-<when>.json`.

## Sharing a screen

The chair has the buttons *Share screen* and *Edit slides* (bottom left, with the other buttons of the meeting: *Mic*, *Raise hand*, *Summary*, *Secretary*, *Close meeting*). The shared screen is in the room, on its walls:
all four walls of the meeting room show it (the east one, which has the door, a smaller one beside the door), and each participant looks at the wall it likes (A/D, the arrows or the wheel turn) and zooms with Ctrl + the wheel.
While a screen is shown and a participant looks at the north wall (within 55 degrees), the three Personae seated on that side are drawn aside, at the ends of the wall, **in that participant's view only**: nobody sits in front of the picture,
and turning away shows the real room. Their places never change, and the camera is never moved.

**No browser bar.** The browser shows its own blue "Stop sharing" bar when a page captures a screen, and a page cannot remove it. The sharer therefore starts the **Screen Helper** on its PC
(`Run-ScreenHelper.cmd`, in `Downloads\MMM-ScreenHelper`; a tray program that listens at 127.0.0.1:7391): the sharer chooses a window in the helper's own window and the helper sends the pictures to the M-Instance,
with no browser capture at all. If the helper is not running, the page falls back to the browser's capture and the bar appears (the page says so). *Edit slides* shares the window of the slides and takes the sharer to it.
A shared screen is a Visual Object (OSD-BVO) that is a stream, placed in the room by MM-Add; whoever has an Item in the room sees it; it is sent over a WebSocket as compressed video (VP9, else VP8, else H.264; a key frame at least every 2 s; the Screen Unit of the browser compresses it, AIF/UserAgent/PhysicalLayer/Browser/mpai-units.js) and, if the sharer shares it, compressed sound (Opus); a watcher that comes in is given the video from the last key frame. The Screen Helper, a program outside the browser, sends the same compressed video (VP8, encoded by ffmpeg, found in MPAI_FFMPEG, the PATH or the winget package) and no sound; where there is no ffmpeg it sends JPEG frames, only when the picture changes, and the viewers show those too.

## The summary is for the participants

Any participant can ask the Secretary for a summary (the *Summary* panel, or by voice through the *Secretary* button). The Secretary condenses the minutes once and **every participant is sent it**, written, in the language
each has chosen in its panel (English until it chooses another); the one who asked gets it as it asked, written or spoken. A new request replaces the summary of everybody. The languages are English, Greek, French, German,
Spanish, Portuguese, Italian, Japanese and Chinese. Somebody who is not a participant is sent nothing.

## What has been tried, and what has not

Tried: the doors and the rights (tests `MmmWorldTests`: the atrium is open to all, the wing and the room to the invited, the convener ends the meeting, the rights end with the meeting's time);
the catalogue choice, the identity by Tailscale's headers and the return of a User (tests `MmmTailscaleTests`); walking through the doors in a browser; two Users in the room seeing each other;
a voice from one heard by the other through the room's reverberation (a test tone, 100-470 ms to the first sound).

Not tried: real Tailscale (this PC had none); four people with real microphones over the internet; Chrome on other people's PCs; the minutes (Whisper) in this world; phones.
The Secretary (a machine Process with the Persona of Persona2) takes a seat and takes the minutes as in the earlier meeting use case.

## Not in the standard

- A shared screen as a Visual Object stream, and the Right to place it (MMAdd at the room), are not in MMM-TEC; the messages over the WebSocket begin with a byte that says what they are: 3 video configuration (JSON: codec, width, height), 4 video chunk (flags, bit 0 = key frame; the time in microseconds, float64; the compressed data), 5 sound configuration (JSON: codec, sampleRate, numberOfChannels), 6 sound chunk (the time, float64; the compressed data, Opus), 1 a JPEG picture (the Screen Helper), 2 raw 16-bit PCM at 24 kHz (older). The server decodes nothing; it keeps the configurations and the video since the last key frame (Mpai.Mmm.Server.ScreenStreams).
- `RightsTime` is used as the period the Rights are valid for; MMM-TEC does not say what it means.
- `PersonaChoice` in the Personal Profile is not in MMM-TEC (Register lets a human name or bring a Persona; here it is chosen from the catalogue of the M-Instance).
- The room's Location Object (`OSD-BLC`) is a minimal one (not validated against the schema); a building's 3D shape is a glTF file named by the Location (`Model`), not yet a 3D Model Object Item.
- Acoustics are carried in the Attributes of the Location Qualifier (they are implementation-defined there).
