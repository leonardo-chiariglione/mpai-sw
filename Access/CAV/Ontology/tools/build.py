# N-54 (2026-11-29) - builds, from ontology_src.py and its sources, the outputs of the Domain Ontology for Automobiles:
#   automobile.ttl                    the ontology (OWL in Turtle)
#   automobile-table.md / .csv        the readable table (each element with its names, definition, source and MPAI holder)
#   mapping-and-gaps.md               the mapping to CAV-TEC V2.0 / OSD V1.5 and what MPAI has no place for
#   ..\..\..\Apps\CAV\CAO\Access\CavTecDomainKnowledgeOntology.json   the new Domain Type knowledge (MMC-DKN-V2.5): the 36 items + the ontology
#   out\dkn-with-signs-and-rules.json a variant with every sign and rule as an item (only for the measure)
#   out\relations.json                the class-level relations (for the measure of what relations would add)
# and CHECKS: every element has a known source; every WordNet synset exists and contains a word of the element; every MPAI holder exists
# (schema property path, enum value, SignID, RuleID). Run: python -I tools\build.py  (from D:\AI\Access\CAV\Ontology)
import csv, json, os, re, sys
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(HERE); AI = os.path.abspath(os.path.join(ROOT, "..", "..", ".."))
sys.path.insert(0, HERE)
import ontology_src as O
import ontology_review as RV                    # the review of the lay words (2026-12-12): the passenger's phrases, element by element, with the context of each
import wn_lookup

NS = "https://raw.githubusercontent.com/leonardo-chiariglione/mpai-sw/main/Access/CAV/Ontology/automobile.ttl#"
problems, notes = [], []
wn = wn_lookup.load(os.path.join(ROOT, "sources", "oewn-2024", "english-wordnet-2024.xml.gz"))
signs = json.load(open(os.path.join(AI, "AIMs", "CAV", "V2.0", "TrafficRules", "Data", "Signs-1968.json"), encoding="utf-8"))
rules = json.load(open(os.path.join(AI, "AIMs", "CAV", "V2.0", "TrafficRules", "Data", "VC1968-Chapter2.json"), encoding="utf-8"))
SIGN = {s["SignID"]: s for s in signs["Signs"]}; RULE = {r["RuleID"]: r for r in rules["Rules"]}
dkn36 = json.load(open(os.path.join(AI, "Apps", "CAV", "CAO", "Access", "CavTecDomainKnowledge.json"), encoding="utf-8"))
OLD = {i["ItemID"]: i for i in dkn36["Items"]}
DKR_STOP = set("a an the to of in on at for and or is are be me my i you your it this that please can could would will do does what which where how with by from we us let lets go take".split())

# ------------------------------------------------------------------ schema checks
def schema(path):
    fam, f = path.split("/", 1)
    folder = {"CAV2": ("CAV2", "V2.0"), "OSD": ("OSD", "V1.5")}[fam]
    return json.load(open(os.path.join(AI, "Services", "schemas", folder[0], folder[1], "data", f), encoding="utf-8"))
def child(node, root, name):
    for _ in range(6):
        if isinstance(node, dict) and "$ref" in node and node["$ref"].startswith("#/"):
            n = root
            for k in node["$ref"][2:].split("/"): n = n[k]
            node = n; continue
        if isinstance(node, dict) and node.get("type") == "array" and "items" in node: node = node["items"]; continue
        break
    props = (node or {}).get("properties") or {}
    return props.get(name)
def enums(o):
    if isinstance(o, dict):
        if "enum" in o: yield from o["enum"]
        for v in o.values(): yield from enums(v)
    elif isinstance(o, list):
        for v in o: yield from enums(v)
def check_map(m):
    try:
        if m.startswith("SIGN:"): return m[5:] in SIGN
        if m.startswith("RULE:"): return m[5:] in RULE
        if "=" in m:
            f, v = m.split("=", 1); return v in set(enums(schema(f)))
        f, p = m.split("#", 1); root = schema(f); node = root
        for name in p.split("."):
            node = child(node, root, name)
            if node is None: return False
        return True
    except Exception as e:
        return False

# ------------------------------------------------------------------ the review of the lay words: each element's phrases added, whole phrases, none twice
for e in O.E:
    if e["id"] in RV.REVIEW:
        have = {x.lower() for x in e["lay"] + e["alt"] + [e["label"]]}
        e["review"] = (RV.REVIEW[e["id"]][0], [p for p in dict.fromkeys(RV.REVIEW[e["id"]][1]) if p.lower() not in have])
        e["lay"] = e["lay"] + e["review"][1]
for k in list(RV.REVIEW) + list(RV.NONE):
    if k not in {e["id"] for e in O.E}: problems.append(f"review: unknown element {k}")
for e in O.E:
    if e["id"] not in RV.REVIEW and e["id"] not in RV.NONE: problems.append(f"review: {e['id']} is neither reviewed nor given a reason for having no passenger phrase")
# ------------------------------------------------------------------ elements: definitions and synonyms from their sources
def words(s): return re.findall(r"[a-z0-9]+", s.lower())
def phrase_ok(p): return not (len(words(p)) == 1 and words(p)[0] in DKR_STOP)   # a lone pronoun would name every request (DKR matches whole phrases)
ids = {e["id"] for e in O.E}
for e in O.E:
    if e["src"] not in O.SOURCES: problems.append(f"{e['id']}: unknown source {e['src']}")
    if e["parent"] not in ids and e["parent"] != "owl:Thing": problems.append(f"{e['id']}: unknown parent {e['parent']}")
    e["wnSyn"], e["wnUsed"] = [], []
    vocab = set(words(" ".join([e["label"], e["id"]] + e["alt"] + e["lay"])))
    for sid in e["wn"]:
        if sid not in wn["defs"]: problems.append(f"{e['id']}: WordNet synset {sid} does not exist"); continue
        mem = wn["members"].get(sid, [])
        if not vocab & set(words(" ".join(mem))): problems.append(f"{e['id']}: WordNet synset {sid} ({', '.join(mem)}: {wn['defs'][sid]}) shares no word with the element")
        e["wnUsed"].append({"Synset": sid, "Members": mem, "Definition": wn["defs"][sid]})
        e["wnSyn"] += [m for m in mem if m.lower() != e["label"].lower() and m not in getattr(O, "WN_EXCLUDE", {}).get(e["id"], [])]
    if e["d"] is None:
        if not e["wnUsed"]: problems.append(f"{e['id']}: no definition and no WordNet synset"); continue
        e["d"] = e["wnUsed"][0]["Definition"][0].upper() + e["wnUsed"][0]["Definition"][1:] + " (Open English WordNet)."
    e["synonyms"] = list(dict.fromkeys([s for s in e["alt"] + e["wnSyn"] if s.lower() != e["label"].lower()]))
    dropped = [p for p in e["lay"] if not phrase_ok(p)]
    if dropped: notes.append(f"{e['id']}: lay words dropped (a lone word DKR ignores): {dropped}")
    e["lay"] = [p for p in e["lay"] if phrase_ok(p)]
    e["mapOK"] = [(m, check_map(m)) for m in e["map"]]
    for m, ok in e["mapOK"]:
        if not ok: problems.append(f"{e['id']}: MPAI holder not found: {m}")
    if e["join"] and e["join"] not in OLD: problems.append(f"{e['id']}: joins unknown item {e['join']}")
for p in O.R:
    if p["src"] not in O.SOURCES: problems.append(f"relation {p['id']}: unknown source")
behaviours = sorted({s["Effect"]["Behaviour"] for s in signs["Signs"] if s.get("Effect")})
for a in O.A:
    for x in (a["s"], a["o"]):
        if x not in ids and not (x.startswith("beh_") and x[4:] in behaviours): problems.append(f"assertion {a}: unknown {x}")

if problems:
    for n in problems: print("PROBLEM", n)
    sys.exit(1)

# ------------------------------------------------------------------ Turtle
def lit(s): return '"' + s.replace("\\", "\\\\").replace('"', '\\"').replace("\n", " ") + '"@en'
def q(id_): return "owl:Thing" if id_ == "owl:Thing" else "auto:" + id_
T = ["@prefix auto: <%s> ." % NS, "@prefix owl: <http://www.w3.org/2002/07/owl#> .", "@prefix rdf: <http://www.w3.org/1999/02/22-rdf-syntax-ns#> .",
     "@prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .", "@prefix skos: <http://www.w3.org/2004/02/skos/core#> .", "@prefix dct: <http://purl.org/dc/terms/> .",
     "@prefix xsd: <http://www.w3.org/2001/XMLSchema#> .", "",
     "<%s> a owl:Ontology ;" % NS[:-1],
     "  dct:title " + lit("A Domain Ontology for Automobiles (MPAI M3332, N-54)") + " ;",
     "  dct:created \"2026-11-29\"^^xsd:date ;",
     "  dct:description " + lit("Classes, relations and individuals of automobile driving as a CAV and its passenger need them; every element with its source (auto:source, auto:sourceLocator, auto:sourceQuote) or marked auto:mpaiChoice, and the MPAI Data Type that holds it (auto:mpaiHolder) or the gap (auto:mpaiGap). Contains material from Open English WordNet 2024 (CC BY 4.0, Princeton WordNet and the Open English WordNet team).") + " .", "",
     "auto:source a owl:AnnotationProperty . auto:sourceLocator a owl:AnnotationProperty . auto:sourceQuote a owl:AnnotationProperty .",
     "auto:mpaiHolder a owl:AnnotationProperty . auto:mpaiGap a owl:AnnotationProperty . auto:mpaiChoice a owl:AnnotationProperty .",
     "auto:layPhrase a owl:AnnotationProperty ; rdfs:subPropertyOf skos:hiddenLabel ; rdfs:comment " + lit("A phrase a passenger uses for the element: MPAI choice (or from the 36 Domain Type items), checked by the measure of M3332.") + " .",
     "auto:wordnetSynset a owl:AnnotationProperty .", "auto:Source a owl:Class ; rdfs:label " + lit("Source") + " .", ""]
for k, s in O.SOURCES.items():
    T.append(f"auto:src_{k} a auto:Source ; dct:title {lit(s['Title'])} ; dct:identifier {lit(s['URL'])} ; dct:hasVersion {lit(s['Version'])} ; dct:license {lit(s['Licence'])} ;")
    T.append(f"  rdfs:comment {lit('Use: ' + s['Use'] + '. Read: ' + s['Read'] + ('. SHA-256 ' + s['SHA256'] + ' of ' + s['File'] if 'SHA256' in s else ''))} .")
T.append("")
for p in O.R:
    T.append(f"auto:{p['id']} a owl:ObjectProperty ; rdfs:label {lit(p['label'])} ; skos:definition {lit(p['d'])} ;")
    if p["domain"] != "owl:Thing": T.append(f"  rdfs:domain {q(p['domain'])} ;")
    if p["range"] != "owl:Thing": T.append(f"  rdfs:range {q(p['range'])} ;")
    if p["inverse"]: T.append(f"  owl:inverseOf auto:{p['inverse']} ;")
    if p["q"]: T.append(f"  auto:sourceQuote {lit(p['q'])} ;")
    T.append(f"  auto:source auto:src_{p['src']} ; auto:sourceLocator {lit(p['loc'])} .")
T.append("auto:isPartOf a owl:ObjectProperty ; rdfs:label " + lit("is part of") + " .")
T.append("")
for e in O.E:
    head = f"auto:{e['id']} a {'owl:Class' if e['kind'] == 'C' else 'owl:NamedIndividual , ' + q(e['parent'])} ;"
    T.append(head)
    if e["kind"] == "C" and e["parent"] != "owl:Thing": T.append(f"  rdfs:subClassOf {q(e['parent'])} ;")
    T.append(f"  rdfs:label {lit(e['label'])} ; skos:prefLabel {lit(e['label'])} ;")
    for s in e["synonyms"]: T.append(f"  skos:altLabel {lit(s)} ;")
    for s in e["lay"]: T.append(f"  auto:layPhrase {lit(s)} ;")
    for w in e["wnUsed"]: T.append(f"  auto:wordnetSynset {lit(w['Synset'])} ;")
    T.append(f"  skos:definition {lit(e['d'])} ;")
    if e["q"]: T.append(f"  auto:sourceQuote {lit(e['q'])} ;")
    for m, ok in e["mapOK"]: T.append(f"  auto:mpaiHolder {lit(m)} ;")
    if e["gap"]: T.append(f"  auto:mpaiGap {lit(e['gap'])} ;")
    if e["choice"]: T.append(f"  auto:mpaiChoice {lit(e['choice'])} ;")
    for u in e["extra"].get("seeAlso", []): T.append(f"  rdfs:seeAlso <{u}> ;")
    T.append(f"  auto:source auto:src_{e['src']} ; auto:sourceLocator {lit(e['loc'])} .")
# individuals from the Traffic Rules data: every sign, every rule, every required behaviour
SIGNCLASS = {"A": "DangerWarningSign", "B": "PrioritySign", "C": "ProhibitorySign", "D": "MandatorySign", "E": "SpecialRegulationSign", "F": "InformationSign",
             "G": "DirectionSign", "H": "AdditionalPanel", "Lights": "TrafficLightState", "Markings": "RoadMarking", "Works": "RoadWorks", "LevelCrossing": "LevelCrossing"}
def sid(x): return re.sub(r"[^A-Za-z0-9_]", "_", x)
for b in behaviours:
    T.append(f"auto:beh_{b} a owl:NamedIndividual , auto:TrafficBehaviour ; rdfs:label {lit(re.sub(r'(?<!^)(?=[A-Z])', ' ', b).lower())} ; auto:source auto:src_VCRSS68 ; auto:sourceLocator {lit('Signs-1968.json Effect.Behaviour ' + b)} .")
for s in signs["Signs"]:
    T.append(f"auto:sign_{sid(s['SignID'])} a owl:NamedIndividual , auto:{SIGNCLASS[s['Category']]} ; rdfs:label {lit(s['Name'].capitalize() if s['Name'].isupper() else s['Name'])} ; auto:mpaiHolder {lit('CAV2/TrafficRules.json#Signs (SignID ' + s['SignID'] + ')')} ;")
    if s.get("Effect"):
        if s["Effect"].get("Behaviour"): T.append(f"  auto:requiresBehaviour auto:beh_{s['Effect']['Behaviour']} ;")
        if s["Effect"].get("Rule") in RULE: T.append(f"  auto:governedBy auto:rule_{sid(s['Effect']['Rule'])} ;")
    T.append(f"  auto:source auto:src_VCRSS68 ; auto:sourceLocator {lit('Signs-1968.json ' + s['SignID'])} .")
ROLE = {"Driver": "Driver", "Pedestrian": "Pedestrian", "Cyclist": "Cyclist", "MotorCyclist": "Motorcyclist", "Passenger": "Passenger", "AllRoadUsers": "RoadUserRole"}
for r in rules["Rules"]:
    T.append(f"auto:rule_{sid(r['RuleID'])} a owl:NamedIndividual , auto:TrafficRule ; rdfs:label {lit(r['RuleID'] + ' ' + r['Title'])} ; auto:mpaiHolder {lit('CAV2/TrafficRules.json#Rules (RuleID ' + r['RuleID'] + ')')} ;")
    for a in r.get("AppliesTo", []):
        if a in ROLE: T.append(f"  auto:appliesTo auto:{ROLE[a]} ;")
    T.append(f"  auto:source auto:src_VC68 ; auto:sourceLocator {lit('Article ' + str(r.get('Article')) + (' (' + r['Paragraph'] + ')' if r.get('Paragraph') else '') + '; VC1968-Chapter2.json ' + r['RuleID'])} .")
for a in O.A:   # class-level assertions as annotations (OWL DL: a relation between classes is not an object property assertion)
    T.append(f"{q(a['s'])} rdfs:seeAlso {q(a['o'])} . # {a['p']} ({a['src']} {a['loc']})")
open(os.path.join(ROOT, "automobile.ttl"), "w", encoding="utf-8", newline="\n").write("\n".join(T) + "\n")

# ------------------------------------------------------------------ the table and the mapping
def srcref(e): return f"{e['src']}: {e['loc']}" + (f" - \"{e['q']}\"" if e["q"] else "")
rows = []
for e in O.E:
    rows.append({"Area": e["area"], "Element": e["id"], "Kind": "class" if e["kind"] == "C" else "individual", "Parent": e["parent"], "Preferred name": e["label"],
                 "Synonyms": "; ".join(e["synonyms"]), "Lay words": "; ".join(e["lay"]), "Definition": e["d"], "Source": srcref(e),
                 "WordNet": "; ".join(w["Synset"] for w in e["wnUsed"]), "MPAI holder": "; ".join(m for m, ok in e["mapOK"]), "Gap": e["gap"], "MPAI choice": e["choice"]})
with open(os.path.join(ROOT, "automobile-table.csv"), "w", encoding="utf-8-sig", newline="") as f:
    w = csv.DictWriter(f, fieldnames=list(rows[0].keys())); w.writeheader(); w.writerows(rows)
def md(s): return (s or "").replace("|", "/").replace("\n", " ")
L = ["# A Domain Ontology for Automobiles - the table (N-54, M3332, 2026-11-29)", "",
     f"{len(O.E)} elements written in the source of the ontology ({sum(e['kind']=='C' for e in O.E)} classes, {sum(e['kind']=='I' for e in O.E)} individuals), "
     f"{len(O.R)} relations, {len(O.A)} class-level assertions; and, from the Traffic Rules data of CAV-TRR, {len(signs['Signs'])} signs, {len(rules['Rules'])} rules and {len(behaviours)} required behaviours as individuals.",
     "Sources: see SOURCES.md. Lay words are MPAI choices (or from the 36 Domain Type items); synonyms come from the element's source or from the Open English WordNet synset given.", ""]
for area in dict.fromkeys(e["area"] for e in O.E):
    L += [f"## {area}", "", "| Element | Preferred name | Synonyms / lay words | Definition | Source | MPAI holder / gap |", "|---|---|---|---|---|---|"]
    for e in [x for x in O.E if x["area"] == area]:
        L.append(f"| {e['id']}{' (ind.)' if e['kind']=='I' else ''} < {e['parent']} | {md(e['label'])} | {md('; '.join(e['synonyms']))}{' // ' + md('; '.join(e['lay'])) if e['lay'] else ''} | {md(e['d'])} | {md(srcref(e))}{' [WordNet ' + ', '.join(w['Synset'] for w in e['wnUsed']) + ']' if e['wnUsed'] else ''}{' [MPAI choice: ' + md(e['choice']) + ']' if e['choice'] else ''} | {md('; '.join(m for m, ok in e['mapOK']))}{' GAP: ' + md(e['gap']) if e['gap'] else ''} |")
    L.append("")
L += ["## Relations", "", "| Relation | Domain -> Range | Definition | Source |", "|---|---|---|---|"]
for p in O.R: L.append(f"| {p['id']} | {p['domain']} -> {p['range']} | {md(p['d'])} | {p['src']}: {md(p['loc'])}{' - \"' + md(p['q']) + '\"' if p['q'] else ''} |")
open(os.path.join(ROOT, "automobile-table.md"), "w", encoding="utf-8", newline="\n").write("\n".join(L) + "\n")

M = ["# The mapping to MPAI and the gaps (N-54, M3332, 2026-11-29)", "",
     "Each element of the ontology and where MPAI (CAV-TEC V2.0, OSD V1.5) holds it; every holder was checked: schema property path, enum value, SignID or RuleID of the Traffic Rules data.", "",
     "| Element | MPAI holder(s) |", "|---|---|"]
for e in O.E:
    if e["mapOK"]: M.append(f"| {e['label']} | {md('; '.join(m for m, ok in e['mapOK']))} |")
M += ["", "## What MPAI has no place for (proposals for CAV-TEC, not edited)", "", "| Element | Gap |", "|---|---|"]
gaps = [e for e in O.E if e["gap"]]
for e in gaps: M.append(f"| {e['label']} | {md(e['gap'])} |")
open(os.path.join(ROOT, "mapping-and-gaps.md"), "w", encoding="utf-8", newline="\n").write("\n".join(M) + "\n")

# ------------------------------------------------------------------ Domain Knowledge (MMC-DKN-V2.5)
FAMILY = {"CAV2": "CAV-TEC V2.0", "OSD": "OSD V1.5"}
def holder_words(e):
    out = []
    for m, ok in e["mapOK"]:
        if m.startswith(("SIGN:", "RULE:")): continue
        f = m.split("/", 1); name = re.sub(r"(?<!^)(?=[A-Z])", " ", f[1].split(".json")[0]); out.append(f"{FAMILY[f[0]]} {name}" + (" (" + f[1].split('#')[1] + ")" if "#" in f[1] else ""))
    return list(dict.fromkeys(out))
def item_text(e):
    t = f"{e['label']}: {e['d']}"
    h = holder_words(e)
    if h: t += " In MPAI: " + "; ".join(h) + "."
    if e["gap"]: t += " Not in CAV-TEC V2.0: " + e["gap"].split(":")[0].rstrip(".") + "."
    return t
def item_source(e):
    s = O.SOURCES[e["src"]]; return f"{s['Title']} ({e['loc']}); ontology {NS}{e['id']}"
items, joined, new = [dict(i) for i in dkn36["Items"]], [], []
byid = {i["ItemID"]: i for i in items}
for e in O.E:
    if not e["dkn"]: continue
    syn = list(dict.fromkeys([e["label"]] + e["synonyms"] + e["lay"]))
    if e["join"]:
        it = byid[e["join"]]; old = it.get("Synonyms", [])
        it["Synonyms"] = list(dict.fromkeys(old + [s for s in syn if s.lower() != (it.get("Name") or "").lower() and s.lower() not in {o.lower() for o in old}]))
        if e["d"][:40].lower() not in it["Text"].lower(): it["Text"] = it["Text"] + " " + e["d"]
        it["Source"] = (it.get("Source", "") + " ; " + item_source(e)).strip(" ;")
        joined.append((e["join"], e["id"]))
    else:
        it = {"ItemID": "auto-" + e["id"], "Name": e["label"], "Synonyms": [s for s in syn if s.lower() != e["label"].lower()], "Text": item_text(e), "Source": item_source(e)}
        items.append(it); new.append(e["id"])
for it in items:   # the schema has no empty strings to fear, but keep only the fields of MMC-DKN Item
    for k in list(it):
        if k not in ("ItemID", "Text", "Name", "Synonyms", "Reference", "Source", "Relevance"): problems.append(f"item {it['ItemID']}: field {k} not in MMC-DKN")
dkn = {"Header": "MMC-DKN-V2.5", "DomainKnowledgeID": "CAV-TEC-V2.0+AUTO-ONTOLOGY-2026-11-29",
       "Domain": dkn36["Domain"] + " With the terms of automobile driving of the Domain Ontology for Automobiles (M3332): road network, traffic control, the vehicle, the trip, the roles, conditions and automation.",
       "DescrMetadata": ("The Domain Type layer of the Domain Knowledge of a CAV: the 36 items of CavTecDomainKnowledge.json (none lost; "
                         f"{len(joined)} joined with the ontology element that is the same thing, their synonyms added) and {len(new)} items made from the Domain Ontology for Automobiles "
                         "(Access\\CAV\\Ontology\\automobile.ttl, N-54, M3332): names, synonyms (from the sources and Open English WordNet 2024, CC BY 4.0), lay words, definitions, the MPAI Data Type that holds each, and its source.")[:2048],
       "Items": items}
open(os.path.join(AI, "Apps", "CAV", "CAO", "Access", "CavTecDomainKnowledgeOntology.json"), "w", encoding="utf-8", newline="\n").write(json.dumps(dkn, ensure_ascii=False, indent=1) + "\n")
# variant: + every sign and rule as an item (only for the measure)
extra = [{"ItemID": "sign-" + s["SignID"], "Name": s["Name"].capitalize() if s["Name"].isupper() else s["Name"],
          "Text": f"Road sign {s['Name']} ({s['Group']}, Convention on Road Signs and Signals 1968)" + (f": {s['Effect'].get('Behaviour')}, rule {s['Effect'].get('Rule')}." if s.get("Effect") else "."),
          "Source": "Signs-1968.json " + s["SignID"]} for s in signs["Signs"]]
extra += [{"ItemID": "rule-" + r["RuleID"], "Name": r["Title"], "Text": f"{r['RuleID']} {r['Title']}: {r['Text']}", "Source": "VC1968-Chapter2.json " + r["RuleID"]} for r in rules["Rules"]]
os.makedirs(os.path.join(ROOT, "out"), exist_ok=True)
json.dump(dict(dkn, DomainKnowledgeID=dkn["DomainKnowledgeID"] + "+SIGNS+RULES", Items=items + extra), open(os.path.join(ROOT, "out", "dkn-with-signs-and-rules.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
item_of = {e["id"]: (e["join"] or "auto-" + e["id"]) for e in O.E if e["dkn"]}
json.dump({"ItemOfElement": item_of, "Assertions": O.A, "Parents": {e["id"]: e["parent"] for e in O.E}},
          open(os.path.join(ROOT, "out", "relations.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)

# ------------------------------------------------------------------ the review table (SYNONYM-REVIEW.md)
who = {}
for e in O.E:
    for ph in e["lay"] + e["synonyms"]: who.setdefault(ph.lower(), []).append(e["id"])
L = ["# The review of the lay words (2026-12-12)", "",
     "Made by tools\\ontology_review.py (the method is in its header); this table is written by build.py. A context is what the passenger says to the CAV when it names the element: O an order, Q a question, S a statement.",
     "A phrase that names more than one element (the last column) names all of them: the CAV acts on the references to the HCI Message that the items carry.", "",
     "| Element | Context | Phrases added | Phrases shared with another element |", "|---|---|---|---|"]
for e in O.E:
    if "review" in e:
        sh = [f"{p} ({', '.join(x for x in who[p.lower()] if x != e['id'])})" for p in e["review"][1] if len(set(who[p.lower()])) > 1]
        L.append(f"| {e['id']} | {e['review'][0]} | {'; '.join(e['review'][1])} | {'; '.join(sh)} |")
L += ["", "## Not named by the passenger", "", "| Element | Why |", "|---|---|"] + [f"| {k} | {v} |" for k, v in RV.NONE.items()]
open(os.path.join(ROOT, "SYNONYM-REVIEW.md"), "w", encoding="utf-8", newline="\n").write("\n".join(L) + "\n")
# ------------------------------------------------------------------ report
print(f"elements {len(O.E)} (classes {sum(e['kind']=='C' for e in O.E)}, individuals {sum(e['kind']=='I' for e in O.E)}), relations {len(O.R)}, assertions {len(O.A)}; "
      f"signs {len(signs['Signs'])}, rules {len(rules['Rules'])}, behaviours {len(behaviours)}")
print(f"holders {sum(len(e['mapOK']) for e in O.E)} checked; elements without holder {sum(1 for e in O.E if not e['map'])}; gaps {len(gaps)}; MPAI choices {sum(1 for e in O.E if e['choice'])}")
print(f"DKN: {len(items)} items = 36 old ({len(joined)} joined) + {len(new)} new; variant +{len(extra)}")
for n in notes: print("NOTE", n)
for p in problems: print("PROBLEM", p)
sys.exit(1 if problems else 0)
