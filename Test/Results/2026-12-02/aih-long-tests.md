# AIH: the long tests after NNW-NNT moved to 1.2 and the key to Storage (N-61, night 2026-12-02)

Everything passed. Nothing was fixed: no failure came from the move to NNW-NNT V1.2 or from the key in Storage. Nothing committed.

Test project built first (Test\Mpai.Aif.Tests, `dotnet build`, 0 errors). Each test run alone (`dotnet test --no-build --filter "FullyQualifiedName=..."`), one after the other. The filter `FullyQualifiedName~Aih&(Group=Long|Group=Slow)` gives these five tests.

| Test | Group | Result | Time |
|---|---|---|---|
| AihEthereumNodeTests.TheContractOnANodeFollowsTheSameRulesAsTheTestLedger | Slow | passed (on a local Hardhat node, not skipped) | 13 s |
| AihEthereumNodeTests.AuditingAndLicenceChangeAreOnlyTheOwners | Slow | passed (on a local Hardhat node, not skipped) | 4 s |
| AihCxrPerPatientTests.TheExperimentRunsOnASmallSubset | Long | passed | 15 s |
| AihCxrRoundTests.TheFirstRoundOnAllTheImages | Long | passed | 83 s |
| AihCxrPerPatientTests.ExperimentOneOnAllTheImages | Long | passed | 1,614 s (27 min) |
| AihFlSecureTests (2 tests, related to the Secure mode of FlDemo) | - | 2 passed | 33 s |

The output of each test: Test\Results\2026-12-02\aih\<test>.txt; the order and times: aih\progress.txt.

## The AIH demo FlDemo (Apps\AIH\HSP\FlDemo)

Built (0 errors) and run with `dotnet run --project FlDemo.csproj` and `-- --secure`. Output: aih\fldemo-plain.txt and aih\fldemo-secure.txt.

| Mode | Exit | Time | The Back End's watermark | Refusals |
|---|---|---|---|---|
| plain | 0 ("Done.") | 207 s | FOUND on 12 of 12 trained AIMs (strength 3.99, threshold 1.05, correlation 0.999) | the result of round 2 (accuracy 60.0% more than 5% below 69.0%) and of round 4 (loss 1.682 more than 0.100 above 1.234): the Back End's model stays as it was |
| Secure | 0 ("Done.") | 286 s | FOUND on 12 of 12; the key is a persistent key of the Back End's Security API, its value in the Back End's Storage, sealed, read by DWI and WEX at the Locator's KeyReference | Alice's update changed on the way: the signature does not verify (InvalidSignature); Chiara's update from altered code: Mpai.Aih.Hfl.dll is not the code approved; no result refused by the quality gate this time |

Compared with earlier runs:
- plain, 2026-11-23 (Night\n46\hspfl-out.txt): 12 of 12 marks found; rounds 3 and 4 refused by the quality gate. Tonight rounds 2 and 4. Which rounds the gate refuses changes from run to run (the training starts from random weights); the kind of refusal is the same.
- Secure, 2026-11-14 (Night\logs-2026-11-14\fldemo-secure.txt): the same two security refusals (Alice, Chiara), 12 of 12 marks found; that night the gate also refused rounds 3 and 4, tonight none.

## Choices I made
- "The refusals are as before" read as: the same kinds of refusal (the security refusals of the Secure mode, the quality gate refusing some results); the rounds the gate refuses are not compared one for one.
- The plain mode has no update without the mark, so a "watermark NOT found" refusal is not seen in either mode (as in the earlier runs).
