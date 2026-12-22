<p align="center"><img src="assets/banner.png" alt="أثر" width="720"></p>

<p align="center">
  <a href="https://github.com/almhdy24/athar/releases/latest"><img alt="أحدث إصدار" src="https://img.shields.io/github/v/release/almhdy24/athar?label=%D8%A3%D8%AD%D8%AF%D8%AB%20%D8%A5%D8%B5%D8%AF%D8%A7%D8%B1"></a>
  <a href="https://github.com/almhdy24/athar/actions/workflows/build.yml"><img alt="build" src="https://github.com/almhdy24/athar/actions/workflows/build.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="MIT" src="https://img.shields.io/badge/license-MIT-0B6E99"></a>
</p>

<p align="center"><b><a href="https://almhdy24.github.io/athar/">موقع أثر</a> · <a href="https://almhdy24.github.io/athar/guide.html">دليل الاستخدام</a> · <a href="https://github.com/almhdy24/athar/releases/latest">التنزيل</a> · <a href="#athar--deleted-file-recovery-for-windows">English</a></b></p>

<p align="center"><img src="docs/screenshots/08-ready-to-recover.png" alt="قائمة الملفات المحذوفة في أثر ومعاينة إحدى الصور قبل استرجاعها" width="860"></p>

<div dir="rtl">

# أثر

حذفت ملفًا بالخطأ؟ أفرغت سلة المحذوفات ثم تذكّرت أن فيها ملفًا تحتاج إليه؟

**أثر** برنامج مجاني ومفتوح المصدر يساعدك على استرجاع ملفاتك المحذوفة على Windows. صُمّمت واجهته بالعربية من البداية. يبحث عن ملفاتك دون أن يكتب شيئًا على القرص، ويبيّن لك فرصة استرجاع كل ملف سليمًا.

## قبل أن تبدأ

**توقّف عن استخدام القرص الذي حُذف منه الملف.** لا تنزّل عليه شيئًا، ولا تثبّت أي برنامج، ولا تحفظ ملفات جديدة. بعد الحذف، تصبح مساحة الملف متاحة من جديد. وقد يحلّ ملف آخر مكانه، فتفقده نهائيًا.

إذا كان ملفك على القرص C:، فشغّل النسخة المحمولة من فلاشة دون تثبيت أثر على جهازك.

## تنزيل أثر

ستجد هذه الملفات في [صفحة أحدث إصدار](https://github.com/almhdy24/athar/releases/latest).

- **`Athar-Setup-x.y.z.exe`** يثبّت أثر ويضيفه إلى قائمة ابدأ. يمكنك إزالته لاحقًا من الإعدادات.
- **`Athar.exe`** هو النسخة المحمولة. يعمل مباشرةً دون تثبيت، وهو الأنسب إذا حذفت ملفك من قرص النظام.
- **`SHA256SUMS.txt`** يحتوي على بصمة كل ملف. استخدمها للتأكد من أن الملف الذي نزّلته يطابق النسخة المنشورة.

يعمل أثر على Windows 10 (الإصدار 1607 أو أحدث) وWindows 11 بمعمارية 64 بت. عند تشغيله، سيطلب إذن المسؤول ليتمكّن من قراءة القرص مباشرةً.

## كيف أسترجع ملفاتي؟

1. **اختر القرص الذي كان عليه ملفك** واضغط «ابدأ الفحص».
2. **انتظر حتى يكتمل الفحص.** على أقراص NTFS، وهي معظم أقراص Windows، يقرأ أثر فهرس الملفات. فتظهر لك أسماء الملفات الأصلية ومجلداتها وتواريخها، حتى لو كانت الأسماء بالعربية.
3. **ابحث عن ملفك** بالاسم أو اختر نوعه من القائمة، مثل «صور» أو «مستندات» أو «مقاطع فيديو». يمكنك معاينة الصور قبل استرجاعها.
4. **حدّد الملفات التي تريد استرجاعها.** اضغط «اختيار مجلد…» واختر مجلدًا على **قرص آخر**، ثم اضغط «استرجاع الملفات المحددة».

لم تجد ملفك؟ اضغط **«فحص عميق»**. يبحث أثر في كل المساحة الفارغة على القرص ويتعرّف على الصور والمستندات ومقاطع الفيديو من محتواها. قد يفيدك هذا إذا هيّأت الفلاشة أو تلف فهرس الملفات. تُحفظ الملفات التي يجدها هذا الفحص دون أسمائها الأصلية.

ستجد شرحًا لكل شاشة في [دليل الاستخدام](https://almhdy24.github.io/athar/guide.html).

## لقطات من أثر

تُلتقط هذه الصور من البرنامج تلقائيًا مع كل تحديث للشيفرة. وهي تعرض مراحل فحص قرص تجريبي واسترجاع ملفات حُذفت منه.

| | |
|---|---|
| ![قائمة الأقراص المتاحة للفحص](docs/screenshots/01-choose-source.png) **اختيار القرص** | ![قائمة الملفات المحذوفة](docs/screenshots/03-results.png) **النتائج** |
| ![قائمة الصور ومعاينة إحداها](docs/screenshots/04-filter-images.png) **معاينة الصور** | ![ملفات عثر عليها أثر بالفحص العميق](docs/screenshots/06-after-deep-scan.png) **نتائج الفحص العميق** |
| ![ملفات محددة ومجلد للحفظ على قرص آخر](docs/screenshots/08-ready-to-recover.png) **تحديد الملفات واختيار مكان الحفظ** | ![عدد الملفات في كل فئة بعد الاسترجاع](docs/screenshots/10-done.png) **ملخص الاسترجاع** |

## ماذا تعني «فرصة الاسترجاع»؟

يفحص أثر المساحة التي كان يشغلها كل ملف، ثم يقدّر فرصة استرجاعه سليمًا. يظهر هذا التقدير بجانب اسم الملف.

| فرصة الاسترجاع | ماذا تعني؟ |
|---|---|
| ● **عالية** | لم تشغل ملفات أخرى مكانه، ويبدو محتواه سليمًا. |
| ◐ **متوسطة** | لم تشغل ملفات أخرى مكانه، لكن لا يمكن التحقّق من محتواه قبل استرجاعه. |
| ▲ **ضعيفة** | تشغل ملفات أخرى جزءًا من مساحته. قد تسترجعه ناقصًا أو تالفًا. |
| ✕ **معدومة** | حلّت بيانات أخرى محلّ محتوى الملف، أو لا يدعم هذا الإصدار استرجاعه. لرؤيته، اختر «إظهار الكل، حتى ملفات النظام والمعدومة». |

بعد الاسترجاع، يعرض أثر ملخصًا للنتائج. ستجد الملفات التي اجتازت فحص البنية ضمن **ملفات تحقّق منها أثر**. افتح بنفسك ما يندرج ضمن **ملفات لم يتحقّق منها أثر** و**ملفات قد تكون تالفة** لتتأكد من سلامتها. وإذا وجدت **ملفات تعذّر استرجاعها**، فراجع التقرير لمعرفة السبب. ستجده في مجلد الاسترجاع باسم `أثر_تقرير.csv`، ويمكنك فتحه مباشرةً في Excel.

## لماذا أثر؟

- **يفتح القرص للقراءة فقط.** يمنعك من حفظ الملفات المسترجعة على القرص نفسه حتى لا يحلّ أحدها مكان ملف آخر تريد استرجاعه.
- **يوضّح لك نتيجة كل محاولة.** إذا لم يبقَ من الملف سوى اسمه، فلن يعرض لك ملفًا فارغًا على أنه استُرجع بنجاح.
- **يحتفظ بأسماء الملفات ومجلداتها** على أقراص NTFS، فيسهل عليك العثور على ما تبحث عنه.
- **يتيح لك فحص نسخة من القرص.** إذا كان القرص بطيئًا أو يصدر أصواتًا غريبة، فاختر «إنشاء نسخة من القرص». انسخه إلى ملف مرة واحدة، ثم افحص النسخة كلما احتجت إلى ذلك.
- **صُمّم بالعربية من البداية.** يشرح لك كل خطوة بلغة بسيطة.

## ما حدود هذا الإصدار؟

- **استرجاع الملفات غير مضمون.** قد تمحو أقراص SSD الحديثة بيانات الملف بعد حذفه بوقت قصير بفعل خاصية TRIM. إذا مُحيت البيانات أو حلّت محلّها بيانات جديدة، فلن تتمكّن من استرجاعها. يوضّح أثر ذلك في نتائج الفحص.
- **يمكن استرجاع الملفات بأسمائها ومجلداتها الأصلية على أقراص NTFS فقط.** على أقراص FAT32 وexFAT، الشائعة في الفلاشات وبطاقات الذاكرة، يتوفر الفحص العميق فقط. وتُحفظ الملفات دون أسمائها الأصلية.
- **أثر غير موقّع رقميًا بعد.** قد يعرض Windows أو برنامج الحماية تحذيرًا عند تشغيله لأول مرة. تحقّق من بصمة الملف أولًا، ثم اختر «مزيد من المعلومات» ثم «التشغيل على أي حال».
- **هذا إصدار مبكر.** جرّبه أولًا على فلاشة تحتوي على ملفات غير مهمة. نختبر الواجهة تلقائيًا على Windows باستخدام نسخة من قرص، وما زلنا بحاجة إلى مزيد من الاختبارات على أقراص فعلية.
- لا يدعم أثر حاليًا أقراص ReFS أو الملفات المضغوطة أو المشفّرة باستخدام NTFS. إذا كان القرص مقفلًا باستخدام BitLocker، فألغِ القفل أولًا.

## أسئلة شائعة

**حذفت ملفًا من قرص SSD. لماذا تظهر فرصة استرجاعه «معدومة»؟**
قد يمحو قرص SSD بيانات الملف بعد حذفه بوقت قصير. إذا حدث ذلك، فلن يتمكّن أي برنامج من استرجاعها.

**هيّأت الفلاشة بالخطأ. هل يمكنني استرجاع ملفاتي؟**
إذا اخترت التهيئة السريعة، فغالبًا ما تبقى فرصة لاسترجاعها. اضغط «فحص عميق» ليبحث أثر عن صورك ومستنداتك من خلال محتواها.

**لماذا يطلب منّي أثر الحفظ على قرص آخر؟**
لأن حفظ ملف على القرص نفسه قد يمحو بيانات ملف آخر تريد استرجاعه.

**استرجعت الملف، لكنني لا أستطيع فتحه. ماذا أفعل؟**
إذا ظهر ضمن «ملفات قد تكون تالفة»، فربما حلّت بيانات جديدة محلّ جزء من محتواه بعد الحذف. جرّب الفحص العميق، فقد تجد نسخة أخرى منه.

## للمطورين

نستخدم GitHub Actions لبناء الإصدارات الرسمية. مع كل تحديث للشيفرة، تعمل اختبارات الوحدات واختبارات شاملة تنشئ أقراص NTFS حقيقية وتحذف منها ملفات ثم تسترجعها وتقارن بصماتها بالأصل. بعد ذلك يُبنى أثر وبرنامج التثبيت وتُلتقط صور الواجهة. عند إضافة وسم بالصيغة `v*`، تُنشر نسخة جديدة تلقائيًا.

لبناء أثر على Windows باستخدام .NET 8 SDK، نفّذ الأمرين التاليين.
```
dotnet publish src/Athar.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish
iscc /DAppVersion=1.0.0 /DNumVersion=1.0.0 installer\athar.iss
```
يمكنك تشغيل نواة البرنامج واختباراتها على أي نظام.
```
dotnet build tests/Athar.Tests -c Release
dotnet tests/Athar.Tests/bin/Release/net8.0/Athar.Tests.dll
sudo python3 tools/run_e2e.py      # يحتاج ntfs-3g و ffmpeg و pillow و py7zr
```

يتوزّع المشروع على الملفات والمجلدات التالية.
- `src/Athar.Core` يضم نواة البرنامج المسؤولة عن قراءة NTFS والفحص العميق وتقدير فرص الاسترجاع واسترجاع الملفات وحماية القرص الأصلي.
- `src/Athar.ViewModels` يضم منطق الواجهة، وهو مستقل عن WPF لتسهيل اختباره.
- `src/Athar.App` يضم واجهة WPF.
- `src/Athar.Cli` يضم أداة سطر الأوامر للاختبار والأتمتة.
- `installer/` يضم سكربت Inno Setup وملف الترجمة العربية.
- `docs/` يضم ملفات الموقع ولقطات الشاشة.
- `assets/` يضم الشعار والأيقونات التي يولّدها `tools/make_icons.py`.
- `DESIGN.md` يشرح قرارات التصميم وما تحقّقنا منه.

## شكر وتقدير

- نستخدم خط [IBM Plex Sans Arabic](https://github.com/IBM/plex) بموجب رخصة SIL Open Font License 1.1.
- نستخدم الترجمة العربية الرسمية لبرنامج التثبيت Inno Setup، وقد أعدّها ناصر بعزيز.

رخصة MIT · من تطوير **Elmahdi Dev** · [almhdy24.com](https://almhdy24.com)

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

Requirements: Windows 10 (1607+) or Windows 11, x64, administrator rights (raw disk access). The interface is Arabic (RTL); an English walkthrough is on the [website](https://almhdy24.github.io/athar/en.html).

## Quick start
1. **Stop using the disk** the file was deleted from. If it is C:, run the portable `Athar.exe` from a USB stick.
2. Start Athar and press «ابدأ الفحص» (Scan) next to the disk.
3. Filter (type, chance, search), preview images, tick what you need.
4. «اختيار مجلد…» (Browse) to a folder on **another disk**, then «استرجاع الملفات المحددة» (Recover selected).
5. Not found? Try «فحص عميق» (Deep scan).

## Features (v1)
- **NTFS**: parses the MFT to recover deleted files **with original names, folders and timestamps**, with an evidence-based recovery chance (High / Medium / Low / Lost) derived from the actual cluster state.
- **Deep scan**: free-space carving for JPEG, PNG, PDF, ZIP/DOCX/XLSX/PPTX, MP4/MOV, 7z, SQLite, BMP. Non-NTFS file systems use deep scan only.
- **Disk imaging** with a bad-sector map, to scan failing drives without stressing them.
- **Post-recovery verification** and a CSV report: Verified / Unverified / Suspect / Failed.
- **Destination guard**: refuses to write recovered files onto the source disk.
- Arabic RTL interface (IBM Plex Sans Arabic, bundled).

## Screenshots
Real screenshots, captured automatically on a Windows CI runner while the app scans a real NTFS image with deleted files and recovers them. See the gallery above, or the [website](https://almhdy24.github.io/athar/en.html).

| Chance | Meaning |
|---|---|
| ● High | clusters free and content looks right, or a tiny file stored in the MFT |
| ◐ Medium | clusters free, content cannot be checked before recovery |
| ▲ Low | part of the file's space was reused |
| ✕ Lost | overwritten, or compressed/encrypted (unsupported); hidden by default |

After recovery each file is **Verified**, **Unverified** (open and check), **Suspect** (may be damaged) or **Failed**; see the CSV report in the output folder.

## Honest limitations
- **No guarantee of recovery**: after TRIM on an SSD, or once clusters are overwritten, a file may really be gone.
- **NTFS only** in v1.0 for named recovery. FAT32/exFAT and others: deep scan only (no original names). No ReFS, locked BitLocker volumes, or NTFS-compressed/encrypted files (LZNT1/EFS).
- **Unsigned**: SmartScreen / antivirus may warn on first run.
- **Early release**: try it on non-critical data first. The WPF UI is exercised on a Windows CI runner against a disk *image*; reading a physical drive (`RawVolumeSource`) still needs real-hardware testing.

## Building
Official builds run on GitHub Actions (`.github/workflows/build.yml`): unit tests, end-to-end tests on real NTFS images (Linux), the Windows `Athar.exe` and installer, and the screenshot tour. Pushing a `v*` tag publishes a release with SHA-256 checksums.
```
dotnet publish src/Athar.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish
iscc /DAppVersion=1.0.0 /DNumVersion=1.0.0 installer\athar.iss
dotnet build tests/Athar.Tests -c Release && dotnet tests/Athar.Tests/bin/Release/net8.0/Athar.Tests.dll
sudo python3 tools/run_e2e.py
```
CLI (same core): `athar info|scan|recover|image ...` in `src/Athar.Cli`.

## Credits
- Font: [IBM Plex Sans Arabic](https://github.com/IBM/plex), SIL Open Font License 1.1.
- Arabic installer translation: the official Inno Setup `Arabic.isl` (by Nacer Baaziz).
- License: MIT © Elmahdi Dev — [almhdy24.com](https://almhdy24.com)
