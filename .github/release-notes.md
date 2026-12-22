## أثر {{VERSION}}

أثر برنامج مجاني بواجهة عربية يساعدك على استرجاع ملفاتك المحذوفة على Windows. يفتح القرص للقراءة فقط، فلا يكتب عليه شيئًا.

### أيّ ملف أنزّل؟

- **`Athar-Setup-{{VERSION}}.exe`** يثبّت أثر ويضيفه إلى قائمة ابدأ. يمكنك إزالته لاحقًا من الإعدادات.
- **`Athar.exe`** هو النسخة المحمولة التي تعمل دون تثبيت. إذا حذفت ملفك من القرص C:، فشغّل هذه النسخة من فلاشة.
- **`SHA256SUMS.txt`** يحتوي على بصمة كل ملف لتتأكد من أن ما نزّلته يطابق النسخة المنشورة.

يعمل أثر على Windows 10 (الإصدار 1607 أو أحدث) وWindows 11 بمعمارية 64 بت.

### قبل أن تبدأ

- **توقّف عن استخدام القرص الذي حُذف منه ملفك.** قد يحلّ أي ملف جديد مكانه، فتفقده نهائيًا.
- **أثر غير موقّع رقميًا بعد.** قد يظهر تحذير من برنامج الحماية. تحقّق من بصمة الملف أولًا. إذا حذّرك Windows، فاختر «مزيد من المعلومات» ثم «التشغيل على أي حال».
- **يمكن استرجاع الملفات بأسمائها ومجلداتها الأصلية على أقراص NTFS فقط.** على أقراص FAT32 وexFAT، الشائعة في الفلاشات وبطاقات الذاكرة، يقتصر هذا الإصدار على الفحص العميق. وتُحفظ الملفات دون أسمائها الأصلية.
- **استرجاع الملفات غير مضمون.** قد يمحو قرص SSD بيانات الملف بعد حذفه بوقت قصير. إذا مُحيت البيانات أو حلّت محلّها بيانات أخرى، فلا يمكن استرجاعها. يوضّح أثر ذلك في النتائج، ولا يعرض ملفًا فارغًا على أنه استُرجع بنجاح.
- **هذا إصدار مبكر.** قبل أن تعتمد عليه لاسترجاع ملفاتك المهمة، جرّبه على فلاشة فيها ملفات يمكنك الاستغناء عنها.

ستجد الخطوات بالتفصيل في [دليل الاستخدام](https://almhdy24.github.io/athar/guide.html).

---

## Athar {{VERSION}} — deleted-file recovery for Windows

**Downloads**
- `Athar-Setup-{{VERSION}}.exe` — installer (Arabic/English), per-machine install to Program Files with a Start Menu shortcut.
- `Athar.exe` — portable single-file build, no install needed (Windows 10 1607+ / 11, x64).
- `SHA256SUMS.txt` — SHA-256 checksums of both files.

**Please read (honest limitations)**
- ⚠️ **Unsigned**: Windows SmartScreen and antivirus software may warn on first run (the tool reads raw disks and requires administrator rights). Verify the files against `SHA256SUMS.txt`.
- **NTFS only in v1.0** for recovery with original names and folders. Other file systems (FAT32/exFAT, etc.) get the **deep scan** only (content-based carving, no original names).
- **Not guaranteed to recover everything**: after TRIM on SSDs, or once the space has been overwritten, a file may truly be gone. Athar shows an evidence-based chance rating and an honest post-recovery verification status (Verified / Unverified / Suspect / Failed).
- **Early release**: try it on non-critical data first (e.g. a test USB stick) before relying on it for important files.
- Athar opens the source disk **read-only** and refuses to save recovered files onto the disk being scanned.

Made by **Elmahdi Dev** — https://almhdy24.com · MIT License · Font: IBM Plex Sans Arabic (SIL OFL 1.1)
