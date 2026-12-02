cd /d/AI/Test/Mpai.Aif.Tests
OUT=/d/AI/Test/Results/2026-12-02/aih
for t in AihEthereumNodeTests.TheContractOnANodeFollowsTheSameRulesAsTheTestLedger AihEthereumNodeTests.AuditingAndLicenceChangeAreOnlyTheOwners AihCxrPerPatientTests.TheExperimentRunsOnASmallSubset AihCxrRoundTests.TheFirstRoundOnAllTheImages AihCxrPerPatientTests.ExperimentOneOnAllTheImages; do
  s=$(date +%s); echo "START $t $(date +%H:%M:%S)"
  timeout 7200 dotnet test --no-build --filter "FullyQualifiedName=Mpai.Aif.Tests.$t" --logger "console;verbosity=normal" > "$OUT/$t.txt" 2>&1
  rc=$?; echo "END $t rc=$rc $(( $(date +%s) - s ))s $(grep -E 'Passed!|Failed!|Total tests|Passed:|Failed:' "$OUT/$t.txt" | tr '\n' ' ')"
done
echo ALLDONE
