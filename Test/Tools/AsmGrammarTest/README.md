# The ASM grammar test (N-59, 2026-12-01)

Every rule of the grammar of Audio Scene Management, said to the ASM window, with a verdict on each answer. Run it again before ASM is shown.

| Step | Command | What it does |
|---|---|---|
| 1 | `python -I make_sentences.py` | the sentences of every rule (`sentences.json`): the short and the full form of its pattern, real numbers, a sound ("violin") and a speech segment ("speech1") for a rule that takes a name; each checked against its own pattern |
| 2 | start a local Controller: `controller-bin\AsmController.exe --listen http://127.0.0.1:5871 --storage <a folder of the test>` (built with `dotnet build Apps\CAE\ASM\Controller\AsmController.csproj -o D:\AI\Test\Tools\AsmGrammarTest\controller-bin`) | never MPAI as a Service, never the person's ASM storage |
| 3 | `python -I run_groups.py http://127.0.0.1:5871` | each group of sentences (chunks of 120) as a script of the window (`AsmUa.exe --controller <url> --script <file>`); the scene set up first; the dump of each chunk kept in `run\` (a chunk with a dump is not run again) |
| 4 | `python -I judge.py <result.md> [<copy.md>]` | DONE / REFUSED (with a reason that holds) / ERROR for every sentence, the table rule x kind of object, the reasons, where each kind of error comes from, each error |

The route works since 2026-12-01: a Controller made without a Controller for each user (AsmController) recorded the started Module under its name only, and every call by the instance key the server gave it found no Module (NotStarted). Fixed in `Apps\MAS\Service\src\ControllerApiRunner.cs` (StartInstance and Stop).

The judgments of the refusal reasons are in `judge.py` (adjudicate); they are to be revised when the AIMs change. The window writes to the same `asm-ua.log` as the person's window: run it when the person is not using ASM.

## Since 2026-12-02 (N-60): run_isolated.py

`python -I run_isolated.py` replaces steps 2 and 3: it starts the local Controller itself (127.0.0.1:5871, a new storage folder under `route\`, its output in `route\storage-*.out.txt`), runs the chunks of run_groups.py, and starts the Controller afresh after a sentence whose "undo that" stops the Module (a rename of speech1, a deletion of a scene) or whenever the Controller reports StopModule; each scene deletion is run alone (DeletedObjects-S1..S8). Two undos stop the whole Module (an AIM DEGRADED, OnDegraded StopModule): see Test\Results\2026-12-02\asm-grammar-test.md. After a translation of speech1 the tool loads speech1 again (a translation no longer keeps the original, and "undo that" does not bring it back).
