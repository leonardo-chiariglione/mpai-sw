# ASM: the grammar test again, after the fixes of 2026-12-01 (N-60, night 2026-12-02)

Report only: nothing of the AIMs or the grammar was changed. Nothing committed.

## The counts, beside those of N-59

| Verdict | N-59 (night 2026-12-01) | N-60 (night 2026-12-02) |
|---|---|---|
| DONE | 1,419 | 1,622 |
| REFUSED with a reason that holds | 20 | 97 |
| ERROR | 308 | 28 |
| Sentences (rules) | 1,747 (746) | 1,747 (746) |

## Two defects the table does not count: an "undo that" that stops the whole Module

The tool says "undo that" after each sentence that changes the names; the judge does not judge those lines. Two of them made an AIM throw; the Controller marks the AIM DEGRADED and the Module's policy (OnDegraded StopModule) stops the whole Module, so every later sentence had no answer (90 s each) until the Controller was started again:

1. **Undo of a rename of a speech segment** ("rename speech1 as x", "set the speech1's name to x", then "undo that"). Speech Object Editing throws "The Module keeps no Speech Object of that name." Where: AIMs\MMC\V2.5\SOE\SoeAimProcessor.cs line 175 - the undo puts the old Basic Speech Object back with SpeechStore.Put (SpeechStore.cs line 172), which requires that a Speech Object of the OLD name exists; after the rename only "x" exists. Seen 8 times in the run (Controller output: route\storage-2026-12-02-*.out.txt). The undo of a rename of a sound works.
2. **Undo of the deletion of a scene that exists** ("save scene x", "delete the scene called x", "undo that"). Audio Scene Editing throws "The Module keeps no such Audio Scene." Where: AIMs\CAE3\V1.0\ASE\AseAim.cs line 323 (Existing), reached from the undo recorded in AseAimProcessor.cs line 131 or 133 - the undo re-opens the deleted Scene, which is no longer kept. Reproduced on its own: repro-2026-12-02\scene-delete-undo.txt(.dump.txt) in Test\Tools\AsmGrammarTest. In the first run this stopped the Module at 01:40 (the scene x had been saved by the NamedScene group); alone, without a scene x, the 8 scene deletions are refused ("no Multimodal Scene of that name": holds).

Also seen, not counted as errors of a rule:
3. **A translation removes the original speech segment, and "undo that" does not bring it back**: after "translate speech1 english" then "undo that", the scene is empty of speech and only speech1-en is kept ("kept and not in the scene: speech1-en"); speech1 is gone. Reproduced: repro-2026-12-02\translate-undo.txt.dump.txt.
4. **"what is in the scene" right after a translation** answers "I put speech1-en where speech1 was, at x -1, y 2, z 0." (the window's own message about the translation), not the listing.
5. **A short answer to a question the window asked** ("1", "up" after "How high?" or similar): the action is done ("Done: updated speech1"), but no written answer reaches the window, which waits 90 s and says "No written answer came: say it again" (4 errors "no answer" below: rules 123, 124, 163, 169).
6. **"translate the speech1 in english"** (the full form with "the ... in") is answered "That is not a speech segment: only speech is translated." while "translate speech1 english" is done (6 errors, rules 718-747).

## How the run was made (and what differs from N-59)

- Controller built from disk: `dotnet build Apps\CAE\ASM\Controller\AsmController.csproj -o Test\Tools\AsmGrammarTest\controller-bin` (0 errors); the ASM window (Apps\CAE\ASM\Ua) rebuilt too, since it was older than the fixes. Local Controller on 127.0.0.1:5871 with storage folders of the test (route\storage-2026-12-02*). Never MPAI as a Service; nobody was using ASM.
- run\ of N-59 moved to run-2026-12-01; sentences.json made again (1,747 sentences, 746 rules; 171 and 173 none, as before).
- 00:04-01:39: run_groups.py, groups UserPoV to ModifiedScene (21 chunks, all answered).
- 01:40: the Module stopped (defect 2). The deletion chunk of that run is kept in run-2026-12-02-broken\.
- From 02:23: a new script, **run_isolated.py** (same chunks, through run_groups.py's code): it starts the local Controller itself (its output kept in route\storage-*.out.txt), cuts a chunk after each sentence whose undo stops the Module (defect 1, defect 2), starts the Controller afresh after it or whenever the Controller reports StopModule, and runs each scene deletion alone on a fresh Controller (DeletedObjects-S1..S8).
- The translations: the tool put speech1 back with "put speech1 at ..." after each translation, but speech1 no longer exists after one (defect 3): 47 later translations then had no speech1. run_groups.py now loads speech1 again after a translation of it; the translation chunk was run again (the first try kept in run-2026-12-02-broken\translate-first-try).

## Choices I made
- The verdicts are those of judge.py as it is (revised by day on 2026-12-01); I did not change the judge. Its own header below still names N-59: it is the same tool.
- The undo lines stay unjudged (as the tool was built); the two that stop the Module are reported above instead.
- run_isolated.py and the reload after a translation are changes to the test tool only, made so that one stop of the Module does not spoil every later sentence.

---

# ASM: the test made from the grammar (N-59)

Run of the night of 2026-12-02 (N-60): 1747 sentences from 746 rules of the grammar (Apps\CAE\ASM\Access\AsmApplicationContext.json, 748 Rules made by compile.py from asm-grammar.json), said to the ASM window in script mode against a local Controller of its own (never MPAI as a Service, never the user's storage). Verdicts: DONE 1622, REFUSED 97, ERROR 28.

Objects: "violin" a sound (Basic Audio Object, Audio Scene Editing), "speech1" a speech segment (Basic Speech Object, Speech Scene Editing); "none": a rule that takes no name. Each chunk starts from a known scene: both loaded, placed (violin at 1, 2, 0; speech1 at -1, 2, 0), a room of 6 by 4 m.

## Before the run: the route

A script run of the window against a Controller of its own did not answer (every read "failed: Failed", 90 s a sentence). The cause: since 2026-11-26 the server starts a Module Instance and then addresses it by the instance key; a Controller made without a Controller for each user (AsmController, and AsmControllerProcessTests that starts it) recorded the Module under its name only, so every call by the instance key found no Module and answered NotStarted. Fixed in Apps\MAS\Service\src\ControllerApiRunner.cs (StartInstance records the instance key; Stop releases the Controller's own Module). The Controller was built into Test\Tools\AsmGrammarTest\controller-bin (the running MPAI as a Service holds the Service's own bin). After the fix a sentence is answered in about 2.5 s.

Not tried: rules 171 and 173 (no sentence that their own pattern accepts could be made from it); a member of a Multimodal Scene by a name of its own (the grammar has no words for one: its Members are the members of the open Scene). The sentences are generated from the patterns: some read oddly ("is41", "bring in it is at position 1 metre") but each is accepted by the pattern of its rule. A command that brings two answers can shift an answer to the next line; the scene set-up waits after the loads for that reason.

## The table: rule x kind of object -> verdict

| Rule | Kind of command | Sentence (first) | none | sound | speech |
|---|---|---|---|---|---|
| 0 | UserPoV | move me at x 1 metre and y 2 metre and facing at 90 degree | DONE |  |  |
| 1 | UserPoV | move me at x 1 metre and y 2 metre | DONE |  |  |
| 2 | UserPoV | move me to the centre | DONE |  |  |
| 3 | UserPoV | let me listen from the centre | DONE |  |  |
| 4 | UserPoV | turn me round by 90 degree | DONE |  |  |
| 5 | UserPoV | turn me round to 90 degree | DONE |  |  |
| 6 | UserPoV | face to 90 degree | DONE |  |  |
| 7 | AddedObjects | place square room at the centre of the space the size is of 4 metre by 3 metre at and with ceiling height of 3 metre high at the centre of the space | DONE |  |  |
| 8 | AddedObjects | place square room at the centre of the space the size is of 4 metre at and with ceiling height of 3 metre high at the centre of the space | DONE |  |  |
| 9 | AddedObjects | now make the ceiling height of the room to 3 metre high | DONE |  |  |
| 10 | AddedObjects | now the ceiling height to 3 metre high | DONE |  |  |
| 11 | AddedObjects | make the room 3 metre high | DONE |  |  |
| 12 | AddedObjects | place room 4 by 3 | DONE |  |  |
| 13 | AddedObjects | place 4 by 3 room | DONE |  |  |
| 14 | AddedObjects | make the room 4 by 3 | DONE |  |  |
| 15 | AddedObjects | place square room 4 | DONE |  |  |
| 16 | MovedObjects | bring in the violin here |  | DONE | DONE |
| 17 | AddedObjects | bring in the violin here |  | DONE | DONE |
| 18 | AddedObjects | bring in the violin here |  | DONE | DONE |
| 19 | AddedObjects | bring in it here | ERROR |  |  |
| 20 | NewScene | start new scene called x | DONE |  |  |
| 21 | OpenedScene | open me the scene called x | DONE |  |  |
| 22 | OpenedScene | open me the x scene | DONE |  |  |
| 23 | NamedScene | please save it scene as x | DONE |  |  |
| 24 | NamedScene | please save it as x | DONE |  |  |
| 25 | ModifiedScene | apply the x acoustic profile to the scene | DONE |  |  |
| 26 | ModifiedScene | apply the acoustic profile x to the scene | DONE |  |  |
| 27 | ModifiedScene | apply x to the scene | ERROR |  |  |
| 28 | ModifiedScene | save the room acoustics as x | DONE |  |  |
| 29 | DeletedObjects | delete the acoustic profile x | DONE |  |  |
| 30 | MovedObjects | set the start time of the violin is 1 second 4 second |  | ERROR | ERROR |
| 31 | MovedObjects | set the end time of the violin is 4 second 1 second |  | ERROR | ERROR |
| 32 | MovedObjects | set the violin duration 1 second 4 second |  | DONE | DONE |
| 33 | MovedObjects | set the violin last start 1 second 4 second |  | ERROR | ERROR |
| 34 | MovedObjects | set the duration of the violin should be starting at 1 second and ending at 4 second |  | DONE | DONE |
| 35 | MovedObjects | set the violin to starting at 1 second and ending at 4 second |  | ERROR | ERROR |
| 36 | MovedObjects | bring in the violin by 1 a metre to the right |  | DONE | DONE |
| 37 | MovedObjects | bring in the violin to the right by 1 a metre |  | DONE | DONE |
| 38 | MovedObjects | bring in the violin by 1 a metre to the left |  | DONE | DONE |
| 39 | MovedObjects | bring in the violin to the left by 1 a metre |  | DONE | ERROR |
| 40 | MovedObjects | bring in the violin by 1 a metre to the forward |  | DONE | DONE |
| 41 | MovedObjects | bring in the violin to the forward by 1 a metre |  | DONE | DONE |
| 42 | MovedObjects | bring in the violin by 1 a metre to the back |  | DONE | DONE |
| 43 | MovedObjects | bring in the violin to the back by 1 a metre |  | DONE | DONE |
| 44 | MovedObjects | bring in the violin by 1 a metre to the up |  | DONE | DONE |
| 45 | MovedObjects | bring in the violin to the up by 1 a metre |  | DONE | DONE |
| 46 | MovedObjects | bring in the violin by 1 a metre to the down |  | DONE | DONE |
| 47 | MovedObjects | bring in the violin to the down by 1 a metre |  | DONE | DONE |
| 48 | AddedObjects | bring in the violin by 1 a metre to the right |  | DONE | DONE |
| 49 | AddedObjects | bring in the violin to the right by 1 a metre |  | DONE | DONE |
| 50 | AddedObjects | bring in the violin by 1 a metre to the left |  | DONE | DONE |
| 51 | AddedObjects | bring in the violin to the left by 1 a metre |  | DONE | DONE |
| 52 | AddedObjects | bring in the violin by 1 a metre to the forward |  | DONE | DONE |
| 53 | AddedObjects | bring in the violin to the forward by 1 a metre |  | DONE | DONE |
| 54 | AddedObjects | bring in the violin by 1 a metre to the back |  | DONE | DONE |
| 55 | AddedObjects | bring in the violin to the back by 1 a metre |  | DONE | DONE |
| 56 | AddedObjects | bring in the violin by 1 a metre to the up |  | DONE | DONE |
| 57 | AddedObjects | bring in the violin to the up by 1 a metre |  | DONE | DONE |
| 58 | AddedObjects | bring in the violin by 1 a metre to the down |  | DONE | DONE |
| 59 | AddedObjects | bring in the violin to the down by 1 a metre |  | DONE | DONE |
| 60 | AddedObjects | bring in it by 1 a metre to the right | DONE |  |  |
| 61 | AddedObjects | bring in it to the right by 1 a metre | DONE |  |  |
| 62 | AddedObjects | bring in it by 1 a metre to the left | DONE |  |  |
| 63 | AddedObjects | bring in it to the left by 1 a metre | DONE |  |  |
| 64 | AddedObjects | bring in it by 1 a metre to the forward | DONE |  |  |
| 65 | AddedObjects | bring in it to the forward by 1 a metre | DONE |  |  |
| 66 | AddedObjects | bring in it by 1 a metre to the back | DONE |  |  |
| 67 | AddedObjects | bring in it to the back by 1 a metre | DONE |  |  |
| 68 | AddedObjects | bring in it by 1 a metre to the up | DONE |  |  |
| 69 | AddedObjects | bring in it to the up by 1 a metre | DONE |  |  |
| 70 | AddedObjects | bring in it by 1 a metre to the down | DONE |  |  |
| 71 | AddedObjects | bring in it to the down by 1 a metre | DONE |  |  |
| 72 | MovedObjects | move it by 1 a metre to the right | DONE |  |  |
| 73 | MovedObjects | move it to the right by 1 a metre | DONE |  |  |
| 74 | MovedObjects | move it by 1 a metre to the left | DONE |  |  |
| 75 | MovedObjects | move it to the left by 1 a metre | DONE |  |  |
| 76 | MovedObjects | move it by 1 a metre to the forward | DONE |  |  |
| 77 | MovedObjects | move it to the forward by 1 a metre | DONE |  |  |
| 78 | MovedObjects | move it by 1 a metre to the back | DONE |  |  |
| 79 | MovedObjects | move it to the back by 1 a metre | DONE |  |  |
| 80 | MovedObjects | move it by 1 a metre to the up | DONE |  |  |
| 81 | MovedObjects | move it to the up by 1 a metre | DONE |  |  |
| 82 | MovedObjects | move it by 1 a metre to the down | DONE |  |  |
| 83 | MovedObjects | move it to the down by 1 a metre | DONE |  |  |
| 84 | MovedObjects | bring in the violin is at 1 and 2 and 0 metre |  | DONE | DONE |
| 85 | MovedObjects | bring in the violin is at x 1 metre and y 2 metre and z 0 metre |  | DONE | DONE |
| 86 | MovedObjects | bring in the violin is at x 1 metre and y 2 metre |  | DONE | DONE |
| 87 | MovedObjects | bring in the violin is at position 1 metre and 2 metre |  | DONE | DONE |
| 88 | AddedObjects | bring in the violin is at 1 and 2 and 0 metre |  | DONE | DONE |
| 89 | AddedObjects | bring in the violin is at x 1 metre and y 2 metre and z 0 metre |  | DONE | DONE |
| 90 | AddedObjects | bring in the violin is at x 1 metre and y 2 metre |  | DONE | DONE |
| 91 | AddedObjects | bring in the violin is at position 1 metre and 2 metre |  | DONE | DONE |
| 92 | AddedObjects | bring in it is at 1 and 2 and 0 metre | ERROR |  |  |
| 93 | AddedObjects | bring in it is at x 1 metre and y 2 metre and z 0 metre | ERROR |  |  |
| 94 | AddedObjects | bring in it is at x 1 metre and y 2 metre | ERROR |  |  |
| 95 | AddedObjects | bring in it is at position 1 metre and 2 metre | ERROR |  |  |
| 96 | MovedObjects | move it is at 1 and 2 and 0 metre | DONE |  |  |
| 97 | MovedObjects | move it is at x 1 metre and y 2 metre and z 0 metre | DONE |  |  |
| 98 | MovedObjects | move it is at x 1 metre and y 2 metre | DONE |  |  |
| 99 | MovedObjects | move it is at position 1 metre and 2 metre | DONE |  |  |
| 100 | MovedObjects | turn the violin to 90 degree |  | DONE | DONE |
| 101 | MovedObjects | turn it to 90 degree | DONE |  |  |
| 102 | MovedObjects | make it face me | DONE |  |  |
| 103 | MovedObjects | make the violin face me |  | DONE | DONE |
| 104 | ChangedObjects | set the level of the violin to -20 lufs |  | DONE | REFUSED |
| 105 | ChangedObjects | set the violin level to -20 lufs |  | DONE | REFUSED |
| 106 | DeletedObjects | delete the scene called x | REFUSED |  |  |
| 107 | DeletedObjects | delete the x scene | REFUSED |  |  |
| 108 | DeletedObjects | remove the scene called x | REFUSED |  |  |
| 109 | DeletedObjects | remove the x scene | REFUSED |  |  |
| 110 | RemovedObjects | remove the violin from the scene |  | DONE | DONE |
| 111 | RemovedObjects | remove the violin from the scene |  | DONE | DONE |
| 112 | DeletedObjects | delete the violin from the store |  | DONE | DONE |
| 113 | ChangedObjects | rename the violin as be x |  | DONE | DONE |
| 114 | ModifiedScene | please play it on the headphones output | DONE |  |  |
| 115 | ModifiedScene | please play it on the stereo speakers output | DONE |  |  |
| 116 | ModifiedScene | please play it on the mono output | DONE |  |  |
| 117 | ModifiedScene | please play it on the quad output | DONE |  |  |
| 118 | ModifiedScene | please play it on the 5.1 output | DONE |  |  |
| 119 | ModifiedScene | please play it on the 7.1 output | DONE |  |  |
| 120 | RevokedUserCommandID | undo that | DONE |  |  |
| 121 | DeliveredObject | play the scene | DONE |  |  |
| 122 | DeliveredObject | play the violin |  | DONE | DONE |
| 123 | MovedObjects | raise it up by 1 a metre | ERROR |  |  |
| 124 | MovedObjects | lower it down by 1 a metre | ERROR |  |  |
| 125 | MovedObjects | raise the violin up by 1 a metre |  | DONE | DONE |
| 126 | MovedObjects | lower the violin down by 1 a metre |  | DONE | DONE |
| 127 | MovedObjects | bring it closer to me by 1 a metre | DONE |  |  |
| 128 | MovedObjects | bring it farther away to me by 1 a metre | DONE |  |  |
| 129 | MovedObjects | bring the violin closer to me by 1 a metre |  | DONE | DONE |
| 130 | MovedObjects | bring the violin farther away to me by 1 a metre |  | DONE | DONE |
| 131 | MovedObjects | bring in the violin on my right |  | DONE | DONE |
| 132 | MovedObjects | bring in the violin on my left |  | DONE | DONE |
| 133 | MovedObjects | bring in the violin in front of me |  | DONE | DONE |
| 134 | MovedObjects | bring in the violin behind me |  | DONE | DONE |
| 135 | AddedObjects | bring in the violin on my right |  | DONE | DONE |
| 136 | AddedObjects | bring in the violin on my left |  | DONE | DONE |
| 137 | AddedObjects | bring in the violin in front of me |  | DONE | DONE |
| 138 | AddedObjects | bring in the violin behind me |  | DONE | DONE |
| 139 | AddedObjects | bring in it on my right | DONE |  |  |
| 140 | AddedObjects | bring in it on my left | DONE |  |  |
| 141 | AddedObjects | bring in it in front of me | DONE |  |  |
| 142 | AddedObjects | bring in it behind me | DONE |  |  |
| 143 | MovedObjects | move it on my right | DONE |  |  |
| 144 | MovedObjects | move it on my left | DONE |  |  |
| 145 | MovedObjects | move it in front of me | DONE |  |  |
| 146 | MovedObjects | move it behind me | DONE |  |  |
| 147 | MovedObjects | bring in the violin to the right |  | DONE | DONE |
| 148 | MovedObjects | bring in the violin to the left |  | DONE | DONE |
| 149 | MovedObjects | bring in the violin to the forward |  | DONE | DONE |
| 150 | MovedObjects | bring in the violin to the back |  | DONE | DONE |
| 151 | MovedObjects | bring in the violin to the up |  | DONE | DONE |
| 152 | MovedObjects | bring in the violin to the down |  | DONE | DONE |
| 153 | AddedObjects | bring in the violin to the right |  | DONE | DONE |
| 154 | AddedObjects | bring in the violin to the left |  | DONE | DONE |
| 155 | AddedObjects | bring in the violin to the forward |  | DONE | DONE |
| 156 | AddedObjects | bring in the violin to the back |  | DONE | DONE |
| 157 | AddedObjects | bring in the violin to the up |  | DONE | DONE |
| 158 | AddedObjects | bring in the violin to the down |  | DONE | DONE |
| 159 | AddedObjects | bring in it to the right | DONE |  |  |
| 160 | AddedObjects | bring in it to the left | DONE |  |  |
| 161 | AddedObjects | bring in it to the forward | DONE |  |  |
| 162 | AddedObjects | bring in it to the back | DONE |  |  |
| 163 | AddedObjects | bring in it to the up | ERROR |  |  |
| 164 | AddedObjects | bring in it to the down | DONE |  |  |
| 165 | MovedObjects | move it to the right | DONE |  |  |
| 166 | MovedObjects | move it to the left | DONE |  |  |
| 167 | MovedObjects | move it to the forward | DONE |  |  |
| 168 | MovedObjects | move it to the back | DONE |  |  |
| 169 | MovedObjects | move it to the up | ERROR |  |  |
| 170 | MovedObjects | move it to the down | DONE |  |  |
| 172 | AddedObjects | place square room 4 metre by 3 | DONE |  |  |
| 174 | AddedObjects | room is 4 metre by 3 | DONE |  |  |
| 175 | MovedObjects | set the position of the violin to x 1 metre and y 2 metre and z 0 metre |  | DONE | DONE |
| 176 | MovedObjects | set the violin's position to x 1 metre and y 2 metre and z 0 metre |  | DONE | DONE |
| 177 | MovedObjects | set the position of the violin to 1 and 2 and 0 metre |  | DONE | DONE |
| 178 | MovedObjects | set the violin's position to 1 and 2 and 0 metre |  | DONE | DONE |
| 179 | MovedObjects | set the orientation of the violin to 90 degree |  | DONE | DONE |
| 180 | MovedObjects | set the violin's orientation to 90 degree |  | DONE | DONE |
| 181 | MovedObjects | set the time of the violin to from 1 second and 3 |  | DONE | DONE |
| 182 | MovedObjects | set the violin's time to from 1 second and 3 |  | DONE | DONE |
| 183 | ChangedObjects | set the level of the violin to -20 lufs |  | DONE | REFUSED |
| 184 | ChangedObjects | set the violin's level to -20 lufs |  | DONE | REFUSED |
| 185 | ChangedObjects | set the name of the violin to x |  | DONE | DONE |
| 186 | ChangedObjects | set the violin's name to x |  | DONE | DONE |
| 187 | ChangedObjects | set the description of the violin to x |  | DONE | DONE |
| 188 | ChangedObjects | set the violin's description to x |  | DONE | DONE |
| 189 | ChangedObjects | set the device of the violin to x |  | DONE | REFUSED |
| 190 | ChangedObjects | set the violin's device to x |  | DONE | REFUSED |
| 191 | ChangedObjects | set the percept status of the violin to on |  | DONE | DONE |
| 192 | ChangedObjects | set the violin's percept status to on |  | DONE | DONE |
| 193 | ChangedObjects | set the percept status of the violin to off |  | DONE | DONE |
| 194 | ChangedObjects | set the violin's percept status to off |  | DONE | DONE |
| 195 | ChangedObjects | set the own time of the violin to from 1 second and 3 |  | DONE | DONE |
| 196 | ChangedObjects | set the violin's own time to from 1 second and 3 |  | REFUSED | DONE |
| 197 | ChangedObjects | set the point of view of the violin to x 1 metre and y 2 metre and z 0 metre |  | DONE | DONE |
| 198 | ChangedObjects | set the violin's point of view to x 1 metre and y 2 metre and z 0 metre |  | DONE | DONE |
| 199 | ChangedObjects | set the point of view of the violin to 1 and 2 and 0 metre |  | DONE | DONE |
| 200 | ChangedObjects | set the violin's point of view to 1 and 2 and 0 metre |  | DONE | DONE |
| 201 | ChangedObjects | set the parent of the violin to x |  | REFUSED | DONE |
| 202 | ChangedObjects | set the violin's parent to x |  | REFUSED | DONE |
| 203 | ModifiedObjects | set the frequency range of the violin to from 4 hz second and 3 hz |  | DONE | REFUSED |
| 204 | ModifiedObjects | set the violin's frequency range to from 4 hz second and 3 hz |  | DONE | REFUSED |
| 205 | ModifiedObjects | set the profile loudness of the violin to -20 lufs |  | DONE | REFUSED |
| 206 | ModifiedObjects | set the violin's profile loudness to -20 lufs |  | DONE | REFUSED |
| 207 | UserPoV | set my position to x 1 metre and y 2 metre | DONE |  |  |
| 208 | UserPoV | set my position to 1 and 2 metre | DONE |  |  |
| 209 | UserPoV | set my orientation to 90 degree | DONE |  |  |
| 210 | NamedScene | set the scene's name to x | DONE |  |  |
| 211 | AddedObjects | set the room size of the room to 4 metre by 3 metre by 3 metre | DONE |  |  |
| 212 | AddedObjects | set the room size of the room to 4 metre by 3 metre | DONE |  |  |
| 213 | AddedObjects | set the room ceiling height to 3 metre | DONE |  |  |
| 214 | ModifiedScene | set the wall absorption coefficient of the wall to 0.3 | DONE |  |  |
| 215 | ModifiedScene | set the wall diffusion coefficient of the wall to 0.3 | DONE |  |  |
| 216 | ModifiedScene | set the wall reverberation time of the wall to 0.8 second | DONE |  |  |
| 217 | ModifiedScene | set the wall rt 30 of the wall to 2 second | DONE |  |  |
| 218 | ModifiedScene | set the wall rt 20 of the wall to 2 second | DONE |  |  |
| 219 | ModifiedScene | set the wall early decay time of the wall to 2 second | DONE |  |  |
| 220 | ModifiedScene | set the wall reflection time of the wall to early 1 second and late 3 second | DONE |  |  |
| 221 | ModifiedScene | set the wall doppler direct sound factor of the wall to 2 | REFUSED |  |  |
| 222 | ModifiedScene | set the wall doppler indirect sound of the wall to 2 | DONE |  |  |
| 223 | ModifiedScene | remove the concrete surface from the floor west | DONE |  |  |
| 224 | ModifiedScene | take the concrete surface off the floor west | DONE |  |  |
| 225 | ModifiedScene | set the floor west material to made of the concrete surface | DONE |  |  |
| 226 | ModifiedScene | cover the floor west with the concrete | DONE |  |  |
| 227 | ModifiedScene | remove the brick surface from the floor west | DONE |  |  |
| 228 | ModifiedScene | take the brick surface off the floor west | DONE |  |  |
| 229 | ModifiedScene | set the floor west material to made of the brick surface | DONE |  |  |
| 230 | ModifiedScene | cover the floor west with the brick | DONE |  |  |
| 231 | ModifiedScene | remove the plaster surface from the floor west | DONE |  |  |
| 232 | ModifiedScene | take the plaster surface off the floor west | DONE |  |  |
| 233 | ModifiedScene | set the floor west material to made of the plaster surface | DONE |  |  |
| 234 | ModifiedScene | cover the floor west with the plaster | DONE |  |  |
| 235 | ModifiedScene | remove the glass surface from the floor west | DONE |  |  |
| 236 | ModifiedScene | take the glass surface off the floor west | DONE |  |  |
| 237 | ModifiedScene | set the floor west material to made of the glass surface | DONE |  |  |
| 238 | ModifiedScene | cover the floor west with the glass | DONE |  |  |
| 239 | ModifiedScene | remove the wood surface from the floor west | DONE |  |  |
| 240 | ModifiedScene | take the wood surface off the floor west | DONE |  |  |
| 241 | ModifiedScene | set the floor west material to made of the wood surface | DONE |  |  |
| 242 | ModifiedScene | cover the floor west with the wood | DONE |  |  |
| 243 | ModifiedScene | remove the carpet surface from the floor west | DONE |  |  |
| 244 | ModifiedScene | take the carpet surface off the floor west | DONE |  |  |
| 245 | ModifiedScene | set the floor west material to made of the carpet surface | DONE |  |  |
| 246 | ModifiedScene | cover the floor west with the carpet | DONE |  |  |
| 247 | ModifiedScene | remove the curtain surface from the floor west | DONE |  |  |
| 248 | ModifiedScene | take the curtain surface off the floor west | DONE |  |  |
| 249 | ModifiedScene | set the floor west material to made of the curtain surface | DONE |  |  |
| 250 | ModifiedScene | cover the floor west with the curtain | DONE |  |  |
| 251 | ModifiedScene | remove the foam surface from the floor west | DONE |  |  |
| 252 | ModifiedScene | take the foam surface off the floor west | DONE |  |  |
| 253 | ModifiedScene | set the floor west material to made of the foam surface | DONE |  |  |
| 254 | ModifiedScene | cover the floor west with the foam | DONE |  |  |
| 255 | ModifiedScene | set the floor west surface absorption to 90 | REFUSED |  |  |
| 256 | ModifiedScene | remove the concrete surface from the ceiling west | DONE |  |  |
| 257 | ModifiedScene | take the concrete surface off the ceiling west | DONE |  |  |
| 258 | ModifiedScene | set the ceiling west material to made of the concrete surface | DONE |  |  |
| 259 | ModifiedScene | cover the ceiling west with the concrete | DONE |  |  |
| 260 | ModifiedScene | remove the brick surface from the ceiling west | DONE |  |  |
| 261 | ModifiedScene | take the brick surface off the ceiling west | DONE |  |  |
| 262 | ModifiedScene | set the ceiling west material to made of the brick surface | DONE |  |  |
| 263 | ModifiedScene | cover the ceiling west with the brick | DONE |  |  |
| 264 | ModifiedScene | remove the plaster surface from the ceiling west | DONE |  |  |
| 265 | ModifiedScene | take the plaster surface off the ceiling west | DONE |  |  |
| 266 | ModifiedScene | set the ceiling west material to made of the plaster surface | DONE |  |  |
| 267 | ModifiedScene | cover the ceiling west with the plaster | DONE |  |  |
| 268 | ModifiedScene | remove the glass surface from the ceiling west | DONE |  |  |
| 269 | ModifiedScene | take the glass surface off the ceiling west | DONE |  |  |
| 270 | ModifiedScene | set the ceiling west material to made of the glass surface | DONE |  |  |
| 271 | ModifiedScene | cover the ceiling west with the glass | DONE |  |  |
| 272 | ModifiedScene | remove the wood surface from the ceiling west | DONE |  |  |
| 273 | ModifiedScene | take the wood surface off the ceiling west | DONE |  |  |
| 274 | ModifiedScene | set the ceiling west material to made of the wood surface | DONE |  |  |
| 275 | ModifiedScene | cover the ceiling west with the wood | DONE |  |  |
| 276 | ModifiedScene | remove the carpet surface from the ceiling west | DONE |  |  |
| 277 | ModifiedScene | take the carpet surface off the ceiling west | DONE |  |  |
| 278 | ModifiedScene | set the ceiling west material to made of the carpet surface | DONE |  |  |
| 279 | ModifiedScene | cover the ceiling west with the carpet | DONE |  |  |
| 280 | ModifiedScene | remove the curtain surface from the ceiling west | DONE |  |  |
| 281 | ModifiedScene | take the curtain surface off the ceiling west | DONE |  |  |
| 282 | ModifiedScene | set the ceiling west material to made of the curtain surface | DONE |  |  |
| 283 | ModifiedScene | cover the ceiling west with the curtain | DONE |  |  |
| 284 | ModifiedScene | remove the foam surface from the ceiling west | DONE |  |  |
| 285 | ModifiedScene | take the foam surface off the ceiling west | DONE |  |  |
| 286 | ModifiedScene | set the ceiling west material to made of the foam surface | DONE |  |  |
| 287 | ModifiedScene | cover the ceiling west with the foam | DONE |  |  |
| 288 | ModifiedScene | set the ceiling west surface absorption to 90 | REFUSED |  |  |
| 289 | ModifiedScene | remove the concrete surface from the left wall west | DONE |  |  |
| 290 | ModifiedScene | take the concrete surface off the left wall west | DONE |  |  |
| 291 | ModifiedScene | set the left wall west material to made of the concrete surface | DONE |  |  |
| 292 | ModifiedScene | cover the left wall west with the concrete | DONE |  |  |
| 293 | ModifiedScene | remove the brick surface from the left wall west | DONE |  |  |
| 294 | ModifiedScene | take the brick surface off the left wall west | DONE |  |  |
| 295 | ModifiedScene | set the left wall west material to made of the brick surface | DONE |  |  |
| 296 | ModifiedScene | cover the left wall west with the brick | DONE |  |  |
| 297 | ModifiedScene | remove the plaster surface from the left wall west | DONE |  |  |
| 298 | ModifiedScene | take the plaster surface off the left wall west | DONE |  |  |
| 299 | ModifiedScene | set the left wall west material to made of the plaster surface | DONE |  |  |
| 300 | ModifiedScene | cover the left wall west with the plaster | DONE |  |  |
| 301 | ModifiedScene | remove the glass surface from the left wall west | DONE |  |  |
| 302 | ModifiedScene | take the glass surface off the left wall west | DONE |  |  |
| 303 | ModifiedScene | set the left wall west material to made of the glass surface | DONE |  |  |
| 304 | ModifiedScene | cover the left wall west with the glass | DONE |  |  |
| 305 | ModifiedScene | remove the wood surface from the left wall west | DONE |  |  |
| 306 | ModifiedScene | take the wood surface off the left wall west | DONE |  |  |
| 307 | ModifiedScene | set the left wall west material to made of the wood surface | DONE |  |  |
| 308 | ModifiedScene | cover the left wall west with the wood | DONE |  |  |
| 309 | ModifiedScene | remove the carpet surface from the left wall west | DONE |  |  |
| 310 | ModifiedScene | take the carpet surface off the left wall west | DONE |  |  |
| 311 | ModifiedScene | set the left wall west material to made of the carpet surface | DONE |  |  |
| 312 | ModifiedScene | cover the left wall west with the carpet | DONE |  |  |
| 313 | ModifiedScene | remove the curtain surface from the left wall west | DONE |  |  |
| 314 | ModifiedScene | take the curtain surface off the left wall west | DONE |  |  |
| 315 | ModifiedScene | set the left wall west material to made of the curtain surface | DONE |  |  |
| 316 | ModifiedScene | cover the left wall west with the curtain | DONE |  |  |
| 317 | ModifiedScene | remove the foam surface from the left wall west | DONE |  |  |
| 318 | ModifiedScene | take the foam surface off the left wall west | DONE |  |  |
| 319 | ModifiedScene | set the left wall west material to made of the foam surface | DONE |  |  |
| 320 | ModifiedScene | cover the left wall west with the foam | DONE |  |  |
| 321 | ModifiedScene | set the left wall west surface absorption to 90 | REFUSED |  |  |
| 322 | ModifiedScene | remove the concrete surface from the right wall west | DONE |  |  |
| 323 | ModifiedScene | take the concrete surface off the right wall west | DONE |  |  |
| 324 | ModifiedScene | set the right wall west material to made of the concrete surface | DONE |  |  |
| 325 | ModifiedScene | cover the right wall west with the concrete | DONE |  |  |
| 326 | ModifiedScene | remove the brick surface from the right wall west | DONE |  |  |
| 327 | ModifiedScene | take the brick surface off the right wall west | DONE |  |  |
| 328 | ModifiedScene | set the right wall west material to made of the brick surface | DONE |  |  |
| 329 | ModifiedScene | cover the right wall west with the brick | DONE |  |  |
| 330 | ModifiedScene | remove the plaster surface from the right wall west | DONE |  |  |
| 331 | ModifiedScene | take the plaster surface off the right wall west | DONE |  |  |
| 332 | ModifiedScene | set the right wall west material to made of the plaster surface | DONE |  |  |
| 333 | ModifiedScene | cover the right wall west with the plaster | DONE |  |  |
| 334 | ModifiedScene | remove the glass surface from the right wall west | DONE |  |  |
| 335 | ModifiedScene | take the glass surface off the right wall west | DONE |  |  |
| 336 | ModifiedScene | set the right wall west material to made of the glass surface | DONE |  |  |
| 337 | ModifiedScene | cover the right wall west with the glass | DONE |  |  |
| 338 | ModifiedScene | remove the wood surface from the right wall west | DONE |  |  |
| 339 | ModifiedScene | take the wood surface off the right wall west | DONE |  |  |
| 340 | ModifiedScene | set the right wall west material to made of the wood surface | DONE |  |  |
| 341 | ModifiedScene | cover the right wall west with the wood | DONE |  |  |
| 342 | ModifiedScene | remove the carpet surface from the right wall west | DONE |  |  |
| 343 | ModifiedScene | take the carpet surface off the right wall west | DONE |  |  |
| 344 | ModifiedScene | set the right wall west material to made of the carpet surface | DONE |  |  |
| 345 | ModifiedScene | cover the right wall west with the carpet | DONE |  |  |
| 346 | ModifiedScene | remove the curtain surface from the right wall west | DONE |  |  |
| 347 | ModifiedScene | take the curtain surface off the right wall west | DONE |  |  |
| 348 | ModifiedScene | set the right wall west material to made of the curtain surface | DONE |  |  |
| 349 | ModifiedScene | cover the right wall west with the curtain | DONE |  |  |
| 350 | ModifiedScene | remove the foam surface from the right wall west | DONE |  |  |
| 351 | ModifiedScene | take the foam surface off the right wall west | DONE |  |  |
| 352 | ModifiedScene | set the right wall west material to made of the foam surface | DONE |  |  |
| 353 | ModifiedScene | cover the right wall west with the foam | DONE |  |  |
| 354 | ModifiedScene | set the right wall west surface absorption to 90 | REFUSED |  |  |
| 355 | ModifiedScene | remove the concrete surface from the front wall west | DONE |  |  |
| 356 | ModifiedScene | take the concrete surface off the front wall west | DONE |  |  |
| 357 | ModifiedScene | set the front wall west material to made of the concrete surface | DONE |  |  |
| 358 | ModifiedScene | cover the front wall west with the concrete | DONE |  |  |
| 359 | ModifiedScene | remove the brick surface from the front wall west | DONE |  |  |
| 360 | ModifiedScene | take the brick surface off the front wall west | DONE |  |  |
| 361 | ModifiedScene | set the front wall west material to made of the brick surface | DONE |  |  |
| 362 | ModifiedScene | cover the front wall west with the brick | DONE |  |  |
| 363 | ModifiedScene | remove the plaster surface from the front wall west | DONE |  |  |
| 364 | ModifiedScene | take the plaster surface off the front wall west | DONE |  |  |
| 365 | ModifiedScene | set the front wall west material to made of the plaster surface | DONE |  |  |
| 366 | ModifiedScene | cover the front wall west with the plaster | DONE |  |  |
| 367 | ModifiedScene | remove the glass surface from the front wall west | DONE |  |  |
| 368 | ModifiedScene | take the glass surface off the front wall west | DONE |  |  |
| 369 | ModifiedScene | set the front wall west material to made of the glass surface | DONE |  |  |
| 370 | ModifiedScene | cover the front wall west with the glass | DONE |  |  |
| 371 | ModifiedScene | remove the wood surface from the front wall west | DONE |  |  |
| 372 | ModifiedScene | take the wood surface off the front wall west | DONE |  |  |
| 373 | ModifiedScene | set the front wall west material to made of the wood surface | DONE |  |  |
| 374 | ModifiedScene | cover the front wall west with the wood | DONE |  |  |
| 375 | ModifiedScene | remove the carpet surface from the front wall west | DONE |  |  |
| 376 | ModifiedScene | take the carpet surface off the front wall west | DONE |  |  |
| 377 | ModifiedScene | set the front wall west material to made of the carpet surface | DONE |  |  |
| 378 | ModifiedScene | cover the front wall west with the carpet | DONE |  |  |
| 379 | ModifiedScene | remove the curtain surface from the front wall west | DONE |  |  |
| 380 | ModifiedScene | take the curtain surface off the front wall west | DONE |  |  |
| 381 | ModifiedScene | set the front wall west material to made of the curtain surface | DONE |  |  |
| 382 | ModifiedScene | cover the front wall west with the curtain | DONE |  |  |
| 383 | ModifiedScene | remove the foam surface from the front wall west | DONE |  |  |
| 384 | ModifiedScene | take the foam surface off the front wall west | DONE |  |  |
| 385 | ModifiedScene | set the front wall west material to made of the foam surface | DONE |  |  |
| 386 | ModifiedScene | cover the front wall west with the foam | DONE |  |  |
| 387 | ModifiedScene | set the front wall west surface absorption to 90 | REFUSED |  |  |
| 388 | ModifiedScene | remove the concrete surface from the back wall west | DONE |  |  |
| 389 | ModifiedScene | take the concrete surface off the back wall west | DONE |  |  |
| 390 | ModifiedScene | set the back wall west material to made of the concrete surface | DONE |  |  |
| 391 | ModifiedScene | cover the back wall west with the concrete | DONE |  |  |
| 392 | ModifiedScene | remove the brick surface from the back wall west | DONE |  |  |
| 393 | ModifiedScene | take the brick surface off the back wall west | DONE |  |  |
| 394 | ModifiedScene | set the back wall west material to made of the brick surface | DONE |  |  |
| 395 | ModifiedScene | cover the back wall west with the brick | DONE |  |  |
| 396 | ModifiedScene | remove the plaster surface from the back wall west | DONE |  |  |
| 397 | ModifiedScene | take the plaster surface off the back wall west | DONE |  |  |
| 398 | ModifiedScene | set the back wall west material to made of the plaster surface | DONE |  |  |
| 399 | ModifiedScene | cover the back wall west with the plaster | DONE |  |  |
| 400 | ModifiedScene | remove the glass surface from the back wall west | DONE |  |  |
| 401 | ModifiedScene | take the glass surface off the back wall west | DONE |  |  |
| 402 | ModifiedScene | set the back wall west material to made of the glass surface | DONE |  |  |
| 403 | ModifiedScene | cover the back wall west with the glass | DONE |  |  |
| 404 | ModifiedScene | remove the wood surface from the back wall west | DONE |  |  |
| 405 | ModifiedScene | take the wood surface off the back wall west | DONE |  |  |
| 406 | ModifiedScene | set the back wall west material to made of the wood surface | DONE |  |  |
| 407 | ModifiedScene | cover the back wall west with the wood | DONE |  |  |
| 408 | ModifiedScene | remove the carpet surface from the back wall west | DONE |  |  |
| 409 | ModifiedScene | take the carpet surface off the back wall west | DONE |  |  |
| 410 | ModifiedScene | set the back wall west material to made of the carpet surface | DONE |  |  |
| 411 | ModifiedScene | cover the back wall west with the carpet | DONE |  |  |
| 412 | ModifiedScene | remove the curtain surface from the back wall west | DONE |  |  |
| 413 | ModifiedScene | take the curtain surface off the back wall west | DONE |  |  |
| 414 | ModifiedScene | set the back wall west material to made of the curtain surface | DONE |  |  |
| 415 | ModifiedScene | cover the back wall west with the curtain | DONE |  |  |
| 416 | ModifiedScene | remove the foam surface from the back wall west | DONE |  |  |
| 417 | ModifiedScene | take the foam surface off the back wall west | DONE |  |  |
| 418 | ModifiedScene | set the back wall west material to made of the foam surface | DONE |  |  |
| 419 | ModifiedScene | cover the back wall west with the foam | DONE |  |  |
| 420 | ModifiedScene | set the back wall west surface absorption to 90 | REFUSED |  |  |
| 421 | ModifiedScene | remove the concrete surface from the west wall west | DONE |  |  |
| 422 | ModifiedScene | take the concrete surface off the west wall west | DONE |  |  |
| 423 | ModifiedScene | set the west wall west material to made of the concrete surface | DONE |  |  |
| 424 | ModifiedScene | cover the west wall west with the concrete | DONE |  |  |
| 425 | ModifiedScene | remove the brick surface from the west wall west | DONE |  |  |
| 426 | ModifiedScene | take the brick surface off the west wall west | DONE |  |  |
| 427 | ModifiedScene | set the west wall west material to made of the brick surface | DONE |  |  |
| 428 | ModifiedScene | cover the west wall west with the brick | DONE |  |  |
| 429 | ModifiedScene | remove the plaster surface from the west wall west | DONE |  |  |
| 430 | ModifiedScene | take the plaster surface off the west wall west | DONE |  |  |
| 431 | ModifiedScene | set the west wall west material to made of the plaster surface | DONE |  |  |
| 432 | ModifiedScene | cover the west wall west with the plaster | DONE |  |  |
| 433 | ModifiedScene | remove the glass surface from the west wall west | DONE |  |  |
| 434 | ModifiedScene | take the glass surface off the west wall west | DONE |  |  |
| 435 | ModifiedScene | set the west wall west material to made of the glass surface | DONE |  |  |
| 436 | ModifiedScene | cover the west wall west with the glass | DONE |  |  |
| 437 | ModifiedScene | remove the wood surface from the west wall west | DONE |  |  |
| 438 | ModifiedScene | take the wood surface off the west wall west | DONE |  |  |
| 439 | ModifiedScene | set the west wall west material to made of the wood surface | DONE |  |  |
| 440 | ModifiedScene | cover the west wall west with the wood | DONE |  |  |
| 441 | ModifiedScene | remove the carpet surface from the west wall west | DONE |  |  |
| 442 | ModifiedScene | take the carpet surface off the west wall west | DONE |  |  |
| 443 | ModifiedScene | set the west wall west material to made of the carpet surface | DONE |  |  |
| 444 | ModifiedScene | cover the west wall west with the carpet | DONE |  |  |
| 445 | ModifiedScene | remove the curtain surface from the west wall west | DONE |  |  |
| 446 | ModifiedScene | take the curtain surface off the west wall west | DONE |  |  |
| 447 | ModifiedScene | set the west wall west material to made of the curtain surface | DONE |  |  |
| 448 | ModifiedScene | cover the west wall west with the curtain | DONE |  |  |
| 449 | ModifiedScene | remove the foam surface from the west wall west | DONE |  |  |
| 450 | ModifiedScene | take the foam surface off the west wall west | DONE |  |  |
| 451 | ModifiedScene | set the west wall west material to made of the foam surface | DONE |  |  |
| 452 | ModifiedScene | cover the west wall west with the foam | DONE |  |  |
| 453 | ModifiedScene | set the west wall west surface absorption to 90 | REFUSED |  |  |
| 454 | ModifiedScene | remove the concrete surface from the east wall west | DONE |  |  |
| 455 | ModifiedScene | take the concrete surface off the east wall west | DONE |  |  |
| 456 | ModifiedScene | set the east wall west material to made of the concrete surface | DONE |  |  |
| 457 | ModifiedScene | cover the east wall west with the concrete | DONE |  |  |
| 458 | ModifiedScene | remove the brick surface from the east wall west | DONE |  |  |
| 459 | ModifiedScene | take the brick surface off the east wall west | DONE |  |  |
| 460 | ModifiedScene | set the east wall west material to made of the brick surface | DONE |  |  |
| 461 | ModifiedScene | cover the east wall west with the brick | DONE |  |  |
| 462 | ModifiedScene | remove the plaster surface from the east wall west | DONE |  |  |
| 463 | ModifiedScene | take the plaster surface off the east wall west | DONE |  |  |
| 464 | ModifiedScene | set the east wall west material to made of the plaster surface | DONE |  |  |
| 465 | ModifiedScene | cover the east wall west with the plaster | DONE |  |  |
| 466 | ModifiedScene | remove the glass surface from the east wall west | DONE |  |  |
| 467 | ModifiedScene | take the glass surface off the east wall west | DONE |  |  |
| 468 | ModifiedScene | set the east wall west material to made of the glass surface | DONE |  |  |
| 469 | ModifiedScene | cover the east wall west with the glass | DONE |  |  |
| 470 | ModifiedScene | remove the wood surface from the east wall west | DONE |  |  |
| 471 | ModifiedScene | take the wood surface off the east wall west | DONE |  |  |
| 472 | ModifiedScene | set the east wall west material to made of the wood surface | DONE |  |  |
| 473 | ModifiedScene | cover the east wall west with the wood | DONE |  |  |
| 474 | ModifiedScene | remove the carpet surface from the east wall west | DONE |  |  |
| 475 | ModifiedScene | take the carpet surface off the east wall west | DONE |  |  |
| 476 | ModifiedScene | set the east wall west material to made of the carpet surface | DONE |  |  |
| 477 | ModifiedScene | cover the east wall west with the carpet | DONE |  |  |
| 478 | ModifiedScene | remove the curtain surface from the east wall west | DONE |  |  |
| 479 | ModifiedScene | take the curtain surface off the east wall west | DONE |  |  |
| 480 | ModifiedScene | set the east wall west material to made of the curtain surface | DONE |  |  |
| 481 | ModifiedScene | cover the east wall west with the curtain | DONE |  |  |
| 482 | ModifiedScene | remove the foam surface from the east wall west | DONE |  |  |
| 483 | ModifiedScene | take the foam surface off the east wall west | DONE |  |  |
| 484 | ModifiedScene | set the east wall west material to made of the foam surface | DONE |  |  |
| 485 | ModifiedScene | cover the east wall west with the foam | DONE |  |  |
| 486 | ModifiedScene | set the east wall west surface absorption to 90 | REFUSED |  |  |
| 487 | ModifiedScene | remove the concrete surface from the north wall west | DONE |  |  |
| 488 | ModifiedScene | take the concrete surface off the north wall west | DONE |  |  |
| 489 | ModifiedScene | set the north wall west material to made of the concrete surface | DONE |  |  |
| 490 | ModifiedScene | cover the north wall west with the concrete | DONE |  |  |
| 491 | ModifiedScene | remove the brick surface from the north wall west | DONE |  |  |
| 492 | ModifiedScene | take the brick surface off the north wall west | DONE |  |  |
| 493 | ModifiedScene | set the north wall west material to made of the brick surface | DONE |  |  |
| 494 | ModifiedScene | cover the north wall west with the brick | DONE |  |  |
| 495 | ModifiedScene | remove the plaster surface from the north wall west | DONE |  |  |
| 496 | ModifiedScene | take the plaster surface off the north wall west | DONE |  |  |
| 497 | ModifiedScene | set the north wall west material to made of the plaster surface | DONE |  |  |
| 498 | ModifiedScene | cover the north wall west with the plaster | DONE |  |  |
| 499 | ModifiedScene | remove the glass surface from the north wall west | DONE |  |  |
| 500 | ModifiedScene | take the glass surface off the north wall west | DONE |  |  |
| 501 | ModifiedScene | set the north wall west material to made of the glass surface | DONE |  |  |
| 502 | ModifiedScene | cover the north wall west with the glass | DONE |  |  |
| 503 | ModifiedScene | remove the wood surface from the north wall west | DONE |  |  |
| 504 | ModifiedScene | take the wood surface off the north wall west | DONE |  |  |
| 505 | ModifiedScene | set the north wall west material to made of the wood surface | DONE |  |  |
| 506 | ModifiedScene | cover the north wall west with the wood | DONE |  |  |
| 507 | ModifiedScene | remove the carpet surface from the north wall west | DONE |  |  |
| 508 | ModifiedScene | take the carpet surface off the north wall west | DONE |  |  |
| 509 | ModifiedScene | set the north wall west material to made of the carpet surface | DONE |  |  |
| 510 | ModifiedScene | cover the north wall west with the carpet | DONE |  |  |
| 511 | ModifiedScene | remove the curtain surface from the north wall west | DONE |  |  |
| 512 | ModifiedScene | take the curtain surface off the north wall west | DONE |  |  |
| 513 | ModifiedScene | set the north wall west material to made of the curtain surface | DONE |  |  |
| 514 | ModifiedScene | cover the north wall west with the curtain | DONE |  |  |
| 515 | ModifiedScene | remove the foam surface from the north wall west | DONE |  |  |
| 516 | ModifiedScene | take the foam surface off the north wall west | DONE |  |  |
| 517 | ModifiedScene | set the north wall west material to made of the foam surface | DONE |  |  |
| 518 | ModifiedScene | cover the north wall west with the foam | DONE |  |  |
| 519 | ModifiedScene | set the north wall west surface absorption to 90 | REFUSED |  |  |
| 520 | ModifiedScene | remove the concrete surface from the south wall west | DONE |  |  |
| 521 | ModifiedScene | take the concrete surface off the south wall west | DONE |  |  |
| 522 | ModifiedScene | set the south wall west material to made of the concrete surface | DONE |  |  |
| 523 | ModifiedScene | cover the south wall west with the concrete | DONE |  |  |
| 524 | ModifiedScene | remove the brick surface from the south wall west | DONE |  |  |
| 525 | ModifiedScene | take the brick surface off the south wall west | DONE |  |  |
| 526 | ModifiedScene | set the south wall west material to made of the brick surface | DONE |  |  |
| 527 | ModifiedScene | cover the south wall west with the brick | DONE |  |  |
| 528 | ModifiedScene | remove the plaster surface from the south wall west | DONE |  |  |
| 529 | ModifiedScene | take the plaster surface off the south wall west | DONE |  |  |
| 530 | ModifiedScene | set the south wall west material to made of the plaster surface | DONE |  |  |
| 531 | ModifiedScene | cover the south wall west with the plaster | DONE |  |  |
| 532 | ModifiedScene | remove the glass surface from the south wall west | DONE |  |  |
| 533 | ModifiedScene | take the glass surface off the south wall west | DONE |  |  |
| 534 | ModifiedScene | set the south wall west material to made of the glass surface | DONE |  |  |
| 535 | ModifiedScene | cover the south wall west with the glass | DONE |  |  |
| 536 | ModifiedScene | remove the wood surface from the south wall west | DONE |  |  |
| 537 | ModifiedScene | take the wood surface off the south wall west | DONE |  |  |
| 538 | ModifiedScene | set the south wall west material to made of the wood surface | DONE |  |  |
| 539 | ModifiedScene | cover the south wall west with the wood | DONE |  |  |
| 540 | ModifiedScene | remove the carpet surface from the south wall west | DONE |  |  |
| 541 | ModifiedScene | take the carpet surface off the south wall west | DONE |  |  |
| 542 | ModifiedScene | set the south wall west material to made of the carpet surface | DONE |  |  |
| 543 | ModifiedScene | cover the south wall west with the carpet | DONE |  |  |
| 544 | ModifiedScene | remove the curtain surface from the south wall west | DONE |  |  |
| 545 | ModifiedScene | take the curtain surface off the south wall west | DONE |  |  |
| 546 | ModifiedScene | set the south wall west material to made of the curtain surface | DONE |  |  |
| 547 | ModifiedScene | cover the south wall west with the curtain | DONE |  |  |
| 548 | ModifiedScene | remove the foam surface from the south wall west | DONE |  |  |
| 549 | ModifiedScene | take the foam surface off the south wall west | DONE |  |  |
| 550 | ModifiedScene | set the south wall west material to made of the foam surface | DONE |  |  |
| 551 | ModifiedScene | cover the south wall west with the foam | DONE |  |  |
| 552 | ModifiedScene | set the south wall west surface absorption to 90 | REFUSED |  |  |
| 553 | ModifiedScene | remove the concrete surface from the walls west | DONE |  |  |
| 554 | ModifiedScene | take the concrete surface off the walls west | DONE |  |  |
| 555 | ModifiedScene | set the walls west material to made of the concrete surface | DONE |  |  |
| 556 | ModifiedScene | cover the walls west with the concrete | DONE |  |  |
| 557 | ModifiedScene | remove the brick surface from the walls west | DONE |  |  |
| 558 | ModifiedScene | take the brick surface off the walls west | DONE |  |  |
| 559 | ModifiedScene | set the walls west material to made of the brick surface | DONE |  |  |
| 560 | ModifiedScene | cover the walls west with the brick | DONE |  |  |
| 561 | ModifiedScene | remove the plaster surface from the walls west | DONE |  |  |
| 562 | ModifiedScene | take the plaster surface off the walls west | DONE |  |  |
| 563 | ModifiedScene | set the walls west material to made of the plaster surface | DONE |  |  |
| 564 | ModifiedScene | cover the walls west with the plaster | DONE |  |  |
| 565 | ModifiedScene | remove the glass surface from the walls west | DONE |  |  |
| 566 | ModifiedScene | take the glass surface off the walls west | DONE |  |  |
| 567 | ModifiedScene | set the walls west material to made of the glass surface | DONE |  |  |
| 568 | ModifiedScene | cover the walls west with the glass | DONE |  |  |
| 569 | ModifiedScene | remove the wood surface from the walls west | DONE |  |  |
| 570 | ModifiedScene | take the wood surface off the walls west | DONE |  |  |
| 571 | ModifiedScene | set the walls west material to made of the wood surface | DONE |  |  |
| 572 | ModifiedScene | cover the walls west with the wood | DONE |  |  |
| 573 | ModifiedScene | remove the carpet surface from the walls west | DONE |  |  |
| 574 | ModifiedScene | take the carpet surface off the walls west | DONE |  |  |
| 575 | ModifiedScene | set the walls west material to made of the carpet surface | DONE |  |  |
| 576 | ModifiedScene | cover the walls west with the carpet | DONE |  |  |
| 577 | ModifiedScene | remove the curtain surface from the walls west | DONE |  |  |
| 578 | ModifiedScene | take the curtain surface off the walls west | DONE |  |  |
| 579 | ModifiedScene | set the walls west material to made of the curtain surface | DONE |  |  |
| 580 | ModifiedScene | cover the walls west with the curtain | DONE |  |  |
| 581 | ModifiedScene | remove the foam surface from the walls west | DONE |  |  |
| 582 | ModifiedScene | take the foam surface off the walls west | DONE |  |  |
| 583 | ModifiedScene | set the walls west material to made of the foam surface | DONE |  |  |
| 584 | ModifiedScene | cover the walls west with the foam | DONE |  |  |
| 585 | ModifiedScene | set the walls west surface absorption to 90 | REFUSED |  |  |
| 586 | ModifiedScene | remove the concrete surface from the wall left west | DONE |  |  |
| 587 | ModifiedScene | take the concrete surface off the wall left west | DONE |  |  |
| 588 | ModifiedScene | set the wall left west material to made of the concrete surface | DONE |  |  |
| 589 | ModifiedScene | cover the wall left west with the concrete | DONE |  |  |
| 590 | ModifiedScene | remove the brick surface from the wall left west | DONE |  |  |
| 591 | ModifiedScene | take the brick surface off the wall left west | DONE |  |  |
| 592 | ModifiedScene | set the wall left west material to made of the brick surface | DONE |  |  |
| 593 | ModifiedScene | cover the wall left west with the brick | DONE |  |  |
| 594 | ModifiedScene | remove the plaster surface from the wall left west | DONE |  |  |
| 595 | ModifiedScene | take the plaster surface off the wall left west | DONE |  |  |
| 596 | ModifiedScene | set the wall left west material to made of the plaster surface | DONE |  |  |
| 597 | ModifiedScene | cover the wall left west with the plaster | DONE |  |  |
| 598 | ModifiedScene | remove the glass surface from the wall left west | DONE |  |  |
| 599 | ModifiedScene | take the glass surface off the wall left west | DONE |  |  |
| 600 | ModifiedScene | set the wall left west material to made of the glass surface | DONE |  |  |
| 601 | ModifiedScene | cover the wall left west with the glass | DONE |  |  |
| 602 | ModifiedScene | remove the wood surface from the wall left west | DONE |  |  |
| 603 | ModifiedScene | take the wood surface off the wall left west | DONE |  |  |
| 604 | ModifiedScene | set the wall left west material to made of the wood surface | DONE |  |  |
| 605 | ModifiedScene | cover the wall left west with the wood | DONE |  |  |
| 606 | ModifiedScene | remove the carpet surface from the wall left west | DONE |  |  |
| 607 | ModifiedScene | take the carpet surface off the wall left west | DONE |  |  |
| 608 | ModifiedScene | set the wall left west material to made of the carpet surface | DONE |  |  |
| 609 | ModifiedScene | cover the wall left west with the carpet | DONE |  |  |
| 610 | ModifiedScene | remove the curtain surface from the wall left west | DONE |  |  |
| 611 | ModifiedScene | take the curtain surface off the wall left west | DONE |  |  |
| 612 | ModifiedScene | set the wall left west material to made of the curtain surface | DONE |  |  |
| 613 | ModifiedScene | cover the wall left west with the curtain | DONE |  |  |
| 614 | ModifiedScene | remove the foam surface from the wall left west | DONE |  |  |
| 615 | ModifiedScene | take the foam surface off the wall left west | DONE |  |  |
| 616 | ModifiedScene | set the wall left west material to made of the foam surface | DONE |  |  |
| 617 | ModifiedScene | cover the wall left west with the foam | DONE |  |  |
| 618 | ModifiedScene | set the wall left west surface absorption to 90 | REFUSED |  |  |
| 619 | ModifiedScene | remove the concrete surface from the wall right west | DONE |  |  |
| 620 | ModifiedScene | take the concrete surface off the wall right west | DONE |  |  |
| 621 | ModifiedScene | set the wall right west material to made of the concrete surface | DONE |  |  |
| 622 | ModifiedScene | cover the wall right west with the concrete | DONE |  |  |
| 623 | ModifiedScene | remove the brick surface from the wall right west | DONE |  |  |
| 624 | ModifiedScene | take the brick surface off the wall right west | DONE |  |  |
| 625 | ModifiedScene | set the wall right west material to made of the brick surface | DONE |  |  |
| 626 | ModifiedScene | cover the wall right west with the brick | DONE |  |  |
| 627 | ModifiedScene | remove the plaster surface from the wall right west | DONE |  |  |
| 628 | ModifiedScene | take the plaster surface off the wall right west | DONE |  |  |
| 629 | ModifiedScene | set the wall right west material to made of the plaster surface | DONE |  |  |
| 630 | ModifiedScene | cover the wall right west with the plaster | DONE |  |  |
| 631 | ModifiedScene | remove the glass surface from the wall right west | DONE |  |  |
| 632 | ModifiedScene | take the glass surface off the wall right west | DONE |  |  |
| 633 | ModifiedScene | set the wall right west material to made of the glass surface | DONE |  |  |
| 634 | ModifiedScene | cover the wall right west with the glass | DONE |  |  |
| 635 | ModifiedScene | remove the wood surface from the wall right west | DONE |  |  |
| 636 | ModifiedScene | take the wood surface off the wall right west | DONE |  |  |
| 637 | ModifiedScene | set the wall right west material to made of the wood surface | DONE |  |  |
| 638 | ModifiedScene | cover the wall right west with the wood | DONE |  |  |
| 639 | ModifiedScene | remove the carpet surface from the wall right west | DONE |  |  |
| 640 | ModifiedScene | take the carpet surface off the wall right west | DONE |  |  |
| 641 | ModifiedScene | set the wall right west material to made of the carpet surface | DONE |  |  |
| 642 | ModifiedScene | cover the wall right west with the carpet | DONE |  |  |
| 643 | ModifiedScene | remove the curtain surface from the wall right west | DONE |  |  |
| 644 | ModifiedScene | take the curtain surface off the wall right west | DONE |  |  |
| 645 | ModifiedScene | set the wall right west material to made of the curtain surface | DONE |  |  |
| 646 | ModifiedScene | cover the wall right west with the curtain | DONE |  |  |
| 647 | ModifiedScene | remove the foam surface from the wall right west | DONE |  |  |
| 648 | ModifiedScene | take the foam surface off the wall right west | DONE |  |  |
| 649 | ModifiedScene | set the wall right west material to made of the foam surface | DONE |  |  |
| 650 | ModifiedScene | cover the wall right west with the foam | DONE |  |  |
| 651 | ModifiedScene | set the wall right west surface absorption to 90 | REFUSED |  |  |
| 652 | ModifiedScene | remove the concrete surface from the wall front west | DONE |  |  |
| 653 | ModifiedScene | take the concrete surface off the wall front west | DONE |  |  |
| 654 | ModifiedScene | set the wall front west material to made of the concrete surface | DONE |  |  |
| 655 | ModifiedScene | cover the wall front west with the concrete | DONE |  |  |
| 656 | ModifiedScene | remove the brick surface from the wall front west | DONE |  |  |
| 657 | ModifiedScene | take the brick surface off the wall front west | DONE |  |  |
| 658 | ModifiedScene | set the wall front west material to made of the brick surface | DONE |  |  |
| 659 | ModifiedScene | cover the wall front west with the brick | DONE |  |  |
| 660 | ModifiedScene | remove the plaster surface from the wall front west | DONE |  |  |
| 661 | ModifiedScene | take the plaster surface off the wall front west | DONE |  |  |
| 662 | ModifiedScene | set the wall front west material to made of the plaster surface | DONE |  |  |
| 663 | ModifiedScene | cover the wall front west with the plaster | DONE |  |  |
| 664 | ModifiedScene | remove the glass surface from the wall front west | DONE |  |  |
| 665 | ModifiedScene | take the glass surface off the wall front west | DONE |  |  |
| 666 | ModifiedScene | set the wall front west material to made of the glass surface | DONE |  |  |
| 667 | ModifiedScene | cover the wall front west with the glass | DONE |  |  |
| 668 | ModifiedScene | remove the wood surface from the wall front west | DONE |  |  |
| 669 | ModifiedScene | take the wood surface off the wall front west | DONE |  |  |
| 670 | ModifiedScene | set the wall front west material to made of the wood surface | DONE |  |  |
| 671 | ModifiedScene | cover the wall front west with the wood | DONE |  |  |
| 672 | ModifiedScene | remove the carpet surface from the wall front west | DONE |  |  |
| 673 | ModifiedScene | take the carpet surface off the wall front west | DONE |  |  |
| 674 | ModifiedScene | set the wall front west material to made of the carpet surface | DONE |  |  |
| 675 | ModifiedScene | cover the wall front west with the carpet | DONE |  |  |
| 676 | ModifiedScene | remove the curtain surface from the wall front west | DONE |  |  |
| 677 | ModifiedScene | take the curtain surface off the wall front west | DONE |  |  |
| 678 | ModifiedScene | set the wall front west material to made of the curtain surface | DONE |  |  |
| 679 | ModifiedScene | cover the wall front west with the curtain | DONE |  |  |
| 680 | ModifiedScene | remove the foam surface from the wall front west | DONE |  |  |
| 681 | ModifiedScene | take the foam surface off the wall front west | DONE |  |  |
| 682 | ModifiedScene | set the wall front west material to made of the foam surface | DONE |  |  |
| 683 | ModifiedScene | cover the wall front west with the foam | DONE |  |  |
| 684 | ModifiedScene | set the wall front west surface absorption to 90 | REFUSED |  |  |
| 685 | ModifiedScene | remove the concrete surface from the wall back west | DONE |  |  |
| 686 | ModifiedScene | take the concrete surface off the wall back west | DONE |  |  |
| 687 | ModifiedScene | set the wall back west material to made of the concrete surface | DONE |  |  |
| 688 | ModifiedScene | cover the wall back west with the concrete | DONE |  |  |
| 689 | ModifiedScene | remove the brick surface from the wall back west | DONE |  |  |
| 690 | ModifiedScene | take the brick surface off the wall back west | DONE |  |  |
| 691 | ModifiedScene | set the wall back west material to made of the brick surface | DONE |  |  |
| 692 | ModifiedScene | cover the wall back west with the brick | DONE |  |  |
| 693 | ModifiedScene | remove the plaster surface from the wall back west | DONE |  |  |
| 694 | ModifiedScene | take the plaster surface off the wall back west | DONE |  |  |
| 695 | ModifiedScene | set the wall back west material to made of the plaster surface | DONE |  |  |
| 696 | ModifiedScene | cover the wall back west with the plaster | DONE |  |  |
| 697 | ModifiedScene | remove the glass surface from the wall back west | DONE |  |  |
| 698 | ModifiedScene | take the glass surface off the wall back west | DONE |  |  |
| 699 | ModifiedScene | set the wall back west material to made of the glass surface | DONE |  |  |
| 700 | ModifiedScene | cover the wall back west with the glass | DONE |  |  |
| 701 | ModifiedScene | remove the wood surface from the wall back west | DONE |  |  |
| 702 | ModifiedScene | take the wood surface off the wall back west | DONE |  |  |
| 703 | ModifiedScene | set the wall back west material to made of the wood surface | DONE |  |  |
| 704 | ModifiedScene | cover the wall back west with the wood | DONE |  |  |
| 705 | ModifiedScene | remove the carpet surface from the wall back west | DONE |  |  |
| 706 | ModifiedScene | take the carpet surface off the wall back west | DONE |  |  |
| 707 | ModifiedScene | set the wall back west material to made of the carpet surface | DONE |  |  |
| 708 | ModifiedScene | cover the wall back west with the carpet | DONE |  |  |
| 709 | ModifiedScene | remove the curtain surface from the wall back west | DONE |  |  |
| 710 | ModifiedScene | take the curtain surface off the wall back west | DONE |  |  |
| 711 | ModifiedScene | set the wall back west material to made of the curtain surface | DONE |  |  |
| 712 | ModifiedScene | cover the wall back west with the curtain | DONE |  |  |
| 713 | ModifiedScene | remove the foam surface from the wall back west | DONE |  |  |
| 714 | ModifiedScene | take the foam surface off the wall back west | DONE |  |  |
| 715 | ModifiedScene | set the wall back west material to made of the foam surface | DONE |  |  |
| 716 | ModifiedScene | cover the wall back west with the foam | DONE |  |  |
| 717 | ModifiedScene | set the wall back west surface absorption to 90 | REFUSED |  |  |
| 718 | TranslatedObjects | translate the violin in english |  | REFUSED | DONE |
| 719 | TranslatedObjects | translate english the violin |  | REFUSED | DONE |
| 720 | TranslatedObjects | translate it in english | DONE |  |  |
| 721 | TranslatedObjects | translate the violin in english |  | REFUSED | ERROR |
| 722 | TranslatedObjects | translate english the violin |  | REFUSED | DONE |
| 723 | TranslatedObjects | translate the violin in french |  | REFUSED | DONE |
| 724 | TranslatedObjects | translate french the violin |  | REFUSED | DONE |
| 725 | TranslatedObjects | translate it in french | DONE |  |  |
| 726 | TranslatedObjects | translate the violin in french |  | REFUSED | ERROR |
| 727 | TranslatedObjects | translate french the violin |  | REFUSED | DONE |
| 728 | TranslatedObjects | translate the violin in german |  | REFUSED | DONE |
| 729 | TranslatedObjects | translate german the violin |  | REFUSED | DONE |
| 730 | TranslatedObjects | translate it in german | DONE |  |  |
| 731 | TranslatedObjects | translate the violin in german |  | REFUSED | ERROR |
| 732 | TranslatedObjects | translate german the violin |  | REFUSED | DONE |
| 733 | TranslatedObjects | translate the violin in spanish |  | REFUSED | DONE |
| 734 | TranslatedObjects | translate spanish the violin |  | REFUSED | DONE |
| 735 | TranslatedObjects | translate it in spanish | DONE |  |  |
| 736 | TranslatedObjects | translate the violin in spanish |  | REFUSED | ERROR |
| 737 | TranslatedObjects | translate spanish the violin |  | REFUSED | DONE |
| 738 | TranslatedObjects | translate the violin in portuguese |  | REFUSED | DONE |
| 739 | TranslatedObjects | translate portuguese the violin |  | REFUSED | DONE |
| 740 | TranslatedObjects | translate it in portuguese | DONE |  |  |
| 741 | TranslatedObjects | translate the violin in portuguese |  | REFUSED | ERROR |
| 742 | TranslatedObjects | translate portuguese the violin |  | REFUSED | DONE |
| 743 | TranslatedObjects | translate the violin in italian |  | REFUSED | DONE |
| 744 | TranslatedObjects | translate italian the violin |  | REFUSED | DONE |
| 745 | TranslatedObjects | translate it in italian | DONE |  |  |
| 746 | TranslatedObjects | translate the violin in italian |  | REFUSED | ERROR |
| 747 | TranslatedObjects | translate italian the violin |  | REFUSED | DONE |

## The refusals and their reasons

| Times | Answer (the reason) |
|---|---|
| 47 | holds: a sound is not speech, and only speech is translated (answer: That is not a speech segment: only speech is translated.) |
| 15 | holds: the value the sentence gives is outside what the schema allows, and the answer says which and why (answer: I understood, but that value cannot be used - fraction: 90 should be at most 1.) |
| 8 | holds: a Basic Speech Object has no Level, DeviceID, Audio Qualifier or Acoustic Profile (answer: Level is not a feature of a Basic Speech Object.) |
| 8 | holds: there is no scene named x (only Multimodal Scene Editing says so, for its own kind of scene) (answer: I could not do that: the Module keeps no Multimodal Scene of that name.) |
| 8 | I could not do that: what an Object is like is its Object Editing's. (answer: I could not do that: what an Object is like is its Object Editing's.) |
| 4 | holds: a Basic Speech Object has no Level, DeviceID, Audio Qualifier or Acoustic Profile (answer: DeviceID is not a feature of a Basic Speech Object.) |
| 4 | ParentAudioObjectIDs is not a feature of a Basic Audio Object (it is of an Audio Object). (answer: ParentAudioObjectIDs is not a feature of a Basic Audio Object (it is of an Audio Object).) |
| 2 | holds: the value the sentence gives is outside what the schema allows, and the answer says which and why (answer: I understood, but that value cannot be used - direct sound factor: 2 should be at most 1.) |
| 1 | DeviceID is not a feature of a Basic Speech Object. (answer: DeviceID is not a feature of a Basic Speech Object.) |

## Where each kind of error comes from

| Kind of error | Times | Where it comes from |
|---|---|---|
| asked back for what the sentence says (the rule gives the command) | 15 | No rule matched in the JSON Interface, which then answers with the Asks of the guide (AIMs\MMC\V2.5\JSI\JsiAimProcessor.cs, about line 425: PatternQuestion, then guide.Asks by words; the Asks are in Apps\CAE\ASM\Grammar\asm-context.base.json, compiled into AsmApplicationContext.json). For "speech1" the rule did not match because a rule about a member takes a name of the set Members, and the JSON Interface fills Members from the listing of the Audio Scene only (the window log: "Members":[{"ObjectID":"violin"...}]): a speech segment is never a member, so moving, placing or timing it falls to the questions. For a sound, the rules about time ("start of violin is 14") are answered by the Ask "When does it end?" although the rule gives a start alone. |
| the reason does not hold: speech1 is a speech segment | 6 | see the log lines of each error below |
| no answer | 4 | No answer within 90 s (see the log lines below). |
| a sentence of the grammar not understood | 3 | The pattern of the rule accepts the sentence, the JSON Interface does not match it: JsiAimProcessor.cs DidNotUnderstand (line ~301). Seen with a speech segment (its name is not in the set the rule takes, see the first row), with short forms that need an object waiting ("here", "at 1 2") and with words the interface reads differently ("play 5x1", "doppler direct sound factor 2", "absorption to 90"). |

## The errors (28)

### Rule 19 (AddedObjects, none): a sentence of the grammar not understood
- Sentence: `here`
- Answer: I did not understand "here". Try: put the speech1 at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": [0, 0, 0]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
00:07:33.713  [window] the window says: I put violin at the centre. Drag it, or tell me where.
00:07:38.259  [device giving CAE-UCM-V1.0] 0a6c5401 RQ {"AcquiredObject":{"Header":"OSD-BSO-V1.5","BasicSpeechObjectID":"speech1","BasicSpeechObjectTime":{"Header":"OSD-STM-V1.5","SimpleTimeID":"d867e9f7-aa48-427b-88f9-8c2834e69ed8","SimpleTimeData":[{"FlagsByte":1,"StartTime":1796166458.258,"EndTime":1796166458.258,"AccuracyMode":"single","AccuracyPlusMinus":0,"TimeType":true,"TimeUnit":"00"}]},"Data":"UklGRpjUAgBXQVZFZm10IBAAAAABAAEAIlYAAESsAAACABAAZGF0YXTUAgD6/wIAAQAAAPv/AAD4//v/\u002B/8CAAYAAAD///3//v8BAAAABQAIAAcAAwAHAAAABgAEAAQABgAEAAQA/v8FAAEA/v8HAAQAAAD7/wAA//8GAAIACQAJAAQAAQAKAAEACAAIAPv/AAAFAAkABAAEAP3//v8RAAkA/f8CAAgAEgAGAAUACgABAAQABwABAAgAAgAHAAkABgAQAAkABAAIAAgACQAGAA8ABgAIAAwAAgACAAYACAANAAoACQAEAAYABAACAAEAAAADAP//AwAHAA0ADQD//wQABwAPAAAACAAFAAYA/P/\u002B/wAAAAAHAAAAAQAAAAgABQAHAAgACAAIAAQABgADAAMAAwADAAsABgAAAPv/CgAIAPf/AwACAAUAAgAFAPv/\u002B/8KAAsA\u002Bf///wcABQASAAoA\u002B/8CAAQAAgACAAEAAAD//wEAAAAFAAgABAAGAAYABQACAAMAAgABAAEABwAGAAgABwADAAMABQD//wEAAQABAPz/AQD\u002B//v////6/wAAAAD2//b/9f/4//n/9//5//7/AQAHAAAAAgD8//j//f////7/9/8OAAUAAAAFAAAAAgACAA4AAgAGAPj/7//8//7/9//9//3/\u002B/8EAAUAAQABAAsA//8KAAcA9P/9//X/\u002BP8AAP///v8AAP7///8AAPv/\u002B//7//b//P8HAAcABgAGAA8AAwADAAAA\u002Bv8CAAIACgAAAAMABQABAAQAAAADAAEAAAAHAAUABwAHAAcACAAKAAoACwAMAAoACwAJAAwADQANAA0ACQAKAAYACwAHAAcACQAJAAwADQAMAAgABwAJAAoABgAHAAcACAAEAAcABQAEAAMAAgAHAAQACQAGAAsADAALAAcACQAKAAcABgAGAAcABwAGAAcABgAFAAkACwABAAEABQAEAAIAAAACAAMAAgADAAQABAADAAEAAQAAAAMAAwAGAAcABgAKAAsADgALAAUAAgADAAAABgAGAAYACgALAAUAAwAFAAUAAgAEAAQABAAFAAUABwAFAAUABgAFAAUAAQAKAAcABwAAAAAAAQAEAAQABwAMAAcABgABAAMA//8IAAQA/P/9/wIACAAAAAUAAgAGAP//AgADAAUACAAHAAcABwAHAAYAAAAGAAcAAQAJAAkAAAD///T/7v///wAAAwAFAAMAAgAAAAIAAwAEAAMABAAGAAUAAAD//wgABgAEAAsACAAOAA0ACwAGAAgACAAJAP3//f8GAAwABAAFAAEAAgAEAAUABgAHAAoABgAAAAQACAACAAcABQAFAAUAAAD\u002B//3//////wUACAAHAAYACAAHAAUABgAGAAQAAAAFAAgABgAHAAcACAAHAAYABAALAAcACgAFAAAA/f/3/wQAAAACAAMA6v/y/xIAFQACAAQACQAFAAAA//8AAAIAAAACAPv//f//////AQD8//j/\u002B/8CAAAA/v/9//7/AAACAAQAAwAHAAYAAgABAAMABgACAAIAAgAHAAgAAQAGAAQACwADAAYACAAKAAQABgAFAAQAAwADAAUAAwAFAAQABAAAAAQAAAD//wcADgAQABEADgAGAAgADgAMAAUAAgAGAAUABAAGAAYABQAAAAMABAADAAAAAgAEAAcAAAABAAYABgAGAAkAAQADAAgABAAFAAEAAAD8//z//f8AAP7//v///wEAAwAEAAcABgAEAAMABwAFAAgAAwAFAAUABAADAAQAAwAEAAYABAAGAAYABgAHAAkACgAGAA0ACwALAAgAAgAHAAgACQAGAAUABAAAAAEAEAALAAwADgALABEACwANAAYACgAGAAgADwANAA0ACAAOAA4ACwAPAAQABwAPABEADAD\u002B/wkADQD8/wIABwAHAAAABQAEAAQABgAEAAoADQAPABEADQAKAAgACAADAAYAAwANAAoAAwADAAgADAAHAAEA\u002BP8IAA0AAgAGABAACAAEAAMA///9/wEA/v/\u002B/wUA//8FAAcABAAAAAcABwANAAQAAgABAAAABAABAAcABgAEAAEAAwACAAMABAADAAMAAAABAAQAAAAAAP///////wAABwAGAAsACwAKAAgACAAAAAQAAAAAAAAA/P8BAPz/\u002B/8AAAIAAQACAAAAAAABAAYAAwACAAYABAADAAYABwAEAAkAAQABAAAA\u002B//\u002B//z/BAABAAQAAwACAAIAAQADAAEAAgAHAAYABAADAAMABQADAAQABAAHAAUAAwAEAAYAAQAEAAQABwABAAIAAAACAPr/9v/7//j/CwAHAAAABQANAAsADAAQAAQABQAHAAoABAAFAAYABQAAAAAAAAABAPv/\u002B///////BAD9/wkACAAGAAkA\u002B//5/wQACAAFAAkAAgAFAAAABAAEAAUAAgAHAAIAAgAIAAYA\u002Bf////v///8EAAAABAACAAkABgAFAAAAAAD8//n/\u002Bv/6//z//f////v////4/wAA//8AAAAA\u002B/8AA...
00:07:38.259  [status] Sent: speech1.
00:07:38.274  [device SpeechReport] delivered CAE-UCM-V1.0: 0a6c5401 RS {"Outcome":"Done","Actions":[{"Action":"AcquiredObject","ObjectID":"speech1","Outcome":"Done"}]}
00:07:38.274  [window] speech segment speech1: Loaded speech1.
00:07:38.274  [window] the sound speech1 is placed at the centre
00:07:38.274  [window] the window says: I put speech1 at the centre. Drag it, or tell me where. To translate it, say: translate speech1 into French.
00:07:38.281  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
00:07:38.282  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
00:07:42.869  [window] Enter pressed, text: what is in the scene
00:07:42.872  [status] Thinking...
00:07:42.872  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"1da9eb94-738a-42d4-bf50-a93a6b2560b5","BasicTextData":[{"Data":"what is in...
00:07:42.895  [device SpeechSceneRep] delivered CAE-UCM-V1.0: a9b09ec0-f5ee-4a7c-916f-9cd4db90c3c5 RS {"Outcome":"Done","Actions":[{"Action":"ListedObjects","Outcome":"Done"}],"ListedObjects":[]}
00:07:42.900  [device SpeechReport] delivered CAE-UCM-V1.0: a9b09ec0-f5ee-4a7c-916f-9cd4db90c3c5 RS {"Outcome":"Done","Actions":[{"Action":"ListedObjects","Outcome":"Done"}],"ListedObjects":[{"ObjectID":"speech1","Kind":"Basic Speech Object","Duration":4.205442,"ChildCount":0,"Version":1}]}
00:07:42.908  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
```

### Rule 92 (AddedObjects, none): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in it is at 1 and 2 and 0 metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
00:13:22.564  [window] Enter pressed, text: bring in it is at 1 and 2 and 0 metre
00:13:22.565  [status] Thinking...
00:13:22.565  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"ae129454-972f-4da6-9099-e8ce5937c6d4","BasicTextData":[{"Data":"bring in i...
00:13:22.684  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"3d76d8c4-a940-45a0-adae-03fbdc3e60e7","BasicTextData":[{"Data":"Where do y...
00:13:22.684  [window] answer shown (and to be spoken): Where do you want to put it? For example: x 2, y 1.
00:13:22.684  [status] Ready.
00:13:22.965  [device ReplySpeech] delivered OSD-BSO-V1.5: {"Header":"OSD-BSO-V1.5","BasicSpeechObjectID":"425e9e58-3577-4eba-bb9d-1f12e389f9f8","BasicSpeechObjectTime":{"Header":...
00:13:22.966  [window] text mode: the answer is written, not said
```

### Rule 93 (AddedObjects, none): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in it is at x 1 metre and y 2 metre and z 0 metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
00:13:27.102  [window] Enter pressed, text: bring in it is at x 1 metre and y 2 metre and z 0 metre
00:13:27.103  [status] Thinking...
00:13:27.103  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"fcf3ddda-f690-4c3b-a281-7abcc2793a35","BasicTextData":[{"Data":"bring in i...
00:13:27.201  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"ce02e0db-a6c0-4412-bf6c-b40ea1f86f40","BasicTextData":[{"Data":"Where do y...
00:13:27.201  [window] answer shown (and to be spoken): Where do you want to put it? For example: x 2, y 1.
00:13:27.201  [status] Ready.
00:13:27.473  [device ReplySpeech] delivered OSD-BSO-V1.5: {"Header":"OSD-BSO-V1.5","BasicSpeechObjectID":"5c7be1a7-72b8-4b8d-9f11-c69060b6b0cf","BasicSpeechObjectTime":{"Header":...
00:13:27.473  [window] text mode: the answer is written, not said
```

### Rule 94 (AddedObjects, none): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in it is at x 1 metre and y 2 metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", 0]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
00:13:27.102  [window] Enter pressed, text: bring in it is at x 1 metre and y 2 metre and z 0 metre
00:13:27.103  [status] Thinking...
00:13:27.103  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"fcf3ddda-f690-4c3b-a281-7abcc2793a35","BasicTextData":[{"Data":"bring in i...
00:13:27.201  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"ce02e0db-a6c0-4412-bf6c-b40ea1f86f40","BasicTextData":[{"Data":"Where do y...
00:13:27.201  [window] answer shown (and to be spoken): Where do you want to put it? For example: x 2, y 1.
00:13:27.201  [status] Ready.
00:13:27.473  [device ReplySpeech] delivered OSD-BSO-V1.5: {"Header":"OSD-BSO-V1.5","BasicSpeechObjectID":"5c7be1a7-72b8-4b8d-9f11-c69060b6b0cf","BasicSpeechObjectTime":{"Header":...
00:13:27.473  [window] text mode: the answer is written, not said
```

### Rule 95 (AddedObjects, none): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in it is at position 1 metre and 2 metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", 0]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 95 (AddedObjects, none): a sentence of the grammar not understood
- Sentence: `at 1 2`
- Answer: I did not understand "at 1 2". Try: put the speech1 at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", 0]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
00:13:14.024  [window] Enter pressed, text: violin at 1 2
00:13:14.024  [status] Thinking...
00:13:14.025  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"95c16b8b-a5e8-43bc-b1dc-ab303ff0c21a","BasicTextData":[{"Data":"violin at ...
00:13:14.068  [device MultimodalRep] delivered CAE-UCM-V1.0: 2e9cbac2-1ae6-483b-863f-becec6d945e9 RS {"Outcome":"Failed","Actions":[{"Action":"MovedObjects","ObjectID":"violin","Outcome":"Failed","Reason":"no Multimodal Scene is open"}]}
00:13:14.082  [device SpeechReport] delivered CAE-UCM-V1.0: 2e9cbac2-1ae6-483b-863f-becec6d945e9 RS {"Outcome":"Failed","Actions":[{"Action":"MovedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"where an Object is in a Scene is Speech Scene Editing\u0027s"}]}
00:13:14.090  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
00:13:14.091  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
00:13:14.092  [device ObjectReport] delivered CAE-UCM-V1.0: 2e9cbac2-1ae6-483b-863f-becec6d945e9 RS {"Outcome":"Failed","Actions":[{"Action":"MovedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"where an Object is in a Scene is Audio Scene Editing\u0027s"}]}
00:13:14.092  [window] report on an object command: 760 bytes
00:13:14.099  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 2e9cbac2-1ae6-483b-863f-becec6d945e9 RS {"Outcome":"Failed","Actions":[{"Action":"MovedObjects","ObjectID":"violin","Outcome":"Failed","Reason":"the open Scene has no such member"}]}
00:13:14.111  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
00:13:14.132  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
00:13:14.155  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5","S...
00:13:14.258  [device SceneReport] delivered CAE-UCM-V1.0: 2e9cbac2-1ae6-483b-863f-becec6d945e9 RS {"Outcome":"Done","Actions":[{"Action":"MovedObjects","ObjectID":"violin","Outcome":"Done","ResultID":"stage"}]}
00:13:14.269  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"653651f6-119c-4495-9027-b4bda91620d4","BasicTextData":[{"Data":"Done: upda...
```

### Rule 163 (AddedObjects, none): no answer
- Sentence: `up`
- Answer: Done: updated speech1.
- Scene after:  violin at 0, -1, 0, facing 180; speech1 at 0, -1, 1, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
00:13:59.750  [device SpeechSceneRep] delivered CAE-UCM-V1.0: f547ec64-2911-46a3-b354-daee3a2282d8 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
00:13:59.756  [device SpeechReport] delivered CAE-UCM-V1.0: f547ec64-2911-46a3-b354-daee3a2282d8 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
00:13:59.764  [device MultimodalRep] delivered CAE-UCM-V1.0: f547ec64-2911-46a3-b354-daee3a2282d8 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
00:13:59.767  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
00:13:59.770  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
00:13:59.785  [device ObjectReport] delivered CAE-UCM-V1.0: f547ec64-2911-46a3-b354-daee3a2282d8 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
00:13:59.786  [window] report on an object command: 732 bytes
00:13:59.822  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5","S...
00:13:59.891  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"stage","AudioSceneDescriptorsSpaceTime":{"Header...
00:13:59.901  [device SceneReport] delivered CAE-UCM-V1.0: f547ec64-2911-46a3-b354-daee3a2282d8 RS {"Outcome":"Done","Actions":[{"Action":"ListedObjects","Outcome":"Done"}],"ListedObjects":[{"ObjectID":"stage","Kind":"Audio Scene","MemberObjectIDs":["violin"],"Duration":10,"ObjectCount":1,"Members":[{"ObjectID":"violin","PoV":{"Header":"OSD-OSA-V1.5","ObjectSpatialAttitudeID":"96613d72-8991-47ed-b1b9-f70e513b9285","Position":{"Header":"OSD-OPS-V1.5","PositionID":"b63a1c8f-0222-40ac-92cf-af643b46bbe4","CartPosition":[1,2,0]},"Orientation":{"Header":"OSD-OOR-V1.5","OrientationID":"5d6b9369-c183-494d-a3cf-de98e3fece4c","Orientation":[0,0,180]}}}]}]}
00:13:59.912  [device SpeechSceneRep] delivered CAE-UCM-V1.0: ce8d91c0-f2a7-40de-9ee3-9e09df6cf8d8 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","ObjectID":"stage","Outcome":"Failed","Reason":"the Module keeps no Speech Scene of that name"}]}
00:13:59.922  [device SpeechReport] delivered CAE-UCM-V1.0: ce8d91c0-f2a7-40de-9ee3-9e09df6cf8d8 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Speech Scenes are listed by Speech Scene Editing"}]}
00:13:59.925  [device MultimodalRep] delivered CAE-UCM-V1.0: ce8d91c0-f2a7-40de-9ee3-9e09df6cf8d8 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Speech Scenes are listed by Speech Scene Editing"}]}
00:13:59.933  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
00:13:59.934  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
```

### Rule 27 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `apply x to the scene`
- Answer: I did not understand "apply x to the scene". Try: put the speech1 at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": "{pname}"}}}`
- The window's log (the first three errors of each kind carry it):
```
00:40:39.525  [window] Enter pressed, text: apply x to the scene
00:40:39.526  [status] Thinking...
00:40:39.526  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"f89e57f5-e03c-4f19-979b-d2edcd29efc6","BasicTextData":[{"Data":"apply x to...
00:40:39.598  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"fe13a7b8-03c1-4ed2-91f3-0caa1ea9533d","BasicTextData":[{"Data":"I did not ...
00:40:39.598  [window] answer shown (and to be spoken): I did not understand "apply x to the scene". Try: put the speech1 at x 2, y 1, or place a room of 4 by 4 metres.
00:40:39.599  [status] Ready.
00:40:40.114  [device ReplySpeech] delivered OSD-BSO-V1.5: {"Header":"OSD-BSO-V1.5","BasicSpeechObjectID":"e04e4f46-c2e2-48b7-b1f1-85ddc162dc31","BasicSpeechObjectTime":{"Header":...
00:40:40.114  [window] text mode: the answer is written, not said
```

### Rule 30 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the start time of the violin is 1 second 4 second`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 30 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the start time of the speech1 is 1 second 4 second`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 31 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the end time of the violin is 4 second 1 second`
- Answer: When does it start? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 31 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `end of violin is 4 to 1`
- Answer: When does it start? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 31 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the end time of the speech1 is 4 second 1 second`
- Answer: When does it start? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 31 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `end of speech1 is 4 to 1`
- Answer: When does it start? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 33 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the violin last start 1 second 4 second`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 33 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the speech1 last start 1 second 4 second`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 35 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `set violin start 1 4`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 35 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `set speech1 start 1 4`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 39 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 left 1`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 123 (MovedObjects, none): no answer
- Sentence: `1`
- Answer: Done: updated speech1.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 1, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
00:25:05.080  [workflow] workflow ASM-VCI over 1CAE-ASM-V1.0-I01
00:25:05.284  [workflow] [C] started 1CAE-ASM-V1.0-I01
00:25:05.286  [status] Text: type and press Enter.
00:25:05.286  [status] Ready.
00:25:05.295  [workflow] device "Voice": stream Voice (OSD-BSO-V1.5)
00:25:05.295  [workflow] device "SoundIn": stream ObjectCommand (CAE-UCM-V1.0)
00:25:05.295  [workflow] device "SceneCommand": stream SceneCommand (CAE-UCM-V1.0:2)
00:25:05.295  [workflow] device "SpeechCommand": stream SpeechCommand (CAE-UCM-V1.0:3)
00:25:05.295  [workflow] device "SpeechSceneCommand": stream SpeechSceneCommand (CAE-UCM-V1.0:4)
00:25:05.295  [workflow] device "SceneIn": stream OpenScene (OSD-ASD-V1.5)
00:25:05.295  [workflow] device "TypedIn": stream TypedText (OSD-BTO-V1.5)
00:25:05.295  [workflow] device "Heard": deliver Heard (OSD-BTO-V1.5)
00:25:05.296  [workflow] device "ReplyText": deliver ResponseText (OSD-BTO-V1.5:2)
00:25:05.296  [workflow] device "ReplySpeech": deliver ResponseSpeech (OSD-BSO-V1.5)
00:25:05.296  [workflow] device "Scene": deliver Scene (OSD-ASD-V1.5)
```

### Rule 124 (MovedObjects, none): no answer
- Sentence: `1`
- Answer: Done: updated violin.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
00:25:05.080  [workflow] workflow ASM-VCI over 1CAE-ASM-V1.0-I01
00:25:05.284  [workflow] [C] started 1CAE-ASM-V1.0-I01
00:25:05.286  [status] Text: type and press Enter.
00:25:05.286  [status] Ready.
00:25:05.295  [workflow] device "Voice": stream Voice (OSD-BSO-V1.5)
00:25:05.295  [workflow] device "SoundIn": stream ObjectCommand (CAE-UCM-V1.0)
00:25:05.295  [workflow] device "SceneCommand": stream SceneCommand (CAE-UCM-V1.0:2)
00:25:05.295  [workflow] device "SpeechCommand": stream SpeechCommand (CAE-UCM-V1.0:3)
00:25:05.295  [workflow] device "SpeechSceneCommand": stream SpeechSceneCommand (CAE-UCM-V1.0:4)
00:25:05.295  [workflow] device "SceneIn": stream OpenScene (OSD-ASD-V1.5)
00:25:05.295  [workflow] device "TypedIn": stream TypedText (OSD-BTO-V1.5)
00:25:05.295  [workflow] device "Heard": deliver Heard (OSD-BTO-V1.5)
00:25:05.296  [workflow] device "ReplyText": deliver ResponseText (OSD-BTO-V1.5:2)
00:25:05.296  [workflow] device "ReplySpeech": deliver ResponseSpeech (OSD-BSO-V1.5)
00:25:05.296  [workflow] device "Scene": deliver Scene (OSD-ASD-V1.5)
```

### Rule 169 (MovedObjects, none): no answer
- Sentence: `up`
- Answer: Done: updated speech1.
- Scene after:  violin at 0, -1, 0, facing 180; speech1 at 0, -1, 1, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 721 (TranslatedObjects, speech): the reason does not hold: speech1 is a speech segment
- Sentence: `translate the speech1 in english`
- Answer: That is not a speech segment: only speech is translated.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "en"}}}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
04:50:54.223  [window] Enter pressed, text: translate the speech1 in english
04:50:54.223  [status] Thinking...
04:50:54.223  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"ed39049e-0e14-4d97-aad1-f5e77a51a6f4","BasicTextData":[{"Data":"translate ...
04:50:54.295  [device MultimodalRep] delivered CAE-UCM-V1.0: aee6ec00-bab0-4868-aff1-da9989a1de5c RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
04:50:54.301  [device SpeechSceneRep] delivered CAE-UCM-V1.0: aee6ec00-bab0-4868-aff1-da9989a1de5c RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"stage","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
04:50:54.314  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
04:50:54.315  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
04:50:54.315  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
04:50:54.323  [device ObjectReport] delivered CAE-UCM-V1.0: aee6ec00-bab0-4868-aff1-da9989a1de5c RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
04:50:54.323  [window] report on an object command: 749 bytes
04:50:54.340  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
04:50:54.382  [device SceneReport] delivered CAE-UCM-V1.0: aee6ec00-bab0-4868-aff1-da9989a1de5c RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"stage","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
04:50:54.404  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5","S...
04:50:54.462  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"stage","AudioSceneDescriptorsSpaceTime":{"Header...
04:50:54.481  [window] the scene as heard: no room acoustics (profile in the scene: False, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
```

### Rule 726 (TranslatedObjects, speech): the reason does not hold: speech1 is a speech segment
- Sentence: `translate the speech1 in french`
- Answer: That is not a speech segment: only speech is translated.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2 at -1, 2, 0, facing 180; speech1-en at -1, 2, 0, facing 180; speech1-fr 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "fr"}}}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
04:53:33.939  [window] Enter pressed, text: translate the speech1 in french
04:53:33.940  [status] Thinking...
04:53:33.941  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"9da21d00-731d-40cb-9691-ff2c071a79da","BasicTextData":[{"Data":"translate ...
04:53:34.039  [device MultimodalRep] delivered CAE-UCM-V1.0: 84c04e0e-e1ea-473a-bf2c-06669f1de37e RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
04:53:34.054  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 84c04e0e-e1ea-473a-bf2c-06669f1de37e RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"stage","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
04:53:34.061  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
04:53:34.062  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
04:53:34.082  [device ObjectReport] delivered CAE-UCM-V1.0: 84c04e0e-e1ea-473a-bf2c-06669f1de37e RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
04:53:34.082  [window] report on an object command: 751 bytes
04:53:34.089  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
04:53:34.097  [device SceneReport] delivered CAE-UCM-V1.0: 84c04e0e-e1ea-473a-bf2c-06669f1de37e RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"stage","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
04:53:34.123  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
04:53:34.144  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5","S...
04:53:34.177  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"stage","AudioSceneDescriptorsSpaceTime":{"Header...
04:53:34.194  [window] the scene as heard: no room acoustics (profile in the scene: False, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
```

### Rule 731 (TranslatedObjects, speech): the reason does not hold: speech1 is a speech segment
- Sentence: `translate the speech1 in german`
- Answer: That is not a speech segment: only speech is translated.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2 at -1, 2, 0, facing 180; speech1-en at -1, 2, 0, facing 180; speech1-fr 2 at -1, 2, 0, facing 180; speech1-fr at -1, 2, 0, facing 180; speech1-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
04:56:23.570  [window] Enter pressed, text: translate the speech1 in german
04:56:23.570  [status] Thinking...
04:56:23.570  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"a0cf1b72-58e6-42a9-a15f-b4e8cd566c58","BasicTextData":[{"Data":"translate ...
04:56:23.639  [device MultimodalRep] delivered CAE-UCM-V1.0: 02af57c9-b793-492f-bd06-d22c9370681b RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
04:56:23.662  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 02af57c9-b793-492f-bd06-d22c9370681b RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"stage","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
04:56:23.663  [device ObjectReport] delivered CAE-UCM-V1.0: 02af57c9-b793-492f-bd06-d22c9370681b RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
04:56:23.663  [window] report on an object command: 751 bytes
04:56:23.664  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
04:56:23.690  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
04:56:23.750  [device SceneReport] delivered CAE-UCM-V1.0: 02af57c9-b793-492f-bd06-d22c9370681b RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"stage","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
04:56:23.774  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5","S...
04:56:23.775  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
04:56:23.804  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"stage","AudioSceneDescriptorsSpaceTime":{"Header...
04:56:23.820  [window] the scene as heard: no room acoustics (profile in the scene: False, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
04:56:23.853  [window] scene: 1 sound(s), room 6 x 4 m, ceiling 2.5 m
```

### Rule 736 (TranslatedObjects, speech): the reason does not hold: speech1 is a speech segment
- Sentence: `translate the speech1 in spanish`
- Answer: That is not a speech segment: only speech is translated.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2 at -1, 2, 0, facing 180; speech1-en at -1, 2, 0, facing 180; speech1-fr 2 at -1, 2, 0, facing 180; speech1-fr at -1, 2, 0, facing 180; speech1-de 2 at -1, 2, 0, facing 180; speech1-de at -1, 2, 0, facing 180; speech1-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 741 (TranslatedObjects, speech): the reason does not hold: speech1 is a speech segment
- Sentence: `translate the speech1 in portuguese`
- Answer: That is not a speech segment: only speech is translated.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2 at -1, 2, 0, facing 180; speech1-en at -1, 2, 0, facing 180; speech1-fr 2 at -1, 2, 0, facing 180; speech1-fr at -1, 2, 0, facing 180; speech1-de 2 at -1, 2, 0, facing 180; speech1-de at -1, 2, 0, facing 180; speech1-es 2 at -1, 2, 0, facing 180; speech1-es at -1, 2, 0, facing 180; speech1-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 746 (TranslatedObjects, speech): the reason does not hold: speech1 is a speech segment
- Sentence: `translate the speech1 in italian`
- Answer: That is not a speech segment: only speech is translated.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2 at -1, 2, 0, facing 180; speech1-en at -1, 2, 0, facing 180; speech1-fr 2 at -1, 2, 0, facing 180; speech1-fr at -1, 2, 0, facing 180; speech1-de 2 at -1, 2, 0, facing 180; speech1-de at -1, 2, 0, facing 180; speech1-es 2 at -1, 2, 0, facing 180; speech1-es at -1, 2, 0, facing 180; speech1-pt 2 at -1, 2, 0, facing 180; speech1-pt at -1, 2, 0, facing 180; speech1-it 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

