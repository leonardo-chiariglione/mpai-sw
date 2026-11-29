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

## How to switch the CAV to the new Domain Knowledge

The deployed file is unchanged: Apps\CAV\CAO\Access\CavTecDomainKnowledge.json. DKR reads its Domain Type layer from the Setting `DomainKnowledge`
(a file of the Access); the L3 AIMs\AMDs\1MMC-DKR-V2.5-I02.json gives that file by its Uri on GitHub. To switch, change that Uri (and the
Access entry of the Controller, AIF\Access\A7C9DC404F96C91CF659710B3148C4EA\source.json) from `.../CavTecDomainKnowledge.json` to
`.../CavTecDomainKnowledgeOntology.json` - or copy the new file over the old one. Before switching, read M3332 3.5: the word "stop" now names
three items, and "Stop at the lights" lost the Route Command Suspend it had with the old knowledge.
