# A Domain Ontology for Automobiles (N-54, M3332, 2026-11-29)

The ontology of automobile driving as a CAV and its passenger need it, made so that every element can be checked: each class, individual and
relation has its source (a span of a source, quoted short, with its reference) or is marked "MPAI choice" with its reason, and the MPAI Data Type
that holds it (checked against the schemas) or the gap.

| File | What it is |
|---|---|
| SOURCES.md | the sources: URL/path, version, licence and what it allows, use, date read, SHA-256 of each download |
| sources\<name>\ | the open-licence downloads, each in its own folder (data, never run) |
| tools\ontology_src.py | THE SOURCE of the ontology, as data: elements, relations, assertions, sources |
| tools\build.py | builds everything below and checks it: sources known, WordNet synsets exist and fit, every MPAI holder exists (schema path, enum value, SignID, RuleID) |
| tools\wn_lookup.py | the synsets of a word in Open English WordNet 2024 |
| automobile.ttl | the ontology, OWL in Turtle (4258 triples: 120 classes, 322 individuals - 20 written, 170 signs, 75 rules, 57 behaviours from the Traffic Rules data -, 21 object properties) |
| automobile-table.md / .csv | the readable table |
| mapping-and-gaps.md | the mapping to CAV-TEC V2.0 / OSD V1.5 and what MPAI has no place for (proposals, not edits) |
| ..\..\..\Apps\CAV\CAO\Access\CavTecDomainKnowledgeOntology.json | the new Domain Type knowledge of the CAV (MMC-DKN-V2.5, valid): the 36 items (25 joined with the ontology) + 96 new = 132 |
| measure\questions.json, measure.py, results.md | the measure: 72 passenger questions, recall of DKR with the old and the new knowledge |
| measure\console\ | the console that calls DKR (AIMs\MMC\V2.5\DKR as built) and validates the knowledge files against MMC-DKN-V2.5 |
| out\ | outputs for the measure (DKR answers, a variant with every sign and rule as an item, the relations) |

Rebuild: `python -I tools\build.py`, then `dotnet build measure\console` and `python -I measure\measure.py` (from this folder).
The WordNet file (12.9 MB) is not in git: fetch it from the URL in SOURCES.md into sources\oewn-2024\ and check its SHA-256.

## The CAV reads the new Domain Knowledge (switched 2026-12-12)

DKR reads its Domain Type layer from the Setting `DomainKnowledge`, a file of the Access that the L3 AIMs\AMDs\1MMC-DKR-V2.5-I02.json gives by its Uri on GitHub
and its SHA-256. Since 2026-12-12 that Uri is `.../Apps/CAV/CAO/Access/CavTecDomainKnowledgeOntology.json` (the old file CavTecDomainKnowledge.json stays: it is
an input of build.py). The Source is new, so the Controller fetches it afresh: no old Access record holds a copy that would not be brought back.
THE SHA-256 MUST FOLLOW EVERY REBUILD: after `python -I tools\build.py` and a push, compute the SHA-256 of the file as GitHub serves it (the LF blob:
`git show HEAD:Apps/CAV/CAO/Access/CavTecDomainKnowledgeOntology.json | sha256sum`), put it in the AMD and in THIRD-PARTY-NOTICES.md and MODELS.md.
What the CAV acts on is unchanged: Route Selection Planning acts only on items whose Reference it knows (the Route Commands and the places), so the many
items of the ontology (signs, roads, vehicle) add words and answers, not actions. "Let me get out", "I want to get off", "stop the trip" name the Route Command Stop;
"please go" names Execute. "Let me out" also names the Door, and "let me out at the corner" the Intersection: the Route is stopped in both. That the CAV
should ask which of getting out and ending the trip is meant is for the HCI (M3361).
