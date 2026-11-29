# Open English WordNet 2024 (CC BY 4.0, sources/oewn-2024): the synsets of a word, with their members and definition.
# Read as data (XML parsed with ElementTree); nothing in it is run. Usage: python -I wn_lookup.py <sources/oewn-2024/english-wordnet-2024.xml.gz> word [word ...]
import gzip, json, os, pickle, sys
import xml.etree.ElementTree as ET

def load(path):
    cache = os.path.join(os.path.dirname(os.path.abspath(__file__)), "oewn.index.pickle")   # our own index, beside the tools (not in sources)
    if os.path.exists(cache) and os.path.getmtime(cache) > os.path.getmtime(path):
        with open(cache, "rb") as f: return pickle.load(f)
    lemma_synsets, members, defs, pos = {}, {}, {}, {}
    with gzip.open(path, "rb") as f:
        for ev, el in ET.iterparse(f, events=("end",)):
            if el.tag == "LexicalEntry":
                lemma = el.find("Lemma").get("writtenForm")
                for s in el.findall("Sense"):
                    sid = s.get("synset")
                    lemma_synsets.setdefault(lemma.lower(), []).append(sid)
                    members.setdefault(sid, []).append(lemma)
                el.clear()
            elif el.tag == "Synset":
                d = el.find("Definition")
                defs[el.get("id")] = d.text if d is not None else ""
                pos[el.get("id")] = el.get("partOfSpeech")
                el.clear()
    index = {"lemma": lemma_synsets, "members": members, "defs": defs, "pos": pos}
    with open(cache, "wb") as f: pickle.dump(index, f)
    return index

def synsets(index, word):
    return [{"Synset": s, "POS": index["pos"].get(s), "Members": index["members"].get(s, []), "Definition": index["defs"].get(s, "")}
            for s in index["lemma"].get(word.lower(), [])]

if __name__ == "__main__":
    idx = load(sys.argv[1])
    for w in sys.argv[2:]:
        for s in synsets(idx, w): print(w, "|", s["Synset"], "|", s["POS"], "|", ", ".join(s["Members"]), "|", s["Definition"])
