<p align="center"><img src="assets/banner.png" alt="أثر" width="720"></p>

<p align="center">
  <a href="https://github.com/almhdy24/athar/releases/latest"><img alt="أحدث إصدار" src="https://img.shields.io/github/v/release/almhdy24/athar?label=%D8%A3%D8%AD%D8%AF%D8%AB%20%D8%A5%D8%B5%D8%AF%D8%A7%D8%B1"></a>
  <a href="https://github.com/almhdy24/athar/actions/workflows/build.yml"><img alt="build" src="https://github.com/almhdy24/athar/actions/workflows/build.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="MIT" src="https://img.shields.io/badge/license-MIT-0B6E99"></a>
</p>

<p align="center"><b><a href="https://almhdy24.github.io/athar/">الموقع</a> · <a href="https://almhdy24.github.io/athar/guide.html">دليل الاستخدام</a> · <a href="https://github.com/almhdy24/athar/releases/latest">التنزيل</a> · <a href="#athar--deleted-file-recovery-for-windows">English</a></b></p>

<p align="center"><img src="docs/screenshots/08-ready-to-recover.png" alt="واجهة أثر: قائمة الملفات المحذوفة ومعاينة صورة قبل استرجاعها" width="860"></p>

<div dir="rtl">

# أثر

حذفتَ ملفاً بالخطأ؟ أو فرّغتَ سلة المحذوفات ثم تذكّرت أن فيها ما تحتاجه؟

**أثر** برنامج مجاني ومفتوح المصدر لاسترجاع الملفات المحذوفة على Windows، بواجهة عربية من الأساس. صُمّم ليكون آمناً قبل كل شيء: لا يكتب حرفاً واحداً على القرص الذي تبحث فيه، ولا يَعِدك بما لا يستطيعه. يُريك ما بقي من ملفاتك، ويخبرك بوضوح أيّها يمكن إنقاذه وأيّها ضاع.

## قبل أي شيء

إذا حذفت ملفاً مهماً الآن، **فتوقّف عن استخدام ذلك القرص**. لا تنزّل عليه شيئاً، ولا تثبّت عليه برامج، ولا تحفظ فيه ملفات جديدة. المكان الذي كان يشغله ملفك صار متاحاً للكتابة، وأي ملف جديد قد يأخذه.

وإن كان الملف على القرص C:، فشغّل النسخة المحمولة من أثر من فلاشة، ولا تثبّته على الجهاز.

## التنزيل

من [صفحة أحدث إصدار](https://github.com/almhdy24/athar/releases/latest):

- **`Athar-Setup-x.y.z.exe`**: برنامج التثبيت المعتاد. يضع أثر في قائمة ابدأ، ويمكنك إزالته متى شئت من الإعدادات.
- **`Athar.exe`**: نسخة محمولة في ملف واحد، تعمل دون تثبيت. اختيارك الأفضل إن كان الملف المحذوف على قرص النظام.
- **`SHA256SUMS.txt`**: بصمة كل ملف، لتتأكد أن ما نزّلته لم يتغيّر في الطريق.

يعمل على Windows 10 (الإصدار 1607 فما بعده) وWindows 11 بنواة 64-بت. وسيطلب صلاحيات المسؤول عند تشغيله، لأن قراءة القرص مباشرة لا تتم بدونها.

## كيف يعمل؟ أربع خطوات

1. **اختر القرص** الذي كان عليه الملف، واضغط «افحص».
2. **انتظر قليلاً.** على أقراص NTFS (وهي أغلب أقراص Windows) يقرأ أثر فهرس الملفات، فيجد المحذوف منها بأسمائها الأصلية ومجلداتها وتواريخها، حتى الأسماء العربية.
3. **ابحث عن ملفك**: بالاسم، أو بالنوع (صور، مستندات، فيديو…)، وعاين الصور قبل أن تقرر.
4. **علّم ما تريد**، واضغط «تصفّح…» لتختار مجلداً على **قرص آخر**، ثم «استعد الملفات المحددة».

لم تجد ملفك؟ اضغط **«فحص عميق»**. يمسح أثر المساحة الفارغة من القرص كلها بحثاً عن بقايا الصور والمستندات والفيديو، ويتعرّف عليها من محتواها لا من اسمها. هذا يفيد بعد تهيئة الفلاشة مثلاً، أو حين يتلف فهرس الملفات. لكن ما يجده بهذه الطريقة يصلك بلا اسمه الأصلي.

الشرح المفصّل لكل شاشة في [دليل الاستخدام](https://almhdy24.github.io/athar/guide.html).

## من الشاشة

هذه لقطات حقيقية من البرنامج نفسه، لا تصاميم توضيحية. تُلتقط تلقائياً مع كل تحديث للشيفرة، أثناء فحص قرص اختبار حُذفت منه ملفات ثم استرجاعها.

| | |
|---|---|
| ![اختيار القرص](docs/screenshots/01-choose-source.png) **اختيار القرص** | ![النتائج](docs/screenshots/03-results.png) **الملفات المحذوفة كما وجدها أثر** |
| ![تصفية الصور](docs/screenshots/04-filter-images.png) **عرض الصور فقط مع معاينة** | ![بعد الفحص العميق](docs/screenshots/06-after-deep-scan.png) **بعد الفحص العميق** |
| ![جاهز للاسترجاع](docs/screenshots/08-ready-to-recover.png) **اختيار الملفات ومكان حفظها** | ![انتهى الاسترجاع](docs/screenshots/10-done.png) **النتيجة بعد التحقق من كل ملف** |

## ماذا تعني «فرصة الاستعادة»؟

بجانب كل ملف تقديرٌ لحظوظه، مبنيّ على ما يجده أثر فعلاً على القرص، لا على التخمين:

| | المعنى |
|---|---|
| ● **عالية** | مكان الملف لم يُمَسّ، ومحتواه يبدو سليماً. |
| ◐ **متوسطة** | مكانه لم يُكتب عليه، لكن لا سبيل للتأكد من محتواه قبل استرجاعه. |
| ▲ **ضعيفة** | جزء من مكانه استُخدم لملفات أخرى، فقد يخرج ناقصاً أو تالفاً. |
| ✕ **ضائع** | كُتب فوقه، أو هو من نوع لا يدعمه هذا الإصدار. لا يظهر إلا إذا طلبت «إظهار كل شيء». |

وبعد الاسترجاع يفحص أثر كل ملف ويضعه في واحدة من أربع خانات: **تم التحقق منها** (الملف سليم البنية)، و**بدون تحقق** (لا طريقة لفحص هذا النوع، فافتحه بنفسك)، و**مشكوك فيها** (قد يكون تالفاً)، و**فشلت**. وتجد التفاصيل كلها في ملف `أثر_تقرير.csv` داخل مجلد الاسترجاع، ويُفتح في Excel مباشرة.

## ما الذي يميّزه؟

- **لا يكتب على قرصك أبداً.** يفتح القرص للقراءة فقط، ويرفض أن تحفظ الملفات المسترجعة على القرص نفسه، فلا تمحو ملفك وأنت تحاول إنقاذه.
- **يصدُقك القول.** لا يعرض لك ملفات فارغة على أنها مسترجعة، ولا يعدك بما لا يملكه.
- **يحفظ الأسماء والمجلدات** على أقراص NTFS، فلا تجد نفسك أمام آلاف الملفات المرقّمة.
- **يرفق بالأقراص المتعبة.** إن كان القرص بطيئاً أو يصدر أصواتاً، انسخه إلى ملف مرة واحدة عبر «إنشاء نسخة من القرص»، ثم افحص النسخة كما تشاء دون أن تُجهد القرص الأصلي.
- **عربي من الأساس**، لا ترجمة ملصقة على برنامج أجنبي.

## ما لا يستطيعه (حتى الآن)

- **لا أحد يضمن استرجاع كل شيء.** أقراص SSD الحديثة تمحو الملفات المحذوفة فعلياً بعد وقت قصير (خاصية TRIM)، وما كُتب فوقه لا يعود. في هذه الحالات سيقول لك أثر إن الملف ضاع، بدل أن يوهمك بغير ذلك.
- **الاسترجاع بالأسماء لأقراص NTFS فقط** في هذا الإصدار. أما FAT32 وexFAT (الشائعة في الفلاشات وبطاقات الذاكرة) فيعمل عليها الفحص العميق، فتعود الملفات بلا أسمائها الأصلية.
- **البرنامج غير موقّع رقمياً بعد**، لذلك قد يحذّرك Windows أو برنامج الحماية عند تشغيله أول مرة. تحقّق من البصمة، ثم اختر «مزيد من المعلومات» ثم «التشغيل على أي حال».
- **هذا إصدار مبكر.** جرّبه أولاً على فلاشة فيها ملفات لا تهمّك قبل أن تعتمد عليه في ما يهمّك. الواجهة تُختبر تلقائياً على Windows باستخدام نسخة قرص، أما القراءة من قرص حقيقي فما زالت تحتاج تجارب أكثر.
- لا يدعم حالياً أقراص ReFS، ولا ملفات NTFS المضغوطة أو المشفّرة. وأقراص BitLocker يجب فتح قفلها أولاً.

## أسئلة تتكرر

**حذفت الملف من قرص SSD ويظهر «ضائع»، لماذا؟**
لأن القرص محاه فعلاً. هذه طريقة عمل أقراص SSD، ولا يوجد برنامج يستطيع تجاوزها.

**هيّأتُ الفلاشة بالخطأ، هل من أمل؟**
نعم في الغالب، إن كانت التهيئة سريعة. شغّل «فحص عميق»، فقد يجد صورك ومستنداتك من محتواها.

**لماذا لا يسمح لي بالحفظ على القرص نفسه؟**
لأن كل ملف تسترجعه إليه قد يُكتب فوق ملف آخر ما زلت تحاول إنقاذه.

**الملف المسترجع لا يفتح.**
إن كان «مشكوكاً فيه» فالأرجح أن جزءاً منه كُتب عليه بعد الحذف. جرّب الفحص العميق، فقد تجد نسخة أخرى منه.

## للمطورين

البناء الرسمي يجري على GitHub Actions. مع كل تحديث للشيفرة تُشغَّل اختبارات الوحدات، واختبارات شاملة تنشئ أقراص NTFS حقيقية وتحذف منها ملفات ثم تتحقق من استرجاعها ببصماتها، ثم يُبنى البرنامج وبرنامج التثبيت وتُلتقط لقطات الشاشة. وأي وسم بالشكل `v*` يُصدر نسخة جديدة تلقائياً.

على Windows مع .NET 8 SDK:
```
dotnet publish src/Athar.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish
iscc /DAppVersion=1.0.0 /DNumVersion=1.0.0 installer\athar.iss
```
النواة والاختبارات تعمل على أي نظام:
```
dotnet build tests/Athar.Tests -c Release
dotnet tests/Athar.Tests/bin/Release/net8.0/Athar.Tests.dll
sudo python3 tools/run_e2e.py      # يحتاج ntfs-3g و ffmpeg و pillow و py7zr
```

بنية المشروع:
- `src/Athar.Core`: قلب البرنامج، أي قراءة NTFS، والفحص العميق، وتقدير الفرص، والاسترجاع، وحماية القرص المصدر.
- `src/Athar.ViewModels`: منطق الواجهة، مستقلاً عن WPF ليسهل اختباره.
- `src/Athar.App`: واجهة WPF.
- `src/Athar.Cli`: أداة سطر أوامر للاختبار والأتمتة.
- `installer/`: سكربت Inno Setup وملف الترجمة العربية.
- `docs/`: الموقع ولقطات الشاشة.
- `assets/`: الشعار والأيقونات (تُولَّد بـ `tools/make_icons.py`).
- `DESIGN.md`: قرارات التصميم وما تم التحقق منه.

## شكر

- الخط [IBM Plex Sans Arabic](https://github.com/IBM/plex) برخصة SIL Open Font License 1.1.
- الترجمة العربية لمعالج التثبيت هي الترجمة الرسمية في Inno Setup، من عمل ناصر بعزيز.

رخصة MIT · صُنع بعناية في **Elmahdi Dev** · [almhdy24.com](https://almhdy24.com)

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
2. Start Athar and press «افحص» (Scan) next to the disk.
3. Filter (type, chance, search), preview images, tick what you need.
4. «تصفّح…» (Browse) to a folder on **another disk**, then «استعد الملفات المحددة» (Recover selected).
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
