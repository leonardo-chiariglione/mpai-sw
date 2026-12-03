# Thalia's accounts and the person's private storage on MPAI as a Service

Built on 2026-12-03 (night request N-66) from the decisions of 2026-12-02. What is here is the Service's side; what is not built yet is listed at the end.

## The account
- The **email** is the identity; **one password** for every Thalia App. Kept in `%LOCALAPPDATA%\MPAI\MAS\accounts\accounts.json` as a salted hash (PBKDF2-SHA256, 100,000 rounds, 16 bytes of salt) - never the password. Code: `ThaliaAccounts.cs`.
- **Registration with a second factor**: `POST /MPAI/AIFU/Account/Register {Email, Password}` sends a six-digit code to the email; `POST .../Account/Confirm {Email, Code}` makes the account. A code lasts 15 minutes. Nobody can take another person's email first.
- **Forgotten password**: `.../Account/Recover {Email}` sends a code; `.../Account/Reset {Email, Code, Password}` sets the new password and ends the sessions of the old one. The answer never says whether an email has an account.
- **Session**: `.../Account/Login {Email, Password}` answers `{Token}`; the client then sends `MPAI-Session: <token>` and never the password again. `.../Account/Logout`.
- **Guessing**: each wrong password makes the guesser (the address that asks) wait longer: 1, 2, 4, 8 s; after 5 wrong ones that guesser is refused for 6 hours, even with the right password. The account's own sessions go on, and the person can enter from elsewhere: nobody locks a person out by guessing. `.../Account/AskUnlock {Email}` sends a code to the account's email; `.../Account/Unlock {Code}` lets that guesser try again at once.
- **https only**: every `/Account` and `/Private` route answers 403 over http - the local Service too.
- **Mail**: the Service sends no mail unless a sender is configured, and none is: the codes are written to `%LOCALAPPDATA%\MPAI\MAS\accounts\outbox`. A real sender needs a mailbox of the project.

- **One list with the MMM** (2026-12-03, `Apps\Accounts\AccountList.cs`): the world of the MMM reads and writes the same file; one password for both. An account the MMM made is unverified (no code was sent): it opens the MMM, and enters MPAI as a Service only after its email is proved with a code (a new password). A world started with its own `--state` folder does not share, unless `--accounts <file>` names a list.

## The private storage
- An area per App and per person (`PrivateStorage.cs`, `%LOCALAPPDATA%\MPAI\MAS\accounts\private`), outside the gallery: **ForgetOnClose does not touch it**; it is kept between sessions.
- Only **ASM** (the arrangements of the scenes) and **ACR** (the descriptors of face and voice) may keep anything. **HCI** may read the descriptors the same person registered with ACR, and nothing else.
- **250 KB per account**, all the Apps together: a write beyond is refused whole, with a message saying how much is used and how much more it needs.
- The person sees what is kept: `GET /MPAI/AIFU/Private` (with `MPAI-Session`), and deletes it: `DELETE /MPAI/AIFU/Private/{App}[/{Key}]`.

## Tests
`Test\Mpai.Aif.Tests\ThaliaAccountsTests.cs` (Group Fast): registration and its code, a code too late, wrong passwords and the waits, the 6-hour wait with a test clock, the code that unlocks, a forgotten password, one person's area against another's and against another App, the 250 KB limit, a scene arrangement found in the next session, HCI reading the same person's ACR descriptors and not another's, http refused.

## Not built yet
- Thalia's side: registering, entering with the email and password, sending `MPAI-Session`, the page that shows and deletes what is kept.
- The Module Instance given the person's area by its Controller: ASM keeps its sounds in its storage today, so it must first keep the arrangements apart from the sounds (the sounds stay on the person's PC); ACR's descriptors moved out of the gallery; HCI recognising from them instead of a gallery of its own.
- A mail sender.
