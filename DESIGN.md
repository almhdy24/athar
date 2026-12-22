# Athar (أثر) — Design & Architecture

Free, offline, Arabic-first file recovery for Windows. Part of the Elmahdi Dev tools.
This document is written BEFORE the code. Every rule here is checked again at the end (see §12).

## 1. Principles (in priority order)

1. **Do no harm.** The source disk is opened read-only. No code path may write to it. The output folder is refused if it lives on the source volume.
2. **Be honest.** Never promise recovery. Every item carries a chance rating computed from facts (cluster allocation, content sanity, format validation), and every recovered file carries a verification status.
3. **Protect the user from themselves.** Users panic, keep using the disk, save recovered files back onto it, and select "everything". The UI front-loads the three rules (stop using the disk, check the Recycle Bin, save elsewhere) and enforces the dangerous ones in code.
4. **Fail gently.** Bad sectors, corrupt MFT records, weird attributes: skip and report, never crash, never hammer a dying disk.
5. **Small trusted surface.** Zero network, zero telemetry, zero dependencies (NuGet is not needed to build the core).

## 2. Scope

| Version | Content |
|---|---|
| V1 (this build) | NTFS volumes / NTFS images: MFT-based undelete (names, folders, dates), allocation-aware chance rating, signature carving of free space (JPEG, PNG, PDF, ZIP/DOCX/XLSX/PPTX, MP4/MOV, 7z, SQLite, BMP), disk imaging with bad-sector map, post-recovery verification + report, WPF Arabic RTL UI. Non-NTFS volumes: deep (carve-only) scan at sector alignment. |
| V2 | FAT32 / exFAT allocation maps + directory undelete (flash drives, SD cards: the most common case in Sudan). |
| V3 | Legacy Office (OLE), RAR, MP3/OGG, GIF, LZNT1 compressed files, partition-table recovery, SSD/TRIM detection via IOCTL. |
| Stretch | MFT-record scavenging: find old `FILE` records inside free space after a quick format and recover names/paths from them. |

Not supported (detected and explained to the user): BitLocker-locked volumes (`-FVE-FS-`), ReFS, EFS-encrypted files, NTFS-compressed files (flagged, not recovered in V1).

## 3. Architecture

```
Athar.Core        net8.0, no dependencies. All logic. Fully testable on Linux with disk images.
Athar.ViewModels  net8.0, no WPF types. State machine + commands. Testable on Linux.
Athar.App         net8.0-windows, WPF. XAML + thin code-behind only (smallest untestable surface).
Athar.Cli         net8.0. Same engine from the command line (used by tests and by power users).
Athar.Tests       console test runner (xUnit is not available offline; no external deps).
```

Dependency rule: App -> ViewModels -> Core. Core knows nothing about UI.

### 3.1 I/O layer
- `IBlockSource`: `Length`, `Read(long offset, Span<byte>)`. Two implementations: `FileImageSource` (any OS, used by tests/CLI) and `RawVolumeSource` (Windows `\\.\X:`).
- Raw volume reads must be sector-aligned in offset and length. `RawVolumeSource` aligns to 4096 internally (clamped to device length) and slices, so callers read arbitrary ranges.
- Length comes from `IOCTL_DISK_GET_LENGTH_INFO`, not `FileStream.Length` (unreliable for devices).
- Read errors: retry the failing block sector-by-sector; zero-fill unreadable sectors and record them in a `BadRegionLog`; abort the whole operation if bad sectors exceed a cap (default 2048) with the advice "image the disk first / take it to a lab". Never retry the same bad sector twice.
- Hot structures (boot sector, MFT map, cluster bitmap) are read once and held in memory; there is no generic block cache (the scan is sequential, so a cache would only cost RAM).
- Sector-level fallback lives in one shared base class (`BlockSourceBase`) so the imager, scanner and recoverer all get identical bad-sector behaviour and it can be tested with a fault-injecting source on Linux.

### 3.2 NTFS engine (the core)
Boot sector -> geometry (bytes/sector, sectors/cluster, MFT LCN, record size: positive = clusters, negative = 2^-n bytes, total sectors).

MFT record parsing rules (each one is a known trap):
- Signature `FILE`; otherwise `BAAD`/zero = skip.
- **Apply update-sequence fixups** per 512-byte stride; if a sector's last two bytes do not equal the USN, the record is torn: skip it.
- Bounds-check every offset/length against `bytesInUse`/record size before reading (hostile or corrupt data must never throw out of the parser).
- Flags: bit0 in-use, bit1 directory. Base record reference != 0 means extension record: not a standalone file.
- Attributes: $STANDARD_INFORMATION (times), $FILE_NAME (parent ref + sequence, name, namespace), $DATA (unnamed only; alternate streams ignored), $ATTRIBUTE_LIST (to find $DATA runs held in extension records; required for fragmented files and for a fragmented $MFT itself).
- Filename choice: prefer Win32 / Win32+DOS namespace over DOS 8.3 names.
- Data runs: header nibbles (length-size, offset-size), signed offset relative to previous LCN, offset-size 0 = sparse. Validate: no zero-length runs, LCN inside the volume, total clusters >= needed for real size, run count cap.
- Resident $DATA (small files) is read straight from the record.
- $DATA flags: compressed (0x0001), encrypted (0x4000) -> flagged unsupported; sparse (0x8000) runs read as zeros.
- Size semantics: write `RealSize` bytes; bytes beyond `InitializedSize` are zeros.

MFT walk: record 0 ($MFT) gives the complete MFT run list (merged across attribute-list extension records); every record is then read through that map in large sequential chunks (1 MiB). Memory control: keep **all directories** (name + parent) for path building but only **deleted files** as full entries.

Path building: parent reference = (record number, sequence). If the parent record's current sequence differs (record was reused) or the chain is broken/cyclic (depth cap 64) the file goes under `[مجلدات مفقودة]` with whatever partial path is known.

Allocation awareness ($Bitmap, record 6): load the cluster bitmap once. For every deleted file compute the share of its clusters that are **currently allocated to another file** (overwritten risk). This is the single most important fact for an honest chance rating.

Chance rating (`Chance`):
- `High`: all clusters free; first cluster is not all-zero (not TRIM-wiped); header matches the extension when the type is known (or is unknown).
- `Medium`: resident data; or a small share of clusters reused; or content check inconclusive.
- `Low`: significant share reused, or first cluster all zeros (likely TRIM/secure erase), or header contradicts the extension.
- `Lost`: all/most clusters reused, size zero with no resident data, or unsupported attribute (compressed/encrypted).
The chance is recomputed at recovery time from a fresh bitmap (a live system keeps writing).

### 3.3 Carving (deep scan)
- Scan **only free clusters** (from $Bitmap) so live files are not duplicated. Unknown filesystems: scan everything at 512-byte alignment.
- NTFS files start on cluster boundaries, so signatures are tested only at cluster starts (cheap, few false positives).
- Each carver determines the **exact size** structurally instead of "up to the next footer":
  - JPEG: walk marker segments (APPn thumbnails are skipped by length, so an embedded thumbnail's EOI does not end the file); after SOS scan entropy data honoring `FF00` and `RSTn` until EOI.
  - PNG: walk chunks with **CRC32 verification** until IEND (CRC failure = fragmentation detected).
  - ZIP/OOXML: find the End-Of-Central-Directory whose `cdOffset + cdSize == eocdPos`; classify docx/xlsx/pptx/zip from central-directory names.
  - MP4/MOV: sum top-level boxes while box types are valid.
  - 7z: header gives next-header offset+size -> exact size.
  - SQLite: page size x page count.
  - BMP: header size field with sanity checks.
  - PDF: last `%%EOF` inside the contiguous free run before the next recognised header (linearized PDFs contain an early `%%EOF`).
- Carving stays inside one contiguous free run (fragmentation is not guessed in V1; documented limitation). Results are marked "carved: no original name".
- De-duplication: skip carve hits whose start cluster equals a deleted MFT entry's first cluster; after a hit, continue after the carved range.

### 3.4 Recovery & verification
- Fresh re-check right before writing: record still deleted? clusters still free?
- Output path: `<dest>\Athar_<yyyyMMdd_HHmm>\<original relative path>`; names sanitised (invalid chars, reserved names `CON/PRN/AUX/NUL/COMx/LPTx`, trailing dots/spaces, segment and total length caps); collisions get ` (2)`; never overwrite.
- `DestinationGuard`: refuse same volume (resolved via volume serial / device identity, also for images mapped back to a drive letter), refuse non-writable, warn if free space < required (with 5% margin).
- Streamed copy with 1 MiB buffer; per-file try/catch; disk-full stops cleanly and reports what finished.
- Timestamps restored from $STANDARD_INFORMATION.
- Verification per file: size equals expected; format validators (JPEG EOI, PNG chunks+CRC, ZIP EOCD, PDF header+EOF, MP4 boxes, SQLite header). Status: `Verified`, `Unverified` (no validator), `Suspect` (validator failed: likely fragmented/overwritten), `Failed`.
- A report file (`أثر_تقرير.csv`, UTF-8 with BOM so Excel shows Arabic) lists every item and its status.

### 3.5 Disk imaging
`DiskImager`: sequential copy to an image file, 1 MiB blocks, on error re-read at sector granularity, zero-fill + record bad ranges to `<image>.badmap.txt`. Recommended whenever read errors appear. The image is then scanned like a disk (and a failing drive is read once, not many times).

## 4. Safety checklist (enforced in code and re-verified in §12)
- [ ] No write/delete/format API is ever called on a source handle. Raw open uses `GENERIC_READ` only.
- [ ] Output on source volume is refused (not just warned).
- [ ] No installer, portable single exe, so nothing is written to the damaged disk by installation.
- [ ] All parsers are bounds-checked; fuzz-style test with random corruption must not throw.
- [ ] Cancellation is honored within ~1 s in every long loop.
- [ ] No network access anywhere.

## 5. UX design

**Audience:** non-technical, anxious, often on an old PC, Arabic speaking. **Tone:** calm, plain Sudanese-friendly MSA, short sentences, no jargon (MFT, carving never appear in the UI; "فحص سريع" and "فحص عميق" do).

**Flow = wizard with 3 big steps + result screen**
1. *اختر المكان* — drive cards (letter, label, size, free space, type, file system). Unsupported ones are shown but disabled with the reason. Top banner with the three rules. Secondary action: open a disk image file.
2. *الفحص* — one progress bar with a phase label ("أقرأ فهرس الملفات", "أحلل المساحة الفارغة"), live counters (found, elapsed), a Cancel button. The quick scan result appears first; the deep scan is offered ("ما لقيت ملفك؟ جرّب الفحص العميق").
3. *النتائج* — right rail (RTL start side): categories with counts (صور, مستندات, فيديو, صوتيات, ملفات مضغوطة, أخرى), chance filter, date and size filters. Main list: checkbox, icon, name, folder, size, last modified, chance chip (**text + colour + shape**, never colour alone). Search box. Image preview pane. Default view hides system noise (temp/cache/Windows folders, zero-byte) with a visible "إظهار كل شيء" toggle, because >95% of a deleted list is garbage.
4. *الاستعادة* — bottom bar shows selection count and size, destination picker (same-volume choice is blocked inline with the reason), one primary button. Completion screen: counts per status, "افتح المجلد", "افتح التقرير", honest explanation for failures.

**Visual system**
- Font: **IBM Plex Sans Arabic** (SIL OFL, embedded: Regular/Medium/SemiBold/Bold), fallback `Segoe UI`, `Tahoma`. Latin/digits come from the same family so mixed text aligns. Monospace for paths: `Cascadia Mono`, `Consolas`.
- Type scale (px): 12 caption, 14 body (minimum for body), 16 emphasis, 20 section title, 28 page title.
- Spacing scale 4/8/12/16/24/32; corner radius 8 (cards) / 6 (controls).
- Palette (light, WCAG AA on all text pairs): background `#F5F7FA`, surface `#FFFFFF`, border `#D9DFE7`, text `#17202B`, secondary text `#556070` (7.3:1 on white), accent `#0B6E99`, accent hover `#095A7D`, success `#1B7F4B`, warning `#9A5B00`, danger `#B3261E`, on-accent `#FFFFFF`.
- RTL: `FlowDirection="RightToLeft"` on the window; file names, paths and sizes render `LeftToRight` inside their cells with `CharacterEllipsis` so Latin names do not scramble.
- Accessibility: full keyboard path, visible focus ring (2px accent), `AutomationProperties.Name` on all interactive elements, minimum hit target 36px, no information by colour alone, supports Windows high-contrast through system brushes fallback for borders.
- Performance: virtualized list bound to a read-only array view (handles 500k rows); filters computed off the UI thread; results added in batches (250 ms); preview decoded only for the selected row, size-capped.
- All strings in one `Strings` class (Arabic now, English-ready).

## 6. Edge cases a veteran expects (and where they are handled)
| Case | Handling |
|---|---|
| Deleted to Recycle Bin (not really deleted) | Banner "check the Recycle Bin first"; Recycle Bin files are normal files |
| Quick-formatted volume | Quick scan finds little -> UI nudges deep scan; stretch goal scavenges old MFT records |
| SSD with TRIM | First-cluster zero test lowers chance to Low and explains why in the report |
| Failing disk (slow reads, clicking) | Bad-sector cap, abort with advice, imaging tool, never `chkdsk` advice |
| BitLocker locked / ReFS | Detected at open, clear message |
| Cluster 64 KiB, 4Kn sectors, 4 KiB MFT records | All geometry from the boot sector, nothing hard-coded |
| Files > 4 GiB, volumes > 2 TiB | `long` everywhere |
| Heavily fragmented file / fragmented $MFT | Data runs + attribute list merge |
| Record reused by a new file | In-use check + sequence number check on parent |
| Names with Arabic, emoji, trailing dots, reserved names | Sanitiser + tests |
| Very long paths | Segment/total caps |
| Windows Defender / Controlled Folder Access blocks | Documented in README; message on access denied |
| Not running as Administrator | Manifest `requireAdministrator`; Access-denied mapped to a plain message |

## 7. Test plan (real data, not mocks)
Real NTFS images created with `mkntfs`, populated through an `ntfs-3g` mount with real JPEG/PNG/PDF/ZIP/DOCX/MP4/7z/SQLite files, SHA-256 manifest recorded, then files deleted and the image unmounted. Scenarios:
1. Plain delete, nested Arabic-named folders, tiny resident files -> exact hash match, names and paths intact.
2. Whole directory tree deleted -> paths rebuilt.
3. Overwrite part of the freed space with new files -> chance rating drops accordingly; recovered-but-overwritten file is reported Suspect/Lost, never Verified.
4. Fragmented large file (interleaved writes) -> data runs recovered exactly.
5. Many small files (MFT grows, multiple runs / attribute lists).
6. MFT records destroyed (zeroed for the deleted files) -> carving recovers JPEG/PNG/PDF/ZIP/MP4/7z/SQLite by content.
7. Corruption fuzz: random byte flips in MFT area and truncated image -> no exceptions, partial results.
8. Destination guard, sanitiser, data-run decoder, fixups, each carver's size logic with crafted vectors (unit tests).
9. Cancellation and progress reporting.
Cross-check with `ntfsundelete`/`ntfsinfo` where available as an independent oracle.

What cannot be tested here and is therefore kept tiny and reviewed twice: `RawVolumeSource` (Win32 P/Invoke) and the WPF XAML/code-behind. GitHub Actions builds the Windows single-file exe and installer, and runs the E2E suite on Linux with real NTFS images.

## 8. Build & delivery
`dotnet publish src/Athar.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true` produces one portable `Athar.exe` (requires Windows 10 1607+ / 11, x64). Built by `.github/workflows/build.yml` on `windows-latest`. Unsigned executables that open raw disks may trigger SmartScreen/AV heuristics; this is expected and documented.

## 9. Known limitations (stated in the UI and README)
Contiguous-only carving; no LZNT1; no EFS; no ReFS; FAT/exFAT undelete arrives in V2; chance rating is evidence-based, not a guarantee.

## 10. Code conventions
Nullable enabled, `LangVersion` latest, no `unsafe`, `ReadOnlySpan<byte>` parsing with explicit bounds checks, no exceptions for control flow inside hot loops, public API documented, deterministic output ordering.

## 11. Order of work
Design -> Core (I/O, NTFS, scan) + tests on real images -> chance rating + recovery + verification -> carving + tests -> imager -> CLI -> ViewModels (+tests) -> WPF UI -> CI + README -> double verification.

## 12. Final verification (the "double check the double check")
Pass 1: run the full test suite and the real-image scenarios. Pass 2: re-audit pass 1 itself: grep that no write API touches a source handle, confirm tests would actually fail if the code were broken (mutation-style spot checks: break a fixup, a run decoder, a guard and watch the tests go red), re-hash recovered files independently with `sha256sum`, and re-read this document against the code.

## 13. Final verification record
- Unit tests: 58/58 (45 core + 13 view-model). E2E: all checks passed against an independent Python SHA-256 oracle.
- Mutation spot checks (torn-record check, run sign extension, same-volume guard, unverifiable-destination guard): each mutant turned tests red; code restored.
- No write API (FileAccess.Write/ReadWrite, WriteFile, GENERIC_WRITE) appears in IO/Ntfs/Scan/Carving.
- NOT verified locally: `RawVolumeSource` (Win32) and the WPF app (`Athar.App`) cannot be compiled on Linux (Windows Desktop targeting pack unavailable); XAML was checked for well-formedness only.
- Verified on CI (2026-12-22, GitHub Actions): `Athar.App` (WPF, XAML compile) and `RawVolumeSource` compile on windows-latest with zero errors and no app warnings; 58/58 unit tests pass on both windows-latest and ubuntu-latest; `tools/run_e2e.py` passes on ubuntu-latest against real ntfs-3g images (basic / overwrite / wipemft); the self-contained single-file `Athar.exe` and the Inno Setup installer are built and SHA-256 checksummed on every push.
- STILL NOT verified: launching the WPF UI and reading a real raw volume on real hardware (CI only compiles it; no interactive or elevated run). A hardware test on a real USB drive is still required before trusting results; the installer has not been run interactively.
