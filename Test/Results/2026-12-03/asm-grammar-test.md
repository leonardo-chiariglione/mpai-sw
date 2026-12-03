# ASM: the test made from the grammar (N-59)

Run of the night of 2026-12-01: 1786 sentences from 767 rules of the grammar (Apps\CAE\ASM\Access\AsmApplicationContext.json, 748 Rules made by compile.py from asm-grammar.json), said to the ASM window in script mode against a local Controller of its own (never MPAI as a Service, never the user's storage). Verdicts: DONE 1649, REFUSED 109, ERROR 28.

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
| 21 | OpenedScene | open me the scene called x | REFUSED |  |  |
| 22 | OpenedScene | open me the x scene | REFUSED |  |  |
| 23 | NamedScene | please save it scene as x | DONE |  |  |
| 24 | NamedScene | please save it as x | DONE |  |  |
| 25 | ModifiedScene | apply the x acoustic profile to the scene | REFUSED |  |  |
| 26 | ModifiedScene | apply the acoustic profile x to the scene | REFUSED |  |  |
| 27 | ModifiedScene | apply x to the scene | ERROR |  |  |
| 28 | ModifiedScene | save the room acoustics as x | DONE |  |  |
| 29 | DeletedObjects | delete the acoustic profile x | REFUSED |  |  |
| 30 | ModifiedScene | call the room x | DONE |  |  |
| 31 | ModifiedScene | give this room the acoustics x | DONE |  |  |
| 32 | MovedObjects | set the start time of the violin is 1 second 4 second |  | ERROR | ERROR |
| 33 | MovedObjects | set the end time of the violin is 4 second 1 second |  | ERROR | ERROR |
| 34 | MovedObjects | set the violin duration 1 second 4 second |  | DONE | DONE |
| 35 | MovedObjects | set the violin last start 1 second 4 second |  | ERROR | ERROR |
| 36 | MovedObjects | set the duration of the violin should be starting at 1 second and ending at 4 second |  | DONE | DONE |
| 37 | MovedObjects | set the violin to starting at 1 second and ending at 4 second |  | ERROR | ERROR |
| 38 | MovedObjects | bring in the violin by 1 a metre to the right |  | DONE | DONE |
| 39 | MovedObjects | bring in the violin to the right by 1 a metre |  | DONE | ERROR |
| 40 | MovedObjects | bring in the violin by 1 a metre to the left |  | DONE | DONE |
| 41 | MovedObjects | bring in the violin to the left by 1 a metre |  | DONE | DONE |
| 42 | MovedObjects | bring in the violin by 1 a metre to the forward |  | DONE | DONE |
| 43 | MovedObjects | bring in the violin to the forward by 1 a metre |  | DONE | DONE |
| 44 | MovedObjects | bring in the violin by 1 a metre to the back |  | DONE | DONE |
| 45 | MovedObjects | bring in the violin to the back by 1 a metre |  | DONE | DONE |
| 46 | MovedObjects | bring in the violin by 1 a metre to the up |  | DONE | DONE |
| 47 | MovedObjects | bring in the violin to the up by 1 a metre |  | DONE | DONE |
| 48 | MovedObjects | bring in the violin by 1 a metre to the down |  | DONE | DONE |
| 49 | MovedObjects | bring in the violin to the down by 1 a metre |  | DONE | DONE |
| 50 | AddedObjects | bring in the violin by 1 a metre to the right |  | DONE | DONE |
| 51 | AddedObjects | bring in the violin to the right by 1 a metre |  | DONE | DONE |
| 52 | AddedObjects | bring in the violin by 1 a metre to the left |  | DONE | DONE |
| 53 | AddedObjects | bring in the violin to the left by 1 a metre |  | DONE | DONE |
| 54 | AddedObjects | bring in the violin by 1 a metre to the forward |  | DONE | DONE |
| 55 | AddedObjects | bring in the violin to the forward by 1 a metre |  | DONE | DONE |
| 56 | AddedObjects | bring in the violin by 1 a metre to the back |  | DONE | DONE |
| 57 | AddedObjects | bring in the violin to the back by 1 a metre |  | DONE | DONE |
| 58 | AddedObjects | bring in the violin by 1 a metre to the up |  | DONE | DONE |
| 59 | AddedObjects | bring in the violin to the up by 1 a metre |  | DONE | DONE |
| 60 | AddedObjects | bring in the violin by 1 a metre to the down |  | DONE | DONE |
| 61 | AddedObjects | bring in the violin to the down by 1 a metre |  | DONE | DONE |
| 62 | AddedObjects | bring in it by 1 a metre to the right | DONE |  |  |
| 63 | AddedObjects | bring in it to the right by 1 a metre | DONE |  |  |
| 64 | AddedObjects | bring in it by 1 a metre to the left | DONE |  |  |
| 65 | AddedObjects | bring in it to the left by 1 a metre | DONE |  |  |
| 66 | AddedObjects | bring in it by 1 a metre to the forward | DONE |  |  |
| 67 | AddedObjects | bring in it to the forward by 1 a metre | DONE |  |  |
| 68 | AddedObjects | bring in it by 1 a metre to the back | DONE |  |  |
| 69 | AddedObjects | bring in it to the back by 1 a metre | DONE |  |  |
| 70 | AddedObjects | bring in it by 1 a metre to the up | DONE |  |  |
| 71 | AddedObjects | bring in it to the up by 1 a metre | DONE |  |  |
| 72 | AddedObjects | bring in it by 1 a metre to the down | DONE |  |  |
| 73 | AddedObjects | bring in it to the down by 1 a metre | DONE |  |  |
| 74 | MovedObjects | move it by 1 a metre to the right | DONE |  |  |
| 75 | MovedObjects | move it to the right by 1 a metre | DONE |  |  |
| 76 | MovedObjects | move it by 1 a metre to the left | DONE |  |  |
| 77 | MovedObjects | move it to the left by 1 a metre | DONE |  |  |
| 78 | MovedObjects | move it by 1 a metre to the forward | DONE |  |  |
| 79 | MovedObjects | move it to the forward by 1 a metre | DONE |  |  |
| 80 | MovedObjects | move it by 1 a metre to the back | DONE |  |  |
| 81 | MovedObjects | move it to the back by 1 a metre | DONE |  |  |
| 82 | MovedObjects | move it by 1 a metre to the up | DONE |  |  |
| 83 | MovedObjects | move it to the up by 1 a metre | DONE |  |  |
| 84 | MovedObjects | move it by 1 a metre to the down | DONE |  |  |
| 85 | MovedObjects | move it to the down by 1 a metre | DONE |  |  |
| 86 | MovedObjects | bring in the violin is at 1 and 2 and 0 metre |  | DONE | DONE |
| 87 | MovedObjects | bring in the violin is at x 1 metre and y 2 metre and z 0 metre |  | DONE | DONE |
| 88 | MovedObjects | bring in the violin is at x 1 metre and y 2 metre |  | DONE | DONE |
| 89 | MovedObjects | bring in the violin is at position 1 metre and 2 metre |  | DONE | DONE |
| 90 | AddedObjects | bring in the violin is at 1 and 2 and 0 metre |  | DONE | DONE |
| 91 | AddedObjects | bring in the violin is at x 1 metre and y 2 metre and z 0 metre |  | DONE | DONE |
| 92 | AddedObjects | bring in the violin is at x 1 metre and y 2 metre |  | DONE | DONE |
| 93 | AddedObjects | bring in the violin is at position 1 metre and 2 metre |  | DONE | DONE |
| 94 | AddedObjects | bring in it is at 1 and 2 and 0 metre | ERROR |  |  |
| 95 | AddedObjects | bring in it is at x 1 metre and y 2 metre and z 0 metre | ERROR |  |  |
| 96 | AddedObjects | bring in it is at x 1 metre and y 2 metre | ERROR |  |  |
| 97 | AddedObjects | bring in it is at position 1 metre and 2 metre | ERROR |  |  |
| 98 | MovedObjects | move it is at 1 and 2 and 0 metre | DONE |  |  |
| 99 | MovedObjects | move it is at x 1 metre and y 2 metre and z 0 metre | DONE |  |  |
| 100 | MovedObjects | move it is at x 1 metre and y 2 metre | DONE |  |  |
| 101 | MovedObjects | move it is at position 1 metre and 2 metre | DONE |  |  |
| 102 | MovedObjects | turn the violin to 90 degree |  | DONE | DONE |
| 103 | MovedObjects | turn it to 90 degree | DONE |  |  |
| 104 | MovedObjects | make it face me | DONE |  |  |
| 105 | MovedObjects | make the violin face me |  | DONE | DONE |
| 106 | ChangedObjects | set the level of the violin to -20 lufs |  | DONE | REFUSED |
| 107 | ChangedObjects | set the violin level to -20 lufs |  | DONE | REFUSED |
| 108 | DeletedObjects | delete the scene called x | REFUSED |  |  |
| 109 | DeletedObjects | delete the x scene | REFUSED |  |  |
| 110 | DeletedObjects | remove the scene called x | REFUSED |  |  |
| 111 | DeletedObjects | remove the x scene | REFUSED |  |  |
| 112 | RemovedObjects | remove the violin from the scene |  | DONE | DONE |
| 113 | RemovedObjects | remove the violin from the scene |  | DONE | DONE |
| 114 | DeletedObjects | delete the violin from the store |  | DONE | DONE |
| 115 | ChangedObjects | rename the violin as be x |  | DONE | ERROR |
| 116 | ModifiedScene | please play it on the headphones output | DONE |  |  |
| 117 | ModifiedScene | please play it on the stereo speakers output | DONE |  |  |
| 118 | ModifiedScene | please play it on the mono output | DONE |  |  |
| 119 | ModifiedScene | please play it on the quad output | DONE |  |  |
| 120 | ModifiedScene | please play it on the 5.1 output | DONE |  |  |
| 121 | ModifiedScene | please play it on the 7.1 output | DONE |  |  |
| 122 | RevokedUserCommandID | undo that | DONE |  |  |
| 123 | DeliveredObject | play the scene | DONE |  |  |
| 124 | DeliveredObject | play the violin |  | DONE | DONE |
| 125 | MovedObjects | raise it up by 1 a metre | ERROR |  |  |
| 126 | MovedObjects | lower it down by 1 a metre | DONE |  |  |
| 127 | MovedObjects | raise the violin up by 1 a metre |  | DONE | DONE |
| 128 | MovedObjects | lower the violin down by 1 a metre |  | DONE | DONE |
| 129 | MovedObjects | bring it closer to me by 1 a metre | DONE |  |  |
| 130 | MovedObjects | bring it farther away to me by 1 a metre | DONE |  |  |
| 131 | MovedObjects | bring the violin closer to me by 1 a metre |  | DONE | DONE |
| 132 | MovedObjects | bring the violin farther away to me by 1 a metre |  | DONE | DONE |
| 133 | MovedObjects | bring in the violin on my right |  | DONE | DONE |
| 134 | MovedObjects | bring in the violin on my left |  | DONE | DONE |
| 135 | MovedObjects | bring in the violin in front of me |  | DONE | DONE |
| 136 | MovedObjects | bring in the violin behind me |  | DONE | DONE |
| 137 | AddedObjects | bring in the violin on my right |  | DONE | DONE |
| 138 | AddedObjects | bring in the violin on my left |  | DONE | DONE |
| 139 | AddedObjects | bring in the violin in front of me |  | DONE | DONE |
| 140 | AddedObjects | bring in the violin behind me |  | DONE | DONE |
| 141 | AddedObjects | bring in it on my right | DONE |  |  |
| 142 | AddedObjects | bring in it on my left | DONE |  |  |
| 143 | AddedObjects | bring in it in front of me | DONE |  |  |
| 144 | AddedObjects | bring in it behind me | DONE |  |  |
| 145 | MovedObjects | move it on my right | DONE |  |  |
| 146 | MovedObjects | move it on my left | DONE |  |  |
| 147 | MovedObjects | move it in front of me | DONE |  |  |
| 148 | MovedObjects | move it behind me | DONE |  |  |
| 149 | MovedObjects | bring in the violin to the right |  | DONE | DONE |
| 150 | MovedObjects | bring in the violin to the left |  | DONE | DONE |
| 151 | MovedObjects | bring in the violin to the forward |  | DONE | DONE |
| 152 | MovedObjects | bring in the violin to the back |  | DONE | DONE |
| 153 | MovedObjects | bring in the violin to the up |  | DONE | DONE |
| 154 | MovedObjects | bring in the violin to the down |  | DONE | DONE |
| 155 | AddedObjects | bring in the violin to the right |  | DONE | DONE |
| 156 | AddedObjects | bring in the violin to the left |  | DONE | DONE |
| 157 | AddedObjects | bring in the violin to the forward |  | DONE | DONE |
| 158 | AddedObjects | bring in the violin to the back |  | DONE | DONE |
| 159 | AddedObjects | bring in the violin to the up |  | DONE | DONE |
| 160 | AddedObjects | bring in the violin to the down |  | DONE | DONE |
| 161 | AddedObjects | bring in it to the right | DONE |  |  |
| 162 | AddedObjects | bring in it to the left | DONE |  |  |
| 163 | AddedObjects | bring in it to the forward | DONE |  |  |
| 164 | AddedObjects | bring in it to the back | DONE |  |  |
| 165 | AddedObjects | bring in it to the up | ERROR |  |  |
| 166 | AddedObjects | bring in it to the down | DONE |  |  |
| 167 | MovedObjects | move it to the right | DONE |  |  |
| 168 | MovedObjects | move it to the left | DONE |  |  |
| 169 | MovedObjects | move it to the forward | DONE |  |  |
| 170 | MovedObjects | move it to the back | DONE |  |  |
| 171 | MovedObjects | move it to the up | ERROR |  |  |
| 172 | MovedObjects | move it to the down | DONE |  |  |
| 174 | AddedObjects | place square room 4 metre by 3 | DONE |  |  |
| 176 | AddedObjects | room is 4 metre by 3 | DONE |  |  |
| 177 | MovedObjects | set the position of the violin to x 1 metre and y 2 metre and z 0 metre |  | DONE | DONE |
| 178 | MovedObjects | set the violin's position to x 1 metre and y 2 metre and z 0 metre |  | DONE | DONE |
| 179 | MovedObjects | set the position of the violin to 1 and 2 and 0 metre |  | DONE | DONE |
| 180 | MovedObjects | set the violin's position to 1 and 2 and 0 metre |  | DONE | DONE |
| 181 | MovedObjects | set the orientation of the violin to 90 degree |  | DONE | DONE |
| 182 | MovedObjects | set the violin's orientation to 90 degree |  | DONE | DONE |
| 183 | MovedObjects | set the time of the violin to from 1 second and 3 |  | DONE | DONE |
| 184 | MovedObjects | set the violin's time to from 1 second and 3 |  | DONE | DONE |
| 185 | ChangedObjects | set the level of the violin to -20 lufs |  | DONE | REFUSED |
| 186 | ChangedObjects | set the violin's level to -20 lufs |  | DONE | REFUSED |
| 187 | ChangedObjects | set the name of the violin to x |  | DONE | DONE |
| 188 | ChangedObjects | set the violin's name to x |  | DONE | DONE |
| 189 | ChangedObjects | set the description of the violin to x |  | DONE | DONE |
| 190 | ChangedObjects | set the violin's description to x |  | DONE | DONE |
| 191 | ChangedObjects | set the device of the violin to x |  | DONE | REFUSED |
| 192 | ChangedObjects | set the violin's device to x |  | DONE | REFUSED |
| 193 | ChangedObjects | set the percept status of the violin to on |  | DONE | DONE |
| 194 | ChangedObjects | set the violin's percept status to on |  | DONE | DONE |
| 195 | ChangedObjects | set the percept status of the violin to off |  | DONE | DONE |
| 196 | ChangedObjects | set the violin's percept status to off |  | DONE | DONE |
| 197 | ChangedObjects | set the own time of the violin to from 1 second and 3 |  | DONE | DONE |
| 198 | ChangedObjects | set the violin's own time to from 1 second and 3 |  | DONE | DONE |
| 199 | ChangedObjects | set the point of view of the violin to x 1 metre and y 2 metre and z 0 metre |  | DONE | DONE |
| 200 | ChangedObjects | set the violin's point of view to x 1 metre and y 2 metre and z 0 metre |  | DONE | DONE |
| 201 | ChangedObjects | set the point of view of the violin to 1 and 2 and 0 metre |  | DONE | DONE |
| 202 | ChangedObjects | set the violin's point of view to 1 and 2 and 0 metre |  | DONE | DONE |
| 203 | ChangedObjects | set the parent of the violin to x |  | REFUSED | DONE |
| 204 | ChangedObjects | set the violin's parent to x |  | REFUSED | DONE |
| 205 | ModifiedObjects | set the frequency range of the violin to from 4 hz second and 3 hz |  | DONE | REFUSED |
| 206 | ModifiedObjects | set the violin's frequency range to from 4 hz second and 3 hz |  | DONE | REFUSED |
| 207 | ModifiedObjects | set the profile loudness of the violin to -20 lufs |  | DONE | REFUSED |
| 208 | ModifiedObjects | set the violin's profile loudness to -20 lufs |  | DONE | REFUSED |
| 209 | UserPoV | set my position to x 1 metre and y 2 metre | DONE |  |  |
| 210 | UserPoV | set my position to 1 and 2 metre | DONE |  |  |
| 211 | UserPoV | set my orientation to 90 degree | DONE |  |  |
| 212 | NamedScene | set the scene's name to x | DONE |  |  |
| 213 | AddedObjects | set the room size of the room to 4 metre by 3 metre by 3 metre | DONE |  |  |
| 214 | AddedObjects | set the room size of the room to 4 metre by 3 metre | DONE |  |  |
| 215 | AddedObjects | set the room ceiling height to 3 metre | DONE |  |  |
| 216 | ModifiedScene | set the wall absorption coefficient of the wall to 0.3 | DONE |  |  |
| 217 | ModifiedScene | set the wall diffusion coefficient of the wall to 0.3 | DONE |  |  |
| 218 | ModifiedScene | set the wall reverberation time of the wall to 0.8 second | DONE |  |  |
| 219 | ModifiedScene | set the wall rt 30 of the wall to 2 second | DONE |  |  |
| 220 | ModifiedScene | set the wall rt 20 of the wall to 2 second | DONE |  |  |
| 221 | ModifiedScene | set the wall early decay time of the wall to 2 second | DONE |  |  |
| 222 | ModifiedScene | set the wall reflection time of the wall to early 1 second and late 3 second | DONE |  |  |
| 223 | ModifiedScene | set the wall doppler direct sound factor of the wall to 2 | REFUSED |  |  |
| 224 | ModifiedScene | set the wall doppler indirect sound of the wall to 2 | DONE |  |  |
| 225 | ModifiedScene | remove the concrete surface from the floor west | DONE |  |  |
| 226 | ModifiedScene | take the concrete surface off the floor west | DONE |  |  |
| 227 | ModifiedScene | set the floor west material to made of the concrete surface | DONE |  |  |
| 228 | ModifiedScene | cover the floor west with the concrete | DONE |  |  |
| 229 | ModifiedScene | remove the brick surface from the floor west | DONE |  |  |
| 230 | ModifiedScene | take the brick surface off the floor west | DONE |  |  |
| 231 | ModifiedScene | set the floor west material to made of the brick surface | DONE |  |  |
| 232 | ModifiedScene | cover the floor west with the brick | DONE |  |  |
| 233 | ModifiedScene | remove the plaster surface from the floor west | DONE |  |  |
| 234 | ModifiedScene | take the plaster surface off the floor west | DONE |  |  |
| 235 | ModifiedScene | set the floor west material to made of the plaster surface | DONE |  |  |
| 236 | ModifiedScene | cover the floor west with the plaster | DONE |  |  |
| 237 | ModifiedScene | remove the glass surface from the floor west | DONE |  |  |
| 238 | ModifiedScene | take the glass surface off the floor west | DONE |  |  |
| 239 | ModifiedScene | set the floor west material to made of the glass surface | DONE |  |  |
| 240 | ModifiedScene | cover the floor west with the glass | DONE |  |  |
| 241 | ModifiedScene | remove the wood surface from the floor west | DONE |  |  |
| 242 | ModifiedScene | take the wood surface off the floor west | DONE |  |  |
| 243 | ModifiedScene | set the floor west material to made of the wood surface | DONE |  |  |
| 244 | ModifiedScene | cover the floor west with the wood | DONE |  |  |
| 245 | ModifiedScene | remove the carpet surface from the floor west | DONE |  |  |
| 246 | ModifiedScene | take the carpet surface off the floor west | DONE |  |  |
| 247 | ModifiedScene | set the floor west material to made of the carpet surface | DONE |  |  |
| 248 | ModifiedScene | cover the floor west with the carpet | DONE |  |  |
| 249 | ModifiedScene | remove the curtain surface from the floor west | DONE |  |  |
| 250 | ModifiedScene | take the curtain surface off the floor west | DONE |  |  |
| 251 | ModifiedScene | set the floor west material to made of the curtain surface | DONE |  |  |
| 252 | ModifiedScene | cover the floor west with the curtain | DONE |  |  |
| 253 | ModifiedScene | remove the foam surface from the floor west | DONE |  |  |
| 254 | ModifiedScene | take the foam surface off the floor west | DONE |  |  |
| 255 | ModifiedScene | set the floor west material to made of the foam surface | DONE |  |  |
| 256 | ModifiedScene | cover the floor west with the foam | DONE |  |  |
| 257 | ModifiedScene | set the floor west surface absorption to 90 | REFUSED |  |  |
| 258 | ModifiedScene | remove the concrete surface from the ceiling west | DONE |  |  |
| 259 | ModifiedScene | take the concrete surface off the ceiling west | DONE |  |  |
| 260 | ModifiedScene | set the ceiling west material to made of the concrete surface | DONE |  |  |
| 261 | ModifiedScene | cover the ceiling west with the concrete | DONE |  |  |
| 262 | ModifiedScene | remove the brick surface from the ceiling west | DONE |  |  |
| 263 | ModifiedScene | take the brick surface off the ceiling west | DONE |  |  |
| 264 | ModifiedScene | set the ceiling west material to made of the brick surface | DONE |  |  |
| 265 | ModifiedScene | cover the ceiling west with the brick | DONE |  |  |
| 266 | ModifiedScene | remove the plaster surface from the ceiling west | DONE |  |  |
| 267 | ModifiedScene | take the plaster surface off the ceiling west | DONE |  |  |
| 268 | ModifiedScene | set the ceiling west material to made of the plaster surface | DONE |  |  |
| 269 | ModifiedScene | cover the ceiling west with the plaster | DONE |  |  |
| 270 | ModifiedScene | remove the glass surface from the ceiling west | DONE |  |  |
| 271 | ModifiedScene | take the glass surface off the ceiling west | DONE |  |  |
| 272 | ModifiedScene | set the ceiling west material to made of the glass surface | DONE |  |  |
| 273 | ModifiedScene | cover the ceiling west with the glass | DONE |  |  |
| 274 | ModifiedScene | remove the wood surface from the ceiling west | DONE |  |  |
| 275 | ModifiedScene | take the wood surface off the ceiling west | DONE |  |  |
| 276 | ModifiedScene | set the ceiling west material to made of the wood surface | DONE |  |  |
| 277 | ModifiedScene | cover the ceiling west with the wood | DONE |  |  |
| 278 | ModifiedScene | remove the carpet surface from the ceiling west | DONE |  |  |
| 279 | ModifiedScene | take the carpet surface off the ceiling west | DONE |  |  |
| 280 | ModifiedScene | set the ceiling west material to made of the carpet surface | DONE |  |  |
| 281 | ModifiedScene | cover the ceiling west with the carpet | DONE |  |  |
| 282 | ModifiedScene | remove the curtain surface from the ceiling west | DONE |  |  |
| 283 | ModifiedScene | take the curtain surface off the ceiling west | DONE |  |  |
| 284 | ModifiedScene | set the ceiling west material to made of the curtain surface | DONE |  |  |
| 285 | ModifiedScene | cover the ceiling west with the curtain | DONE |  |  |
| 286 | ModifiedScene | remove the foam surface from the ceiling west | DONE |  |  |
| 287 | ModifiedScene | take the foam surface off the ceiling west | DONE |  |  |
| 288 | ModifiedScene | set the ceiling west material to made of the foam surface | DONE |  |  |
| 289 | ModifiedScene | cover the ceiling west with the foam | DONE |  |  |
| 290 | ModifiedScene | set the ceiling west surface absorption to 90 | REFUSED |  |  |
| 291 | ModifiedScene | remove the concrete surface from the left wall west | DONE |  |  |
| 292 | ModifiedScene | take the concrete surface off the left wall west | DONE |  |  |
| 293 | ModifiedScene | set the left wall west material to made of the concrete surface | DONE |  |  |
| 294 | ModifiedScene | cover the left wall west with the concrete | DONE |  |  |
| 295 | ModifiedScene | remove the brick surface from the left wall west | DONE |  |  |
| 296 | ModifiedScene | take the brick surface off the left wall west | DONE |  |  |
| 297 | ModifiedScene | set the left wall west material to made of the brick surface | DONE |  |  |
| 298 | ModifiedScene | cover the left wall west with the brick | DONE |  |  |
| 299 | ModifiedScene | remove the plaster surface from the left wall west | DONE |  |  |
| 300 | ModifiedScene | take the plaster surface off the left wall west | DONE |  |  |
| 301 | ModifiedScene | set the left wall west material to made of the plaster surface | DONE |  |  |
| 302 | ModifiedScene | cover the left wall west with the plaster | DONE |  |  |
| 303 | ModifiedScene | remove the glass surface from the left wall west | DONE |  |  |
| 304 | ModifiedScene | take the glass surface off the left wall west | DONE |  |  |
| 305 | ModifiedScene | set the left wall west material to made of the glass surface | DONE |  |  |
| 306 | ModifiedScene | cover the left wall west with the glass | DONE |  |  |
| 307 | ModifiedScene | remove the wood surface from the left wall west | DONE |  |  |
| 308 | ModifiedScene | take the wood surface off the left wall west | DONE |  |  |
| 309 | ModifiedScene | set the left wall west material to made of the wood surface | DONE |  |  |
| 310 | ModifiedScene | cover the left wall west with the wood | DONE |  |  |
| 311 | ModifiedScene | remove the carpet surface from the left wall west | DONE |  |  |
| 312 | ModifiedScene | take the carpet surface off the left wall west | DONE |  |  |
| 313 | ModifiedScene | set the left wall west material to made of the carpet surface | DONE |  |  |
| 314 | ModifiedScene | cover the left wall west with the carpet | DONE |  |  |
| 315 | ModifiedScene | remove the curtain surface from the left wall west | DONE |  |  |
| 316 | ModifiedScene | take the curtain surface off the left wall west | DONE |  |  |
| 317 | ModifiedScene | set the left wall west material to made of the curtain surface | DONE |  |  |
| 318 | ModifiedScene | cover the left wall west with the curtain | DONE |  |  |
| 319 | ModifiedScene | remove the foam surface from the left wall west | DONE |  |  |
| 320 | ModifiedScene | take the foam surface off the left wall west | DONE |  |  |
| 321 | ModifiedScene | set the left wall west material to made of the foam surface | DONE |  |  |
| 322 | ModifiedScene | cover the left wall west with the foam | DONE |  |  |
| 323 | ModifiedScene | set the left wall west surface absorption to 90 | REFUSED |  |  |
| 324 | ModifiedScene | remove the concrete surface from the right wall west | DONE |  |  |
| 325 | ModifiedScene | take the concrete surface off the right wall west | DONE |  |  |
| 326 | ModifiedScene | set the right wall west material to made of the concrete surface | DONE |  |  |
| 327 | ModifiedScene | cover the right wall west with the concrete | DONE |  |  |
| 328 | ModifiedScene | remove the brick surface from the right wall west | DONE |  |  |
| 329 | ModifiedScene | take the brick surface off the right wall west | DONE |  |  |
| 330 | ModifiedScene | set the right wall west material to made of the brick surface | DONE |  |  |
| 331 | ModifiedScene | cover the right wall west with the brick | DONE |  |  |
| 332 | ModifiedScene | remove the plaster surface from the right wall west | DONE |  |  |
| 333 | ModifiedScene | take the plaster surface off the right wall west | DONE |  |  |
| 334 | ModifiedScene | set the right wall west material to made of the plaster surface | DONE |  |  |
| 335 | ModifiedScene | cover the right wall west with the plaster | DONE |  |  |
| 336 | ModifiedScene | remove the glass surface from the right wall west | DONE |  |  |
| 337 | ModifiedScene | take the glass surface off the right wall west | DONE |  |  |
| 338 | ModifiedScene | set the right wall west material to made of the glass surface | DONE |  |  |
| 339 | ModifiedScene | cover the right wall west with the glass | DONE |  |  |
| 340 | ModifiedScene | remove the wood surface from the right wall west | DONE |  |  |
| 341 | ModifiedScene | take the wood surface off the right wall west | DONE |  |  |
| 342 | ModifiedScene | set the right wall west material to made of the wood surface | DONE |  |  |
| 343 | ModifiedScene | cover the right wall west with the wood | DONE |  |  |
| 344 | ModifiedScene | remove the carpet surface from the right wall west | DONE |  |  |
| 345 | ModifiedScene | take the carpet surface off the right wall west | DONE |  |  |
| 346 | ModifiedScene | set the right wall west material to made of the carpet surface | DONE |  |  |
| 347 | ModifiedScene | cover the right wall west with the carpet | DONE |  |  |
| 348 | ModifiedScene | remove the curtain surface from the right wall west | DONE |  |  |
| 349 | ModifiedScene | take the curtain surface off the right wall west | DONE |  |  |
| 350 | ModifiedScene | set the right wall west material to made of the curtain surface | DONE |  |  |
| 351 | ModifiedScene | cover the right wall west with the curtain | DONE |  |  |
| 352 | ModifiedScene | remove the foam surface from the right wall west | DONE |  |  |
| 353 | ModifiedScene | take the foam surface off the right wall west | DONE |  |  |
| 354 | ModifiedScene | set the right wall west material to made of the foam surface | DONE |  |  |
| 355 | ModifiedScene | cover the right wall west with the foam | DONE |  |  |
| 356 | ModifiedScene | set the right wall west surface absorption to 90 | REFUSED |  |  |
| 357 | ModifiedScene | remove the concrete surface from the front wall west | DONE |  |  |
| 358 | ModifiedScene | take the concrete surface off the front wall west | DONE |  |  |
| 359 | ModifiedScene | set the front wall west material to made of the concrete surface | DONE |  |  |
| 360 | ModifiedScene | cover the front wall west with the concrete | DONE |  |  |
| 361 | ModifiedScene | remove the brick surface from the front wall west | DONE |  |  |
| 362 | ModifiedScene | take the brick surface off the front wall west | DONE |  |  |
| 363 | ModifiedScene | set the front wall west material to made of the brick surface | DONE |  |  |
| 364 | ModifiedScene | cover the front wall west with the brick | DONE |  |  |
| 365 | ModifiedScene | remove the plaster surface from the front wall west | DONE |  |  |
| 366 | ModifiedScene | take the plaster surface off the front wall west | DONE |  |  |
| 367 | ModifiedScene | set the front wall west material to made of the plaster surface | DONE |  |  |
| 368 | ModifiedScene | cover the front wall west with the plaster | DONE |  |  |
| 369 | ModifiedScene | remove the glass surface from the front wall west | DONE |  |  |
| 370 | ModifiedScene | take the glass surface off the front wall west | DONE |  |  |
| 371 | ModifiedScene | set the front wall west material to made of the glass surface | DONE |  |  |
| 372 | ModifiedScene | cover the front wall west with the glass | DONE |  |  |
| 373 | ModifiedScene | remove the wood surface from the front wall west | DONE |  |  |
| 374 | ModifiedScene | take the wood surface off the front wall west | DONE |  |  |
| 375 | ModifiedScene | set the front wall west material to made of the wood surface | DONE |  |  |
| 376 | ModifiedScene | cover the front wall west with the wood | DONE |  |  |
| 377 | ModifiedScene | remove the carpet surface from the front wall west | DONE |  |  |
| 378 | ModifiedScene | take the carpet surface off the front wall west | DONE |  |  |
| 379 | ModifiedScene | set the front wall west material to made of the carpet surface | DONE |  |  |
| 380 | ModifiedScene | cover the front wall west with the carpet | DONE |  |  |
| 381 | ModifiedScene | remove the curtain surface from the front wall west | DONE |  |  |
| 382 | ModifiedScene | take the curtain surface off the front wall west | DONE |  |  |
| 383 | ModifiedScene | set the front wall west material to made of the curtain surface | DONE |  |  |
| 384 | ModifiedScene | cover the front wall west with the curtain | DONE |  |  |
| 385 | ModifiedScene | remove the foam surface from the front wall west | DONE |  |  |
| 386 | ModifiedScene | take the foam surface off the front wall west | DONE |  |  |
| 387 | ModifiedScene | set the front wall west material to made of the foam surface | DONE |  |  |
| 388 | ModifiedScene | cover the front wall west with the foam | DONE |  |  |
| 389 | ModifiedScene | set the front wall west surface absorption to 90 | REFUSED |  |  |
| 390 | ModifiedScene | remove the concrete surface from the back wall west | DONE |  |  |
| 391 | ModifiedScene | take the concrete surface off the back wall west | DONE |  |  |
| 392 | ModifiedScene | set the back wall west material to made of the concrete surface | DONE |  |  |
| 393 | ModifiedScene | cover the back wall west with the concrete | DONE |  |  |
| 394 | ModifiedScene | remove the brick surface from the back wall west | DONE |  |  |
| 395 | ModifiedScene | take the brick surface off the back wall west | DONE |  |  |
| 396 | ModifiedScene | set the back wall west material to made of the brick surface | DONE |  |  |
| 397 | ModifiedScene | cover the back wall west with the brick | DONE |  |  |
| 398 | ModifiedScene | remove the plaster surface from the back wall west | DONE |  |  |
| 399 | ModifiedScene | take the plaster surface off the back wall west | DONE |  |  |
| 400 | ModifiedScene | set the back wall west material to made of the plaster surface | DONE |  |  |
| 401 | ModifiedScene | cover the back wall west with the plaster | DONE |  |  |
| 402 | ModifiedScene | remove the glass surface from the back wall west | DONE |  |  |
| 403 | ModifiedScene | take the glass surface off the back wall west | DONE |  |  |
| 404 | ModifiedScene | set the back wall west material to made of the glass surface | DONE |  |  |
| 405 | ModifiedScene | cover the back wall west with the glass | DONE |  |  |
| 406 | ModifiedScene | remove the wood surface from the back wall west | DONE |  |  |
| 407 | ModifiedScene | take the wood surface off the back wall west | DONE |  |  |
| 408 | ModifiedScene | set the back wall west material to made of the wood surface | DONE |  |  |
| 409 | ModifiedScene | cover the back wall west with the wood | DONE |  |  |
| 410 | ModifiedScene | remove the carpet surface from the back wall west | DONE |  |  |
| 411 | ModifiedScene | take the carpet surface off the back wall west | DONE |  |  |
| 412 | ModifiedScene | set the back wall west material to made of the carpet surface | DONE |  |  |
| 413 | ModifiedScene | cover the back wall west with the carpet | DONE |  |  |
| 414 | ModifiedScene | remove the curtain surface from the back wall west | DONE |  |  |
| 415 | ModifiedScene | take the curtain surface off the back wall west | DONE |  |  |
| 416 | ModifiedScene | set the back wall west material to made of the curtain surface | DONE |  |  |
| 417 | ModifiedScene | cover the back wall west with the curtain | DONE |  |  |
| 418 | ModifiedScene | remove the foam surface from the back wall west | DONE |  |  |
| 419 | ModifiedScene | take the foam surface off the back wall west | DONE |  |  |
| 420 | ModifiedScene | set the back wall west material to made of the foam surface | DONE |  |  |
| 421 | ModifiedScene | cover the back wall west with the foam | DONE |  |  |
| 422 | ModifiedScene | set the back wall west surface absorption to 90 | REFUSED |  |  |
| 423 | ModifiedScene | remove the concrete surface from the west wall west | DONE |  |  |
| 424 | ModifiedScene | take the concrete surface off the west wall west | DONE |  |  |
| 425 | ModifiedScene | set the west wall west material to made of the concrete surface | DONE |  |  |
| 426 | ModifiedScene | cover the west wall west with the concrete | DONE |  |  |
| 427 | ModifiedScene | remove the brick surface from the west wall west | DONE |  |  |
| 428 | ModifiedScene | take the brick surface off the west wall west | DONE |  |  |
| 429 | ModifiedScene | set the west wall west material to made of the brick surface | DONE |  |  |
| 430 | ModifiedScene | cover the west wall west with the brick | DONE |  |  |
| 431 | ModifiedScene | remove the plaster surface from the west wall west | DONE |  |  |
| 432 | ModifiedScene | take the plaster surface off the west wall west | DONE |  |  |
| 433 | ModifiedScene | set the west wall west material to made of the plaster surface | DONE |  |  |
| 434 | ModifiedScene | cover the west wall west with the plaster | DONE |  |  |
| 435 | ModifiedScene | remove the glass surface from the west wall west | DONE |  |  |
| 436 | ModifiedScene | take the glass surface off the west wall west | DONE |  |  |
| 437 | ModifiedScene | set the west wall west material to made of the glass surface | DONE |  |  |
| 438 | ModifiedScene | cover the west wall west with the glass | DONE |  |  |
| 439 | ModifiedScene | remove the wood surface from the west wall west | DONE |  |  |
| 440 | ModifiedScene | take the wood surface off the west wall west | DONE |  |  |
| 441 | ModifiedScene | set the west wall west material to made of the wood surface | DONE |  |  |
| 442 | ModifiedScene | cover the west wall west with the wood | DONE |  |  |
| 443 | ModifiedScene | remove the carpet surface from the west wall west | DONE |  |  |
| 444 | ModifiedScene | take the carpet surface off the west wall west | DONE |  |  |
| 445 | ModifiedScene | set the west wall west material to made of the carpet surface | DONE |  |  |
| 446 | ModifiedScene | cover the west wall west with the carpet | DONE |  |  |
| 447 | ModifiedScene | remove the curtain surface from the west wall west | DONE |  |  |
| 448 | ModifiedScene | take the curtain surface off the west wall west | DONE |  |  |
| 449 | ModifiedScene | set the west wall west material to made of the curtain surface | DONE |  |  |
| 450 | ModifiedScene | cover the west wall west with the curtain | DONE |  |  |
| 451 | ModifiedScene | remove the foam surface from the west wall west | DONE |  |  |
| 452 | ModifiedScene | take the foam surface off the west wall west | DONE |  |  |
| 453 | ModifiedScene | set the west wall west material to made of the foam surface | DONE |  |  |
| 454 | ModifiedScene | cover the west wall west with the foam | DONE |  |  |
| 455 | ModifiedScene | set the west wall west surface absorption to 90 | REFUSED |  |  |
| 456 | ModifiedScene | remove the concrete surface from the east wall west | DONE |  |  |
| 457 | ModifiedScene | take the concrete surface off the east wall west | DONE |  |  |
| 458 | ModifiedScene | set the east wall west material to made of the concrete surface | DONE |  |  |
| 459 | ModifiedScene | cover the east wall west with the concrete | DONE |  |  |
| 460 | ModifiedScene | remove the brick surface from the east wall west | DONE |  |  |
| 461 | ModifiedScene | take the brick surface off the east wall west | DONE |  |  |
| 462 | ModifiedScene | set the east wall west material to made of the brick surface | DONE |  |  |
| 463 | ModifiedScene | cover the east wall west with the brick | DONE |  |  |
| 464 | ModifiedScene | remove the plaster surface from the east wall west | DONE |  |  |
| 465 | ModifiedScene | take the plaster surface off the east wall west | DONE |  |  |
| 466 | ModifiedScene | set the east wall west material to made of the plaster surface | DONE |  |  |
| 467 | ModifiedScene | cover the east wall west with the plaster | DONE |  |  |
| 468 | ModifiedScene | remove the glass surface from the east wall west | DONE |  |  |
| 469 | ModifiedScene | take the glass surface off the east wall west | DONE |  |  |
| 470 | ModifiedScene | set the east wall west material to made of the glass surface | DONE |  |  |
| 471 | ModifiedScene | cover the east wall west with the glass | DONE |  |  |
| 472 | ModifiedScene | remove the wood surface from the east wall west | DONE |  |  |
| 473 | ModifiedScene | take the wood surface off the east wall west | DONE |  |  |
| 474 | ModifiedScene | set the east wall west material to made of the wood surface | DONE |  |  |
| 475 | ModifiedScene | cover the east wall west with the wood | DONE |  |  |
| 476 | ModifiedScene | remove the carpet surface from the east wall west | DONE |  |  |
| 477 | ModifiedScene | take the carpet surface off the east wall west | DONE |  |  |
| 478 | ModifiedScene | set the east wall west material to made of the carpet surface | DONE |  |  |
| 479 | ModifiedScene | cover the east wall west with the carpet | DONE |  |  |
| 480 | ModifiedScene | remove the curtain surface from the east wall west | DONE |  |  |
| 481 | ModifiedScene | take the curtain surface off the east wall west | DONE |  |  |
| 482 | ModifiedScene | set the east wall west material to made of the curtain surface | DONE |  |  |
| 483 | ModifiedScene | cover the east wall west with the curtain | DONE |  |  |
| 484 | ModifiedScene | remove the foam surface from the east wall west | DONE |  |  |
| 485 | ModifiedScene | take the foam surface off the east wall west | DONE |  |  |
| 486 | ModifiedScene | set the east wall west material to made of the foam surface | DONE |  |  |
| 487 | ModifiedScene | cover the east wall west with the foam | DONE |  |  |
| 488 | ModifiedScene | set the east wall west surface absorption to 90 | REFUSED |  |  |
| 489 | ModifiedScene | remove the concrete surface from the north wall west | DONE |  |  |
| 490 | ModifiedScene | take the concrete surface off the north wall west | DONE |  |  |
| 491 | ModifiedScene | set the north wall west material to made of the concrete surface | DONE |  |  |
| 492 | ModifiedScene | cover the north wall west with the concrete | DONE |  |  |
| 493 | ModifiedScene | remove the brick surface from the north wall west | DONE |  |  |
| 494 | ModifiedScene | take the brick surface off the north wall west | DONE |  |  |
| 495 | ModifiedScene | set the north wall west material to made of the brick surface | DONE |  |  |
| 496 | ModifiedScene | cover the north wall west with the brick | DONE |  |  |
| 497 | ModifiedScene | remove the plaster surface from the north wall west | DONE |  |  |
| 498 | ModifiedScene | take the plaster surface off the north wall west | DONE |  |  |
| 499 | ModifiedScene | set the north wall west material to made of the plaster surface | DONE |  |  |
| 500 | ModifiedScene | cover the north wall west with the plaster | DONE |  |  |
| 501 | ModifiedScene | remove the glass surface from the north wall west | DONE |  |  |
| 502 | ModifiedScene | take the glass surface off the north wall west | DONE |  |  |
| 503 | ModifiedScene | set the north wall west material to made of the glass surface | DONE |  |  |
| 504 | ModifiedScene | cover the north wall west with the glass | DONE |  |  |
| 505 | ModifiedScene | remove the wood surface from the north wall west | DONE |  |  |
| 506 | ModifiedScene | take the wood surface off the north wall west | DONE |  |  |
| 507 | ModifiedScene | set the north wall west material to made of the wood surface | DONE |  |  |
| 508 | ModifiedScene | cover the north wall west with the wood | DONE |  |  |
| 509 | ModifiedScene | remove the carpet surface from the north wall west | DONE |  |  |
| 510 | ModifiedScene | take the carpet surface off the north wall west | DONE |  |  |
| 511 | ModifiedScene | set the north wall west material to made of the carpet surface | DONE |  |  |
| 512 | ModifiedScene | cover the north wall west with the carpet | DONE |  |  |
| 513 | ModifiedScene | remove the curtain surface from the north wall west | DONE |  |  |
| 514 | ModifiedScene | take the curtain surface off the north wall west | DONE |  |  |
| 515 | ModifiedScene | set the north wall west material to made of the curtain surface | DONE |  |  |
| 516 | ModifiedScene | cover the north wall west with the curtain | DONE |  |  |
| 517 | ModifiedScene | remove the foam surface from the north wall west | DONE |  |  |
| 518 | ModifiedScene | take the foam surface off the north wall west | DONE |  |  |
| 519 | ModifiedScene | set the north wall west material to made of the foam surface | DONE |  |  |
| 520 | ModifiedScene | cover the north wall west with the foam | DONE |  |  |
| 521 | ModifiedScene | set the north wall west surface absorption to 90 | REFUSED |  |  |
| 522 | ModifiedScene | remove the concrete surface from the south wall west | DONE |  |  |
| 523 | ModifiedScene | take the concrete surface off the south wall west | DONE |  |  |
| 524 | ModifiedScene | set the south wall west material to made of the concrete surface | DONE |  |  |
| 525 | ModifiedScene | cover the south wall west with the concrete | DONE |  |  |
| 526 | ModifiedScene | remove the brick surface from the south wall west | DONE |  |  |
| 527 | ModifiedScene | take the brick surface off the south wall west | DONE |  |  |
| 528 | ModifiedScene | set the south wall west material to made of the brick surface | DONE |  |  |
| 529 | ModifiedScene | cover the south wall west with the brick | DONE |  |  |
| 530 | ModifiedScene | remove the plaster surface from the south wall west | DONE |  |  |
| 531 | ModifiedScene | take the plaster surface off the south wall west | DONE |  |  |
| 532 | ModifiedScene | set the south wall west material to made of the plaster surface | DONE |  |  |
| 533 | ModifiedScene | cover the south wall west with the plaster | DONE |  |  |
| 534 | ModifiedScene | remove the glass surface from the south wall west | DONE |  |  |
| 535 | ModifiedScene | take the glass surface off the south wall west | DONE |  |  |
| 536 | ModifiedScene | set the south wall west material to made of the glass surface | DONE |  |  |
| 537 | ModifiedScene | cover the south wall west with the glass | DONE |  |  |
| 538 | ModifiedScene | remove the wood surface from the south wall west | DONE |  |  |
| 539 | ModifiedScene | take the wood surface off the south wall west | DONE |  |  |
| 540 | ModifiedScene | set the south wall west material to made of the wood surface | DONE |  |  |
| 541 | ModifiedScene | cover the south wall west with the wood | DONE |  |  |
| 542 | ModifiedScene | remove the carpet surface from the south wall west | DONE |  |  |
| 543 | ModifiedScene | take the carpet surface off the south wall west | DONE |  |  |
| 544 | ModifiedScene | set the south wall west material to made of the carpet surface | DONE |  |  |
| 545 | ModifiedScene | cover the south wall west with the carpet | DONE |  |  |
| 546 | ModifiedScene | remove the curtain surface from the south wall west | DONE |  |  |
| 547 | ModifiedScene | take the curtain surface off the south wall west | DONE |  |  |
| 548 | ModifiedScene | set the south wall west material to made of the curtain surface | DONE |  |  |
| 549 | ModifiedScene | cover the south wall west with the curtain | DONE |  |  |
| 550 | ModifiedScene | remove the foam surface from the south wall west | DONE |  |  |
| 551 | ModifiedScene | take the foam surface off the south wall west | DONE |  |  |
| 552 | ModifiedScene | set the south wall west material to made of the foam surface | DONE |  |  |
| 553 | ModifiedScene | cover the south wall west with the foam | DONE |  |  |
| 554 | ModifiedScene | set the south wall west surface absorption to 90 | REFUSED |  |  |
| 555 | ModifiedScene | remove the concrete surface from the walls west | DONE |  |  |
| 556 | ModifiedScene | take the concrete surface off the walls west | DONE |  |  |
| 557 | ModifiedScene | set the walls west material to made of the concrete surface | DONE |  |  |
| 558 | ModifiedScene | cover the walls west with the concrete | DONE |  |  |
| 559 | ModifiedScene | remove the brick surface from the walls west | DONE |  |  |
| 560 | ModifiedScene | take the brick surface off the walls west | DONE |  |  |
| 561 | ModifiedScene | set the walls west material to made of the brick surface | DONE |  |  |
| 562 | ModifiedScene | cover the walls west with the brick | DONE |  |  |
| 563 | ModifiedScene | remove the plaster surface from the walls west | DONE |  |  |
| 564 | ModifiedScene | take the plaster surface off the walls west | DONE |  |  |
| 565 | ModifiedScene | set the walls west material to made of the plaster surface | DONE |  |  |
| 566 | ModifiedScene | cover the walls west with the plaster | DONE |  |  |
| 567 | ModifiedScene | remove the glass surface from the walls west | DONE |  |  |
| 568 | ModifiedScene | take the glass surface off the walls west | DONE |  |  |
| 569 | ModifiedScene | set the walls west material to made of the glass surface | DONE |  |  |
| 570 | ModifiedScene | cover the walls west with the glass | DONE |  |  |
| 571 | ModifiedScene | remove the wood surface from the walls west | DONE |  |  |
| 572 | ModifiedScene | take the wood surface off the walls west | DONE |  |  |
| 573 | ModifiedScene | set the walls west material to made of the wood surface | DONE |  |  |
| 574 | ModifiedScene | cover the walls west with the wood | DONE |  |  |
| 575 | ModifiedScene | remove the carpet surface from the walls west | DONE |  |  |
| 576 | ModifiedScene | take the carpet surface off the walls west | DONE |  |  |
| 577 | ModifiedScene | set the walls west material to made of the carpet surface | DONE |  |  |
| 578 | ModifiedScene | cover the walls west with the carpet | DONE |  |  |
| 579 | ModifiedScene | remove the curtain surface from the walls west | DONE |  |  |
| 580 | ModifiedScene | take the curtain surface off the walls west | DONE |  |  |
| 581 | ModifiedScene | set the walls west material to made of the curtain surface | DONE |  |  |
| 582 | ModifiedScene | cover the walls west with the curtain | DONE |  |  |
| 583 | ModifiedScene | remove the foam surface from the walls west | DONE |  |  |
| 584 | ModifiedScene | take the foam surface off the walls west | DONE |  |  |
| 585 | ModifiedScene | set the walls west material to made of the foam surface | DONE |  |  |
| 586 | ModifiedScene | cover the walls west with the foam | DONE |  |  |
| 587 | ModifiedScene | set the walls west surface absorption to 90 | REFUSED |  |  |
| 588 | ModifiedScene | remove the concrete surface from the wall left west | DONE |  |  |
| 589 | ModifiedScene | take the concrete surface off the wall left west | DONE |  |  |
| 590 | ModifiedScene | set the wall left west material to made of the concrete surface | DONE |  |  |
| 591 | ModifiedScene | cover the wall left west with the concrete | DONE |  |  |
| 592 | ModifiedScene | remove the brick surface from the wall left west | DONE |  |  |
| 593 | ModifiedScene | take the brick surface off the wall left west | DONE |  |  |
| 594 | ModifiedScene | set the wall left west material to made of the brick surface | DONE |  |  |
| 595 | ModifiedScene | cover the wall left west with the brick | DONE |  |  |
| 596 | ModifiedScene | remove the plaster surface from the wall left west | DONE |  |  |
| 597 | ModifiedScene | take the plaster surface off the wall left west | DONE |  |  |
| 598 | ModifiedScene | set the wall left west material to made of the plaster surface | DONE |  |  |
| 599 | ModifiedScene | cover the wall left west with the plaster | DONE |  |  |
| 600 | ModifiedScene | remove the glass surface from the wall left west | DONE |  |  |
| 601 | ModifiedScene | take the glass surface off the wall left west | DONE |  |  |
| 602 | ModifiedScene | set the wall left west material to made of the glass surface | DONE |  |  |
| 603 | ModifiedScene | cover the wall left west with the glass | DONE |  |  |
| 604 | ModifiedScene | remove the wood surface from the wall left west | DONE |  |  |
| 605 | ModifiedScene | take the wood surface off the wall left west | DONE |  |  |
| 606 | ModifiedScene | set the wall left west material to made of the wood surface | DONE |  |  |
| 607 | ModifiedScene | cover the wall left west with the wood | DONE |  |  |
| 608 | ModifiedScene | remove the carpet surface from the wall left west | DONE |  |  |
| 609 | ModifiedScene | take the carpet surface off the wall left west | DONE |  |  |
| 610 | ModifiedScene | set the wall left west material to made of the carpet surface | DONE |  |  |
| 611 | ModifiedScene | cover the wall left west with the carpet | DONE |  |  |
| 612 | ModifiedScene | remove the curtain surface from the wall left west | DONE |  |  |
| 613 | ModifiedScene | take the curtain surface off the wall left west | DONE |  |  |
| 614 | ModifiedScene | set the wall left west material to made of the curtain surface | DONE |  |  |
| 615 | ModifiedScene | cover the wall left west with the curtain | DONE |  |  |
| 616 | ModifiedScene | remove the foam surface from the wall left west | DONE |  |  |
| 617 | ModifiedScene | take the foam surface off the wall left west | DONE |  |  |
| 618 | ModifiedScene | set the wall left west material to made of the foam surface | DONE |  |  |
| 619 | ModifiedScene | cover the wall left west with the foam | DONE |  |  |
| 620 | ModifiedScene | set the wall left west surface absorption to 90 | REFUSED |  |  |
| 621 | ModifiedScene | remove the concrete surface from the wall right west | DONE |  |  |
| 622 | ModifiedScene | take the concrete surface off the wall right west | DONE |  |  |
| 623 | ModifiedScene | set the wall right west material to made of the concrete surface | DONE |  |  |
| 624 | ModifiedScene | cover the wall right west with the concrete | DONE |  |  |
| 625 | ModifiedScene | remove the brick surface from the wall right west | DONE |  |  |
| 626 | ModifiedScene | take the brick surface off the wall right west | DONE |  |  |
| 627 | ModifiedScene | set the wall right west material to made of the brick surface | DONE |  |  |
| 628 | ModifiedScene | cover the wall right west with the brick | DONE |  |  |
| 629 | ModifiedScene | remove the plaster surface from the wall right west | DONE |  |  |
| 630 | ModifiedScene | take the plaster surface off the wall right west | DONE |  |  |
| 631 | ModifiedScene | set the wall right west material to made of the plaster surface | DONE |  |  |
| 632 | ModifiedScene | cover the wall right west with the plaster | DONE |  |  |
| 633 | ModifiedScene | remove the glass surface from the wall right west | DONE |  |  |
| 634 | ModifiedScene | take the glass surface off the wall right west | DONE |  |  |
| 635 | ModifiedScene | set the wall right west material to made of the glass surface | DONE |  |  |
| 636 | ModifiedScene | cover the wall right west with the glass | DONE |  |  |
| 637 | ModifiedScene | remove the wood surface from the wall right west | DONE |  |  |
| 638 | ModifiedScene | take the wood surface off the wall right west | DONE |  |  |
| 639 | ModifiedScene | set the wall right west material to made of the wood surface | DONE |  |  |
| 640 | ModifiedScene | cover the wall right west with the wood | DONE |  |  |
| 641 | ModifiedScene | remove the carpet surface from the wall right west | DONE |  |  |
| 642 | ModifiedScene | take the carpet surface off the wall right west | DONE |  |  |
| 643 | ModifiedScene | set the wall right west material to made of the carpet surface | DONE |  |  |
| 644 | ModifiedScene | cover the wall right west with the carpet | DONE |  |  |
| 645 | ModifiedScene | remove the curtain surface from the wall right west | DONE |  |  |
| 646 | ModifiedScene | take the curtain surface off the wall right west | DONE |  |  |
| 647 | ModifiedScene | set the wall right west material to made of the curtain surface | DONE |  |  |
| 648 | ModifiedScene | cover the wall right west with the curtain | DONE |  |  |
| 649 | ModifiedScene | remove the foam surface from the wall right west | DONE |  |  |
| 650 | ModifiedScene | take the foam surface off the wall right west | DONE |  |  |
| 651 | ModifiedScene | set the wall right west material to made of the foam surface | DONE |  |  |
| 652 | ModifiedScene | cover the wall right west with the foam | DONE |  |  |
| 653 | ModifiedScene | set the wall right west surface absorption to 90 | REFUSED |  |  |
| 654 | ModifiedScene | remove the concrete surface from the wall front west | DONE |  |  |
| 655 | ModifiedScene | take the concrete surface off the wall front west | DONE |  |  |
| 656 | ModifiedScene | set the wall front west material to made of the concrete surface | DONE |  |  |
| 657 | ModifiedScene | cover the wall front west with the concrete | DONE |  |  |
| 658 | ModifiedScene | remove the brick surface from the wall front west | DONE |  |  |
| 659 | ModifiedScene | take the brick surface off the wall front west | DONE |  |  |
| 660 | ModifiedScene | set the wall front west material to made of the brick surface | DONE |  |  |
| 661 | ModifiedScene | cover the wall front west with the brick | DONE |  |  |
| 662 | ModifiedScene | remove the plaster surface from the wall front west | DONE |  |  |
| 663 | ModifiedScene | take the plaster surface off the wall front west | DONE |  |  |
| 664 | ModifiedScene | set the wall front west material to made of the plaster surface | DONE |  |  |
| 665 | ModifiedScene | cover the wall front west with the plaster | DONE |  |  |
| 666 | ModifiedScene | remove the glass surface from the wall front west | DONE |  |  |
| 667 | ModifiedScene | take the glass surface off the wall front west | DONE |  |  |
| 668 | ModifiedScene | set the wall front west material to made of the glass surface | DONE |  |  |
| 669 | ModifiedScene | cover the wall front west with the glass | DONE |  |  |
| 670 | ModifiedScene | remove the wood surface from the wall front west | DONE |  |  |
| 671 | ModifiedScene | take the wood surface off the wall front west | DONE |  |  |
| 672 | ModifiedScene | set the wall front west material to made of the wood surface | DONE |  |  |
| 673 | ModifiedScene | cover the wall front west with the wood | DONE |  |  |
| 674 | ModifiedScene | remove the carpet surface from the wall front west | DONE |  |  |
| 675 | ModifiedScene | take the carpet surface off the wall front west | DONE |  |  |
| 676 | ModifiedScene | set the wall front west material to made of the carpet surface | DONE |  |  |
| 677 | ModifiedScene | cover the wall front west with the carpet | DONE |  |  |
| 678 | ModifiedScene | remove the curtain surface from the wall front west | DONE |  |  |
| 679 | ModifiedScene | take the curtain surface off the wall front west | DONE |  |  |
| 680 | ModifiedScene | set the wall front west material to made of the curtain surface | DONE |  |  |
| 681 | ModifiedScene | cover the wall front west with the curtain | DONE |  |  |
| 682 | ModifiedScene | remove the foam surface from the wall front west | DONE |  |  |
| 683 | ModifiedScene | take the foam surface off the wall front west | DONE |  |  |
| 684 | ModifiedScene | set the wall front west material to made of the foam surface | DONE |  |  |
| 685 | ModifiedScene | cover the wall front west with the foam | DONE |  |  |
| 686 | ModifiedScene | set the wall front west surface absorption to 90 | REFUSED |  |  |
| 687 | ModifiedScene | remove the concrete surface from the wall back west | DONE |  |  |
| 688 | ModifiedScene | take the concrete surface off the wall back west | DONE |  |  |
| 689 | ModifiedScene | set the wall back west material to made of the concrete surface | DONE |  |  |
| 690 | ModifiedScene | cover the wall back west with the concrete | REFUSED |  |  |
| 691 | ModifiedScene | remove the brick surface from the wall back west | DONE |  |  |
| 692 | ModifiedScene | take the brick surface off the wall back west | DONE |  |  |
| 693 | ModifiedScene | set the wall back west material to made of the brick surface | DONE |  |  |
| 694 | ModifiedScene | cover the wall back west with the brick | DONE |  |  |
| 695 | ModifiedScene | remove the plaster surface from the wall back west | DONE |  |  |
| 696 | ModifiedScene | take the plaster surface off the wall back west | DONE |  |  |
| 697 | ModifiedScene | set the wall back west material to made of the plaster surface | DONE |  |  |
| 698 | ModifiedScene | cover the wall back west with the plaster | DONE |  |  |
| 699 | ModifiedScene | remove the glass surface from the wall back west | DONE |  |  |
| 700 | ModifiedScene | take the glass surface off the wall back west | DONE |  |  |
| 701 | ModifiedScene | set the wall back west material to made of the glass surface | DONE |  |  |
| 702 | ModifiedScene | cover the wall back west with the glass | DONE |  |  |
| 703 | ModifiedScene | remove the wood surface from the wall back west | DONE |  |  |
| 704 | ModifiedScene | take the wood surface off the wall back west | DONE |  |  |
| 705 | ModifiedScene | set the wall back west material to made of the wood surface | DONE |  |  |
| 706 | ModifiedScene | cover the wall back west with the wood | DONE |  |  |
| 707 | ModifiedScene | remove the carpet surface from the wall back west | DONE |  |  |
| 708 | ModifiedScene | take the carpet surface off the wall back west | DONE |  |  |
| 709 | ModifiedScene | set the wall back west material to made of the carpet surface | DONE |  |  |
| 710 | ModifiedScene | cover the wall back west with the carpet | DONE |  |  |
| 711 | ModifiedScene | remove the curtain surface from the wall back west | DONE |  |  |
| 712 | ModifiedScene | take the curtain surface off the wall back west | DONE |  |  |
| 713 | ModifiedScene | set the wall back west material to made of the curtain surface | DONE |  |  |
| 714 | ModifiedScene | cover the wall back west with the curtain | DONE |  |  |
| 715 | ModifiedScene | remove the foam surface from the wall back west | DONE |  |  |
| 716 | ModifiedScene | take the foam surface off the wall back west | DONE |  |  |
| 717 | ModifiedScene | set the wall back west material to made of the foam surface | DONE |  |  |
| 718 | ModifiedScene | cover the wall back west with the foam | DONE |  |  |
| 719 | ModifiedScene | set the wall back west surface absorption to 90 | REFUSED |  |  |
| 720 | TranslatedObjects | translate the violin in english |  | REFUSED | DONE |
| 721 | TranslatedObjects | translate english the violin |  | REFUSED | DONE |
| 722 | TranslatedObjects | translate it in english | DONE |  |  |
| 723 | TranslatedObjects | translate the violin in english |  | REFUSED | ERROR |
| 724 | TranslatedObjects | translate english the violin |  | REFUSED | DONE |
| 725 | TranslatedObjects | translate the violin in french |  | REFUSED | DONE |
| 726 | TranslatedObjects | translate french the violin |  | REFUSED | DONE |
| 727 | TranslatedObjects | translate it in french | DONE |  |  |
| 728 | TranslatedObjects | translate the violin in french |  | REFUSED | ERROR |
| 729 | TranslatedObjects | translate french the violin |  | REFUSED | DONE |
| 730 | TranslatedObjects | translate the violin in german |  | REFUSED | DONE |
| 731 | TranslatedObjects | translate german the violin |  | REFUSED | DONE |
| 732 | TranslatedObjects | translate it in german | DONE |  |  |
| 733 | TranslatedObjects | translate the violin in german |  | REFUSED | ERROR |
| 734 | TranslatedObjects | translate german the violin |  | REFUSED | DONE |
| 735 | TranslatedObjects | translate the violin in spanish |  | REFUSED | DONE |
| 736 | TranslatedObjects | translate spanish the violin |  | REFUSED | DONE |
| 737 | TranslatedObjects | translate it in spanish | DONE |  |  |
| 738 | TranslatedObjects | translate the violin in spanish |  | REFUSED | ERROR |
| 739 | TranslatedObjects | translate spanish the violin |  | REFUSED | DONE |
| 740 | TranslatedObjects | translate the violin in portuguese |  | REFUSED | DONE |
| 741 | TranslatedObjects | translate portuguese the violin |  | REFUSED | DONE |
| 742 | TranslatedObjects | translate it in portuguese | DONE |  |  |
| 743 | TranslatedObjects | translate the violin in portuguese |  | REFUSED | ERROR |
| 744 | TranslatedObjects | translate portuguese the violin |  | REFUSED | DONE |
| 745 | TranslatedObjects | translate the violin in italian |  | REFUSED | DONE |
| 746 | TranslatedObjects | translate italian the violin |  | REFUSED | DONE |
| 747 | TranslatedObjects | translate it in italian | DONE |  |  |
| 748 | TranslatedObjects | translate the violin in italian |  | REFUSED | ERROR |
| 749 | TranslatedObjects | translate italian the violin |  | REFUSED | DONE |
| 1000 | PropertiesOf | give the properties of violin |  | DONE | DONE |
| 1001 | PropertiesOf | give me the properties of violin |  | DONE | DONE |
| 1002 | PropertiesOf | give all the properties of violin |  | DONE | DONE |
| 1003 | PropertiesOf | give me all the properties of violin |  | DONE | DONE |
| 1004 | PropertiesOf | list the properties of violin |  | DONE | DONE |
| 1005 | PropertiesOf | list all the properties of violin |  | DONE | DONE |
| 1006 | PropertiesOf | show the properties of violin |  | DONE | DONE |
| 1007 | PropertiesOf | show me the properties of violin |  | DONE | DONE |
| 1008 | PropertiesOf | show all the properties of violin |  | DONE | DONE |
| 1009 | PropertiesOf | show me all the properties of violin |  | DONE | DONE |
| 1010 | PropertiesOf | tell me all the properties of violin |  | DONE | DONE |
| 1011 | PropertiesOf | what are all the properties of violin |  | DONE | DONE |
| 1012 | PropertiesOf | display the properties of violin |  | DONE | DONE |
| 1013 | PropertiesOf | what are the properties of violin |  | DONE | DONE |
| 1014 | PropertiesOf | tell me the properties of violin |  | DONE | DONE |
| 1015 | PropertiesOf | describe violin |  | DONE | DONE |
| 1016 | PropertiesOf | give the properties of the sound violin |  | DONE |  |
| 1017 | PropertiesOf | give the properties of the speech speech1 |  |  | DONE |
| 1018 | PropertiesOf | give the properties of pluto | REFUSED |  |  |

## The refusals and their reasons

| Times | Answer (the reason) |
|---|---|
| 48 | holds: a sound is not speech, and only speech is translated (answer: That is not a speech segment: only speech is translated.) |
| 16 | holds: the value the sentence gives is outside what the schema allows, and the answer says which and why (answer: I understood, but that value cannot be used - fraction: 90 should be at most 1.) |
| 8 | holds: a Basic Speech Object has no Level, DeviceID, Audio Qualifier or Acoustic Profile (answer: Level is not a feature of a Basic Speech Object.) |
| 8 | I could not do that: what an Object is like is its Object Editing's. (answer: I could not do that: what an Object is like is its Object Editing's.) |
| 7 | holds: there is no scene named x (only Multimodal Scene Editing says so, for its own kind of scene) (answer: I could not do that: the Module keeps no Multimodal Scene of that name.) |
| 4 | holds: a Basic Speech Object has no Level, DeviceID, Audio Qualifier or Acoustic Profile (answer: DeviceID is not a feature of a Basic Speech Object.) |
| 4 | ParentAudioObjectIDs is not a feature of a Basic Audio Object (it is of an Audio Object). (answer: ParentAudioObjectIDs is not a feature of a Basic Audio Object (it is of an Audio Object).) |
| 4 | I have no saved scene with that name. Say: list my scenes. (answer: I have no saved scene with that name. Say: list my scenes.) |
| 3 | I could not do that: the Module keeps no Acoustic Profile named "x". (answer: I could not do that: the Module keeps no Acoustic Profile named "x".) |
| 2 | I could not do that: the scene x uses it: give it other acoustics first (apply another acoustic profile), then delete x. (answer: I could not do that: the scene x uses it: give it other acoustics first (apply another acoustic profile), then delete x.) |
| 2 | holds: the value the sentence gives is outside what the schema allows, and the answer says which and why (answer: I understood, but that value cannot be used - direct sound factor: 2 should be at most 1.) |
| 1 | I could not do that: the Module keeps no Speech Object of that name. (answer: I could not do that: the Module keeps no Speech Object of that name.) |
| 1 | I could not do that: the Module keeps no Acoustic Profile named "x two the scene". (answer: I could not do that: the Module keeps no Acoustic Profile named "x two the scene".) |
| 1 | There is no sound called pluto. The sounds in the scene are: violin, violin 2, violin 3, violin 4, violin 5, speech1. (answer: There is no sound called pluto. The sounds in the scene are: violin, violin 2, violin 3, violin 4, violin 5, speech1.) |

## Where each kind of error comes from

| Kind of error | Times | Where it comes from |
|---|---|---|
| asked back for what the sentence says (the rule gives the command) | 15 | No rule matched in the JSON Interface, which then answers with the Asks of the guide (AIMs\MMC\V2.5\JSI\JsiAimProcessor.cs, about line 425: PatternQuestion, then guide.Asks by words; the Asks are in Apps\CAE\ASM\Grammar\asm-context.base.json, compiled into AsmApplicationContext.json). For "speech1" the rule did not match because a rule about a member takes a name of the set Members, and the JSON Interface fills Members from the listing of the Audio Scene only (the window log: "Members":[{"ObjectID":"violin"...}]): a speech segment is never a member, so moving, placing or timing it falls to the questions. For a sound, the rules about time ("start of violin is 14") are answered by the Ask "When does it end?" although the rule gives a start alone. |
| the reason does not hold: speech1 is a speech segment | 6 | see the log lines of each error below |
| a sentence of the grammar not understood | 3 | The pattern of the rule accepts the sentence, the JSON Interface does not match it: JsiAimProcessor.cs DidNotUnderstand (line ~301). Seen with a speech segment (its name is not in the set the rule takes, see the first row), with short forms that need an object waiting ("here", "at 1 2") and with words the interface reads differently ("play 5x1", "doppler direct sound factor 2", "absorption to 90"). |
| no answer | 3 | No answer within 90 s (see the log lines below). |
| the wrong object changed (violin, not speech1) | 1 | see the log lines of each error below |

## The errors (28)

### Rule 19 (AddedObjects, none): a sentence of the grammar not understood
- Sentence: `here`
- Answer: I did not understand "here". Try: put the speech1 at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 0, 0, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": [0, 0, 0]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
02:49:29.854  [device SpeechReport] delivered CAE-UCM-V1.0: {"Header":"CAE-UCM-V1.0","UserCommandID":"375368f7-8072-4944-bc73-f1712d25e6b5","UserCommandTime":{"Header":"OSD-STM-V1.5","SimpleTimeID":"a95317e8-aa86-43f7-8186-93a0e30fc695","SimpleTimeData":[{"FlagsByte":1,"StartTime":1796262569.841,"EndTime":1796262569.841,"AccuracyMode":"single","AccuracyPlusMinus":0}]},"UserCommandRS":{"ReportTime":{"Header":"OSD-STM-V1.5","SimpleTimeID":"b28be5a8-962d-4aa7-818c-374b3af08e7c","SimpleTimeData":[{"FlagsByte":1,"StartTime":1796262569.842,"EndTime":1796262569.842,"AccuracyMode":"single","AccuracyPlusMinus":0,"TimeType":true,"TimeUnit":"00"}]},"Outcome":"Failed","Actions":[{"Action":"AddedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"where an Object is in a Scene is Speech Scene Editing\u0027s"}]}}
02:49:29.867  [device SpeechSceneRep] delivered CAE-UCM-V1.0: {"Header":"CAE-UCM-V1.0","UserCommandID":"375368f7-8072-4944-bc73-f1712d25e6b5","UserCommandTime":{"Header":"OSD-STM-V1.5","SimpleTimeID":"a95317e8-aa86-43f7-8186-93a0e30fc695","SimpleTimeData":[{"FlagsByte":1,"StartTime":1796262569.841,"EndTime":1796262569.841,"AccuracyMode":"single","AccuracyPlusMinus":0}]},"UserCommandRS":{"ReportTime":{"Header":"OSD-STM-V1.5","SimpleTimeID":"93aaec50-7599-407c-89a3-bea323dbd284","SimpleTimeData":[{"FlagsByte":1,"StartTime":1796262569.861,"EndTime":1796262569.861,"AccuracyMode":"single","AccuracyPlusMinus":0,"TimeType":true,"TimeUnit":"00"}]},"Outcome":"Failed","Actions":[{"Action":"AddedObjects","ObjectID":"violin 2","Outcome":"Failed","Reason":"no such Basic Speech Object"}]}}
02:49:29.869  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
02:49:29.870  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
02:49:29.882  [device ObjectReport] delivered CAE-UCM-V1.0: 375368f7-8072-4944-bc73-f1712d25e6b5 RS {"Outcome":"Ignored","Actions":[]}
02:49:29.882  [window] report on an object command: 620 bytes
02:49:29.888  [window] the scene as heard: no room acoustics (profile in the scene: False, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
02:49:29.930  [window] scene: 1 sound(s), room 6 x 4 m, ceiling 2.5 m
02:49:29.942  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin 2","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5",...
02:49:30.044  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"stage","AudioSceneDescriptorsSpaceTime":{"Header...
02:49:30.063  [window] the scene as heard: no room acoustics (profile in the scene: False, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
02:49:30.104  [window] scene: 1 sound(s), room 6 x 4 m, ceiling 2.5 m
02:49:30.164  [device SceneReport] delivered CAE-UCM-V1.0: {"Header":"CAE-UCM-V1.0","UserCommandID":"375368f7-8072-4944-bc73-f1712d25e6b5","UserCommandTime":{"Header":"OSD-STM-V1.5","SimpleTimeID":"a95317e8-aa86-43f7-8186-93a0e30fc695","SimpleTimeData":[{"FlagsByte":1,"StartTime":1796262569.841,"EndTime":1796262569.841,"AccuracyMode":"single","AccuracyPlusMinus":0}]},"UserCommandRS":{"ReportTime":{"Header":"OSD-STM-V1.5","SimpleTimeID":"b3dfac12-6543-4ba2-850c-723888b787c9","SimpleTimeData":[{"FlagsByte":1,"StartTime":1796262570.069,"EndTime":1796262570.069,"AccuracyMode":"single","AccuracyPlusMinus":0,"TimeType":true,"TimeUnit":"00"}]},"Outcome":"Done","Actions":[{"Action":"AddedObjects","ObjectID":"violin 2","Outcome":"Done","ResultID":"stage"}]}}
02:49:30.182  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"46eb601e-1cfa-4a95-88b4-599ad2b5389b","BasicTextData":[{"Data":"Done: put ...
02:49:30.182  [window] answer shown (and to be spoken): Done: put violin 2 in the scene.
```

### Rule 94 (AddedObjects, none): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in it is at 1 and 2 and 0 metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 1, 2, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
02:56:35.717  [window] Enter pressed, text: bring in it is at 1 and 2 and 0 metre
02:56:35.718  [status] Thinking...
02:56:35.718  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"7102883f-018b-4519-bf71-8de9279c0c5b","BasicTextData":[{"Data":"bring in i...
02:56:35.807  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"5b51531f-80dd-4d49-ba92-8cc05d4b7773","BasicTextData":[{"Data":"Where do y...
02:56:35.807  [window] answer shown (and to be spoken): Where do you want to put it? For example: x 2, y 1.
02:56:35.807  [status] Ready.
02:56:36.079  [device ReplySpeech] delivered OSD-BSO-V1.5: {"Header":"OSD-BSO-V1.5","BasicSpeechObjectID":"52207775-4981-43cb-8c88-9a86e6ebcf77","BasicSpeechObjectTime":{"Header":...
02:56:36.079  [window] text mode: the answer is written, not said
```

### Rule 95 (AddedObjects, none): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in it is at x 1 metre and y 2 metre and z 0 metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 1, 2, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
02:56:40.830  [window] Enter pressed, text: bring in it is at x 1 metre and y 2 metre and z 0 metre
02:56:40.830  [status] Thinking...
02:56:40.831  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"19c5c7fa-e5dc-44aa-ab8d-c07a7e6eb435","BasicTextData":[{"Data":"bring in i...
02:56:40.923  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"2c370d3e-09fb-4ce3-9dbf-2237fd91517e","BasicTextData":[{"Data":"Where do y...
02:56:40.923  [window] answer shown (and to be spoken): Where do you want to put it? For example: x 2, y 1.
02:56:40.923  [status] Ready.
02:56:41.187  [device ReplySpeech] delivered OSD-BSO-V1.5: {"Header":"OSD-BSO-V1.5","BasicSpeechObjectID":"2a552f7c-59df-4fe2-a62a-21eee7171f36","BasicSpeechObjectTime":{"Header":...
02:56:41.188  [window] text mode: the answer is written, not said
```

### Rule 96 (AddedObjects, none): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in it is at x 1 metre and y 2 metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 1, 2, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", 0]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
02:56:40.830  [window] Enter pressed, text: bring in it is at x 1 metre and y 2 metre and z 0 metre
02:56:40.830  [status] Thinking...
02:56:40.831  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"19c5c7fa-e5dc-44aa-ab8d-c07a7e6eb435","BasicTextData":[{"Data":"bring in i...
02:56:40.923  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"2c370d3e-09fb-4ce3-9dbf-2237fd91517e","BasicTextData":[{"Data":"Where do y...
02:56:40.923  [window] answer shown (and to be spoken): Where do you want to put it? For example: x 2, y 1.
02:56:40.923  [status] Ready.
02:56:41.187  [device ReplySpeech] delivered OSD-BSO-V1.5: {"Header":"OSD-BSO-V1.5","BasicSpeechObjectID":"2a552f7c-59df-4fe2-a62a-21eee7171f36","BasicSpeechObjectTime":{"Header":...
02:56:41.188  [window] text mode: the answer is written, not said
```

### Rule 97 (AddedObjects, none): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in it is at position 1 metre and 2 metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 1, 2, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", 0]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 97 (AddedObjects, none): a sentence of the grammar not understood
- Sentence: `at 1 2`
- Answer: I did not understand "at 1 2". Try: put the speech1 at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", 0]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
02:56:24.976  [window] Enter pressed, text: violin at 1 2
02:56:24.976  [status] Thinking...
02:56:24.976  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"e159af9f-85a6-463d-8f57-8895c6118e7f","BasicTextData":[{"Data":"violin at ...
02:56:25.015  [device MultimodalRep] delivered CAE-UCM-V1.0: f80e3547-d8d3-445e-a262-d7a5f607c035 RS {"Outcome":"Failed","Actions":[{"Action":"MovedObjects","ObjectID":"violin","Outcome":"Failed","Reason":"no Multimodal Scene is open"}]}
02:56:25.028  [device SpeechReport] delivered CAE-UCM-V1.0: f80e3547-d8d3-445e-a262-d7a5f607c035 RS {"Outcome":"Failed","Actions":[{"Action":"MovedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"where an Object is in a Scene is Speech Scene Editing\u0027s"}]}
02:56:25.032  [device ObjectReport] delivered CAE-UCM-V1.0: f80e3547-d8d3-445e-a262-d7a5f607c035 RS {"Outcome":"Failed","Actions":[{"Action":"MovedObjects","ObjectID":"violin 2","Outcome":"NotSupported","Reason":"where an Object is in a Scene is Audio Scene Editing\u0027s"}]}
02:56:25.032  [window] report on an object command: 762 bytes
02:56:25.036  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
02:56:25.037  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
02:56:25.051  [device SpeechSceneRep] delivered CAE-UCM-V1.0: f80e3547-d8d3-445e-a262-d7a5f607c035 RS {"Outcome":"Failed","Actions":[{"Action":"MovedObjects","ObjectID":"violin","Outcome":"Failed","Reason":"the open Scene has no such member"}]}
02:56:25.064  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
02:56:25.097  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
02:56:25.100  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin 2","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5",...
02:56:25.326  [device SceneReport] delivered CAE-UCM-V1.0: f80e3547-d8d3-445e-a262-d7a5f607c035 RS {"Outcome":"Done","Actions":[{"Action":"MovedObjects","ObjectID":"violin","Outcome":"Done","ResultID":"stage"}]}
02:56:25.337  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"907daa15-ab7e-4a51-9282-388018706eab","BasicTextData":[{"Data":"Done: upda...
```

### Rule 165 (AddedObjects, none): no answer
- Sentence: `up`
- Answer: Done: updated speech1.
- Scene after:  violin at 0, -1, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 0, -1, 1, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
02:57:12.943  [device SpeechSceneRep] delivered CAE-UCM-V1.0: eb67b751-cea8-4343-a7d3-e04863876910 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
02:57:12.946  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin 2","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5",...
02:57:12.947  [device SpeechReport] delivered CAE-UCM-V1.0: eb67b751-cea8-4343-a7d3-e04863876910 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
02:57:12.956  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
02:57:12.957  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
02:57:12.972  [device MultimodalRep] delivered CAE-UCM-V1.0: eb67b751-cea8-4343-a7d3-e04863876910 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
02:57:12.973  [window] report on an object command: 732 bytes
02:57:13.039  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin 2","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5",...
02:57:13.098  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"stage","AudioSceneDescriptorsSpaceTime":{"Header...
02:57:13.141  [window] the scene as heard: no room acoustics (profile in the scene: False, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
02:57:13.148  [device SceneReport] delivered CAE-UCM-V1.0: eb67b751-cea8-4343-a7d3-e04863876910 RS {"Outcome":"Done","Actions":[{"Action":"ListedObjects","Outcome":"Done"}],"ListedObjects":[{"ObjectID":"stage","Kind":"Audio Scene","MemberObjectIDs":["violin","violin 2"],"Duration":10,"ObjectCount":2,"Members":[{"ObjectID":"violin","PoV":{"Header":"OSD-OSA-V1.5","ObjectSpatialAttitudeID":"1063f0f0-1049-4cff-a642-76fb6dbf0067","Position":{"Header":"OSD-OPS-V1.5","PositionID":"5d5924bc-ec74-41ad-89f4-d54ab5ff7a1e","CartPosition":[1,2,0]},"Orientation":{"Header":"OSD-OOR-V1.5","OrientationID":"8cab4fa1-7b73-45a4-8ab4-2afac24a56f6","Orientation":[0,0,180]}}},{"ObjectID":"violin 2","PoV":{"Header":"OSD-OSA-V1.5","ObjectSpatialAttitudeID":"657858d5-52de-4f60-8f20-7fbc7fe2417a","Position":{"Header":"OSD-OPS-V1.5","PositionID":"28a1fee7-46b6-49df-8cda-6a18ff2fb0fd","CartPosition":[0,0,0]},"Orientation":{"Header":"OSD-OOR-V1.5","OrientationID":"938f0502-85fd-4934-ae2e-56f2607aad42","Orientation":[0,0,180]}}}]}]}
02:57:13.192  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 971ad768-58c9-4952-b4e7-3a9377bf0614 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","ObjectID":"stage","Outcome":"Failed","Reason":"the Module keeps no Speech Scene of that name"}]}
02:57:13.195  [device MultimodalRep] delivered CAE-UCM-V1.0: 971ad768-58c9-4952-b4e7-3a9377bf0614 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Speech Scenes are listed by Speech Scene Editing"}]}
02:57:13.202  [device SpeechReport] delivered CAE-UCM-V1.0: 971ad768-58c9-4952-b4e7-3a9377bf0614 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Speech Scenes are listed by Speech Scene Editing"}]}
02:57:13.211  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
```

### Rule 115 (ChangedObjects, speech): the wrong object changed (violin, not speech1)
- Sentence: `rename the speech1 as be x`
- Answer: Done: changed speech1.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Name": "{text}"}]}}}`
- The window's log (the first three errors of each kind carry it):
```
05:50:57.851  [window] Enter pressed, text: rename the speech1 as be x
05:50:57.851  [status] Thinking...
05:50:57.851  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"d5c8fb91-cfeb-402c-ba5f-971faa36ac07","BasicTextData":[{"Data":"rename the...
05:50:57.914  [device MultimodalRep] delivered CAE-UCM-V1.0: d2e4ce40-b0c8-4937-8ad6-18984b5622f4 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
05:50:57.923  [device SpeechSceneRep] delivered CAE-UCM-V1.0: d2e4ce40-b0c8-4937-8ad6-18984b5622f4 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
05:50:57.923  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
05:50:57.924  [device SpeechReport] delivered CAE-UCM-V1.0: d2e4ce40-b0c8-4937-8ad6-18984b5622f4 RS {"Outcome":"Done","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"Done","ResultID":"x"}]}
05:50:57.929  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
05:50:57.932  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"x","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","Time":{...
05:50:57.933  [device ObjectReport] delivered CAE-UCM-V1.0: d2e4ce40-b0c8-4937-8ad6-18984b5622f4 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"Failed","Reason":"the Module keeps no Object of that name"}]}
05:50:57.933  [window] report on an object command: 737 bytes
05:50:57.933  [window] speech x as the Module holds it: 185504 bytes, hash 98B9EB50E794
05:50:57.959  [device SceneReport] delivered CAE-UCM-V1.0: d2e4ce40-b0c8-4937-8ad6-18984b5622f4 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
05:50:57.970  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"a0c89568-a213-433e-8892-b4d0a655a194","BasicTextData":[{"Data":"Done: chan...
05:50:57.970  [window] answer shown (and to be spoken): Done: changed speech1.
```

### Rule 27 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `apply x to the scene`
- Answer: I did not understand "apply x to the scene". Try: put the speech1 at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin 2 at 0, 0, 0, facing 180; violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": "{pname}"}}}`
- The window's log (the first three errors of each kind carry it):
```
03:33:14.253  [window] Enter pressed, text: apply x to the scene
03:33:14.254  [status] Thinking...
03:33:14.255  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"2471fc38-8e14-416b-99e8-968d8aac29db","BasicTextData":[{"Data":"apply x to...
03:33:14.347  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"3ba6e032-6d3b-4668-b9bf-80c5b3b913dc","BasicTextData":[{"Data":"I did not ...
03:33:14.348  [window] answer shown (and to be spoken): I did not understand "apply x to the scene". Try: put the speech1 at x 2, y 1, or place a room of 4 by 4 metres.
03:33:14.348  [status] Ready.
03:33:14.863  [device ReplySpeech] delivered OSD-BSO-V1.5: {"Header":"OSD-BSO-V1.5","BasicSpeechObjectID":"bc921e99-7098-4434-86e3-d0444712b860","BasicSpeechObjectTime":{"Header":...
03:33:14.863  [window] text mode: the answer is written, not said
```

### Rule 32 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the start time of the violin is 1 second 4 second`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 32 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the start time of the speech1 is 1 second 4 second`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 33 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the end time of the violin is 4 second 1 second`
- Answer: When does it start? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 33 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `end of violin is 4 to 1`
- Answer: When does it start? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 33 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the end time of the speech1 is 4 second 1 second`
- Answer: When does it start? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 33 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `end of speech1 is 4 to 1`
- Answer: When does it start? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 35 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the violin last start 1 second 4 second`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 35 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the speech1 last start 1 second 4 second`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 37 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `set violin start 1 4`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 37 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `set speech1 start 1 4`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 0, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 39 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the right by 1 a metre`
- Answer: When does it start? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 4, 0, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 3, 0, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 125 (MovedObjects, none): no answer
- Sentence: `1`
- Answer: Done: updated speech1.
- Scene after:  violin at 1, 2, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 1, 2, 1, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:10:49.569  [status] Text: type and press Enter.
03:10:49.700  [status] Wait while the avatar loads.
03:10:52.145  [status] Wait while the audio scene module starts. The first time takes a minute.
03:10:52.254  [workflow] workflow ASM-VCI over 1CAE-ASM-V1.0-I01
03:10:52.323  [workflow] [C] started 1CAE-ASM-V1.0-I01
03:10:52.325  [status] Text: type and press Enter.
03:10:52.325  [status] Ready.
03:10:52.334  [workflow] device "Voice": stream Voice (OSD-BSO-V1.5)
03:10:52.334  [workflow] device "SoundIn": stream ObjectCommand (CAE-UCM-V1.0)
03:10:52.334  [workflow] device "SceneCommand": stream SceneCommand (CAE-UCM-V1.0:2)
03:10:52.334  [workflow] device "SpeechCommand": stream SpeechCommand (CAE-UCM-V1.0:3)
03:10:52.334  [workflow] device "SpeechSceneCommand": stream SpeechSceneCommand (CAE-UCM-V1.0:4)
03:10:52.334  [workflow] device "SceneIn": stream OpenScene (OSD-ASD-V1.5)
03:10:52.334  [workflow] device "TypedIn": stream TypedText (OSD-BTO-V1.5)
03:10:52.335  [workflow] device "Heard": deliver Heard (OSD-BTO-V1.5)
```

### Rule 171 (MovedObjects, none): no answer
- Sentence: `up`
- Answer: Done: updated speech1.
- Scene after:  violin at 0, -1, 0, facing 180; violin 2 at 0, 0, 0, facing 180; speech1 at 0, -1, 1, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:10:58.325  [device SpeechSceneRep] delivered CAE-UCM-V1.0: b347feb0-9a85-4ce6-814b-d456f5119dd1 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
03:10:58.332  [device SpeechReport] delivered CAE-UCM-V1.0: b347feb0-9a85-4ce6-814b-d456f5119dd1 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
03:10:58.341  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:10:58.343  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:10:58.354  [device MultimodalRep] delivered CAE-UCM-V1.0: b347feb0-9a85-4ce6-814b-d456f5119dd1 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
03:10:58.355  [device ObjectReport] delivered CAE-UCM-V1.0: b347feb0-9a85-4ce6-814b-d456f5119dd1 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
03:10:58.356  [window] report on an object command: 732 bytes
03:10:58.419  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin 2","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5",...
03:10:58.475  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"stage","AudioSceneDescriptorsSpaceTime":{"Header...
03:10:58.515  [window] the scene as heard: no room acoustics (profile in the scene: False, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
03:10:58.596  [device SceneReport] delivered CAE-UCM-V1.0: b347feb0-9a85-4ce6-814b-d456f5119dd1 RS {"Outcome":"Done","Actions":[{"Action":"ListedObjects","Outcome":"Done"}],"ListedObjects":[{"ObjectID":"stage","Kind":"Audio Scene","MemberObjectIDs":["violin","violin 2"],"Duration":10,"ObjectCount":2,"Members":[{"ObjectID":"violin","PoV":{"Header":"OSD-OSA-V1.5","ObjectSpatialAttitudeID":"1063f0f0-1049-4cff-a642-76fb6dbf0067","SpatialAttitudeTime":{"Header":"OSD-STM-V1.5","SimpleTimeID":"time","SimpleTimeData":[{"FlagsByte":0,"StartTime":1,"EndTime":4,"AccuracyMode":"single","AccuracyPlusMinus":0,"TimeType":false,"TimeUnit":"00"}]},"Position":{"Header":"OSD-OPS-V1.5","PositionID":"d3d4285c-4e52-4ba6-89ed-89b572e19cad","CartPosition":[1,2,0]},"Orientation":{"Header":"OSD-OOR-V1.5","OrientationID":"8cab4fa1-7b73-45a4-8ab4-2afac24a56f6","Orientation":[0,0,180]}},"Time":{"Header":"OSD-STM-V1.5","SimpleTimeID":"time","SimpleTimeData":[{"FlagsByte":0,"StartTime":1,"EndTime":4,"AccuracyMode":"single","AccuracyPlusMinus":0,"TimeType":false,"TimeUnit":"00"}]}},{"ObjectID":"violin 2","PoV":{"Header":"OSD-OSA-V1.5","ObjectSpatialAttitudeID":"657858d5-52de-4f60-8f20-7fbc7fe2417a","Position":{"Header":"OSD-OPS-V1.5","PositionID":"2109fe4d-5c26-4e17-807b-09ce3809b2dc","CartPosition":[0,0,0]},"Orientation":{"Header":"OSD-OOR-V1.5","OrientationID":"938f0502-85fd-4934-ae2e-56f2607aad42","Orientation":[0,0,180]}}}]}]}
03:10:58.598  [window] scene: 2 sound(s), room 6 x 4 m, ceiling 2.5 m
03:10:58.632  [device MultimodalRep] delivered CAE-UCM-V1.0: 28378bcd-6d90-450a-a811-5360d43d379f RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Speech Scenes are listed by Speech Scene Editing"}]}
03:10:58.647  [device SpeechReport] delivered CAE-UCM-V1.0: 28378bcd-6d90-450a-a811-5360d43d379f RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Speech Scenes are listed by Speech Scene Editing"}]}
03:10:58.648  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 28378bcd-6d90-450a-a811-5360d43d379f RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","ObjectID":"stage","Outcome":"Failed","Reason":"the Module keeps no Speech Scene of that name"}]}
```

### Rule 723 (TranslatedObjects, speech): the reason does not hold: speech1 is a speech segment
- Sentence: `translate the speech1 in english`
- Answer: That is not a speech segment: only speech is translated.
- Scene after:  violin at 1, 2, 0, facing 180; violin 2 at 0, 0, 0, facing 180; violin 3 at 0, 0, 0, facing 180; violin 4 at 0, 0, 0, facing 180; speech1-en 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "en"}}}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
06:19:49.319  [window] Enter pressed, text: translate the speech1 in english
06:19:49.320  [status] Thinking...
06:19:49.320  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"64639428-ee3b-4c25-8cbd-7f7f7c2ef05f","BasicTextData":[{"Data":"translate ...
06:19:49.396  [device MultimodalRep] delivered CAE-UCM-V1.0: 4120c4a7-2be0-41d3-8f1e-5d41e6b0ebb2 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
06:19:49.399  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 4120c4a7-2be0-41d3-8f1e-5d41e6b0ebb2 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"stage","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
06:19:49.411  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
06:19:49.415  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
06:19:49.416  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
06:19:49.418  [device ObjectReport] delivered CAE-UCM-V1.0: 4120c4a7-2be0-41d3-8f1e-5d41e6b0ebb2 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"violin 4","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
06:19:49.418  [window] report on an object command: 751 bytes
06:19:49.432  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
06:19:49.476  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin 4","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5",...
06:19:49.566  [device SceneReport] delivered CAE-UCM-V1.0: 4120c4a7-2be0-41d3-8f1e-5d41e6b0ebb2 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"stage","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
06:19:49.846  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"stage","AudioSceneDescriptorsSpaceTime":{"Header...
06:19:49.923  [window] the scene as heard: no room acoustics (profile in the scene: True, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
```

### Rule 728 (TranslatedObjects, speech): the reason does not hold: speech1 is a speech segment
- Sentence: `translate the speech1 in french`
- Answer: That is not a speech segment: only speech is translated.
- Scene after:  violin at 1, 2, 0, facing 180; violin 2 at 0, 0, 0, facing 180; violin 3 at 0, 0, 0, facing 180; violin 4 at 0, 0, 0, facing 180; speech1-en 2 at -1, 2, 0, facing 180; speech1-en at -1, 2, 0, facing 180; speech1-fr 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "fr"}}}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
06:24:44.966  [window] Enter pressed, text: translate the speech1 in french
06:24:44.967  [status] Thinking...
06:24:44.967  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"ed48124a-5bcb-426c-af9f-ed35f569fa01","BasicTextData":[{"Data":"translate ...
06:24:45.061  [device MultimodalRep] delivered CAE-UCM-V1.0: fa355300-063f-42dc-84d0-5bbf804e836a RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
06:24:45.078  [device SpeechSceneRep] delivered CAE-UCM-V1.0: fa355300-063f-42dc-84d0-5bbf804e836a RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"stage","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
06:24:45.083  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
06:24:45.083  [device ObjectReport] delivered CAE-UCM-V1.0: fa355300-063f-42dc-84d0-5bbf804e836a RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"violin 4","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
06:24:45.084  [window] report on an object command: 753 bytes
06:24:45.084  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
06:24:45.101  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
06:24:45.127  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
06:24:45.141  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin 4","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5",...
06:24:45.231  [device SceneReport] delivered CAE-UCM-V1.0: fa355300-063f-42dc-84d0-5bbf804e836a RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"stage","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
06:24:45.517  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"stage","AudioSceneDescriptorsSpaceTime":{"Header...
06:24:45.585  [window] the scene as heard: no room acoustics (profile in the scene: True, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
```

### Rule 733 (TranslatedObjects, speech): the reason does not hold: speech1 is a speech segment
- Sentence: `translate the speech1 in german`
- Answer: That is not a speech segment: only speech is translated.
- Scene after:  violin at 1, 2, 0, facing 180; violin 2 at 0, 0, 0, facing 180; violin 3 at 0, 0, 0, facing 180; violin 4 at 0, 0, 0, facing 180; speech1-en 2 at -1, 2, 0, facing 180; speech1-en at -1, 2, 0, facing 180; speech1-fr 2 at -1, 2, 0, facing 180; speech1-fr at -1, 2, 0, facing 180; speech1-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
06:29:38.950  [window] Enter pressed, text: translate the speech1 in german
06:29:38.950  [status] Thinking...
06:29:38.950  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"f520da8f-b36b-4855-8de5-2c6a73e0dfc3","BasicTextData":[{"Data":"translate ...
06:29:39.023  [device MultimodalRep] delivered CAE-UCM-V1.0: 27d9d80a-af7b-486c-863e-27b982c4011c RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
06:29:39.041  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
06:29:39.042  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
06:29:39.044  [device ObjectReport] delivered CAE-UCM-V1.0: 27d9d80a-af7b-486c-863e-27b982c4011c RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"violin 4","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
06:29:39.045  [window] report on an object command: 753 bytes
06:29:39.049  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 27d9d80a-af7b-486c-863e-27b982c4011c RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"stage","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
06:29:39.075  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
06:29:39.113  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"stage","SpeechSceneDescriptorsSpaceTime":{"Head...
06:29:39.118  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin 4","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5",...
06:29:39.189  [device SceneReport] delivered CAE-UCM-V1.0: 27d9d80a-af7b-486c-863e-27b982c4011c RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"stage","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
06:29:39.469  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"stage","AudioSceneDescriptorsSpaceTime":{"Header...
06:29:39.541  [window] the scene as heard: no room acoustics (profile in the scene: True, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
```

### Rule 738 (TranslatedObjects, speech): the reason does not hold: speech1 is a speech segment
- Sentence: `translate the speech1 in spanish`
- Answer: That is not a speech segment: only speech is translated.
- Scene after:  violin at 1, 2, 0, facing 180; violin 2 at 0, 0, 0, facing 180; violin 3 at 0, 0, 0, facing 180; violin 4 at 0, 0, 0, facing 180; speech1-en 2 at -1, 2, 0, facing 180; speech1-en at -1, 2, 0, facing 180; speech1-fr 2 at -1, 2, 0, facing 180; speech1-fr at -1, 2, 0, facing 180; speech1-de 2 at -1, 2, 0, facing 180; speech1-de at -1, 2, 0, facing 180; speech1-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 743 (TranslatedObjects, speech): the reason does not hold: speech1 is a speech segment
- Sentence: `translate the speech1 in portuguese`
- Answer: That is not a speech segment: only speech is translated.
- Scene after:  violin at 1, 2, 0, facing 180; violin 2 at 0, 0, 0, facing 180; violin 3 at 0, 0, 0, facing 180; violin 4 at 0, 0, 0, facing 180; speech1-en 2 at -1, 2, 0, facing 180; speech1-en at -1, 2, 0, facing 180; speech1-fr 2 at -1, 2, 0, facing 180; speech1-fr at -1, 2, 0, facing 180; speech1-de 2 at -1, 2, 0, facing 180; speech1-de at -1, 2, 0, facing 180; speech1-es 2 at -1, 2, 0, facing 180; speech1-es at -1, 2, 0, facing 180; speech1-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 748 (TranslatedObjects, speech): the reason does not hold: speech1 is a speech segment
- Sentence: `translate the speech1 in italian`
- Answer: That is not a speech segment: only speech is translated.
- Scene after:  violin at 1, 2, 0, facing 180; violin 2 at 0, 0, 0, facing 180; violin 3 at 0, 0, 0, facing 180; violin 4 at 0, 0, 0, facing 180; speech1-en 2 at -1, 2, 0, facing 180; speech1-en at -1, 2, 0, facing 180; speech1-fr 2 at -1, 2, 0, facing 180; speech1-fr at -1, 2, 0, facing 180; speech1-de 2 at -1, 2, 0, facing 180; speech1-de at -1, 2, 0, facing 180; speech1-es 2 at -1, 2, 0, facing 180; speech1-es at -1, 2, 0, facing 180; speech1-pt 2 at -1, 2, 0, facing 180; speech1-pt at -1, 2, 0, facing 180; speech1-it 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

