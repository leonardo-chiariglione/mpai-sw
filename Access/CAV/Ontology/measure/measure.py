# N-54 (2026-11-29) - the measure of M3332: recall of Domain Knowledge Retrieval (MMC-DKR-V2.5, BM25, at most 6 items) for the questions of a
# passenger (questions.json, each with the items that should answer it), with the old knowledge (36 items), the new one (the ontology), and the new
# one with every sign and rule as an item; and what the relations of the ontology would add (simulated here: DKR does not use relations).
# Run from D:\AI\Access\CAV\Ontology: python -I measure\measure.py   (it runs Night\n54\measure, the console that calls DKR as built)
import json, os, re, subprocess, sys
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(HERE); AI = os.path.abspath(os.path.join(ROOT, "..", "..", ".."))
EXE = os.path.join(HERE, "console", "bin", "Debug", "net10.0", "Measure.exe")   # built first: dotnet build measure\console
FILES = {"old": os.path.join(AI, "Apps", "CAV", "CAO", "Access", "CavTecDomainKnowledge.json"),
         "new": os.path.join(AI, "Apps", "CAV", "CAO", "Access", "CavTecDomainKnowledgeOntology.json"),
         "new+signs+rules": os.path.join(ROOT, "out", "dkn-with-signs-and-rules.json")}
out = os.path.join(ROOT, "out", "dkr-answers.json")
run = subprocess.run([EXE, os.path.join(AI, "Services", "schemas"), os.path.join(HERE, "questions.json"), out] + [f"{k}={v}" for k, v in FILES.items()], capture_output=True, text=True)
print(run.stdout.strip()); print(run.stderr.strip()) if run.stderr.strip() else None
if run.returncode != 0: sys.exit(run.returncode)
Q = json.load(open(os.path.join(HERE, "questions.json"), encoding="utf-8"))
A = json.load(open(out, encoding="utf-8"))
K = {k: {i["ItemID"]: i for i in json.load(open(f, encoding="utf-8"))["Items"]} for k, f in FILES.items()}
rel = json.load(open(os.path.join(ROOT, "out", "relations.json"), encoding="utf-8"))
ITEM = rel["ItemOfElement"]; ELEM = {v: k for k, v in ITEM.items()}
nbr = {}
for a in rel["Assertions"]:
    s, o = ITEM.get(a["s"]), ITEM.get(a["o"])
    if s and o: nbr.setdefault(s, set()).add(o); nbr.setdefault(o, set()).add(s)
for e, p in rel["Parents"].items():          # subclass links too (a class and its parent)
    s, o = ITEM.get(e), ITEM.get(p)
    if s and o: nbr.setdefault(s, set()).add(o); nbr.setdefault(o, set()).add(s)

def phrase(t): return " " + " ".join(re.findall(r"[\w]+", t.lower())) + " "
def named_in(q, item):
    if not item: return False
    ns = [item.get("Name", "")] + item.get("Synonyms", [])
    return any(n and phrase(n).strip() and phrase(n) in phrase(q) for n in ns)

rows, summary = [], {}
for k in FILES:
    tot = found = full = hit = named_found = 0; ret = 0; unnamed_tot = unnamed_found = 0; old_ans_tot = old_ans_found = 0
    for q, ans in zip(Q, A[k]["Answers"]):
        got = [a["ItemID"] for a in ans]; ret += len(got)
        f = [e for e in q["Expected"] if e in got]
        tot += len(q["Expected"]); found += len(f); full += len(f) == len(q["Expected"]); hit += len(f) > 0
        named_found += sum(1 for a in ans if a["ItemID"] in q["Expected"] and a["Relevance"] >= 1)
        nn = [e for e in q["Expected"] if not named_in(q["Q"], K["new"].get(e))]   # gold items the question does not name literally (with the new vocabulary)
        unnamed_tot += len(nn); unnamed_found += sum(1 for e in nn if e in got)
        ex = [e for e in q["Expected"] if e in K["old"]]; old_ans_tot += len(ex); old_ans_found += sum(1 for e in ex if e in got)
    summary[k] = {"Items": A[k]["Items"], "Recall": found / tot, "Found": found, "Expected": tot, "QuestionsFull": full, "QuestionsHit": hit,
                  "FoundAsNamed": named_found, "MeanReturned": ret / len(Q), "PrecisionOfReturned": found / max(1, ret),
                  "RecallNotNamed": unnamed_found / max(1, unnamed_tot), "NotNamedExpected": unnamed_tot,
                  "RecallOnItemsOldHas": old_ans_found / max(1, old_ans_tot), "ItemsOldHas": old_ans_tot}
# what relations would add: the 1-hop neighbours (ontology assertions and subclass links) of the items DKR returns with the new knowledge
tot = found = added = 0; gained = []
for q, ans in zip(Q, A["new"]["Answers"]):
    got = [a["ItemID"] for a in ans]; plus = set()
    for g in got: plus |= nbr.get(g, set())
    plus -= set(got); added += len(plus)
    tot += len(q["Expected"]); found += sum(1 for e in q["Expected"] if e in got or e in plus)
    for e in q["Expected"]:
        if e not in got and e in plus: gained.append((q["N"], q["Q"], e))
summary["new + 1-hop relations (simulated)"] = {"Recall": found / tot, "Found": found, "Expected": tot, "MeanAdded": added / len(Q), "Gained": gained}

L = ["# The measure (N-54, M3332, 2026-11-29)", "",
     f"{len(Q)} questions of a passenger in a taxi, {sum(len(q['Expected']) for q in Q)} expected items; DKR (MMC-DKR-V2.5 as built, BM25, at most 6 items).", "",
     "| Knowledge | Items | Recall | Questions fully answered | Questions with one expected item at least | Expected items found as named (Relevance 1) | Mean items returned | Expected among returned | Recall of expected items the question does not name | Recall on the expected items the old knowledge has |",
     "|---|---|---|---|---|---|---|---|---|---|"]
for k, s in summary.items():
    if "Items" in s:
        L.append(f"| {k} | {s['Items']} | {s['Recall']:.2f} ({s['Found']}/{s['Expected']}) | {s['QuestionsFull']}/{len(Q)} | {s['QuestionsHit']}/{len(Q)} | {s['FoundAsNamed']} | {s['MeanReturned']:.1f} | {s['PrecisionOfReturned']:.2f} | {s['RecallNotNamed']:.2f} (of {s['NotNamedExpected']}) | {s['RecallOnItemsOldHas']:.2f} (of {s['ItemsOldHas']}) |")
s = summary["new + 1-hop relations (simulated)"]
L += ["", f"With the relations of the ontology (simulated, not built): the items DKR returns with the new knowledge plus their 1-hop neighbours (assertions and subclass links): recall {s['Recall']:.2f} ({s['Found']}/{s['Expected']}), {s['MeanAdded']:.1f} items added per question on average.", ""]
L += ["Expected items gained by the relations:", ""] + [f"- Q{n} \"{q}\": {e}" for n, q, e in s["Gained"]] + [""]
L += ["## Per question", "", "| N | Question | Expected | Old: returned | New: returned |", "|---|---|---|---|---|"]
def fmt(ans, exp): return ", ".join(("**" + a["ItemID"] + "**" if a["ItemID"] in exp else a["ItemID"]) + ("=1" if a["Relevance"] >= 1 else "") for a in ans)
for q, ao, an in zip(Q, A["old"]["Answers"], A["new"]["Answers"]):
    L.append(f"| {q['N']} | {q['Q']} | {', '.join(q['Expected'])} | {fmt(ao, q['Expected'])} | {fmt(an, q['Expected'])} |")
open(os.path.join(HERE, "results.md"), "w", encoding="utf-8", newline="\n").write("\n".join(L) + "\n")
json.dump(summary, open(os.path.join(HERE, "results.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
for k, s in summary.items(): print(k, {x: (round(y, 3) if isinstance(y, float) else y) for x, y in s.items() if x != "Gained"})
