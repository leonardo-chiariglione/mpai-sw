# ASM grammar test: 2026-12-02 (before) against 2026-12-03 (after N-67, N-68, N-69)

Before: Test\Results\2026-12-02\asm-grammar-test.md (N-60) - 1,747 sentences: DONE 1,622, REFUSED 97, ERROR 28.
After: Test\Results\2026-12-03\asm-grammar-test.md - 1,786 sentences: DONE 1,649, REFUSED 109, ERROR 28. Run 02:47-07:02 (Test\Tools\AsmGrammarTest\run; the run of 2026-12-02 kept in run-2026-12-02-before). Verdicts compared by sentence and kind of object.

## New sentences (39)
- 35 of N-67 (PropertiesOf): 34 DONE, 1 REFUSED as intended ("give the properties of pluto": "There is no sound called pluto. The sounds in the scene are: violin, speech1.").
- 4 of N-69 ("call the room x", "give this room the acoustics x" and their short forms): DONE in this run - but "call the room x" was still taken by a scene-naming rule then (fixed after the run, see below).

## Verdicts that changed (17)
From tonight's changes (the profile sentences reach their rules now):
- "apply acoustic profile x", "apply x acoustic profile", "apply the x acoustic profile to the scene": DONE -> REFUSED "the Module keeps no Acoustic Profile named x" - the reason holds (before, these were answered "The Acoustic Profile is shown in the panel" and judged DONE: wrong).
- "apply the acoustic profile x to the scene": DONE -> REFUSED with the profile named "x two the scene" - a recogniser rule turned "x to" into "x two". FIXED after the run (AIMs\MMC\V2.5\JSI\RuleGrammar.cs: not before "the/a/an"); in the window now "Done: set the acoustics of the room (profile x)".
- "delete the acoustic profile x", "delete acoustic profile x": DONE -> REFUSED "the scene x uses it: give it other acoustics first" - N-69 asked for this.
Of the state the sentences find (the same kinds N-60 described: what an earlier sentence of the chunk left):
- "open (me) (the) (scene) x (scene)" x4: DONE -> REFUSED "I have no saved scene with that name" - the scene x was not saved this time ("save as x" now says "named the scene x" where it said "already exists").
- speech1 moved or renamed: 2 DONE -> ERROR and 2 ERROR -> DONE ("it" is the newest sound: which one depends on the sentences before).
- "set the violin's own time to from 1 second and 3": REFUSED -> DONE.
- "cover the wall back west with the concrete": DONE -> REFUSED "fraction: 90 should be at most 1" (a number of an earlier sentence kept by the grammar's memory; cause not checked further).
- "translate the violin in english": DONE -> REFUSED "a sound is not speech" - the reason holds.

## The same verdict, another answer (18)
- "save the room acoustics as x": was "The Acoustic Profile is shown in the panel"; in this run "Done: named the scene acoustics as x" - a scene-naming rule took it (it renamed the scene). FIXED after the run: the profile rules now come before the scene rules (compile.py); only 3 sentences of the 1,786 take another rule because of it ("save the room acoustics as x", "call the room x", "call room x"). In the window now: "Done: set the acoustics of the room (profile x)".
- Room-property sentences: "Done: set the acoustics of the room (profile Room 1)" (N-69).
- Answers of translations ("I put speech1-en where speech1 was, at x -1, y 2, z 0" instead of "put speech1-en in the scene") and of deletions naming another scene: not from tonight's changes (the window's own answers and the scenes left by earlier sentences).

## After the run (07:00-07:15)
The two fixes above; the ASM, JSI, VCI and Revocation test classes: 224 passed, 1 skipped; AsmGrammarTests and JsiGrammarTests pass; the profile sentences checked again in the real window (route\n69-save-as.txt.dump.txt): Room 1 -> x -> applied in another scene -> Hall -> Cathedral, all as asked.
