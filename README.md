<p align="center"><img src="assets/banner.png" alt="أثر — Athar" width="720"></p>

<p align="center">
  <a href="https://github.com/almhdy24/athar/releases/latest"><img alt="أحدث إصدار" src="https://img.shields.io/github/v/release/almhdy24/athar?label=%D8%A3%D8%AD%D8%AF%D8%AB%20%D8%A5%D8%B5%D8%AF%D8%A7%D8%B1"></a>
  <a href="https://github.com/almhdy24/athar/actions/workflows/build.yml"><img alt="build" src="https://github.com/almhdy24/athar/actions/workflows/build.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="MIT" src="https://img.shields.io/badge/license-MIT-0B6E99"></a>
</p>

<div dir="rtl">

# أثر — استرجاع الملفات المحذوفة لنظام Windows

برنامج مجاني ومفتوح المصدر من **Elmahdi Dev** لاسترجاع الملفات المحذوفة بأمان. يقرأ القرص المصدر **للقراءة فقط**، وكل الكتابة تذهب إلى مجلد على قرص آخر.

## التنزيل

من [صفحة أحدث إصدار](https://github.com/almhdy24/athar/releases/latest):

| الملف | الوصف |
|---|---|
| `Athar-Setup-x.y.z.exe` | المثبّت (عربي/إنجليزي): يثبّت في Program Files مع اختصار في قائمة ابدأ واختصار اختياري على سطح المكتب، ومع أداة إزالة. |
| `Athar.exe` | نسخة محمولة: ملف واحد، لا يحتاج تثبيتاً ولا .NET. |
| `SHA256SUMS.txt` | بصمات SHA-256 للتحقق من الملفات. |

المتطلبات: Windows 10 (1607 أو أحدث) أو Windows 11، 64-بت، وصلاحيات المسؤول (لقراءة القرص مباشرة).

## المزايا (الإصدار 1)
- **NTFS**: قراءة جدول MFT لاسترجاع الملفات المحذوفة **بأسمائها ومجلداتها وتواريخها**، مع تقدير صادق لفرصة الاستعادة (عالية / متوسطة / منخفضة / ضائعة) مبني على حالة القطاعات الفعلية.
- **الفحص العميق**: نحت (carving) للمساحة الحرة: JPEG, PNG, PDF, ZIP/DOCX/XLSX/PPTX, MP4/MOV, 7z, SQLite, BMP. أنظمة الملفات غير NTFS تستخدم الفحص العميق فقط.
- **نسخة قرص** مع خريطة القطاعات التالفة، لفحص الأقراص المتعبة دون إجهادها.
- **تحقق بعد الاستعادة** وتقرير CSV: موثّق / غير موثّق / مشكوك فيه / فشل.
- **حارس الوجهة**: يرفض الحفظ على نفس القرص الذي تسترجع منه.
- واجهة عربية RTL (خط IBM Plex Sans Arabic، مضمّن).

## لقطات الشاشة
<!-- TODO: أضف لقطات من جهاز Windows حقيقي إلى docs/screenshots/ -->
_قريباً._

## حدود صريحة
- **لا يضمن استعادة كل شيء**: بعد TRIM على SSD أو الكتابة فوق القطاعات قد يكون الملف ضائعاً فعلاً.
- **NTFS فقط** في الإصدار 1.0 للاسترجاع بالأسماء. FAT32/exFAT وغيرها: الفحص العميق فقط (بدون أسماء أصلية). لا يدعم ReFS ولا أقراص BitLocker المقفلة ولا الملفات المضغوطة/المشفرة في NTFS (LZNT1/EFS).
- **غير موقّع رقمياً**؛ قد يحذّر SmartScreen/مضاد الفيروسات عند أول تشغيل.
- **أول إصدار**: جرّبه على بيانات غير مهمة أولاً. أجزاء Windows (قراءة القرص الخام والواجهة) تُبنى وتُختبر آلياً على GitHub Actions، لكنها لم تُجرَّب بعد على عتاد حقيقي (فلاشة/قرص).

## البناء من المصدر
البناء الرسمي على GitHub Actions (`.github/workflows/build.yml`): اختبارات الوحدة، واختبارات شاملة على نسخ NTFS حقيقية (Linux)، ثم بناء `Athar.exe` والمثبّت على Windows. وسم `v*` ينشئ إصداراً تلقائياً.

على Windows مع .NET 8 SDK:
```
dotnet publish src/Athar.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish
iscc /DAppVersion=1.0.0 /DNumVersion=1.0.0 installer\athar.iss
```
النواة والاختبارات على أي نظام:
```
dotnet build tests/Athar.Tests -c Release
dotnet tests/Athar.Tests/bin/Release/net8.0/Athar.Tests.dll
sudo python3 tools/run_e2e.py      # يحتاج ntfs-3g و ffmpeg و pillow و py7zr
```
الأيقونات تُولَّد بـ `python3 tools/make_icons.py` (Pillow فقط).

## الهيكل
- `src/Athar.Core` — NTFS، النحت، التقدير، الاستعادة، حارس الوجهة.
- `src/Athar.ViewModels` — منطق الواجهة بلا أي نوع WPF.
- `src/Athar.App` — واجهة WPF.
- `src/Athar.Cli` — أداة سطر أوامر للاختبار.
- `installer/` — سكربت Inno Setup وملف الترجمة العربية.
- `DESIGN.md` — التصميم والقرارات.

## شكر وحقوق
- الخط: [IBM Plex Sans Arabic](https://github.com/IBM/plex) — رخصة SIL Open Font License 1.1 (`src/Athar.App/Fonts/OFL.txt`).
- ترجمة معالج التثبيت العربية: ملف `Arabic.isl` الرسمي من Inno Setup (ترجمة ناصر بعزيز).
- الرخصة: MIT © Elmahdi Dev — [almhdy24.com](https://almhdy24.com)

</div>

---

# Athar — deleted-file recovery for Windows

Free, open-source tool by **Elmahdi Dev** to recover deleted files safely. The source disk is opened **read-only**; everything is written to a folder on a different disk.

## Download

From the [latest release](https://github.com/almhdy24/athar/releases/latest):

| File | What it is |
|---|---|
| `Athar-Setup-x.y.z.exe` | Installer (Arabic/English): per-machine install to Program Files, Start Menu shortcut, optional desktop shortcut, uninstaller. |
| `Athar.exe` | Portable single-file build, no install and no .NET required. |
| `SHA256SUMS.txt` | SHA-256 checksums. |

Requirements: Windows 10 (1607+) or Windows 11, x64, administrator rights (raw disk access).

## Features (v1)
- **NTFS**: parses the MFT to recover deleted files **with original names, folders and timestamps**, with an evidence-based recovery chance (High / Medium / Low / Lost) derived from the actual cluster state.
- **Deep scan**: free-space carving for JPEG, PNG, PDF, ZIP/DOCX/XLSX/PPTX, MP4/MOV, 7z, SQLite, BMP. Non-NTFS file systems use deep scan only.
- **Disk imaging** with a bad-sector map, to scan failing drives without stressing them.
- **Post-recovery verification** and a CSV report: Verified / Unverified / Suspect / Failed.
- **Destination guard**: refuses to write recovered files onto the source disk.
- Arabic RTL interface (IBM Plex Sans Arabic, bundled).

## Screenshots
<!-- TODO: add screenshots from a real Windows machine to docs/screenshots/ -->
_Coming soon._

## Honest limitations
- **No guarantee of recovery**: after TRIM on an SSD, or once clusters are overwritten, a file may really be gone.
- **NTFS only** in v1.0 for named recovery. FAT32/exFAT and others: deep scan only (no original names). No ReFS, locked BitLocker volumes, or NTFS-compressed/encrypted files (LZNT1/EFS).
- **Unsigned**: SmartScreen / antivirus may warn on first run.
- **First release**: try it on non-critical data first. The Windows-specific parts (raw disk reader, WPF UI) are compiled and tested automatically on GitHub Actions but have not yet been exercised on real hardware.

## Building
Official builds run on GitHub Actions (`.github/workflows/build.yml`): unit tests, end-to-end tests on real NTFS images (Linux), then the Windows `Athar.exe` and installer. Pushing a `v*` tag publishes a release. See the commands in the Arabic section above.

## Credits
- Font: [IBM Plex Sans Arabic](https://github.com/IBM/plex), SIL Open Font License 1.1.
- Arabic installer translation: the official Inno Setup `Arabic.isl` (by Nacer Baaziz).
- License: MIT © Elmahdi Dev — [almhdy24.com](https://almhdy24.com)
