#!/usr/bin/env python3
"""
Builds REAL NTFS test images for Athar (mkntfs + ntfs-3g mount), populates them with real files
(JPEG/PNG/PDF/DOCX-style zip/MP4/7z/SQLite/text), records SHA-256 of everything, deletes the "victim"
files and unmounts. Needs root + FUSE (works in the sandbox).

usage: make_fixture.py <outdir> <scenario>
scenarios:
  basic      plain deletion of nested Arabic-named folders and files
  overwrite  basic, then new files are written into the freed space (partial overwrite)
  wipemft    basic, then the MFT records of the deleted files are zeroed (forces carving)
  many       thousands of small files (MFT growth), half deleted
  format     basic, then the volume is quick-formatted (fresh empty MFT), data clusters untouched
  demo       realistic-looking files (drawn photos, documents) for README screenshots; some space overwritten
"""
import hashlib, io, json, os, random, shutil, sqlite3, struct, subprocess, sys, time, zipfile

OUT = sys.argv[1]
SCEN = sys.argv[2]
IMG = os.path.join(OUT, f"{SCEN}.img")
MNT = os.path.join(OUT, f"mnt_{SCEN}")
MANIFEST = os.path.join(OUT, f"{SCEN}.json")
random.seed(20261130)
ENV = dict(os.environ, LC_ALL="C.UTF-8", LANG="C.UTF-8")


def sh(*a, **k):
    return subprocess.run(a, check=True, capture_output=True, text=True, env=ENV, **k)


def sha(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def mount():
    os.makedirs(MNT, exist_ok=True)
    sh("mount", "-t", "ntfs-3g", "-o", "loop,locale=C.UTF-8", IMG, MNT)


def umount():
    sh("sync")
    sh("umount", MNT)


# ---------------------------------------------------------------- content makers (all real formats)
def make_jpeg(path, w=900, h=700, seed=1):
    rnd = random.Random(seed)
    tmp = path + ".raw"
    with open(tmp, "wb") as f:
        f.write(bytes(rnd.getrandbits(8) for _ in range(w * h * 3)))
    sh("ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{w}x{h}", "-i", tmp,
       "-frames:v", "1", "-q:v", "3", path)
    os.remove(tmp)


def make_png(path, w=500, h=400, seed=2):
    from PIL import Image
    rnd = random.Random(seed)
    img = Image.frombytes("RGB", (w, h), bytes(rnd.getrandbits(8) for _ in range(w * h * 3)))
    img.save(path, "PNG")


def make_photo(path, kind, seed, w=1600, h=1067):
    """A picture that looks like a photo (drawn with Pillow), for the demo/screenshot fixture."""
    from PIL import Image, ImageDraw, ImageFilter
    rnd = random.Random(seed)
    img = Image.new("RGB", (w, h))
    d = ImageDraw.Draw(img)
    skies = {"sunset": ((255, 170, 90), (120, 60, 140)), "beach": ((120, 190, 240), (230, 245, 255)),
             "mountain": ((90, 150, 220), (210, 230, 250)), "night": ((10, 20, 60), (60, 40, 110))}
    top, bot = skies[kind]
    for y in range(h):
        t = y / h
        d.line([(0, y), (w, y)], fill=tuple(int(top[i] + (bot[i] - top[i]) * t) for i in range(3)))
    if kind in ("sunset", "beach"):
        sx, sy, r = rnd.randint(w // 4, 3 * w // 4), int(h * 0.42), 90
        d.ellipse([sx - r, sy - r, sx + r, sy + r], fill=(255, 235, 150) if kind == "sunset" else (255, 250, 220))
        sea = (30, 90, 140) if kind == "sunset" else (20, 130, 170)
        d.rectangle([0, int(h * 0.55), w, int(h * 0.8)], fill=sea)
        d.rectangle([0, int(h * 0.8), w, h], fill=(225, 200, 150))
        for _ in range(40):
            y = rnd.randint(int(h * 0.56), int(h * 0.79)); x = rnd.randint(0, w)
            d.line([(x, y), (x + rnd.randint(40, 160), y)], fill=(200, 220, 235), width=2)
    elif kind == "mountain":
        for layer, col in enumerate(((110, 120, 140), (70, 90, 80), (40, 70, 50))):
            base = int(h * (0.55 + 0.12 * layer))
            pts = [(0, h)]
            x = 0
            while x <= w:
                pts.append((x, base - rnd.randint(60, 260 - 50 * layer))); x += rnd.randint(120, 260)
            pts += [(w, base - 80), (w, h)]
            d.polygon(pts, fill=col)
    else:
        for _ in range(250):
            x, y = rnd.randint(0, w), rnd.randint(0, int(h * 0.7))
            d.point((x, y), fill=(255, 255, 230))
        d.ellipse([w * 0.7, h * 0.15, w * 0.7 + 120, h * 0.15 + 120], fill=(245, 240, 210))
        for i in range(14):
            x0 = i * w // 14; bh = rnd.randint(int(h * 0.2), int(h * 0.5))
            d.rectangle([x0, h - bh, x0 + w // 14 - 8, h], fill=(25, 25, 40))
            for _ in range(12):
                wx, wy = rnd.randint(x0 + 6, x0 + w // 14 - 20), rnd.randint(h - bh + 10, h - 20)
                d.rectangle([wx, wy, wx + 8, wy + 12], fill=(255, 210, 120))
    img = img.filter(ImageFilter.GaussianBlur(1.2))
    img.save(path, "JPEG", quality=90)


def make_pdf(path, pages=40, seed=3):
    rnd = random.Random(seed)
    objs = []
    kids = []
    objs.append(b"")  # 1 catalog
    objs.append(b"")  # 2 pages
    for p in range(pages):
        content = f"BT /F1 12 Tf 72 720 Td (Page {p} {'x' * rnd.randint(200, 900)} {rnd.random()}) Tj ET".encode()
        pg = len(objs) + 1
        objs.append(f"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents {pg + 1} 0 R "
                    f"/Resources << /Font << /F1 << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> >> >>".encode())
        objs.append(b"<< /Length %d >>\nstream\n" % len(content) + content + b"\nendstream")
        kids.append(f"{pg} 0 R")
    objs[0] = b"<< /Type /Catalog /Pages 2 0 R >>"
    objs[1] = f"<< /Type /Pages /Count {pages} /Kids [{' '.join(kids)}] >>".encode()
    out = io.BytesIO()
    out.write(b"%PDF-1.4\n")
    offs = []
    for i, o in enumerate(objs, 1):
        offs.append(out.tell())
        out.write(f"{i} 0 obj\n".encode() + o + b"\nendobj\n")
    x = out.tell()
    out.write(f"xref\n0 {len(objs) + 1}\n".encode() + b"0000000000 65535 f \n")
    for o in offs:
        out.write(f"{o:010d} 00000 n \n".encode())
    out.write(f"trailer\n<< /Size {len(objs) + 1} /Root 1 0 R >>\nstartxref\n{x}\n%%EOF\n".encode())
    open(path, "wb").write(out.getvalue())


def make_docx(path, seed=4):
    rnd = random.Random(seed)
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("[Content_Types].xml", "<Types/>")
        z.writestr("word/document.xml", "<w:document>" + "".join(f"<w:p>{rnd.random()}</w:p>" for _ in range(3000)) + "</w:document>")
        z.writestr("word/media/img.bin", bytes(rnd.getrandbits(8) for _ in range(60000)))


def make_mp4(path, seconds=3, seed=5):
    sh("ffmpeg", "-y", "-loglevel", "error", "-f", "lavfi", "-i", f"testsrc2=size=320x240:rate=15:duration={seconds}",
       "-f", "lavfi", "-i", f"sine=frequency=440:duration={seconds}", "-c:v", "libx264", "-preset", "ultrafast",
       "-c:a", "aac", "-shortest", path)


def make_7z(path, seed=6):
    import py7zr
    rnd = random.Random(seed)
    tmp = path + ".src"
    open(tmp, "wb").write(bytes(rnd.getrandbits(8) for _ in range(120000)))
    with py7zr.SevenZipFile(path, "w") as z:
        z.write(tmp, "payload.bin")
    os.remove(tmp)


def make_sqlite(path, seed=7):
    rnd = random.Random(seed)
    db = sqlite3.connect(path)
    db.execute("create table m(id integer primary key, body text)")
    db.executemany("insert into m(body) values (?)", [("msg %d %s" % (i, "y" * rnd.randint(20, 200)),) for i in range(3000)])
    db.commit()
    db.close()


def make_random(path, size, seed):
    rnd = random.Random(seed)
    with open(path, "wb") as f:
        left = size
        while left:
            n = min(left, 1 << 20)
            f.write(rnd.randbytes(n))
            left -= n


def write_text(path, text):
    with open(path, "w", encoding="utf-8") as f:
        f.write(text)


# ---------------------------------------------------------------- scenarios
def build(size_mb):
    sh("truncate", "-s", f"{size_mb}M", IMG)
    sh("mkntfs", "-F", "-Q", "-c", "4096", "-L", "ATHAR", IMG)
    mount()


def main():
    os.makedirs(OUT, exist_ok=True)
    if os.path.exists(IMG):
        os.remove(IMG)
    manifest = {"scenario": SCEN, "victims": {}, "live": {}, "inodes": {}}

    if SCEN == "many":
        build(256)
        root = os.path.join(MNT, "bulk")
        os.makedirs(root)
        rnd = random.Random(99)
        for d in range(40):
            os.makedirs(os.path.join(root, f"dir{d:02d}"))
        for i in range(6000):
            p = os.path.join(root, f"dir{i % 40:02d}", f"file_{i:05d}.txt")
            with open(p, "wb") as f:
                f.write(rnd.randbytes(rnd.choice([40, 300, 900, 1500, 5000, 20000])))
        for i in range(6000):
            p = os.path.join(root, f"dir{i % 40:02d}", f"file_{i:05d}.txt")
            rel = "\\bulk\\" + f"dir{i % 40:02d}" + "\\" + f"file_{i:05d}.txt"
            h = sha(p)
            if i % 2 == 0:
                manifest["victims"][rel] = h
                manifest["inodes"][rel] = os.stat(p).st_ino
            else:
                manifest["live"][rel] = h
        for rel in list(manifest["victims"]):
            os.remove(os.path.join(MNT, rel.lstrip("\\").replace("\\", "/")))
        umount()
        json.dump(manifest, open(MANIFEST, "w"), ensure_ascii=False, indent=1)
        return

    if SCEN == "frag":
        # tiny nearly-full volume: the only free space is 64 KiB holes, so the victim must be fragmented
        build(40)
        os.makedirs(f"{MNT}/fill")
        i = 0
        while True:
            try:
                make_random(f"{MNT}/fill/f{i:04d}.bin", 65536, 1000 + i)
                i += 1
            except OSError:
                break
        n = i
        try:
            os.remove(f"{MNT}/fill/f{n:04d}.bin")  # partially written file from the failed write
        except OSError:
            pass
        for k in range(0, n, 2):
            os.remove(f"{MNT}/fill/f{k:04d}.bin")
        vp = f"{MNT}/fragmented_victim.dat"
        make_random(vp, 9 * 1024 * 1024, 77)
        key = "\\fragmented_victim.dat"
        manifest["victims"][key] = sha(vp)
        manifest["inodes"][key] = os.stat(vp).st_ino
        os.remove(vp)
        umount()
        json.dump(manifest, open(MANIFEST, "w"), ensure_ascii=False, indent=1)
        print("ok", IMG, "frag n=", n)
        return

    if SCEN == "demo":
        build(128)
        base = MNT
        V = []
        for d in ["صور/رحلة الشاطئ", "صور/العائلة", "المستندات/الجامعة", "المستندات/العمل", "فيديو", "keep"]:
            os.makedirs(f"{base}/{d}", exist_ok=True)
        files = [
            ("صور/رحلة الشاطئ/غروب الشمس.jpg", lambda p: make_photo(p, "sunset", 1)),
            ("صور/رحلة الشاطئ/البحر.jpg", lambda p: make_photo(p, "beach", 2)),
            ("صور/رحلة الشاطئ/IMG_2041.jpg", lambda p: make_photo(p, "beach", 3)),
            ("صور/العائلة/الجبل.jpg", lambda p: make_photo(p, "mountain", 4)),
            ("صور/العائلة/المدينة ليلاً.jpg", lambda p: make_photo(p, "night", 5)),
            ("صور/العائلة/IMG_2050.jpg", lambda p: make_photo(p, "mountain", 6)),
            ("المستندات/الجامعة/مشروع التخرج.pdf", lambda p: make_pdf(p, 30, 7)),
            ("المستندات/الجامعة/بحث.docx", lambda p: make_docx(p, 8)),
            ("المستندات/العمل/تقرير المبيعات.pdf", lambda p: make_pdf(p, 12, 9)),
            ("المستندات/العمل/عقد العمل.docx", lambda p: make_docx(p, 10)),
            ("المستندات/العمل/أرقام مهمة.txt", lambda p: write_text(p, "ملاحظات قصيرة\n")),
            ("فيديو/عيد ميلاد.mp4", lambda p: make_mp4(p, 4)),
            ("المستندات/أرشيف.7z", lambda p: make_7z(p, 11)),
            ("صور/IMG_1999.jpg", lambda p: make_photo(p, "sunset", 12)),
            ("صور/IMG_2000.jpg", lambda p: make_photo(p, "night", 13)),
        ]
        for rel, fn in files:
            fn(f"{base}/{rel}"); V.append(rel)
        make_photo(f"{base}/keep/still_here.jpg", "beach", 40)
        for rel in V:
            p = f"{base}/{rel}"
            manifest["victims"]["\\" + rel.replace("/", "\\")] = sha(p)
        for rel in V:
            os.remove(f"{base}/{rel}")
        # some new data lands on freed clusters, so the chance ratings are honestly mixed
        make_random(f"{base}/keep/new_download.bin", 900 * 1024, 77)
        umount()
        json.dump(manifest, open(MANIFEST, "w"), ensure_ascii=False, indent=1)
        print("ok", IMG, "demo")
        return

    build(128)
    V = []  # victims (relative posix path)

    def victim(rel):
        V.append(rel)

    base = MNT
    os.makedirs(f"{base}/المستندات/تقارير", exist_ok=True)
    os.makedirs(f"{base}/صور/رحلة الشاطئ", exist_ok=True)
    os.makedirs(f"{base}/Work/Projects/Alpha", exist_ok=True)
    os.makedirs(f"{base}/keep", exist_ok=True)

    make_pdf(f"{base}/المستندات/تقارير/تقرير نهائي.pdf"); victim("المستندات/تقارير/تقرير نهائي.pdf")
    make_docx(f"{base}/المستندات/عقد.docx"); victim("المستندات/عقد.docx")
    write_text(f"{base}/المستندات/ملاحظة.txt", "مرحبا، هذا ملف صغير جداً داخل سجل MFT.\n"); victim("المستندات/ملاحظة.txt")
    write_text(f"{base}/Work/Projects/Alpha/notes.txt", "x" * 50000); victim("Work/Projects/Alpha/notes.txt")
    make_jpeg(f"{base}/صور/رحلة الشاطئ/IMG_0001.jpg", seed=11); victim("صور/رحلة الشاطئ/IMG_0001.jpg")
    make_jpeg(f"{base}/صور/رحلة الشاطئ/IMG_0002.jpg", 1200, 800, seed=12); victim("صور/رحلة الشاطئ/IMG_0002.jpg")
    make_png(f"{base}/صور/screenshot.png"); victim("صور/screenshot.png")
    make_mp4(f"{base}/صور/video.mp4"); victim("صور/video.mp4")
    make_7z(f"{base}/Work/archive.7z"); victim("Work/archive.7z")
    make_sqlite(f"{base}/Work/Projects/msgstore.db"); victim("Work/Projects/msgstore.db")
    make_random(f"{base}/Work/big.bin", 8 * 1024 * 1024, 21); victim("Work/big.bin")
    open(f"{base}/Work/empty.dat", "wb").close()  # zero-length: nothing to recover
    write_text(f"{base}/Work/CON.txt.bak" if False else f"{base}/Work/name with  spaces & (x).txt", "special name\n"); victim("Work/name with  spaces & (x).txt")

    # (heavily fragmented files are covered by the dedicated "frag" scenario)
    make_random(f"{base}/Work/fragmented.bin", 3 * 1024 * 1024, 31)
    victim("Work/fragmented.bin")
    make_random(f"{base}/keep/neighbour.bin", 2 * 1024 * 1024, 32)

    # live files that must NOT be reported
    make_jpeg(f"{base}/keep/live.jpg", seed=41)
    write_text(f"{base}/keep/live.txt", "still here\n")

    for rel in V:
        p = f"{base}/{rel}"
        key = "\\" + rel.replace("/", "\\")
        manifest["victims"][key] = sha(p)
        manifest["inodes"][key] = os.stat(p).st_ino
    for root, _, files in os.walk(f"{base}/keep"):
        for fn in files:
            p = os.path.join(root, fn)
            manifest["live"]["\\" + os.path.relpath(p, base).replace("/", "\\")] = sha(p)

    # delete: remove the files, then the (now empty) directories of the first two trees
    for rel in V:
        os.remove(f"{base}/{rel}")
    for d in ["المستندات/تقارير", "المستندات", "صور/رحلة الشاطئ", "صور"]:
        os.rmdir(f"{base}/{d}")

    if SCEN == "overwrite":
        # new data lands on the lowest free clusters = exactly where deleted files lived
        for i in range(4):
            make_random(f"{base}/keep/new_{i}.bin", 3 * 1024 * 1024, 100 + i)
        for i in range(4):
            manifest["live"][f"\\keep\\new_{i}.bin"] = sha(f"{base}/keep/new_{i}.bin")

    umount()

    if SCEN == "wipemft":
        with open(IMG, "r+b") as f:
            boot = f.read(512)
            bps = struct.unpack_from("<H", boot, 0x0B)[0]
            spc = boot[0x0D]
            mft_lcn = struct.unpack_from("<q", boot, 0x30)[0]
            mft_off = mft_lcn * bps * spc
            for key, ino in manifest["inodes"].items():
                f.seek(mft_off + ino * 1024)
                f.write(b"\x00" * 1024)
        manifest["note"] = "MFT records of victims zeroed"

    if SCEN == "format":
        # quick format: fresh volume structures, data area untouched (mkntfs -Q writes only metadata)
        sh("mkntfs", "-F", "-Q", "-c", "4096", "-L", "FORMATTED", IMG)

    json.dump(manifest, open(MANIFEST, "w"), ensure_ascii=False, indent=1)
    print("ok", IMG, len(manifest["victims"]), "victims")


main()
