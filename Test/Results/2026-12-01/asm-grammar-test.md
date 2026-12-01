# ASM: the test made from the grammar (N-59)

Run of the night of 2026-12-01: 1747 sentences from 746 rules of the grammar (Apps\CAE\ASM\Access\AsmApplicationContext.json, 748 Rules made by compile.py from asm-grammar.json), said to the ASM window in script mode against a local Controller of its own (never MPAI as a Service, never the user's storage). Verdicts: DONE 1419, ERROR 308, REFUSED 20.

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
| 30 | MovedObjects | set the start time of the violin is1 second4 second |  | ERROR | ERROR |
| 31 | MovedObjects | set the end time of the violin is4 second1 second |  | ERROR | ERROR |
| 32 | MovedObjects | set the violin duration1 second4 second |  | DONE | DONE |
| 33 | MovedObjects | set the violin last start1 second4 second |  | ERROR | ERROR |
| 34 | MovedObjects | set the duration of the violin should be starting at 1 second and ending at 4 second |  | DONE | DONE |
| 35 | MovedObjects | set the violin to starting at 1 second and ending at 4 second |  | ERROR | ERROR |
| 36 | MovedObjects | bring in the violin by 1 a metre to the right |  | DONE | ERROR |
| 37 | MovedObjects | bring in the violin to the right by 1 a metre |  | DONE | ERROR |
| 38 | MovedObjects | bring in the violin by 1 a metre to the left |  | DONE | ERROR |
| 39 | MovedObjects | bring in the violin to the left by 1 a metre |  | DONE | ERROR |
| 40 | MovedObjects | bring in the violin by 1 a metre to the forward |  | DONE | ERROR |
| 41 | MovedObjects | bring in the violin to the forward by 1 a metre |  | DONE | ERROR |
| 42 | MovedObjects | bring in the violin by 1 a metre to the back |  | DONE | ERROR |
| 43 | MovedObjects | bring in the violin to the back by 1 a metre |  | DONE | ERROR |
| 44 | MovedObjects | bring in the violin by 1 a metre to the up |  | DONE | ERROR |
| 45 | MovedObjects | bring in the violin to the up by 1 a metre |  | DONE | ERROR |
| 46 | MovedObjects | bring in the violin by 1 a metre to the down |  | DONE | ERROR |
| 47 | MovedObjects | bring in the violin to the down by 1 a metre |  | DONE | ERROR |
| 48 | AddedObjects | bring in the violin by 1 a metre to the right |  | DONE | ERROR |
| 49 | AddedObjects | bring in the violin to the right by 1 a metre |  | DONE | ERROR |
| 50 | AddedObjects | bring in the violin by 1 a metre to the left |  | DONE | ERROR |
| 51 | AddedObjects | bring in the violin to the left by 1 a metre |  | DONE | ERROR |
| 52 | AddedObjects | bring in the violin by 1 a metre to the forward |  | DONE | ERROR |
| 53 | AddedObjects | bring in the violin to the forward by 1 a metre |  | DONE | ERROR |
| 54 | AddedObjects | bring in the violin by 1 a metre to the back |  | DONE | ERROR |
| 55 | AddedObjects | bring in the violin to the back by 1 a metre |  | DONE | ERROR |
| 56 | AddedObjects | bring in the violin by 1 a metre to the up |  | DONE | ERROR |
| 57 | AddedObjects | bring in the violin to the up by 1 a metre |  | DONE | ERROR |
| 58 | AddedObjects | bring in the violin by 1 a metre to the down |  | DONE | ERROR |
| 59 | AddedObjects | bring in the violin to the down by 1 a metre |  | DONE | ERROR |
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
| 85 | MovedObjects | bring in the violin is at x 1 metre and y 2 metre and z 0 metre |  | DONE | ERROR |
| 86 | MovedObjects | bring in the violin is at x 1 metre and y 2 metre |  | DONE | ERROR |
| 87 | MovedObjects | bring in the violin is at position 1 metre and 2 metre |  | DONE | DONE |
| 88 | AddedObjects | bring in the violin is at 1 and 2 and 0 metre |  | DONE | DONE |
| 89 | AddedObjects | bring in the violin is at x 1 metre and y 2 metre and z 0 metre |  | DONE | ERROR |
| 90 | AddedObjects | bring in the violin is at x 1 metre and y 2 metre |  | DONE | ERROR |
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
| 110 | RemovedObjects | remove the violin from the scene |  | ERROR | ERROR |
| 111 | RemovedObjects | remove the violin from the scene |  | ERROR | ERROR |
| 112 | DeletedObjects | delete the violin from the store |  | ERROR | ERROR |
| 113 | ChangedObjects | rename the violin as be x |  | ERROR | ERROR |
| 114 | ModifiedScene | please play it on the headphones output | DONE |  |  |
| 115 | ModifiedScene | please play it on the stereo speakers output | DONE |  |  |
| 116 | ModifiedScene | please play it on the mono output | DONE |  |  |
| 117 | ModifiedScene | please play it on the quad output | DONE |  |  |
| 118 | ModifiedScene | please play it on the 5x1 output | ERROR |  |  |
| 119 | ModifiedScene | please play it on the 7x1 output | ERROR |  |  |
| 120 | RevokedUserCommandID | undo that | DONE |  |  |
| 121 | DeliveredObject | play the scene | DONE |  |  |
| 122 | DeliveredObject | play the violin |  | DONE | ERROR |
| 123 | MovedObjects | raise it up by 1 a metre | ERROR |  |  |
| 124 | MovedObjects | lower it down by 1 a metre | ERROR |  |  |
| 125 | MovedObjects | raise the violin up by 1 a metre |  | DONE | ERROR |
| 126 | MovedObjects | lower the violin down by 1 a metre |  | DONE | ERROR |
| 127 | MovedObjects | bring it closer to me by 1 a metre | DONE |  |  |
| 128 | MovedObjects | bring it farther away to me by 1 a metre | DONE |  |  |
| 129 | MovedObjects | bring the violin closer to me by 1 a metre |  | DONE | ERROR |
| 130 | MovedObjects | bring the violin farther away to me by 1 a metre |  | DONE | ERROR |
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
| 147 | MovedObjects | bring in the violin to the right |  | DONE | ERROR |
| 148 | MovedObjects | bring in the violin to the left |  | DONE | ERROR |
| 149 | MovedObjects | bring in the violin to the forward |  | DONE | ERROR |
| 150 | MovedObjects | bring in the violin to the back |  | DONE | ERROR |
| 151 | MovedObjects | bring in the violin to the up |  | DONE | ERROR |
| 152 | MovedObjects | bring in the violin to the down |  | DONE | ERROR |
| 153 | AddedObjects | bring in the violin to the right |  | DONE | ERROR |
| 154 | AddedObjects | bring in the violin to the left |  | DONE | ERROR |
| 155 | AddedObjects | bring in the violin to the forward |  | DONE | ERROR |
| 156 | AddedObjects | bring in the violin to the back |  | DONE | ERROR |
| 157 | AddedObjects | bring in the violin to the up |  | DONE | ERROR |
| 158 | AddedObjects | bring in the violin to the down |  | DONE | ERROR |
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
| 172 | AddedObjects | place square room4 metre by 3 | DONE |  |  |
| 174 | AddedObjects | room is 4 metre by 3 | DONE |  |  |
| 175 | MovedObjects | set the position of the violin to x 1 metre and y 2 metre and z 0 metre |  | DONE | ERROR |
| 176 | MovedObjects | set the violin's position to x 1 metre and y 2 metre and z 0 metre |  | DONE | DONE |
| 177 | MovedObjects | set the position of the violin to 1 and 2 and 0 metre |  | DONE | DONE |
| 178 | MovedObjects | set the violin's position to 1 and 2 and 0 metre |  | DONE | DONE |
| 179 | MovedObjects | set the orientation of the violin to 90 degree |  | DONE | DONE |
| 180 | MovedObjects | set the violin's orientation to 90 degree |  | DONE | DONE |
| 181 | MovedObjects | set the time of the violin to from 1 second and 3 |  | DONE | DONE |
| 182 | MovedObjects | set the violin's time to from 1 second and 3 |  | DONE | DONE |
| 183 | ChangedObjects | set the level of the violin to -20 lufs |  | ERROR | REFUSED |
| 184 | ChangedObjects | set the violin's level to -20 lufs |  | ERROR | REFUSED |
| 185 | ChangedObjects | set the name of the violin to x |  | ERROR | ERROR |
| 186 | ChangedObjects | set the violin's name to x |  | ERROR | ERROR |
| 187 | ChangedObjects | set the description of the violin to x |  | ERROR | ERROR |
| 188 | ChangedObjects | set the violin's description to x |  | ERROR | ERROR |
| 189 | ChangedObjects | set the device of the violin to x |  | ERROR | REFUSED |
| 190 | ChangedObjects | set the violin's device to x |  | ERROR | REFUSED |
| 191 | ChangedObjects | set the percept status of the violin to on |  | ERROR | ERROR |
| 192 | ChangedObjects | set the violin's percept status to on |  | ERROR | ERROR |
| 193 | ChangedObjects | set the percept status of the violin to off |  | ERROR | ERROR |
| 194 | ChangedObjects | set the violin's percept status to off |  | ERROR | ERROR |
| 195 | ChangedObjects | set the own time of the violin to from 1 second and 3 |  | ERROR | ERROR |
| 196 | ChangedObjects | set the violin's own time to from 1 second and 3 |  | ERROR | ERROR |
| 197 | ChangedObjects | set the point of view of the violin to x 1 metre and y 2 metre and z 0 metre |  | ERROR | ERROR |
| 198 | ChangedObjects | set the violin's point of view to x 1 metre and y 2 metre and z 0 metre |  | ERROR | ERROR |
| 199 | ChangedObjects | set the point of view of the violin to 1 and 2 and 0 metre |  | ERROR | ERROR |
| 200 | ChangedObjects | set the violin's point of view to 1 and 2 and 0 metre |  | ERROR | ERROR |
| 201 | ChangedObjects | set the parent of the violin to x |  | ERROR | ERROR |
| 202 | ChangedObjects | set the violin's parent to x |  | ERROR | ERROR |
| 203 | ModifiedObjects | set the frequency range of the violin to from 4 hz second and 3 hz |  | DONE | ERROR |
| 204 | ModifiedObjects | set the violin's frequency range to from 4 hz second and 3 hz |  | DONE | ERROR |
| 205 | ModifiedObjects | set the profile loudness of the violin to -20 lufs |  | DONE | ERROR |
| 206 | ModifiedObjects | set the violin's profile loudness to -20 lufs |  | DONE | ERROR |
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
| 221 | ModifiedScene | set the wall doppler direct sound factor of the wall to 2 | ERROR |  |  |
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
| 255 | ModifiedScene | set the floor west surface absorption to 90 | ERROR |  |  |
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
| 288 | ModifiedScene | set the ceiling west surface absorption to 90 | ERROR |  |  |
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
| 321 | ModifiedScene | set the left wall west surface absorption to 90 | ERROR |  |  |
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
| 354 | ModifiedScene | set the right wall west surface absorption to 90 | ERROR |  |  |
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
| 387 | ModifiedScene | set the front wall west surface absorption to 90 | ERROR |  |  |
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
| 420 | ModifiedScene | set the back wall west surface absorption to 90 | ERROR |  |  |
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
| 453 | ModifiedScene | set the west wall west surface absorption to 90 | ERROR |  |  |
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
| 486 | ModifiedScene | set the east wall west surface absorption to 90 | ERROR |  |  |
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
| 519 | ModifiedScene | set the north wall west surface absorption to 90 | ERROR |  |  |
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
| 552 | ModifiedScene | set the south wall west surface absorption to 90 | ERROR |  |  |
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
| 585 | ModifiedScene | set the walls west surface absorption to 90 | ERROR |  |  |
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
| 618 | ModifiedScene | set the wall left west surface absorption to 90 | ERROR |  |  |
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
| 651 | ModifiedScene | set the wall right west surface absorption to 90 | ERROR |  |  |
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
| 684 | ModifiedScene | set the wall front west surface absorption to 90 | ERROR |  |  |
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
| 717 | ModifiedScene | set the wall back west surface absorption to 90 | ERROR |  |  |
| 718 | TranslatedObjects | translate the violin in english |  | ERROR | DONE |
| 719 | TranslatedObjects | translate english the violin |  | ERROR | ERROR |
| 720 | TranslatedObjects | translate it in english | DONE |  |  |
| 721 | TranslatedObjects | translate the violin in english |  | ERROR | ERROR |
| 722 | TranslatedObjects | translate english the violin |  | ERROR | ERROR |
| 723 | TranslatedObjects | translate the violin in french |  | ERROR | ERROR |
| 724 | TranslatedObjects | translate french the violin |  | ERROR | ERROR |
| 725 | TranslatedObjects | translate it in french | DONE |  |  |
| 726 | TranslatedObjects | translate the violin in french |  | ERROR | ERROR |
| 727 | TranslatedObjects | translate french the violin |  | ERROR | ERROR |
| 728 | TranslatedObjects | translate the violin in german |  | ERROR | ERROR |
| 729 | TranslatedObjects | translate german the violin |  | ERROR | ERROR |
| 730 | TranslatedObjects | translate it in german | DONE |  |  |
| 731 | TranslatedObjects | translate the violin in german |  | ERROR | ERROR |
| 732 | TranslatedObjects | translate german the violin |  | ERROR | ERROR |
| 733 | TranslatedObjects | translate the violin in spanish |  | ERROR | ERROR |
| 734 | TranslatedObjects | translate spanish the violin |  | ERROR | ERROR |
| 735 | TranslatedObjects | translate it in spanish | DONE |  |  |
| 736 | TranslatedObjects | translate the violin in spanish |  | ERROR | ERROR |
| 737 | TranslatedObjects | translate spanish the violin |  | ERROR | ERROR |
| 738 | TranslatedObjects | translate the violin in portuguese |  | ERROR | ERROR |
| 739 | TranslatedObjects | translate portuguese the violin |  | ERROR | ERROR |
| 740 | TranslatedObjects | translate it in portuguese | DONE |  |  |
| 741 | TranslatedObjects | translate the violin in portuguese |  | ERROR | ERROR |
| 742 | TranslatedObjects | translate portuguese the violin |  | ERROR | ERROR |
| 743 | TranslatedObjects | translate the violin in italian |  | ERROR | ERROR |
| 744 | TranslatedObjects | translate italian the violin |  | ERROR | ERROR |
| 745 | TranslatedObjects | translate it in italian | DONE |  |  |
| 746 | TranslatedObjects | translate the violin in italian |  | ERROR | ERROR |
| 747 | TranslatedObjects | translate italian the violin |  | ERROR | ERROR |

## The refusals and their reasons

| Times | Answer (the reason) |
|---|---|
| 12 | holds: a Basic Speech Object has no Level and no DeviceID (the words "nothing to change" do not say so) (answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.) |
| 7 | holds: there is no scene named x (only Multimodal Scene Editing says so, for its own kind of scene) (answer: I could not do that: the Module keeps no Multimodal Scene of that name.) |
| 1 | I could not do that: no such Basic Speech Object. (answer: I could not do that: no such Basic Speech Object.) |

## Where each kind of error comes from

| Kind of error | Times | Where it comes from |
|---|---|---|
| asked back for what the sentence says (the rule gives the command) | 94 | No rule matched in the JSON Interface, which then answers with the Asks of the guide (AIMs\MMC\V2.5\JSI\JsiAimProcessor.cs, about line 425: PatternQuestion, then guide.Asks by words; the Asks are in Apps\CAE\ASM\Grammar\asm-context.base.json, compiled into AsmApplicationContext.json). For "speech1" the rule did not match because a rule about a member takes a name of the set Members, and the JSON Interface fills Members from the listing of the Audio Scene only (the window log: "Members":[{"ObjectID":"violin"...}]): a speech segment is never a member, so moving, placing or timing it falls to the questions. For a sound, the rules about time ("start of violin is 14") are answered by the Ask "When does it end?" although the rule gives a start alone. |
| the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object" | 45 | Speech Object Editing, TranslatedObjects: AIMs\MMC\V2.5\SOE\SoeAimProcessor.cs line 287 ("no such Basic Speech Object") - it does not find the speech segment the window loaded and Speech Scene Editing holds; joined with the NotSupported of the other Editing AIMs (SseAimProcessor.cs 258, AseAimProcessor.cs 266, MseAimProcessor.cs 253). |
| the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer | 41 | Speech Object Editing, ChangedObjects: AIMs\MMC\V2.5\SOE\SoeAimProcessor.cs line 267 refuses a sound ("no such Basic Speech Object"); Audio Object Editing, whose feature it is (AIMs\CAE3\V1.0\AOE), gives no Done in the merged answer: the merge of the reports of the Editing AIMs (the JSON Interface, the reply of the Responses) says the refusal. |
| the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object) | 41 | TranslatedObjects of a sound: Speech Scene Editing (SseAimProcessor.cs 258 "speech is translated by Speech Object Editing") and Speech Object Editing (SoeAimProcessor.cs 287) - two refusals joined by "; " in the reply. |
| a sentence of the grammar not understood | 34 | The pattern of the rule accepts the sentence, the JSON Interface does not match it: JsiAimProcessor.cs DidNotUnderstand (line ~301). Seen with a speech segment (its name is not in the set the rule takes, see the first row), with short forms that need an object waiting ("here", "at 1 2") and with words the interface reads differently ("play 5x1", "doppler direct sound factor 2", "absorption to 90"). |
| the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said | 32 | Speech Object Editing, ChangedObjects: AIMs\MMC\V2.5\SOE\SoeAimProcessor.cs line 272 ("nothing to change: a Speech Qualifier or a Spatial Attitude is required"): it changes only these two, while a Basic Speech Object (OSD V1.5) has a name, Parent Objects, a User PoV, a Percept Status, a time and DescrMetadata. |
| the refusals of two AIMs joined | 11 | A NotSupported of Audio Object Editing ("where an Object is in a Scene is Audio Scene Editing's", AoeAimProcessor.cs 239/268) or Speech Object Editing (SoeAimProcessor.cs 232) joined with the refusal of another AIM in one reply. |
| no answer | 4 | No answer within 90 s (see the log lines below). |
| the wrong AIM answers: the object is in the Audio or the Speech Scene, Multimodal Scene Editing refuses for a Multimodal Scene | 4 | Multimodal Scene Editing (AIMs\OSD\V1.5\MSE\MseAimProcessor.cs) answers "the Module keeps no Multimodal Scene of that name" for a sound or a speech segment removed from the scene; the answer of Audio or Speech Scene Editing is not the one said. |
| the reason does not hold: speech1 is in the scene (the Speech Scene); "play" looks for it among the sounds only | 2 | The Reasons of the guide (asm-context.base.json, Reasons: "the open Scene has no such member" -> "That sound is not in the scene"): "play" looks for the name in the Audio Scene; the speech segment is in the Speech Scene. |

## The errors (308)

### Rule 19 (AddedObjects, none): the refusals of two AIMs joined
- Sentence: `bring in it here`
- Answer: I could not do that: a Basic Audio Scene holds Basic Audio Objects, named by their names; where an Object is in a Scene is Speech Scene Editing's.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": [0, 0, 0]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
01:58:10.895  [window] Enter pressed, text: bring in it here
01:58:10.896  [status] Thinking...
01:58:10.897  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"aaf30bc4-9f72-48bd-8ce8-7cfbd803da07","BasicTextData":[{"Data":"bring in i...
01:58:10.936  [device MultimodalRep] delivered CAE-UCM-V1.0: {"Header":"CAE-UCM-V1.0","UserCommandID":"942122a8-ebdb-41f8-a1c4-63901e4a3209","UserCommandTime":{"Header":"OSD-STM-V1.5","SimpleTimeID":"39069704-4d05-465b-8580-d79703d63b32","SimpleTimeData":[{"FlagsByte":1,"StartTime":1796086690.923,"EndTime":1796086690.923,"AccuracyMode":"single","AccuracyPlusMinus":0}]},"UserCommandRS":{"ReportTime":{"Header":"OSD-STM-V1.5","SimpleTimeID":"c26d8f45-79a5-4b5b-b413-10d2f994ecbb","SimpleTimeData":[{"FlagsByte":1,"StartTime":1796086690.931,"EndTime":1796086690.931,"AccuracyMode":"single","AccuracyPlusMinus":0,"TimeType":true,"TimeUnit":"00"}]},"Outcome":"Failed","Actions":[{"Action":"AddedObjects","ObjectID":"in it","Outcome":"Failed","Reason":"a Multimodal Scene holds Scenes and Objects, named by their names"}]}}
```

### Rule 19 (AddedObjects, none): a sentence of the grammar not understood
- Sentence: `here`
- Answer: I did not understand "here". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": [0, 0, 0]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
01:56:49.661  [window] the window says: I put violin at the centre. Drag it, or tell me where.
01:56:54.233  [device giving CAE-UCM-V1.0] dc05bfa7 RQ {"AcquiredObject":{"Header":"OSD-BSO-V1.5","BasicSpeechObjectID":"speech1","BasicSpeechObjectTime":{"Header":"OSD-STM-V1.5","SimpleTimeID":"e30b99ff-1120-422b-86be-ad6cfda2c811","SimpleTimeData":[{"FlagsByte":1,"StartTime":1796086614.229,"EndTime":1796086614.229,"AccuracyMode":"single","AccuracyPlusMinus":0,"TimeType":true,"TimeUnit":"00"}]},"Data":"UklGRpjUAgBXQVZFZm10IBAAAAABAAEAIlYAAESsAAACABAAZGF0YXTUAgD6/wIAAQAAAPv/AAD4//v/\u002B/8CAAYAAAD///3//v8BAAAABQAIAAcAAwAHAAAABgAEAAQABgAEAAQA/v8FAAEA/v8HAAQAAAD7/wAA//8GAAIACQAJAAQAAQAKAAEACAAIAPv/AAAFAAkABAAEAP3//v8RAAkA/f8CAAgAEgAGAAUACgABAAQABwABAAgAAgAHAAkABgAQAAkABAAIAAgACQAGAA8ABgAIAAwAAgACAAYACAANAAoACQAEAAYABAACAAEAAAADAP//AwAHAA0ADQD//wQABwAPAAAACAAFAAYA/P/\u002B/wAAAAAHAAAAAQAAAAgABQAHAAgACAAIAAQABgADAAMAAwADAAsABgAAAPv/CgAIAPf/AwACAAUAAgAFAPv/\u002B/8KAAsA\u002Bf///wcABQASAAoA\u002B/8CAAQAAgACAAEAAAD//wEAAAAFAAgABAAGAAYABQACAAMAAgABAAEABwAGAAgABwADAAMABQD//wEAAQABAPz/AQD\u002B//v////6/wAAAAD2//b/9f/4//n/9//5//7/AQAHAAAAAgD8//j//f////7/9/8OAAUAAAAFAAAAAgACAA4AAgAGAPj/7//8//7/9//9//3/\u002B/8EAAUAAQABAAsA//8KAAcA9P/9//X/\u002BP8AAP///v8AAP7///8AAPv/\u002B//7//b//P8HAAcABgAGAA8AAwADAAAA\u002Bv8CAAIACgAAAAMABQABAAQAAAADAAEAAAAHAAUABwAHAAcACAAKAAoACwAMAAoACwAJAAwADQANAA0ACQAKAAYACwAHAAcACQAJAAwADQAMAAgABwAJAAoABgAHAAcACAAEAAcABQAEAAMAAgAHAAQACQAGAAsADAALAAcACQAKAAcABgAGAAcABwAGAAcABgAFAAkACwABAAEABQAEAAIAAAACAAMAAgADAAQABAADAAEAAQAAAAMAAwAGAAcABgAKAAsADgALAAUAAgADAAAABgAGAAYACgALAAUAAwAFAAUAAgAEAAQABAAFAAUABwAFAAUABgAFAAUAAQAKAAcABwAAAAAAAQAEAAQABwAMAAcABgABAAMA//8IAAQA/P/9/wIACAAAAAUAAgAGAP//AgADAAUACAAHAAcABwAHAAYAAAAGAAcAAQAJAAkAAAD///T/7v///wAAAwAFAAMAAgAAAAIAAwAEAAMABAAGAAUAAAD//wgABgAEAAsACAAOAA0ACwAGAAgACAAJAP3//f8GAAwABAAFAAEAAgAEAAUABgAHAAoABgAAAAQACAACAAcABQAFAAUAAAD\u002B//3//////wUACAAHAAYACAAHAAUABgAGAAQAAAAFAAgABgAHAAcACAAHAAYABAALAAcACgAFAAAA/f/3/wQAAAACAAMA6v/y/xIAFQACAAQACQAFAAAA//8AAAIAAAACAPv//f//////AQD8//j/\u002B/8CAAAA/v/9//7/AAACAAQAAwAHAAYAAgABAAMABgACAAIAAgAHAAgAAQAGAAQACwADAAYACAAKAAQABgAFAAQAAwADAAUAAwAFAAQABAAAAAQAAAD//wcADgAQABEADgAGAAgADgAMAAUAAgAGAAUABAAGAAYABQAAAAMABAADAAAAAgAEAAcAAAABAAYABgAGAAkAAQADAAgABAAFAAEAAAD8//z//f8AAP7//v///wEAAwAEAAcABgAEAAMABwAFAAgAAwAFAAUABAADAAQAAwAEAAYABAAGAAYABgAHAAkACgAGAA0ACwALAAgAAgAHAAgACQAGAAUABAAAAAEAEAALAAwADgALABEACwANAAYACgAGAAgADwANAA0ACAAOAA4ACwAPAAQABwAPABEADAD\u002B/wkADQD8/wIABwAHAAAABQAEAAQABgAEAAoADQAPABEADQAKAAgACAADAAYAAwANAAoAAwADAAgADAAHAAEA\u002BP8IAA0AAgAGABAACAAEAAMA///9/wEA/v/\u002B/wUA//8FAAcABAAAAAcABwANAAQAAgABAAAABAABAAcABgAEAAEAAwACAAMABAADAAMAAAABAAQAAAAAAP///////wAABwAGAAsACwAKAAgACAAAAAQAAAAAAAAA/P8BAPz/\u002B/8AAAIAAQACAAAAAAABAAYAAwACAAYABAADAAYABwAEAAkAAQABAAAA\u002B//\u002B//z/BAABAAQAAwACAAIAAQADAAEAAgAHAAYABAADAAMABQADAAQABAAHAAUAAwAEAAYAAQAEAAQABwABAAIAAAACAPr/9v/7//j/CwAHAAAABQANAAsADAAQAAQABQAHAAoABAAFAAYABQAAAAAAAAABAPv/\u002B///////BAD9/wkACAAGAAkA\u002B//5/wQACAAFAAkAAgAFAAAABAAEAAUAAgAHAAIAAgAIAAYA\u002Bf////v///8EAAAABAACAAkABgAFAAAAAAD8//n/\u002Bv/6//z//f////v////4/wAA//8AAAAA\u002B/8AA...
01:56:54.234  [status] Sent: speech1.
01:56:54.408  [device SpeechReport] delivered CAE-UCM-V1.0: dc05bfa7 RS {"Outcome":"Done","Actions":[{"Action":"AcquiredObject","ObjectID":"speech1","Outcome":"Done"}]}
01:56:54.408  [window] speech segment speech1: Loaded speech1.
01:56:54.408  [window] the sound speech1 is placed at the centre
01:56:54.409  [window] the window says: I put speech1 at the centre. Drag it, or tell me where. To translate it, say: translate speech1 into French.
01:56:54.416  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
01:56:54.418  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
01:56:58.949  [window] Enter pressed, text: what is in the scene
01:56:58.953  [status] Thinking...
01:56:58.954  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"062b931e-12b7-4815-9979-016d1d3cb0f5","BasicTextData":[{"Data":"what is in...
01:56:58.972  [device MultimodalRep] delivered CAE-UCM-V1.0: 9491df42-48bf-4af4-a3e6-bdb345e8a73e RS {"Outcome":"Done","Actions":[{"Action":"ListedObjects","Outcome":"Done"}],"ListedObjects":[]}
01:56:58.985  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 9491df42-48bf-4af4-a3e6-bdb345e8a73e RS {"Outcome":"Done","Actions":[{"Action":"ListedObjects","Outcome":"Done"}],"ListedObjects":[]}
01:56:58.994  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
```

### Rule 48 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 by 1 a metre to the right`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 2, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
01:58:20.616  [window] Enter pressed, text: bring in the speech1 by 1 a metre to the right
01:58:20.617  [status] Thinking...
01:58:20.618  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"5036478a-ff88-4624-84ae-7f16fa428275","BasicTextData":[{"Data":"bring in t...
01:58:20.810  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"f160fafd-8799-4869-a64f-3f6512be3775","BasicTextData":[{"Data":"Where do y...
01:58:20.810  [window] answer shown (and to be spoken): Where do you want to put it? For example: x 2, y 1.
01:58:20.810  [status] Ready.
01:58:21.062  [device ReplySpeech] delivered OSD-BSO-V1.5: {"Header":"OSD-BSO-V1.5","BasicSpeechObjectID":"1afaa5ce-5800-4b4e-abf7-25e6ee506a60","BasicSpeechObjectTime":{"Header":...
01:58:21.063  [window] text mode: the answer is written, not said
```

### Rule 48 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 1 right`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 2, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
01:58:22.340  [window] Enter pressed, text: bring in speech1 1 right
01:58:22.341  [status] Thinking...
01:58:22.342  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"d53b9109-71dc-4457-b328-7c08279f3847","BasicTextData":[{"Data":"bring in s...
01:58:22.458  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"c0c34894-e234-46ec-ad87-45a45c649246","BasicTextData":[{"Data":"Where do y...
01:58:22.458  [window] answer shown (and to be spoken): Where do you want to put it? For example: x 2, y 1.
01:58:22.458  [status] Ready.
01:58:22.728  [device ReplySpeech] delivered OSD-BSO-V1.5: {"Header":"OSD-BSO-V1.5","BasicSpeechObjectID":"6f291b8b-efb1-4204-8bd5-2f659c2d0d4e","BasicSpeechObjectTime":{"Header":...
01:58:22.728  [window] text mode: the answer is written, not said
```

### Rule 49 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the right by 1 a metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 4, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
01:58:29.251  [window] Enter pressed, text: bring in the speech1 to the right by 1 a metre
01:58:29.251  [status] Thinking...
01:58:29.251  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"5b63a4f8-10fa-449f-9a55-3486de631365","BasicTextData":[{"Data":"bring in t...
01:58:29.321  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"45a1ed4c-eca6-4c8c-a5c3-180c97c3568e","BasicTextData":[{"Data":"Where do y...
01:58:29.321  [window] answer shown (and to be spoken): Where do you want to put it? For example: x 2, y 1.
01:58:29.321  [status] Ready.
01:58:29.576  [device ReplySpeech] delivered OSD-BSO-V1.5: {"Header":"OSD-BSO-V1.5","BasicSpeechObjectID":"53444096-6c93-44e1-ba4c-7bfcc34d2a19","BasicSpeechObjectTime":{"Header":...
01:58:29.576  [window] text mode: the answer is written, not said
```

### Rule 49 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 right 1`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 4, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 50 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 by 1 a metre to the left`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 2, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 50 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 1 left`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 2, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 51 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the left by 1 a metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 51 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 left 1`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 52 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 by 1 a metre to the forward`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 52 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 1 forward`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 53 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the forward by 1 a metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 4, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 53 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 forward 1`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 4, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 54 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 by 1 a metre to the back`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 54 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 1 back`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 55 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the back by 1 a metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 55 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 back 1`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 56 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 by 1 a metre to the up`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 2, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 56 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 1 up`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 2, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 57 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the up by 1 a metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 4, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 57 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 up 1`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 4, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 58 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 by 1 a metre to the down`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 2, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 58 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 1 down`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 2, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 59 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the down by 1 a metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 59 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 down 1`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 89 (AddedObjects, speech): a sentence of the grammar not understood
- Sentence: `speech1 x 1 y 2 z 0`
- Answer: I did not understand "speech1 x 1 y 2 z 0". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
02:01:22.384  [window] Enter pressed, text: speech1 x 1 y 2 z 0
02:01:22.385  [status] Thinking...
02:01:22.385  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"b7905952-22bc-48d7-a93e-f330bc2086c3","BasicTextData":[{"Data":"speech1 x ...
02:01:22.489  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"8dc8af71-4eeb-45bb-bdab-78d4af5eb622","BasicTextData":[{"Data":"I did not ...
02:01:22.489  [window] answer shown (and to be spoken): I did not understand "speech1 x 1 y 2 z 0". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
02:01:22.489  [status] Ready.
02:01:23.074  [device ReplySpeech] delivered OSD-BSO-V1.5: {"Header":"OSD-BSO-V1.5","BasicSpeechObjectID":"822effcd-84b2-4ac6-a7cc-d55432bc72a2","BasicSpeechObjectTime":{"Header":...
02:01:23.074  [window] text mode: the answer is written, not said
```

### Rule 90 (AddedObjects, speech): a sentence of the grammar not understood
- Sentence: `speech1 x 1 y 2`
- Answer: I did not understand "speech1 x 1 y 2". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", 0]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
02:01:22.384  [window] Enter pressed, text: speech1 x 1 y 2 z 0
02:01:22.385  [status] Thinking...
02:01:22.385  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"b7905952-22bc-48d7-a93e-f330bc2086c3","BasicTextData":[{"Data":"speech1 x ...
02:01:22.489  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"8dc8af71-4eeb-45bb-bdab-78d4af5eb622","BasicTextData":[{"Data":"I did not ...
02:01:22.489  [window] answer shown (and to be spoken): I did not understand "speech1 x 1 y 2 z 0". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
02:01:22.489  [status] Ready.
02:01:23.074  [device ReplySpeech] delivered OSD-BSO-V1.5: {"Header":"OSD-BSO-V1.5","BasicSpeechObjectID":"822effcd-84b2-4ac6-a7cc-d55432bc72a2","BasicSpeechObjectTime":{"Header":...
02:01:23.074  [window] text mode: the answer is written, not said
02:01:23.996  [window] Enter pressed, text: bring in the violin is at x 1 metre and y 2 metre
02:01:23.998  [status] Thinking...
02:01:23.998  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"dbc831dc-d579-402e-987c-7b2bc3c3d0ec","BasicTextData":[{"Data":"bring in t...
02:01:24.065  [device MultimodalRep] delivered CAE-UCM-V1.0: 47621963-454d-4ec1-9c5c-37021c85dece RS {"Outcome":"Failed","Actions":[{"Action":"MovedObjects","ObjectID":"violin","Outcome":"Failed","Reason":"no Multimodal Scene is open"}]}
02:01:24.069  [device SpeechReport] delivered CAE-UCM-V1.0: 47621963-454d-4ec1-9c5c-37021c85dece RS {"Outcome":"Failed","Actions":[{"Action":"MovedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"where an Object is in a Scene is Speech Scene Editing\u0027s"}]}
02:01:24.076  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
02:01:24.077  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
```

### Rule 92 (AddedObjects, none): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in it is at 1 and 2 and 0 metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 93 (AddedObjects, none): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in it is at x 1 metre and y 2 metre and z 0 metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 94 (AddedObjects, none): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in it is at x 1 metre and y 2 metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", 0]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 95 (AddedObjects, none): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in it is at position 1 metre and 2 metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", 0]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 95 (AddedObjects, none): a sentence of the grammar not understood
- Sentence: `at 1 2`
- Answer: I did not understand "at 1 2". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 4 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", 0]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 153 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the right`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 2, -1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 153 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 right`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 2, -1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 154 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the left`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, -1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 154 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 left`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, -1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 155 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the forward`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 155 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 forward`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 156 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the back`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, -1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 156 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 back`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, -1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 157 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the up`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, -1, 2, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 157 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 up`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, -1, 2, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 158 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the down`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, -1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 158 (AddedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 down`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, -1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`

### Rule 163 (AddedObjects, none): no answer
- Sentence: `up`
- Answer: Done: updated violin.
- Scene after:  violin at 0, -1, 1, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"AddedObjects": {"ObjectID": "{scene}", "Objects": [{"ObjectID": "{name}", "SpatialAttitude": {"Position": {"CartPosition": ["{px}", "{py}", "{pz}"]}, "Orientation": {"Orientation": [0, 0, 180]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
02:02:19.140  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 12728de1-b55d-4932-810b-fcfcd8b37554 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
02:02:19.146  [device SpeechReport] delivered CAE-UCM-V1.0: 12728de1-b55d-4932-810b-fcfcd8b37554 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
02:02:19.152  [device MultimodalRep] delivered CAE-UCM-V1.0: 12728de1-b55d-4932-810b-fcfcd8b37554 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
02:02:19.158  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
02:02:19.159  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
02:02:19.175  [device ObjectReport] delivered CAE-UCM-V1.0: 12728de1-b55d-4932-810b-fcfcd8b37554 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
02:02:19.176  [window] report on an object command: 732 bytes
02:02:19.190  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5","S...
02:02:19.277  [device SceneReport] delivered CAE-UCM-V1.0: 12728de1-b55d-4932-810b-fcfcd8b37554 RS {"Outcome":"Done","Actions":[{"Action":"ListedObjects","Outcome":"Done"}],"ListedObjects":[{"ObjectID":"stage","Kind":"Audio Scene","MemberObjectIDs":["violin"],"Duration":10,"ObjectCount":1,"Members":[{"ObjectID":"violin","PoV":{"Header":"OSD-OSA-V1.5","ObjectSpatialAttitudeID":"6bf8a42b-591b-4eaa-b22a-4ce8e338638f","Position":{"Header":"OSD-OPS-V1.5","PositionID":"1bc9b74c-f949-44d7-8018-fcd64decfad7","CartPosition":[1,2,0]},"Orientation":{"Header":"OSD-OOR-V1.5","OrientationID":"2e523e93-48bb-489b-81ed-70be67ff7ced","Orientation":[0,0,180]}}}]}]}
02:02:19.279  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"stage","AudioSceneDescriptorsSpaceTime":{"Header...
02:02:19.305  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5","S...
02:02:19.321  [device MultimodalRep] delivered CAE-UCM-V1.0: 35eae625-013d-464e-95dd-f80cba598b68 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
02:02:19.322  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 35eae625-013d-464e-95dd-f80cba598b68 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
02:02:19.343  [device SpeechReport] delivered CAE-UCM-V1.0: 35eae625-013d-464e-95dd-f80cba598b68 RS {"Outcome":"Failed","Actions":[{"Action":"ListedObjects","Outcome":"NotSupported","Reason":"the Audio Scenes are listed by Audio Scene Editing"}]}
02:02:19.349  [window] the scene as heard: no room acoustics (profile in the scene: False, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
```

### Rule 113 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `rename violin as x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Name": "{text}"}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:22:20.051  [window] Enter pressed, text: rename violin as x
03:22:20.052  [status] Thinking...
03:22:20.052  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"90823376-54d7-4be8-aa25-8bac786c53b1","BasicTextData":[{"Data":"rename vio...
03:22:20.098  [device MultimodalRep] delivered CAE-UCM-V1.0: 63a4b81c-895d-498c-89a2-2c92a43a9c74 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:22:20.102  [device SpeechReport] delivered CAE-UCM-V1.0: 63a4b81c-895d-498c-89a2-2c92a43a9c74 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"violin","Outcome":"Failed","Reason":"no such Basic Speech Object"}]}
03:22:20.105  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"x","AudioSceneDescriptorsSpaceTime":{"Header":"O...
03:22:20.105  [window] the scene as heard: no room acoustics (profile in the scene: False, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
03:22:20.105  [window] scene: 0 sound(s), room 6 x 4 m, ceiling 2.5 m
03:22:20.108  [device SceneReport] delivered CAE-UCM-V1.0: 63a4b81c-895d-498c-89a2-2c92a43a9c74 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:22:20.108  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 63a4b81c-895d-498c-89a2-2c92a43a9c74 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:22:20.113  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:22:20.114  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:22:20.121  [device ObjectReport] delivered CAE-UCM-V1.0: 63a4b81c-895d-498c-89a2-2c92a43a9c74 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"violin","Outcome":"Failed","Reason":"the Module keeps no Object of that name"}]}
03:22:20.121  [window] report on an object command: 736 bytes
03:22:20.124  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
```

### Rule 113 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `rename the speech1 as be x`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Name": "{text}"}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:22:21.876  [window] Enter pressed, text: rename the speech1 as be x
03:22:21.876  [status] Thinking...
03:22:21.876  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"8d902217-55e2-4ce5-a2ad-24fba811e9fd","BasicTextData":[{"Data":"rename the...
03:22:21.920  [device MultimodalRep] delivered CAE-UCM-V1.0: 34ef08a2-3d78-40c8-b2ff-797395161bc3 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:22:21.924  [device SpeechReport] delivered CAE-UCM-V1.0: 34ef08a2-3d78-40c8-b2ff-797395161bc3 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"Failed","Reason":"nothing to change: a Speech Qualifier or a Spatial Attitude is required"}]}
03:22:21.925  [device SceneReport] delivered CAE-UCM-V1.0: 34ef08a2-3d78-40c8-b2ff-797395161bc3 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:22:21.926  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"x","AudioSceneDescriptorsSpaceTime":{"Header":"O...
03:22:21.926  [window] the scene as heard: no room acoustics (profile in the scene: False, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
03:22:21.927  [window] scene: 0 sound(s), room 6 x 4 m, ceiling 2.5 m
03:22:21.929  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 34ef08a2-3d78-40c8-b2ff-797395161bc3 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:22:21.936  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:22:21.937  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:22:21.943  [device ObjectReport] delivered CAE-UCM-V1.0: 34ef08a2-3d78-40c8-b2ff-797395161bc3 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"Failed","Reason":"the Module keeps no Object of that name"}]}
03:22:21.943  [window] report on an object command: 737 bytes
03:22:21.944  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
```

### Rule 113 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `rename speech1 as x`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Name": "{text}"}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:22:23.606  [window] Enter pressed, text: rename speech1 as x
03:22:23.606  [status] Thinking...
03:22:23.606  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"878fed62-5888-4c0d-96d2-cb3b61df7ff0","BasicTextData":[{"Data":"rename spe...
03:22:23.647  [device MultimodalRep] delivered CAE-UCM-V1.0: 5a5e5b05-ecd7-405a-8fdb-c8c98fe08ed1 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:22:23.654  [device SpeechReport] delivered CAE-UCM-V1.0: 5a5e5b05-ecd7-405a-8fdb-c8c98fe08ed1 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"Failed","Reason":"nothing to change: a Speech Qualifier or a Spatial Attitude is required"}]}
03:22:23.654  [device SceneReport] delivered CAE-UCM-V1.0: 5a5e5b05-ecd7-405a-8fdb-c8c98fe08ed1 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:22:23.656  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"x","AudioSceneDescriptorsSpaceTime":{"Header":"O...
03:22:23.656  [window] the scene as heard: no room acoustics (profile in the scene: False, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
03:22:23.657  [window] scene: 0 sound(s), room 6 x 4 m, ceiling 2.5 m
03:22:23.658  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 5a5e5b05-ecd7-405a-8fdb-c8c98fe08ed1 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:22:23.665  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:22:23.666  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:22:23.669  [device ObjectReport] delivered CAE-UCM-V1.0: 5a5e5b05-ecd7-405a-8fdb-c8c98fe08ed1 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"Failed","Reason":"the Module keeps no Object of that name"}]}
03:22:23.669  [window] report on an object command: 737 bytes
03:22:23.672  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
```

### Rule 183 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the level of the violin to -20 lufs`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Level": "{v}"}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:21:58.146  [window] Enter pressed, text: set the level of the violin to -20 lufs
03:21:58.147  [status] Thinking...
03:21:58.147  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"ca9336bb-2bf9-4bd6-bb8d-4c9467ad9ae3","BasicTextData":[{"Data":"set the le...
03:21:58.191  [device MultimodalRep] delivered CAE-UCM-V1.0: 59e8e16c-a7cc-4bcf-a94f-9c79421497e1 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:21:58.193  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 59e8e16c-a7cc-4bcf-a94f-9c79421497e1 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:21:58.195  [device SpeechReport] delivered CAE-UCM-V1.0: 59e8e16c-a7cc-4bcf-a94f-9c79421497e1 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"violin","Outcome":"Failed","Reason":"no such Basic Speech Object"}]}
03:21:58.204  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:21:58.205  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:21:58.205  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:21:58.223  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:21:58.246  [device SceneReport] delivered CAE-UCM-V1.0: 59e8e16c-a7cc-4bcf-a94f-9c79421497e1 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:21:58.297  [device ObjectReport] delivered CAE-UCM-V1.0: 59e8e16c-a7cc-4bcf-a94f-9c79421497e1 RS {"Outcome":"Done","Actions":[{"Action":"ChangedObjects","ObjectID":"violin","Outcome":"Done","ResultID":"violin"}]}
03:21:58.297  [window] report on an object command: 699 bytes
03:21:58.309  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"06b3e483-6b2b-455e-864e-ae4456e3d72f","BasicTextData":[{"Data":"Done: chan...
03:21:58.309  [window] answer shown (and to be spoken): Done: changed violin.
```

### Rule 183 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set level of violin -20`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Level": "{v}"}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:22:27.047  [window] Enter pressed, text: set level of violin -20
03:22:27.047  [status] Thinking...
03:22:27.047  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"29edc4cb-8823-435c-99e9-64842b59e42e","BasicTextData":[{"Data":"set level ...
03:22:27.092  [device MultimodalRep] delivered CAE-UCM-V1.0: 77e59dd0-16e9-4b9c-ba0a-2e2eccc0f70d RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:22:27.094  [device SpeechReport] delivered CAE-UCM-V1.0: 77e59dd0-16e9-4b9c-ba0a-2e2eccc0f70d RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"violin","Outcome":"Failed","Reason":"no such Basic Speech Object"}]}
03:22:27.096  [device SceneReport] delivered CAE-UCM-V1.0: 77e59dd0-16e9-4b9c-ba0a-2e2eccc0f70d RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:22:27.098  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"x","AudioSceneDescriptorsSpaceTime":{"Header":"O...
03:22:27.099  [window] the scene as heard: no room acoustics (profile in the scene: False, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
03:22:27.099  [window] scene: 0 sound(s), room 6 x 4 m, ceiling 2.5 m
03:22:27.102  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 77e59dd0-16e9-4b9c-ba0a-2e2eccc0f70d RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:22:27.103  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:22:27.104  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:22:27.115  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:22:27.118  [device ObjectReport] delivered CAE-UCM-V1.0: 77e59dd0-16e9-4b9c-ba0a-2e2eccc0f70d RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"violin","Outcome":"Failed","Reason":"the Module keeps no Object of that name"}]}
03:22:27.118  [window] report on an object command: 736 bytes
```

### Rule 184 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the violin's level to -20 lufs`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Level": "{v}"}]}}}`

### Rule 184 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `violin's level -20`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Level": "{v}"}]}}}`

### Rule 185 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the name of the violin to x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Name": "{text}"}]}}}`

### Rule 185 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set name of violin x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Name": "{text}"}]}}}`

### Rule 185 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set the name of the speech1 to x`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Name": "{text}"}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:22:42.764  [window] Enter pressed, text: set the name of the speech1 to x
03:22:42.765  [status] Thinking...
03:22:42.765  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"46a5c783-14f7-4327-abae-4d75dbb37726","BasicTextData":[{"Data":"set the na...
03:22:42.808  [device MultimodalRep] delivered CAE-UCM-V1.0: a867cf36-6d5d-4507-b8e3-28044fb0aa08 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:22:42.812  [device SpeechReport] delivered CAE-UCM-V1.0: a867cf36-6d5d-4507-b8e3-28044fb0aa08 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"Failed","Reason":"nothing to change: a Speech Qualifier or a Spatial Attitude is required"}]}
03:22:42.813  [device SceneReport] delivered CAE-UCM-V1.0: a867cf36-6d5d-4507-b8e3-28044fb0aa08 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:22:42.813  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"x","AudioSceneDescriptorsSpaceTime":{"Header":"O...
03:22:42.813  [window] the scene as heard: no room acoustics (profile in the scene: False, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
03:22:42.814  [window] scene: 0 sound(s), room 6 x 4 m, ceiling 2.5 m
03:22:42.818  [device SpeechSceneRep] delivered CAE-UCM-V1.0: a867cf36-6d5d-4507-b8e3-28044fb0aa08 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"the features of an Object are Audio Object Editing\u0027s; here, where an Object is in the Scene"}]}
03:22:42.822  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:22:42.823  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:22:42.830  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:22:42.834  [device ObjectReport] delivered CAE-UCM-V1.0: a867cf36-6d5d-4507-b8e3-28044fb0aa08 RS {"Outcome":"Failed","Actions":[{"Action":"ChangedObjects","ObjectID":"speech1","Outcome":"Failed","Reason":"the Module keeps no Object of that name"}]}
03:22:42.834  [window] report on an object command: 737 bytes
```

### Rule 185 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set name of speech1 x`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Name": "{text}"}]}}}`

### Rule 186 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the violin's name to x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Name": "{text}"}]}}}`

### Rule 186 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `violin's name x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Name": "{text}"}]}}}`

### Rule 186 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set the speech1's name to x`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Name": "{text}"}]}}}`

### Rule 186 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `speech1's name x`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Name": "{text}"}]}}}`

### Rule 187 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the description of the violin to x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "DescrMetadata": "{text}"}]}}}`

### Rule 187 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set description of violin x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "DescrMetadata": "{text}"}]}}}`

### Rule 187 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set the description of the speech1 to x`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "DescrMetadata": "{text}"}]}}}`

### Rule 187 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set description of speech1 x`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "DescrMetadata": "{text}"}]}}}`

### Rule 188 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the violin's description to x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "DescrMetadata": "{text}"}]}}}`

### Rule 188 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `violin's description x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "DescrMetadata": "{text}"}]}}}`

### Rule 188 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set the speech1's description to x`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "DescrMetadata": "{text}"}]}}}`

### Rule 188 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `speech1's description x`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "DescrMetadata": "{text}"}]}}}`

### Rule 189 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the device of the violin to x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "DeviceID": "{text}"}]}}}`

### Rule 189 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set device of violin x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "DeviceID": "{text}"}]}}}`

### Rule 190 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the violin's device to x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "DeviceID": "{text}"}]}}}`

### Rule 190 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `violin's device x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "DeviceID": "{text}"}]}}}`

### Rule 191 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the percept status of the violin to on`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "PerceptStatus": true}]}}}`

### Rule 191 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set percept status of violin on`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "PerceptStatus": true}]}}}`

### Rule 191 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set the percept status of the speech1 to on`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "PerceptStatus": true}]}}}`

### Rule 191 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set percept status of speech1 on`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "PerceptStatus": true}]}}}`

### Rule 192 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the violin's percept status to on`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "PerceptStatus": true}]}}}`

### Rule 192 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `violin's percept status on`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "PerceptStatus": true}]}}}`

### Rule 192 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set the speech1's percept status to on`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "PerceptStatus": true}]}}}`

### Rule 192 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `speech1's percept status on`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "PerceptStatus": true}]}}}`

### Rule 193 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the percept status of the violin to off`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "PerceptStatus": false}]}}}`

### Rule 193 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set percept status of violin off`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "PerceptStatus": false}]}}}`

### Rule 193 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set the percept status of the speech1 to off`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "PerceptStatus": false}]}}}`

### Rule 194 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the violin's percept status to off`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "PerceptStatus": false}]}}}`

### Rule 194 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `violin's percept status off`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "PerceptStatus": false}]}}}`

### Rule 194 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set the speech1's percept status to off`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "PerceptStatus": false}]}}}`

### Rule 194 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `speech1's percept status off`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "PerceptStatus": false}]}}}`

### Rule 195 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the own time of the violin to from 1 second and 3`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Time": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{a}", "EndTime": "{b}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeType": false, "TimeUnit": "00"}]}}]}}}`

### Rule 195 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set own time of violin 1 3`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Time": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{a}", "EndTime": "{b}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeType": false, "TimeUnit": "00"}]}}]}}}`

### Rule 195 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set the own time of the speech1 to from 1 second and 3`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Time": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{a}", "EndTime": "{b}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeType": false, "TimeUnit": "00"}]}}]}}}`

### Rule 195 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set own time of speech1 1 3`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Time": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{a}", "EndTime": "{b}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeType": false, "TimeUnit": "00"}]}}]}}}`

### Rule 196 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the violin's own time to from 1 second and 3`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Time": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{a}", "EndTime": "{b}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeType": false, "TimeUnit": "00"}]}}]}}}`

### Rule 196 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `violin's own time 1 3`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Time": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{a}", "EndTime": "{b}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeType": false, "TimeUnit": "00"}]}}]}}}`

### Rule 196 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set the speech1's own time to from 1 second and 3`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Time": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{a}", "EndTime": "{b}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeType": false, "TimeUnit": "00"}]}}]}}}`

### Rule 196 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `speech1's own time 1 3`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "Time": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{a}", "EndTime": "{b}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeType": false, "TimeUnit": "00"}]}}]}}}`

### Rule 197 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the point of view of the violin to x 1 metre and y 2 metre and z 0 metre`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "UserPoV": {"Header": "OSD-OPV-V1.5", "PointOfViewID": "{name}", "CartPosition": ["{x}", "{y}", "{z}"], "Orientation": [0, 0, 0]}}]}}}`

### Rule 197 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set point of view of violin x 1 y 2 z 0`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "UserPoV": {"Header": "OSD-OPV-V1.5", "PointOfViewID": "{name}", "CartPosition": ["{x}", "{y}", "{z}"], "Orientation": [0, 0, 0]}}]}}}`

### Rule 197 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set the point of view of the speech1 to x 1 metre and y 2 metre and z 0 metre`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "UserPoV": {"Header": "OSD-OPV-V1.5", "PointOfViewID": "{name}", "CartPosition": ["{x}", "{y}", "{z}"], "Orientation": [0, 0, 0]}}]}}}`

### Rule 197 (ChangedObjects, speech): a sentence of the grammar not understood
- Sentence: `set point of view of speech1 x 1 y 2 z 0`
- Answer: I did not understand "set point of view of speech1 x 1 y 2 z 0". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "UserPoV": {"Header": "OSD-OPV-V1.5", "PointOfViewID": "{name}", "CartPosition": ["{x}", "{y}", "{z}"], "Orientation": [0, 0, 0]}}]}}}`

### Rule 198 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the violin's point of view to x 1 metre and y 2 metre and z 0 metre`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "UserPoV": {"Header": "OSD-OPV-V1.5", "PointOfViewID": "{name}", "CartPosition": ["{x}", "{y}", "{z}"], "Orientation": [0, 0, 0]}}]}}}`

### Rule 198 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `violin's point of view x 1 y 2 z 0`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "UserPoV": {"Header": "OSD-OPV-V1.5", "PointOfViewID": "{name}", "CartPosition": ["{x}", "{y}", "{z}"], "Orientation": [0, 0, 0]}}]}}}`

### Rule 198 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set the speech1's point of view to x 1 metre and y 2 metre and z 0 metre`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "UserPoV": {"Header": "OSD-OPV-V1.5", "PointOfViewID": "{name}", "CartPosition": ["{x}", "{y}", "{z}"], "Orientation": [0, 0, 0]}}]}}}`

### Rule 198 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `speech1's point of view x 1 y 2 z 0`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "UserPoV": {"Header": "OSD-OPV-V1.5", "PointOfViewID": "{name}", "CartPosition": ["{x}", "{y}", "{z}"], "Orientation": [0, 0, 0]}}]}}}`

### Rule 199 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the point of view of the violin to 1 and 2 and 0 metre`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "UserPoV": {"Header": "OSD-OPV-V1.5", "PointOfViewID": "{name}", "CartPosition": ["{x}", "{y}", "{z}"], "Orientation": [0, 0, 0]}}]}}}`

### Rule 199 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set point of view of violin 1 2 0`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "UserPoV": {"Header": "OSD-OPV-V1.5", "PointOfViewID": "{name}", "CartPosition": ["{x}", "{y}", "{z}"], "Orientation": [0, 0, 0]}}]}}}`

### Rule 199 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set the point of view of the speech1 to 1 and 2 and 0 metre`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "UserPoV": {"Header": "OSD-OPV-V1.5", "PointOfViewID": "{name}", "CartPosition": ["{x}", "{y}", "{z}"], "Orientation": [0, 0, 0]}}]}}}`

### Rule 199 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set point of view of speech1 1 2 0`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "UserPoV": {"Header": "OSD-OPV-V1.5", "PointOfViewID": "{name}", "CartPosition": ["{x}", "{y}", "{z}"], "Orientation": [0, 0, 0]}}]}}}`

### Rule 200 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the violin's point of view to 1 and 2 and 0 metre`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "UserPoV": {"Header": "OSD-OPV-V1.5", "PointOfViewID": "{name}", "CartPosition": ["{x}", "{y}", "{z}"], "Orientation": [0, 0, 0]}}]}}}`

### Rule 200 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `violin's point of view 1 2 0`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "UserPoV": {"Header": "OSD-OPV-V1.5", "PointOfViewID": "{name}", "CartPosition": ["{x}", "{y}", "{z}"], "Orientation": [0, 0, 0]}}]}}}`

### Rule 200 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set the speech1's point of view to 1 and 2 and 0 metre`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "UserPoV": {"Header": "OSD-OPV-V1.5", "PointOfViewID": "{name}", "CartPosition": ["{x}", "{y}", "{z}"], "Orientation": [0, 0, 0]}}]}}}`

### Rule 200 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `speech1's point of view 1 2 0`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "UserPoV": {"Header": "OSD-OPV-V1.5", "PointOfViewID": "{name}", "CartPosition": ["{x}", "{y}", "{z}"], "Orientation": [0, 0, 0]}}]}}}`

### Rule 201 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the parent of the violin to x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "ParentAudioObjectIDs": ["{text}"]}]}}}`

### Rule 201 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set parent of violin x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "ParentAudioObjectIDs": ["{text}"]}]}}}`

### Rule 201 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set the parent of the speech1 to x`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "ParentAudioObjectIDs": ["{text}"]}]}}}`

### Rule 201 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set parent of speech1 x`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "ParentAudioObjectIDs": ["{text}"]}]}}}`

### Rule 202 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `set the violin's parent to x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "ParentAudioObjectIDs": ["{text}"]}]}}}`

### Rule 202 (ChangedObjects, sound): the refusal of the speech AIM reaches the person for a sound: the feature of a sound is Audio Object Editing's, which did not answer
- Sentence: `violin's parent x`
- Answer: I could not do that: no such Basic Speech Object.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "ParentAudioObjectIDs": ["{text}"]}]}}}`

### Rule 202 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `set the speech1's parent to x`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "ParentAudioObjectIDs": ["{text}"]}]}}}`

### Rule 202 (ChangedObjects, speech): the reason does not hold: a Basic Speech Object has this feature (name, parent, point of view, percept status, time or description), and "nothing to change" is said
- Sentence: `speech1's parent x`
- Answer: I could not do that: nothing to change: a Speech Qualifier or a Spatial Attitude is required.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ChangedObjects": {"Objects": [{"ObjectID": "{name}", "ParentAudioObjectIDs": ["{text}"]}]}}}`

### Rule 112 (DeletedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `delete violin`
- Answer: Which object do you mean?
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"DeletedObjects": {"Objects": [{"ObjectID": "{name}"}]}}}`

### Rule 112 (DeletedObjects, speech): a sentence of the grammar not understood
- Sentence: `delete speech1`
- Answer: I did not understand "delete speech1". Try: place a room of 4 by 4 metres, or ask what is in the scene.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"DeletedObjects": {"Objects": [{"ObjectID": "{name}"}]}}}`

### Rule 122 (DeliveredObject, speech): the reason does not hold: speech1 is in the scene (the Speech Scene); "play" looks for it among the sounds only
- Sentence: `play the speech1`
- Answer: That sound is not in the scene. Put it in the scene first.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"DeliveredObject": "{name}"}}`
- The window's log (the first three errors of each kind carry it):
```
03:27:02.867  [window] Enter pressed, text: play the speech1
03:27:02.867  [status] Thinking...
03:27:02.867  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"eb9c8d54-4066-4f7e-8c76-bca0476bb4a5","BasicTextData":[{"Data":"play the s...
03:27:02.913  [device MultimodalRep] delivered CAE-UCM-V1.0: e0ec175d-d6d2-4255-8b32-f88a048b2675 RS {"Outcome":"Ignored","Actions":[]}
03:27:02.916  [device SpeechReport] delivered CAE-UCM-V1.0: e0ec175d-d6d2-4255-8b32-f88a048b2675 RS {"Outcome":"Ignored","Actions":[]}
03:27:02.923  [device SpeechSceneRep] delivered CAE-UCM-V1.0: e0ec175d-d6d2-4255-8b32-f88a048b2675 RS {"Outcome":"Ignored","Actions":[]}
03:27:02.926  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:27:02.927  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:27:02.934  [device ObjectReport] delivered CAE-UCM-V1.0: e0ec175d-d6d2-4255-8b32-f88a048b2675 RS {"Outcome":"Ignored","Actions":[]}
03:27:02.934  [window] report on an object command: 620 bytes
03:27:02.936  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:27:02.958  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:27:02.974  [device SceneReport] delivered CAE-UCM-V1.0: e0ec175d-d6d2-4255-8b32-f88a048b2675 RS {"Outcome":"Failed","Actions":[{"Action":"DeliveredObject","ObjectID":"speech1","Outcome":"Failed","Reason":"the open Scene has no such member"}]}
03:27:02.990  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"3349db20-39b3-43cc-9e44-77edfdc18d29","BasicTextData":[{"Data":"That sound...
03:27:02.990  [window] answer shown (and to be spoken): That sound is not in the scene. Put it in the scene first.
```

### Rule 122 (DeliveredObject, speech): the reason does not hold: speech1 is in the scene (the Speech Scene); "play" looks for it among the sounds only
- Sentence: `play speech1`
- Answer: That sound is not in the scene. Put it in the scene first.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"DeliveredObject": "{name}"}}`
- The window's log (the first three errors of each kind carry it):
```
03:27:05.350  [window] Enter pressed, text: play speech1
03:27:05.352  [status] Thinking...
03:27:05.352  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"08c5df49-28c4-4687-a248-a6b09fa5a081","BasicTextData":[{"Data":"play speec...
03:27:05.437  [device MultimodalRep] delivered CAE-UCM-V1.0: 61644078-5a60-4aa0-b529-76e26e76bba9 RS {"Outcome":"Ignored","Actions":[]}
03:27:05.444  [device SpeechReport] delivered CAE-UCM-V1.0: 61644078-5a60-4aa0-b529-76e26e76bba9 RS {"Outcome":"Ignored","Actions":[]}
03:27:05.446  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 61644078-5a60-4aa0-b529-76e26e76bba9 RS {"Outcome":"Ignored","Actions":[]}
03:27:05.454  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:27:05.455  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:27:05.456  [device ObjectReport] delivered CAE-UCM-V1.0: 61644078-5a60-4aa0-b529-76e26e76bba9 RS {"Outcome":"Ignored","Actions":[]}
03:27:05.457  [window] report on an object command: 618 bytes
03:27:05.459  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:27:05.479  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:27:05.501  [device SceneReport] delivered CAE-UCM-V1.0: 61644078-5a60-4aa0-b529-76e26e76bba9 RS {"Outcome":"Failed","Actions":[{"Action":"DeliveredObject","ObjectID":"speech1","Outcome":"Failed","Reason":"the open Scene has no such member"}]}
03:27:05.516  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5","S...
03:27:05.516  [window] answer shown (and to be spoken): That sound is not in the scene. Put it in the scene first.
```

### Rule 203 (ModifiedObjects, speech): the refusals of two AIMs joined
- Sentence: `set the frequency range of the speech1 to from 4 hz second and 3 hz`
- Answer: I could not do that: what an Object is like is its Object Editing's; a Speech Object has no Acoustic Profile to modify; what an Object is like is Speech Object Editing's.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedObjects": {"Objects": [{"ObjectID": "{name}", "AcousticProfile": {"AcousticProfileID": "{name}", "FrequencyRange": {"MinFrequencyHz": "{a}", "MaxFrequencyHz": "{b}"}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:27:47.047  [window] Enter pressed, text: set the frequency range of the speech1 to from 4 hz second and 3 hz
03:27:47.048  [status] Thinking...
03:27:47.048  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"52f71385-bc0d-4a36-8354-7c051257387a","BasicTextData":[{"Data":"set the fr...
03:27:47.103  [device MultimodalRep] delivered CAE-UCM-V1.0: b474f0f6-1868-4f10-bed0-b1528a8e55c5 RS {"Outcome":"Failed","Actions":[{"Action":"ModifiedObjects","Outcome":"NotSupported","Reason":"what an Object is like is its Object Editing\u0027s"}]}
03:27:47.106  [device SpeechReport] delivered CAE-UCM-V1.0: b474f0f6-1868-4f10-bed0-b1528a8e55c5 RS {"Outcome":"Failed","Actions":[{"Action":"ModifiedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"a Speech Object has no Acoustic Profile to modify"}]}
03:27:47.115  [device SpeechSceneRep] delivered CAE-UCM-V1.0: b474f0f6-1868-4f10-bed0-b1528a8e55c5 RS {"Outcome":"Failed","Actions":[{"Action":"ModifiedObjects","ObjectID":"x","Outcome":"NotSupported","Reason":"what an Object is like is Speech Object Editing\u0027s"}]}
03:27:47.116  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:27:47.117  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:27:47.128  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:27:47.132  [device ObjectReport] delivered CAE-UCM-V1.0: b474f0f6-1868-4f10-bed0-b1528a8e55c5 RS {"Outcome":"Failed","Actions":[{"Action":"ModifiedObjects","ObjectID":"speech1","Outcome":"Failed","Reason":"the Module keeps no Audio Object of that name"}]}
03:27:47.132  [window] report on an object command: 744 bytes
03:27:47.146  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:27:47.158  [device SceneReport] delivered CAE-UCM-V1.0: b474f0f6-1868-4f10-bed0-b1528a8e55c5 RS {"Outcome":"Failed","Actions":[{"Action":"ModifiedObjects","ObjectID":"x","Outcome":"NotSupported","Reason":"what an Object is like is Audio Object Editing\u0027s"}]}
03:27:47.172  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"d618660d-2884-4a98-b95f-6d72d2f93778","BasicTextData":[{"Data":"I could no...
03:27:47.172  [window] answer shown (and to be spoken): I could not do that: what an Object is like is its Object Editing's; a Speech Object has no Acoustic Profile to modify; what an Object is like is Speech Object Editing's.
```

### Rule 203 (ModifiedObjects, speech): the refusals of two AIMs joined
- Sentence: `set frequency range of speech1 4 3`
- Answer: I could not do that: what an Object is like is its Object Editing's; a Speech Object has no Acoustic Profile to modify; what an Object is like is Speech Object Editing's.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedObjects": {"Objects": [{"ObjectID": "{name}", "AcousticProfile": {"AcousticProfileID": "{name}", "FrequencyRange": {"MinFrequencyHz": "{a}", "MaxFrequencyHz": "{b}"}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:27:49.632  [window] Enter pressed, text: set frequency range of speech1 4 3
03:27:49.632  [status] Thinking...
03:27:49.633  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"531be745-9e7d-4db1-80af-49fe50f5103f","BasicTextData":[{"Data":"set freque...
03:27:49.680  [device MultimodalRep] delivered CAE-UCM-V1.0: 46313269-8ade-4138-84fb-bb72b2acd426 RS {"Outcome":"Failed","Actions":[{"Action":"ModifiedObjects","Outcome":"NotSupported","Reason":"what an Object is like is its Object Editing\u0027s"}]}
03:27:49.681  [device SpeechReport] delivered CAE-UCM-V1.0: 46313269-8ade-4138-84fb-bb72b2acd426 RS {"Outcome":"Failed","Actions":[{"Action":"ModifiedObjects","ObjectID":"speech1","Outcome":"NotSupported","Reason":"a Speech Object has no Acoustic Profile to modify"}]}
03:27:49.689  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:27:49.690  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:27:49.693  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 46313269-8ade-4138-84fb-bb72b2acd426 RS {"Outcome":"Failed","Actions":[{"Action":"ModifiedObjects","ObjectID":"x","Outcome":"NotSupported","Reason":"what an Object is like is Speech Object Editing\u0027s"}]}
03:27:49.705  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:27:49.712  [device ObjectReport] delivered CAE-UCM-V1.0: 46313269-8ade-4138-84fb-bb72b2acd426 RS {"Outcome":"Failed","Actions":[{"Action":"ModifiedObjects","ObjectID":"speech1","Outcome":"Failed","Reason":"the Module keeps no Audio Object of that name"}]}
03:27:49.712  [window] report on an object command: 744 bytes
03:27:49.724  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:27:49.734  [device SceneReport] delivered CAE-UCM-V1.0: 46313269-8ade-4138-84fb-bb72b2acd426 RS {"Outcome":"Failed","Actions":[{"Action":"ModifiedObjects","ObjectID":"x","Outcome":"NotSupported","Reason":"what an Object is like is Audio Object Editing\u0027s"}]}
03:27:49.749  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"fc15b593-9ebf-48bc-bc93-d89cfd35850c","BasicTextData":[{"Data":"I could no...
03:27:49.749  [window] answer shown (and to be spoken): I could not do that: what an Object is like is its Object Editing's; a Speech Object has no Acoustic Profile to modify; what an Object is like is Speech Object Editing's.
```

### Rule 204 (ModifiedObjects, speech): the refusals of two AIMs joined
- Sentence: `set the speech1's frequency range to from 4 hz second and 3 hz`
- Answer: I could not do that: what an Object is like is its Object Editing's; a Speech Object has no Acoustic Profile to modify; what an Object is like is Speech Object Editing's.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedObjects": {"Objects": [{"ObjectID": "{name}", "AcousticProfile": {"AcousticProfileID": "{name}", "FrequencyRange": {"MinFrequencyHz": "{a}", "MaxFrequencyHz": "{b}"}}}]}}}`

### Rule 204 (ModifiedObjects, speech): the refusals of two AIMs joined
- Sentence: `speech1's frequency range 4 3`
- Answer: I could not do that: what an Object is like is its Object Editing's; a Speech Object has no Acoustic Profile to modify; what an Object is like is Speech Object Editing's.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedObjects": {"Objects": [{"ObjectID": "{name}", "AcousticProfile": {"AcousticProfileID": "{name}", "FrequencyRange": {"MinFrequencyHz": "{a}", "MaxFrequencyHz": "{b}"}}}]}}}`

### Rule 205 (ModifiedObjects, speech): the refusals of two AIMs joined
- Sentence: `set the profile loudness of the speech1 to -20 lufs`
- Answer: I could not do that: what an Object is like is its Object Editing's; a Speech Object has no Acoustic Profile to modify; what an Object is like is Speech Object Editing's.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedObjects": {"Objects": [{"ObjectID": "{name}", "AcousticProfile": {"AcousticProfileID": "{name}", "Loudness": "{v}"}}]}}}`

### Rule 205 (ModifiedObjects, speech): the refusals of two AIMs joined
- Sentence: `set profile loudness of speech1 -20`
- Answer: I could not do that: what an Object is like is its Object Editing's; a Speech Object has no Acoustic Profile to modify; what an Object is like is Speech Object Editing's.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedObjects": {"Objects": [{"ObjectID": "{name}", "AcousticProfile": {"AcousticProfileID": "{name}", "Loudness": "{v}"}}]}}}`

### Rule 206 (ModifiedObjects, speech): the refusals of two AIMs joined
- Sentence: `set the speech1's profile loudness to -20 lufs`
- Answer: I could not do that: what an Object is like is its Object Editing's; a Speech Object has no Acoustic Profile to modify; what an Object is like is Speech Object Editing's.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedObjects": {"Objects": [{"ObjectID": "{name}", "AcousticProfile": {"AcousticProfileID": "{name}", "Loudness": "{v}"}}]}}}`

### Rule 206 (ModifiedObjects, speech): the refusals of two AIMs joined
- Sentence: `speech1's profile loudness -20`
- Answer: I could not do that: what an Object is like is its Object Editing's; a Speech Object has no Acoustic Profile to modify; what an Object is like is Speech Object Editing's.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedObjects": {"Objects": [{"ObjectID": "{name}", "AcousticProfile": {"AcousticProfileID": "{name}", "Loudness": "{v}"}}]}}}`

### Rule 27 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `apply x to the scene`
- Answer: I did not understand "apply x to the scene". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": "{pname}"}}}`

### Rule 118 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `please play it on the 5x1 output`
- Answer: I did not understand "please play it on the 5x1 output". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"RenderingMode": "Multichannel", "ChannelCount": 6}}}`

### Rule 118 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `play 5x1`
- Answer: I did not understand "play 5x1". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"RenderingMode": "Multichannel", "ChannelCount": 6}}}`

### Rule 119 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `please play it on the 7x1 output`
- Answer: I did not understand "please play it on the 7x1 output". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"RenderingMode": "Multichannel", "ChannelCount": 8}}}`

### Rule 119 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `play 7x1`
- Answer: I did not understand "play 7x1". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"RenderingMode": "Multichannel", "ChannelCount": 8}}}`

### Rule 221 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `set the wall doppler direct sound factor of the wall to 2`
- Answer: I did not understand "set the wall doppler direct sound factor of the wall to 2". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Doppler": [{"DirectSoundFactor": "{v}"}]}}}}`

### Rule 221 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `doppler direct sound factor 2`
- Answer: I did not understand "doppler direct sound factor 2". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Doppler": [{"DirectSoundFactor": "{v}"}]}}}}`

### Rule 255 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `set the floor west surface absorption to 90`
- Answer: I did not understand "set the floor west surface absorption to 90". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Walls": [{"RightParallelepipedID": "room", "Face": "Floor", "MaterialIDOrMaterial": [{"Header": "OSD-MTR-V1.5", "MaterialID": "floor absorbing", "Acoustic": {"Absorption": [{"FrequencyHz": 1000, "Fraction": "{v}"`

### Rule 288 (ModifiedScene, none): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the ceiling west surface absorption to 90`
- Answer: How big is the room? For example: 4 by 4 metres, ceiling 3.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Walls": [{"RightParallelepipedID": "room", "Face": "Ceiling", "MaterialIDOrMaterial": [{"Header": "OSD-MTR-V1.5", "MaterialID": "ceiling absorbing", "Acoustic": {"Absorption": [{"FrequencyHz": 1000, "Fraction": "`

### Rule 321 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `set the left wall west surface absorption to 90`
- Answer: I did not understand "set the left wall west surface absorption to 90". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Walls": [{"RightParallelepipedID": "room", "Face": "Left", "MaterialIDOrMaterial": [{"Header": "OSD-MTR-V1.5", "MaterialID": "left wall absorbing", "Acoustic": {"Absorption": [{"FrequencyHz": 1000, "Fraction": "{`

### Rule 354 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `set the right wall west surface absorption to 90`
- Answer: I did not understand "set the right wall west surface absorption to 90". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Walls": [{"RightParallelepipedID": "room", "Face": "Right", "MaterialIDOrMaterial": [{"Header": "OSD-MTR-V1.5", "MaterialID": "right wall absorbing", "Acoustic": {"Absorption": [{"FrequencyHz": 1000, "Fraction": `

### Rule 387 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `set the front wall west surface absorption to 90`
- Answer: I did not understand "set the front wall west surface absorption to 90". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Walls": [{"RightParallelepipedID": "room", "Face": "Front", "MaterialIDOrMaterial": [{"Header": "OSD-MTR-V1.5", "MaterialID": "front wall absorbing", "Acoustic": {"Absorption": [{"FrequencyHz": 1000, "Fraction": `

### Rule 420 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `set the back wall west surface absorption to 90`
- Answer: I did not understand "set the back wall west surface absorption to 90". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Walls": [{"RightParallelepipedID": "room", "Face": "Back", "MaterialIDOrMaterial": [{"Header": "OSD-MTR-V1.5", "MaterialID": "back wall absorbing", "Acoustic": {"Absorption": [{"FrequencyHz": 1000, "Fraction": "{`

### Rule 453 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `set the west wall west surface absorption to 90`
- Answer: I did not understand "set the west wall west surface absorption to 90". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Walls": [{"RightParallelepipedID": "room", "Face": "Left", "MaterialIDOrMaterial": [{"Header": "OSD-MTR-V1.5", "MaterialID": "west wall absorbing", "Acoustic": {"Absorption": [{"FrequencyHz": 1000, "Fraction": "{`

### Rule 486 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `set the east wall west surface absorption to 90`
- Answer: I did not understand "set the east wall west surface absorption to 90". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Walls": [{"RightParallelepipedID": "room", "Face": "Right", "MaterialIDOrMaterial": [{"Header": "OSD-MTR-V1.5", "MaterialID": "east wall absorbing", "Acoustic": {"Absorption": [{"FrequencyHz": 1000, "Fraction": "`

### Rule 519 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `set the north wall west surface absorption to 90`
- Answer: I did not understand "set the north wall west surface absorption to 90". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Walls": [{"RightParallelepipedID": "room", "Face": "Front", "MaterialIDOrMaterial": [{"Header": "OSD-MTR-V1.5", "MaterialID": "north wall absorbing", "Acoustic": {"Absorption": [{"FrequencyHz": 1000, "Fraction": `

### Rule 552 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `set the south wall west surface absorption to 90`
- Answer: I did not understand "set the south wall west surface absorption to 90". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Walls": [{"RightParallelepipedID": "room", "Face": "Back", "MaterialIDOrMaterial": [{"Header": "OSD-MTR-V1.5", "MaterialID": "south wall absorbing", "Acoustic": {"Absorption": [{"FrequencyHz": 1000, "Fraction": "`

### Rule 585 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `set the walls west surface absorption to 90`
- Answer: I did not understand "set the walls west surface absorption to 90". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Walls": [{"RightParallelepipedID": "room", "Face": "Left", "MaterialIDOrMaterial": [{"Header": "OSD-MTR-V1.5", "MaterialID": "walls absorbing", "Acoustic": {"Absorption": [{"FrequencyHz": 1000, "Fraction": "{v}"}`

### Rule 618 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `set the wall left west surface absorption to 90`
- Answer: I did not understand "set the wall left west surface absorption to 90". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Walls": [{"RightParallelepipedID": "room", "Face": "Left", "MaterialIDOrMaterial": [{"Header": "OSD-MTR-V1.5", "MaterialID": "wall left absorbing", "Acoustic": {"Absorption": [{"FrequencyHz": 1000, "Fraction": "{`

### Rule 651 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `set the wall right west surface absorption to 90`
- Answer: I did not understand "set the wall right west surface absorption to 90". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Walls": [{"RightParallelepipedID": "room", "Face": "Right", "MaterialIDOrMaterial": [{"Header": "OSD-MTR-V1.5", "MaterialID": "wall right absorbing", "Acoustic": {"Absorption": [{"FrequencyHz": 1000, "Fraction": `

### Rule 684 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `set the wall front west surface absorption to 90`
- Answer: I did not understand "set the wall front west surface absorption to 90". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Walls": [{"RightParallelepipedID": "room", "Face": "Front", "MaterialIDOrMaterial": [{"Header": "OSD-MTR-V1.5", "MaterialID": "wall front absorbing", "Acoustic": {"Absorption": [{"FrequencyHz": 1000, "Fraction": `

### Rule 717 (ModifiedScene, none): a sentence of the grammar not understood
- Sentence: `set the wall back west surface absorption to 90`
- Answer: I did not understand "set the wall back west surface absorption to 90". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"ModifiedScene": {"AcousticProfile": {"AcousticProfileID": "walls", "Walls": [{"RightParallelepipedID": "room", "Face": "Back", "MaterialIDOrMaterial": [{"Header": "OSD-MTR-V1.5", "MaterialID": "wall back absorbing", "Acoustic": {"Absorption": [{"FrequencyHz": 1000, "Fraction": "{`

### Rule 30 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the start time of the violin is1 second4 second`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 30 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `start of violin is14`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 30 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the start time of the speech1 is1 second4 second`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 30 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `start of speech1 is14`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 31 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the end time of the violin is4 second1 second`
- Answer: When does it start? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 31 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `end of violin is41`
- Answer: When does it start? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 31 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the end time of the speech1 is4 second1 second`
- Answer: When does it start? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 31 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `end of speech1 is41`
- Answer: When does it start? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 33 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the violin last start1 second4 second`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 33 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `violin start14`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 33 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `set the speech1 last start1 second4 second`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 33 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `speech1 start14`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 35 (MovedObjects, sound): asked back for what the sentence says (the rule gives the command)
- Sentence: `set violin start 1 4`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 35 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `set speech1 start 1 4`
- Answer: When does it end? For example: start at 1, end at 4 seconds.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"SpatialAttitudeTime": {"Header": "OSD-STM-V1.5", "SimpleTimeID": "time", "SimpleTimeData": [{"FlagsByte": 0, "StartTime": "{s}", "EndTime": "{e}", "AccuracyMode": "single", "AccuracyPlusMinus": 0, "TimeTyp`

### Rule 36 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 by 1 a metre to the right`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 2, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 36 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 1 right`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 2, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 37 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the right by 1 a metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 4, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 37 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 right 1`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 4, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 38 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 by 1 a metre to the left`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 2, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 38 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 1 left`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 2, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 39 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the left by 1 a metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 39 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 left 1`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 40 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 by 1 a metre to the forward`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 40 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 1 forward`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 41 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the forward by 1 a metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 4, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 41 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 forward 1`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 4, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 42 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 by 1 a metre to the back`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 42 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 1 back`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 43 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the back by 1 a metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 43 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 back 1`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 44 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 by 1 a metre to the up`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 2, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 44 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 1 up`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 2, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 45 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the up by 1 a metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 4, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 45 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 up 1`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 4, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 46 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 by 1 a metre to the down`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 2, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 46 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 1 down`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 2, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 47 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the down by 1 a metre`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 47 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 down 1`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 0, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 85 (MovedObjects, speech): a sentence of the grammar not understood
- Sentence: `speech1 x 1 y 2 z 0`
- Answer: I did not understand "speech1 x 1 y 2 z 0". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 86 (MovedObjects, speech): a sentence of the grammar not understood
- Sentence: `speech1 x 1 y 2`
- Answer: I did not understand "speech1 x 1 y 2". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", 0]}}}]}}}`

### Rule 123 (MovedObjects, none): asked back for what the sentence says (the rule gives the command)
- Sentence: `raise it up by 1 a metre`
- Answer: Which object do you mean?
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 123 (MovedObjects, none): no answer
- Sentence: `1`
- Answer: Which object do you mean?
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
02:12:04.411  [status] Text: type and press Enter.
02:12:04.569  [status] Wait while the avatar loads.
02:12:07.496  [status] Wait while the audio scene module starts. The first time takes a minute.
02:12:07.599  [workflow] workflow ASM-VCI over 1CAE-ASM-V1.0-I01
02:12:07.669  [workflow] [C] started 1CAE-ASM-V1.0-I01
02:12:07.671  [status] Text: type and press Enter.
02:12:07.672  [status] Ready.
02:12:07.680  [workflow] device "Voice": stream Voice (OSD-BSO-V1.5)
02:12:07.680  [workflow] device "SoundIn": stream ObjectCommand (CAE-UCM-V1.0)
02:12:07.681  [workflow] device "SceneCommand": stream SceneCommand (CAE-UCM-V1.0:2)
02:12:07.681  [workflow] device "SpeechCommand": stream SpeechCommand (CAE-UCM-V1.0:3)
02:12:07.681  [workflow] device "SpeechSceneCommand": stream SpeechSceneCommand (CAE-UCM-V1.0:4)
02:12:07.681  [workflow] device "SceneIn": stream OpenScene (OSD-ASD-V1.5)
02:12:07.681  [workflow] device "TypedIn": stream TypedText (OSD-BTO-V1.5)
02:12:07.681  [workflow] device "Heard": deliver Heard (OSD-BTO-V1.5)
```

### Rule 124 (MovedObjects, none): asked back for what the sentence says (the rule gives the command)
- Sentence: `lower it down by 1 a metre`
- Answer: Which object do you mean?
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 124 (MovedObjects, none): no answer
- Sentence: `1`
- Answer: Which object do you mean?
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
02:12:04.411  [status] Text: type and press Enter.
02:12:04.569  [status] Wait while the avatar loads.
02:12:07.496  [status] Wait while the audio scene module starts. The first time takes a minute.
02:12:07.599  [workflow] workflow ASM-VCI over 1CAE-ASM-V1.0-I01
02:12:07.669  [workflow] [C] started 1CAE-ASM-V1.0-I01
02:12:07.671  [status] Text: type and press Enter.
02:12:07.672  [status] Ready.
02:12:07.680  [workflow] device "Voice": stream Voice (OSD-BSO-V1.5)
02:12:07.680  [workflow] device "SoundIn": stream ObjectCommand (CAE-UCM-V1.0)
02:12:07.681  [workflow] device "SceneCommand": stream SceneCommand (CAE-UCM-V1.0:2)
02:12:07.681  [workflow] device "SpeechCommand": stream SpeechCommand (CAE-UCM-V1.0:3)
02:12:07.681  [workflow] device "SpeechSceneCommand": stream SpeechSceneCommand (CAE-UCM-V1.0:4)
02:12:07.681  [workflow] device "SceneIn": stream OpenScene (OSD-ASD-V1.5)
02:12:07.681  [workflow] device "TypedIn": stream TypedText (OSD-BTO-V1.5)
02:12:07.681  [workflow] device "Heard": deliver Heard (OSD-BTO-V1.5)
```

### Rule 125 (MovedObjects, speech): a sentence of the grammar not understood
- Sentence: `raise speech1 1`
- Answer: I did not understand "raise speech1 1". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 2, facing 180; speech1 at 1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 126 (MovedObjects, speech): a sentence of the grammar not understood
- Sentence: `lower speech1 1`
- Answer: I did not understand "lower speech1 1". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 129 (MovedObjects, speech): a sentence of the grammar not understood
- Sentence: `bring speech1 closer 1`
- Answer: I did not understand "bring speech1 closer 1". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 0.11, 0.21, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 130 (MovedObjects, speech): a sentence of the grammar not understood
- Sentence: `bring speech1 farther 1`
- Answer: I did not understand "bring speech1 farther 1". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 147 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the right`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 2, -1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 147 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 right`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 2, -1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 148 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the left`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, -1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 148 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 left`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, -1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 149 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the forward`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 149 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 forward`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, 1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 150 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the back`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, -1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 150 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 back`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, -1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 151 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the up`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, -1, 2, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 151 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 up`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, -1, 2, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 152 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in the speech1 to the down`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, -1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 152 (MovedObjects, speech): asked back for what the sentence says (the rule gives the command)
- Sentence: `bring in speech1 down`
- Answer: Where do you want to put it? For example: x 2, y 1.
- Scene after:  violin at 0, -1, 0, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 169 (MovedObjects, none): no answer
- Sentence: `up`
- Answer: Done: updated violin.
- Scene after:  violin at 0, -1, 1, facing 180; speech1 at 0, -1, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 175 (MovedObjects, speech): a sentence of the grammar not understood
- Sentence: `set position of speech1 x 1 y 2 z 0`
- Answer: I did not understand "set position of speech1 x 1 y 2 z 0". Try: put the violin at x 2, y 1, or place a room of 4 by 4 metres.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at 1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m, listener at 1, 2 looking 90
- Command of the rule: `{"UserCommandRQ": {"MovedObjects": {"Objects": [{"ObjectID": "{name}", "NewSpatialAttitude": {"Position": {"CartPosition": ["{x}", "{y}", "{z}"]}}}]}}}`

### Rule 110 (RemovedObjects, sound): the wrong AIM answers: the object is in the Audio or the Speech Scene, Multimodal Scene Editing refuses for a Multimodal Scene
- Sentence: `remove the violin from the scene`
- Answer: I could not do that: the Module keeps no Multimodal Scene of that name.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"RemovedObjects": {"Objects": [{"ObjectID": "{name}"}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:25:18.666  [window] Enter pressed, text: remove the violin from the scene
03:25:18.667  [status] Thinking...
03:25:18.667  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"1c9886dd-3e60-4ce7-b6a6-2eb11003df88","BasicTextData":[{"Data":"remove the...
03:25:18.753  [device MultimodalRep] delivered CAE-UCM-V1.0: 31616752-6260-441e-a283-a16973a6404b RS {"Outcome":"Failed","Actions":[{"Action":"DeletedObjects","ObjectID":"violin from the","Outcome":"Failed","Reason":"the Module keeps no Multimodal Scene of that name"}]}
03:25:18.753  [device SpeechReport] delivered CAE-UCM-V1.0: 31616752-6260-441e-a283-a16973a6404b RS {"Outcome":"Failed","Actions":[{"Action":"DeletedObjects","ObjectID":"violin from the","Outcome":"Failed","Reason":"the Module keeps no Speech Object of that name"}]}
03:25:18.761  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 31616752-6260-441e-a283-a16973a6404b RS {"Outcome":"Failed","Actions":[{"Action":"DeletedObjects","ObjectID":"violin from the","Outcome":"Failed","Reason":"the Module keeps no Speech Scene of that name"}]}
03:25:18.763  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:25:18.764  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:25:18.769  [device ObjectReport] delivered CAE-UCM-V1.0: 31616752-6260-441e-a283-a16973a6404b RS {"Outcome":"Failed","Actions":[{"Action":"DeletedObjects","ObjectID":"violin from the","Outcome":"Failed","Reason":"the Module keeps no Audio Object of that name"}]}
03:25:18.769  [window] report on an object command: 749 bytes
03:25:18.773  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:25:18.792  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:25:18.796  [device SceneReport] delivered CAE-UCM-V1.0: 31616752-6260-441e-a283-a16973a6404b RS {"Outcome":"Failed","Actions":[{"Action":"DeletedObjects","ObjectID":"violin from the","Outcome":"Failed","Reason":"the Module keeps no Audio Scene of that name"}]}
03:25:18.813  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"75618692-8e55-489c-a756-670a9193ec97","BasicTextData":[{"Data":"I could no...
03:25:18.814  [window] answer shown (and to be spoken): I could not do that: the Module keeps no Multimodal Scene of that name.
```

### Rule 110 (RemovedObjects, speech): the wrong AIM answers: the object is in the Audio or the Speech Scene, Multimodal Scene Editing refuses for a Multimodal Scene
- Sentence: `remove the speech1 from the scene`
- Answer: I could not do that: the Module keeps no Multimodal Scene of that name.
- Scene after:  speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"RemovedObjects": {"Objects": [{"ObjectID": "{name}"}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:25:22.876  [window] Enter pressed, text: remove the speech1 from the scene
03:25:22.878  [status] Thinking...
03:25:22.879  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"d419b469-658b-4447-a6b1-f845fdbf91a2","BasicTextData":[{"Data":"remove the...
03:25:22.948  [device MultimodalRep] delivered CAE-UCM-V1.0: 3f6cb763-f6e6-4af1-b510-b6301213c2d9 RS {"Outcome":"Failed","Actions":[{"Action":"DeletedObjects","ObjectID":"speech1 from the","Outcome":"Failed","Reason":"the Module keeps no Multimodal Scene of that name"}]}
03:25:22.956  [device SpeechReport] delivered CAE-UCM-V1.0: 3f6cb763-f6e6-4af1-b510-b6301213c2d9 RS {"Outcome":"Failed","Actions":[{"Action":"DeletedObjects","ObjectID":"speech1 from the","Outcome":"Failed","Reason":"the Module keeps no Speech Object of that name"}]}
03:25:22.958  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"x","AudioSceneDescriptorsSpaceTime":{"Header":"O...
03:25:22.958  [window] the scene as heard: no room acoustics (profile in the scene: False, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
03:25:22.958  [window] scene: 0 sound(s), room 6 x 4 m, ceiling 2.5 m
03:25:22.959  [device SceneReport] delivered CAE-UCM-V1.0: 3f6cb763-f6e6-4af1-b510-b6301213c2d9 RS {"Outcome":"Failed","Actions":[{"Action":"DeletedObjects","ObjectID":"speech1 from the","Outcome":"Failed","Reason":"the Module keeps no Audio Scene of that name"}]}
03:25:22.960  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 3f6cb763-f6e6-4af1-b510-b6301213c2d9 RS {"Outcome":"Failed","Actions":[{"Action":"DeletedObjects","ObjectID":"speech1 from the","Outcome":"Failed","Reason":"the Module keeps no Speech Scene of that name"}]}
03:25:22.966  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:25:22.967  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:25:22.970  [device ObjectReport] delivered CAE-UCM-V1.0: 3f6cb763-f6e6-4af1-b510-b6301213c2d9 RS {"Outcome":"Failed","Actions":[{"Action":"DeletedObjects","ObjectID":"speech1 from the","Outcome":"Failed","Reason":"the Module keeps no Audio Object of that name"}]}
03:25:22.970  [window] report on an object command: 752 bytes
03:25:22.974  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
```

### Rule 111 (RemovedObjects, sound): the wrong AIM answers: the object is in the Audio or the Speech Scene, Multimodal Scene Editing refuses for a Multimodal Scene
- Sentence: `remove the violin from the scene`
- Answer: I could not do that: the Module keeps no Multimodal Scene of that name.
- Scene after:  no sounds, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"RemovedObjects": {"Objects": [{"ObjectID": "{name}"}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:25:18.666  [window] Enter pressed, text: remove the violin from the scene
03:25:18.667  [status] Thinking...
03:25:18.667  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"1c9886dd-3e60-4ce7-b6a6-2eb11003df88","BasicTextData":[{"Data":"remove the...
03:25:18.753  [device MultimodalRep] delivered CAE-UCM-V1.0: 31616752-6260-441e-a283-a16973a6404b RS {"Outcome":"Failed","Actions":[{"Action":"DeletedObjects","ObjectID":"violin from the","Outcome":"Failed","Reason":"the Module keeps no Multimodal Scene of that name"}]}
03:25:18.753  [device SpeechReport] delivered CAE-UCM-V1.0: 31616752-6260-441e-a283-a16973a6404b RS {"Outcome":"Failed","Actions":[{"Action":"DeletedObjects","ObjectID":"violin from the","Outcome":"Failed","Reason":"the Module keeps no Speech Object of that name"}]}
03:25:18.761  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 31616752-6260-441e-a283-a16973a6404b RS {"Outcome":"Failed","Actions":[{"Action":"DeletedObjects","ObjectID":"violin from the","Outcome":"Failed","Reason":"the Module keeps no Speech Scene of that name"}]}
03:25:18.763  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:25:18.764  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:25:18.769  [device ObjectReport] delivered CAE-UCM-V1.0: 31616752-6260-441e-a283-a16973a6404b RS {"Outcome":"Failed","Actions":[{"Action":"DeletedObjects","ObjectID":"violin from the","Outcome":"Failed","Reason":"the Module keeps no Audio Object of that name"}]}
03:25:18.769  [window] report on an object command: 749 bytes
03:25:18.773  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:25:18.792  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:25:18.796  [device SceneReport] delivered CAE-UCM-V1.0: 31616752-6260-441e-a283-a16973a6404b RS {"Outcome":"Failed","Actions":[{"Action":"DeletedObjects","ObjectID":"violin from the","Outcome":"Failed","Reason":"the Module keeps no Audio Scene of that name"}]}
03:25:18.813  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"75618692-8e55-489c-a756-670a9193ec97","BasicTextData":[{"Data":"I could no...
03:25:18.814  [window] answer shown (and to be spoken): I could not do that: the Module keeps no Multimodal Scene of that name.
```

### Rule 111 (RemovedObjects, sound): the refusals of two AIMs joined
- Sentence: `remove violin`
- Answer: I could not do that: That sound is not in the scene. Put it in the scene first; where an Object is in a Scene is Speech Scene Editing's.
- Scene after:  no sounds, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"RemovedObjects": {"Objects": [{"ObjectID": "{name}"}]}}}`

### Rule 111 (RemovedObjects, speech): the wrong AIM answers: the object is in the Audio or the Speech Scene, Multimodal Scene Editing refuses for a Multimodal Scene
- Sentence: `remove the speech1 from the scene`
- Answer: I could not do that: the Module keeps no Multimodal Scene of that name.
- Scene after:  no sounds, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"RemovedObjects": {"Objects": [{"ObjectID": "{name}"}]}}}`

### Rule 111 (RemovedObjects, speech): the refusals of two AIMs joined
- Sentence: `remove speech1`
- Answer: I could not do that: That sound is not in the scene. Put it in the scene first; where an Object is in a Scene is Audio Scene Editing's.
- Scene after:  no sounds, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"RemovedObjects": {"Objects": [{"ObjectID": "{name}"}]}}}`

### Rule 718 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate the violin in english`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "en"}}}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:28:57.583  [window] Enter pressed, text: translate the violin in english
03:28:57.584  [status] Thinking...
03:28:57.585  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"26e10264-5c05-41d4-9e5a-f205578eeade","BasicTextData":[{"Data":"translate ...
03:28:57.766  [device SceneReport] delivered CAE-UCM-V1.0: 117d0556-3d88-4fb0-a475-a13c94903b68 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"x","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:28:57.766  [device ObjectReport] delivered CAE-UCM-V1.0: 117d0556-3d88-4fb0-a475-a13c94903b68 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:28:57.772  [window] report on an object command: 751 bytes
03:28:57.781  [device SpeechReport] delivered CAE-UCM-V1.0: 81c96060-18a6-4a46-854f-4c1e33e862c7 RS {"Outcome":"Done","Actions":[{"Action":"ListedObjects","Outcome":"Done"}],"ListedObjects":[{"ObjectID":"speech1","Kind":"Basic Speech Object","Duration":4.205442,"ChildCount":0,"Version":1}]}
03:28:57.781  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 81c96060-18a6-4a46-854f-4c1e33e862c7 RS {"Outcome":"Done","Actions":[{"Action":"ListedObjects","Outcome":"Done"}],"ListedObjects":[{"ObjectID":"x","Kind":"Speech Scene","MemberObjectIDs":["speech1"]}]}
03:28:57.782  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:28:57.783  [device MultimodalRep] delivered CAE-UCM-V1.0: 81c96060-18a6-4a46-854f-4c1e33e862c7 RS {"Outcome":"Done","Actions":[{"Action":"ListedObjects","Outcome":"Done"}],"ListedObjects":[]}
03:28:57.784  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:28:57.784  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:28:57.802  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:28:57.803  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:28:57.810  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
```

### Rule 718 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate violin english`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "en"}}}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:29:00.596  [window] Enter pressed, text: translate violin english
03:29:00.597  [status] Thinking...
03:29:00.598  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"19fea8f0-c9af-4e75-a29e-2323746d47bc","BasicTextData":[{"Data":"translate ...
03:29:00.687  [device MultimodalRep] delivered CAE-UCM-V1.0: 27a18618-6e81-4b3b-bdee-fd974ceb4e56 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:00.691  [device SpeechReport] delivered CAE-UCM-V1.0: 27a18618-6e81-4b3b-bdee-fd974ceb4e56 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"violin","Outcome":"Failed","Reason":"no such Basic Speech Object"}]}
03:29:00.697  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 27a18618-6e81-4b3b-bdee-fd974ceb4e56 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"x","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:00.700  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:29:00.701  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:29:00.710  [device ObjectReport] delivered CAE-UCM-V1.0: 27a18618-6e81-4b3b-bdee-fd974ceb4e56 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:00.710  [window] report on an object command: 751 bytes
03:29:00.711  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:29:00.730  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:29:00.740  [device SceneReport] delivered CAE-UCM-V1.0: 27a18618-6e81-4b3b-bdee-fd974ceb4e56 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"x","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:00.753  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"9a23028a-ed64-4473-b526-c53778e1715a","BasicTextData":[{"Data":"I could no...
03:29:00.753  [window] answer shown (and to be spoken): I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
```

### Rule 719 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate english the violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "en"}}}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:29:22.626  [window] Enter pressed, text: translate english the violin
03:29:22.626  [status] Thinking...
03:29:22.627  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"0aab7b0b-3f22-48c3-bf12-e98cb2e175f5","BasicTextData":[{"Data":"translate ...
03:29:22.704  [device MultimodalRep] delivered CAE-UCM-V1.0: 36c223d8-1243-4afc-a4ff-8d4d6e90a44d RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:22.719  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 36c223d8-1243-4afc-a4ff-8d4d6e90a44d RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"x","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:22.730  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:29:22.737  [device SpeechReport] delivered CAE-UCM-V1.0: 36c223d8-1243-4afc-a4ff-8d4d6e90a44d RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"violin","Outcome":"Failed","Reason":"no such Basic Speech Object"}]}
03:29:22.738  [device ObjectReport] delivered CAE-UCM-V1.0: 36c223d8-1243-4afc-a4ff-8d4d6e90a44d RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:22.738  [window] report on an object command: 751 bytes
03:29:22.744  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1-en","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":""...
03:29:22.745  [window] speech speech1-en as the Module holds it: 158880 bytes, hash F5C4CB494561
03:29:22.763  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:29:22.769  [device SceneReport] delivered CAE-UCM-V1.0: 36c223d8-1243-4afc-a4ff-8d4d6e90a44d RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"x","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:22.794  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5","S...
03:29:22.833  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"d0f34204-809a-424e-a829-cf308b860e86","BasicTextData":[{"Data":"I could no...
```

### Rule 719 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate english the speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "en"}}}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:29:27.920  [window] Enter pressed, text: translate english the speech1
03:29:27.921  [status] Thinking...
03:29:27.921  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"5871c7b8-d2d8-46bf-a9d3-088a951d18b0","BasicTextData":[{"Data":"translate ...
03:29:28.007  [device MultimodalRep] delivered CAE-UCM-V1.0: ae1e7dc8-005a-4c33-9df9-1178c72992a6 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:28.013  [device SpeechReport] delivered CAE-UCM-V1.0: ae1e7dc8-005a-4c33-9df9-1178c72992a6 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"speech1","Outcome":"Failed","Reason":"no such Basic Speech Object"}]}
03:29:28.018  [device SpeechSceneRep] delivered CAE-UCM-V1.0: ae1e7dc8-005a-4c33-9df9-1178c72992a6 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"x","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:28.022  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1-en","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":""...
03:29:28.023  [window] speech speech1-en as the Module holds it: 158880 bytes, hash F5C4CB494561
03:29:28.031  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:29:28.033  [device ObjectReport] delivered CAE-UCM-V1.0: ae1e7dc8-005a-4c33-9df9-1178c72992a6 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:28.033  [window] report on an object command: 751 bytes
03:29:28.048  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:29:28.070  [device SceneReport] delivered CAE-UCM-V1.0: ae1e7dc8-005a-4c33-9df9-1178c72992a6 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"x","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:28.092  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"1f9d619a-c806-4b2e-b174-7a3aa7888834","BasicTextData":[{"Data":"I could no...
03:29:28.092  [window] answer shown (and to be spoken): I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
```

### Rule 719 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate english speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "en"}}}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:29:30.506  [window] Enter pressed, text: translate english speech1
03:29:30.506  [status] Thinking...
03:29:30.506  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"57d6e918-24e9-4afb-9449-7fcc40717aee","BasicTextData":[{"Data":"translate ...
03:29:30.577  [device MultimodalRep] delivered CAE-UCM-V1.0: 8e4db5fd-3ddb-45c6-9b05-f1370533edb1 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:30.609  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 8e4db5fd-3ddb-45c6-9b05-f1370533edb1 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"x","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:30.610  [window] report on an object command: 749 bytes
03:29:30.610  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1-en","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":""...
03:29:30.611  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:29:30.611  [window] speech speech1-en as the Module holds it: 158880 bytes, hash F5C4CB494561
03:29:30.629  [device SceneReport] delivered CAE-UCM-V1.0: 8e4db5fd-3ddb-45c6-9b05-f1370533edb1 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"x","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:30.630  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:29:30.642  [device ReplyText] delivered OSD-BTO-V1.5: {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"c378d760-e7c4-4f8c-9ac7-dbc9f89e53e0","BasicTextData":[{"Data":"I could no...
03:29:30.642  [window] answer shown (and to be spoken): I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
03:29:30.642  [status] Ready.
03:29:30.654  [device SpeechSceneRep] delivered CAE-UCM-V1.0: b6cff177-c0f9-4da0-9247-94872dba1b74 RS {"Outcome":"Done","Actions":[{"Action":"ListedObjects","Outcome":"Done"}],"ListedObjects":[{"ObjectID":"x","Kind":"Speech Scene","MemberObjectIDs":["speech1-en"]}]}
```

### Rule 721 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate violin english`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "en"}}}}}]}}}`

### Rule 721 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate the speech1 in english`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "en"}}}}}]}}}`
- The window's log (the first three errors of each kind carry it):
```
03:29:03.072  [window] Enter pressed, text: translate the speech1 in english
03:29:03.072  [status] Thinking...
03:29:03.072  [device giving OSD-BTO-V1.5] {"Header":"OSD-BTO-V1.5","BasicTextObjectID":"3b3bde3e-f7c8-4a10-adc9-d45c16b6ca24","BasicTextData":[{"Data":"translate ...
03:29:03.149  [device MultimodalRep] delivered CAE-UCM-V1.0: 031cdcaa-3794-4e15-a9a0-e8f0b72ffe33 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:03.159  [device SpeechSceneRep] delivered CAE-UCM-V1.0: 031cdcaa-3794-4e15-a9a0-e8f0b72ffe33 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"x","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:03.173  [device ObjectReport] delivered CAE-UCM-V1.0: 031cdcaa-3794-4e15-a9a0-e8f0b72ffe33 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"violin","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:03.173  [window] report on an object command: 751 bytes
03:29:03.174  [device SpeechOut] delivered OSD-SPO-V1.5: {"Header":"OSD-SPO-V1.5","SpeechObjectID":"speech1","SpeechObjectSpaceTime":{"Header":"OSD-SPT-V1.5","SpaceTimeID":"","T...
03:29:03.175  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:29:03.175  [window] speech speech1 as the Module holds it: 185504 bytes, hash 98B9EB50E794
03:29:03.193  [device SpeechScene] delivered OSD-SSD-V1.5: {"Header":"OSD-SSD-V1.5","MInstanceID":"ASM","SpeechSceneDescriptorsID":"x","SpeechSceneDescriptorsSpaceTime":{"Header":...
03:29:03.198  [device SceneReport] delivered CAE-UCM-V1.0: 031cdcaa-3794-4e15-a9a0-e8f0b72ffe33 RS {"Outcome":"Failed","Actions":[{"Action":"TranslatedObjects","ObjectID":"x","Outcome":"NotSupported","Reason":"speech is translated by Speech Object Editing"}]}
03:29:03.240  [device Unused] delivered OSD-AUO-V1.5: {"Header":"OSD-AUO-V1.5","MInstanceID":"ASM","AudioObjectID":"violin","AudioObjectSpaceTime":{"Header":"OSD-SPT-V1.5","S...
03:29:03.278  [device Scene] delivered OSD-ASD-V1.5: {"Header":"OSD-ASD-V1.5","MInstanceID":"ASM","AudioSceneDescriptorsID":"x","AudioSceneDescriptorsSpaceTime":{"Header":"O...
03:29:03.295  [window] the scene as heard: no room acoustics (profile in the scene: False, walls: True, keys: Header,MInstanceID,AudioSceneDescriptorsID,AudioSceneDescriptorsSpaceTime,UserPoV,SubAudioSceneCount,SubAudioScenes)
```

### Rule 721 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate speech1 english`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "en"}}}}}]}}}`

### Rule 722 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate english the violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "en"}}}}}]}}}`

### Rule 722 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate english violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "en"}}}}}]}}}`

### Rule 722 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate english the speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "en"}}}}}]}}}`

### Rule 722 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate english speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "en"}}}}}]}}}`

### Rule 723 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate the violin in french`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "fr"}}}}}]}}}`

### Rule 723 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate violin french`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "fr"}}}}}]}}}`

### Rule 723 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate the speech1 in french`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "fr"}}}}}]}}}`

### Rule 723 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate speech1 french`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "fr"}}}}}]}}}`

### Rule 724 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate french the violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "fr"}}}}}]}}}`

### Rule 724 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate french violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "fr"}}}}}]}}}`

### Rule 724 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate french the speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "fr"}}}}}]}}}`

### Rule 724 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate french speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-en at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "fr"}}}}}]}}}`

### Rule 726 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate violin french`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "fr"}}}}}]}}}`

### Rule 726 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate speech1 french`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "fr"}}}}}]}}}`

### Rule 727 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate french the violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "fr"}}}}}]}}}`

### Rule 727 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate french violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "fr"}}}}}]}}}`

### Rule 727 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate french the speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "fr"}}}}}]}}}`

### Rule 727 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate french speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "fr"}}}}}]}}}`

### Rule 728 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate the violin in german`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`

### Rule 728 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate violin german`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`

### Rule 728 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate the speech1 in german`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`

### Rule 728 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate speech1 german`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`

### Rule 729 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate german the violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`

### Rule 729 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate german violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`

### Rule 729 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate german the speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`

### Rule 729 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate german speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`

### Rule 731 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate violin german`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`

### Rule 731 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate the speech1 in german`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`

### Rule 731 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate speech1 german`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`

### Rule 732 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate german the violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`

### Rule 732 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate german violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`

### Rule 732 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate german the speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`

### Rule 732 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate german speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "de"}}}}}]}}}`

### Rule 733 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate the violin in spanish`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 733 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate violin spanish`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 733 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate the speech1 in spanish`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 733 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate speech1 spanish`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 734 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate spanish the violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 734 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate spanish violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 734 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate spanish the speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 734 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate spanish speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 736 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate violin spanish`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 736 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate the speech1 in spanish`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 736 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate speech1 spanish`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 737 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate spanish the violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 737 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate spanish violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 737 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate spanish the speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 737 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate spanish speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "es"}}}}}]}}}`

### Rule 738 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate the violin in portuguese`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 738 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate violin portuguese`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 738 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate the speech1 in portuguese`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 738 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate speech1 portuguese`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 739 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate portuguese the violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 739 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate portuguese violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 739 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate portuguese the speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 739 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate portuguese speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 741 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate violin portuguese`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 741 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate the speech1 in portuguese`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 741 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate speech1 portuguese`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 742 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate portuguese the violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 742 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate portuguese violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 742 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate portuguese the speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 742 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate portuguese speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "pt"}}}}}]}}}`

### Rule 743 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate the violin in italian`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

### Rule 743 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate violin italian`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

### Rule 743 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate the speech1 in italian`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

### Rule 743 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate speech1 italian`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

### Rule 744 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate italian the violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

### Rule 744 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate italian violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

### Rule 744 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate italian the speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

### Rule 744 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate italian speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

### Rule 746 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate violin italian`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2-it 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

### Rule 746 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate the speech1 in italian`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2-it 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

### Rule 746 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate speech1 italian`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2-it 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

### Rule 747 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate italian the violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2-it 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

### Rule 747 (TranslatedObjects, sound): the refusals of two AIMs joined (a sound is not speech: Speech Scene Editing says so; Speech Object Editing adds that it has no such object)
- Sentence: `translate italian violin`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2-it 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

### Rule 747 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate italian the speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2-it 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

### Rule 747 (TranslatedObjects, speech): the reason does not hold: speech1 is a Basic Speech Object, loaded and in the scene, yet Speech Object Editing says "no such Basic Speech Object"
- Sentence: `translate italian speech1`
- Answer: I could not do that: speech is translated by Speech Object Editing; no such Basic Speech Object.
- Scene after:  violin at 1, 2, 0, facing 180; speech1-en 2-fr 2-de 2-es 2-pt 2-it 2 at -1, 2, 0, facing 180, room 6 x 4 m, ceiling 2.5 m
- Command of the rule: `{"UserCommandRQ": {"TranslatedObjects": {"Objects": [{"ObjectID": "{name}", "SpeechQualifier": {"Header": "TFA-SPQ-V1.5", "SpeechQualifierID": "translated", "SubTypes": {}, "Formats": {}, "Attributes": {"Metadata": {"Language": {"LanguageFormat": "ISO 639-1", "LanguageCode": "it"}}}}}]}}}`

