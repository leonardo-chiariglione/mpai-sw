"""The ready-made companies of the CUI-CPP App (N-36, 2026-11-18; N-89, 2026-12-20): Apps/CUI/CPP/Files/companies/<name>/<schema>.json, one file for each Data Type of
MPAI-CUI V2.1 the company has (copies of Test/Data/CUI/Companies), and index.json: the plain name of each and the file of each of its Data Types. app.json, icon.svg and
the READMEs are written by hand."""
import json
import shutil
from pathlib import Path

ROOT = Path(r"D:\AI")
SRC = ROOT / "Test" / "Data" / "CUI" / "Companies"
APP = ROOT / "Apps" / "CUI" / "CPP"
OUT = APP / "Files" / "companies"
NAMES = [
    ("healthy-small", "A small healthy company"),
    ("blue-chip", "A large blue-chip company"),
    ("average", "An average company"),
    ("family-owned", "A family-owned company"),
    ("leveraged", "A company with heavy debts"),
    ("loss-making", "A loss-making company"),
    ("distressed", "A company in distress"),
    ("startup", "A young start-up"),
    ("climate-exposed", "A company exposed to climate risks"),
    ("cyber-attacked", "A company hit by a cyber attack"),
    ("all-risks", "A company with every risk"),
]
PARTS = [("CUI-FND-V2.1", "FinancialDescriptors"), ("CUI-GVD-V2.1", "GovernanceDescriptors"), ("CUI-LRD-V2.1", "ClimateRiskDescriptors"),
         ("CUI-YRD-V2.1", "CyberRiskDescriptors"), ("CUI-SRS-V2.1", "SecondaryRiskStatements")]
OUT.mkdir(parents=True, exist_ok=True)
index = []
for file, name in NAMES:
    (OUT / file).mkdir(exist_ok=True)
    data = []
    for data_type, part in PARTS:
        if (SRC / file / f"{part}.json").exists():
            shutil.copyfile(SRC / file / f"{part}.json", OUT / file / f"{part}.json")
            data.append({"DataType": data_type, "file": f"Apps/CPP/Files/companies/{file}/{part}.json"})
    index.append({"name": name, "data": data})
(OUT / "index.json").write_text(json.dumps({"companies": index}, indent=1), encoding="utf-8")
print("ok", len(index))
