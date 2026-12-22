#!/usr/bin/env python3
"""
End-to-end tests on REAL NTFS images. Needs root + FUSE + mkntfs/ntfs-3g (see make_fixture.py).
Every expectation is checked against SHA-256 hashes recorded BEFORE the files were deleted, computed by Python
(not by Athar). Exit code 1 on any failure.
usage: run_e2e.py [workdir]
"""
import hashlib, json, os, shutil, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
WORK = sys.argv[1] if len(sys.argv) > 1 else "/tmp/athar_e2e"
CLI = ["dotnet", os.path.join(ROOT, "src/Athar.Cli/bin/Release/net8.0/athar.dll")]
FAILS = []


def check(cond, msg):
    print(("  ok   " if cond else "  FAIL ") + msg)
    if not cond:
        FAILS.append(msg)


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def run_cli(*args):
    r = subprocess.run(CLI + list(args), capture_output=True, text=True)
    return r.returncode, r.stdout, r.stderr


def fixture(name):
    subprocess.run([sys.executable, os.path.join(HERE, "make_fixture.py"), WORK, name], check=True, capture_output=True)
    return os.path.join(WORK, name + ".img"), json.load(open(os.path.join(WORK, name + ".json"), encoding="utf-8"))


def recover(img, name, *flags):
    out = os.path.join(WORK, "out_" + name)
    shutil.rmtree(out, ignore_errors=True)
    os.makedirs(out)
    code, stdout, stderr = run_cli("recover", img, out, *flags)
    sub = [d for d in os.listdir(out) if d.startswith("Athar_")]
    root = os.path.join(out, sub[0]) if sub else out
    files = {}
    for dp, _, fs in os.walk(root):
        for fn in fs:
            if fn.endswith(".csv"):
                continue
            p = os.path.join(dp, fn)
            files["\\" + os.path.relpath(p, root).replace("/", "\\")] = sha(p)
    results = [l.split("\t") for l in stdout.splitlines() if l.startswith("RESULT")]
    return code, files, results, stdout, root


def exact(manifest, files):
    return [k for k, h in manifest["victims"].items() if files.get(k) == h]


def by_content(manifest, files):
    hs = set(files.values())
    return [k for k, h in manifest["victims"].items() if h in hs]


def no_false_verified(manifest, results, files):
    allh = set(manifest["victims"].values()) | set(manifest["live"].values())
    for r in results:
        if r[1] == "Verified":
            out = r[3]
            rel = "\\" + os.path.relpath(out, os.path.dirname(os.path.dirname(out))).replace("/", "\\") if out else ""
            # r[3] is the absolute output path; compare by hash directly
            if out and os.path.exists(out) and sha(out) not in allh:
                return False
    return True


os.makedirs(WORK, exist_ok=True)

print("== info / refusal / live files")
img, m = fixture("basic")
code, out, _ = run_cli("info", img)
check(code == 0 and "fs=Ntfs" in out, "info detects NTFS")
code, out, _ = run_cli("scan", img, "--all")
listed = [l.split("\t")[-1] for l in out.splitlines() if l.startswith("Mft")]
check(not any(p.endswith("\\keep\\live.jpg") or p.endswith("\\keep\\live.txt") for p in listed), "live files are never listed as deleted")
check(any(p.endswith("تقرير نهائي.pdf") for p in listed), "Arabic path listed")

print("== basic: plain deletion, nested Arabic folders")
code, files, results, _, root = recover(img, "basic", "--all")
ex = exact(m, files)
check(len(ex) == len(m["victims"]), f"{len(ex)}/{len(m['victims'])} files exact (name + path + SHA-256)")
check(no_false_verified(m, results, files), "no file marked Verified whose hash is not an original")
check(os.path.exists(os.path.join(root, "أثر_تقرير.csv")), "CSV report written")

print("== overwrite: new data written into freed space")
img, m = fixture("overwrite")
code, files, results, _, _ = recover(img, "overwrite", "--all", "--include-lost")
ex = exact(m, files)
check(0 < len(ex) < len(m["victims"]), f"mixture as intended: {len(ex)}/{len(m['victims'])} exact, the rest damaged")
# The honesty invariant: Verified must never be attached to wrong bytes.
liars = 0
unverified_wrong = 0
for r in results:
    status, orig, out = r[1], r[2], r[3]
    if orig in m["victims"] and out and os.path.exists(out):
        same = sha(out) == m["victims"][orig]
        if status == "Verified" and not same:
            liars += 1
        if status == "Unverified" and not same:
            unverified_wrong += 1
check(liars == 0, "no file with wrong content is marked Verified")
check(unverified_wrong == 0, "no file with wrong content is marked Unverified either (overwritten ones are Suspect)")
damaged = [k for k in m["victims"] if k not in ex]
flagged = {r[2] for r in results if r[1] in ("Suspect", "Failed")}
check(all(k in flagged or k not in {r[2] for r in results} for k in damaged), "every damaged file was flagged Suspect/Failed (or not offered)")

print("== frag: one file in many runs")
img, m = fixture("frag")
code, out, _ = run_cli("scan", img, "--all")
line = [l for l in out.splitlines() if l.endswith("fragmented_victim.dat")]
runs = int(line[0].split("\t")[5]) if line else 0
check(runs >= 8, f"victim really is fragmented ({runs} runs)")
code, files, results, _, _ = recover(img, "frag", "--all")
check(len(exact(m, files)) == 1, "fragmented file recovered exactly")

print("== many: 6000 files, MFT with many records")
img, m = fixture("many")
code, files, results, _, _ = recover(img, "many", "--all")
check(len(exact(m, files)) == len(m["victims"]), f"{len(exact(m, files))}/{len(m['victims'])} small files exact")
check(not any(k in files for k in m["live"]), "no live file was 'recovered'")

print("== wipemft: file records destroyed, carving by content")
img, m = fixture("wipemft")
code, files, results, _, _ = recover(img, "wipemft", "--deep", "--all", "--carved-only")
got = by_content(m, files)
carvable = [k for k in m["victims"] if k.rsplit(".", 1)[-1] in ("jpg", "png", "pdf", "docx", "mp4", "7z", "db")]
check(set(carvable) <= set(got), f"{len(set(carvable) & set(got))}/{len(carvable)} carvable files recovered byte-exact by content")
check(no_false_verified(m, results, files), "carved files marked Verified are all real originals")

print("== format: volume re-created, data untouched")
img, m = fixture("format")
code, files, results, _, _ = recover(img, "format", "--deep", "--all", "--carved-only")
got = by_content(m, files)
check(set(carvable) <= set(got), f"{len(set(carvable) & set(got))}/{len(carvable)} carvable files recovered after a quick format")
check(no_false_verified(m, results, files), "no false Verified after format")

print("== refusal: output inside the source volume is impossible for images? (no volume) -> allowed; truncated image must not crash")
img, m = fixture("basic")
trunc = os.path.join(WORK, "trunc.img")
with open(img, "rb") as f, open(trunc, "wb") as g:
    g.write(f.read(3 * 1024 * 1024))
code, out, err = run_cli("scan", trunc, "--all")
check(code in (0, 2), f"truncated image handled gracefully (exit {code})")
corrupt = os.path.join(WORK, "corrupt.img")
shutil.copy(img, corrupt)
import random
rnd = random.Random(1)
with open(corrupt, "r+b") as f:
    size = os.path.getsize(corrupt)
    for _ in range(4000):
        f.seek(rnd.randrange(0, 2 * 1024 * 1024))
        f.write(bytes([rnd.randrange(256)]))
code, out, err = run_cli("scan", corrupt, "--deep", "--all")
check(code in (0, 2) and "Unhandled exception" not in err, f"randomly corrupted image never crashes (exit {code})")

print()
print("FAILED" if FAILS else "ALL E2E CHECKS PASSED", len(FAILS))
for f in FAILS:
    print("  -", f)
sys.exit(1 if FAILS else 0)
