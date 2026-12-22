#!/usr/bin/env python3
"""
Independent oracle for Athar end-to-end tests.
usage: verify_recovery.py <manifest.json> <recovered_root> [--expect-named N] [--expect-carved N]
Hashes every recovered file with sha256 (Python, not Athar) and compares to the manifest recorded BEFORE deletion.
 - named match   : same relative path and same hash
 - content match : different/no name but hash equals a victim (carved files)
Prints a table and exits 1 on any hash mismatch for a file Athar reported as Verified.
"""
import csv, hashlib, json, os, sys

manifest = json.load(open(sys.argv[1], encoding="utf-8"))
root = sys.argv[2]
sub = [d for d in os.listdir(root) if d.startswith("Athar_")]
if len(sub) == 1:
    root = os.path.join(root, sub[0])
victims = manifest["victims"]
by_hash = {}
for k, h in victims.items():
    by_hash.setdefault(h, []).append(k)
all_hashes = set(victims.values()) | set(manifest.get("live", {}).values())


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


recovered = {}
for dp, _, fs in os.walk(root):
    for fn in fs:
        if fn.endswith(".csv"):
            continue
        p = os.path.join(dp, fn)
        recovered[p] = sha(p)

named_ok, content_ok = set(), set()
bad = []
for p, h in recovered.items():
    rel = "\\" + os.path.relpath(p, root).replace("/", "\\")
    if rel in victims and victims[rel] == h:
        named_ok.add(rel)
    elif h in by_hash:
        content_ok.update(by_hash[h])
    else:
        bad.append(rel)

live_leaked = [r for r in recovered if any(os.path.basename(r) == os.path.basename(k) and k in manifest["live"] for k in manifest["live"])]

print(f"victims={len(victims)} recovered_files={len(recovered)}")
print(f"  exact (name+path+hash): {len(named_ok)}")
print(f"  content-only (hash):    {len(content_ok - named_ok)}")
missing = [k for k in victims if k not in named_ok and k not in content_ok]
print(f"  not recovered:          {len(missing)}")
for k in missing:
    print("     MISSING", k)
print(f"  recovered files matching no victim (junk/corrupt/other): {len(bad)}")
for k in bad[:15]:
    print("     OTHER", k)

# Athar's own report: any "Verified" row whose hash is wrong is a real bug.
report = None
for dp, _, fs in os.walk(root):
    for fn in fs:
        if fn.endswith(".csv"):
            report = os.path.join(dp, fn)
if report:
    wrong = 0
    with open(report, encoding="utf-8-sig") as f:
        rd = csv.reader(f)
        next(rd)
        for row in rd:
            name, orig, size, status, note, outp = row
            if status == "تم التحقق" and outp and outp in recovered:
                h = recovered[outp]
                if h not in all_hashes:
                    wrong += 1
                    print("     FALSE-VERIFIED", orig)
    print(f"  files marked Verified whose hash matches NO original: {wrong}")
    if wrong:
        sys.exit(1)

exp_named = None
for i, a in enumerate(sys.argv):
    if a == "--expect-named":
        exp_named = int(sys.argv[i + 1])
if exp_named is not None and len(named_ok) < exp_named:
    print(f"FAIL: expected at least {exp_named} exact matches")
    sys.exit(1)
