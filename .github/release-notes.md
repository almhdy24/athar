## أثر {{VERSION}}

برنامج مجاني لاسترجاع الملفات المحذوفة على Windows، بواجهة عربية، ولا يكتب شيئاً على القرص الذي تبحث فيه.

### ماذا أنزّل؟

- **`Athar-Setup-{{VERSION}}.exe`**: برنامج التثبيت. يضيف أثر إلى قائمة ابدأ، ويمكنك إزالته لاحقاً من الإعدادات.
- **`Athar.exe`**: نسخة محمولة تعمل دون تثبيت. هي الأنسب إن كان الملف المحذوف على القرص C:، فشغّلها من فلاشة.
- **`SHA256SUMS.txt`**: بصمة كل ملف، لتتأكد أنه وصلك سليماً.

يعمل على Windows 10 (1607 فما بعده) وWindows 11، بنواة 64-بت.

### قبل أن تبدأ، اقرأ هذا

- **توقّف عن استخدام القرص** الذي حُذف منه الملف، فكل ملف جديد يُحفظ عليه قد يأخذ مكان ملفك.
- **البرنامج غير موقّع رقمياً بعد**، فقد يحذّرك Windows أو برنامج الحماية. طابِق البصمة أولاً، ثم اختر «مزيد من المعلومات» ثم «التشغيل على أي حال».
- **الاسترجاع بالأسماء والمجلدات لأقراص NTFS فقط** في هذا الإصدار. على FAT32 وexFAT (الفلاشات وبطاقات الذاكرة غالباً) يعمل الفحص العميق، فتعود الملفات بلا أسمائها.
- **لا يمكن استرجاع كل شيء.** أقراص SSD تمحو المحذوف فعلياً بعد وقت قصير، وما كُتب فوقه لا يعود. وأثر يخبرك بذلك صراحة، ولا يعطيك ملفات فارغة على أنها مسترجعة.
- **هذا إصدار مبكر.** جرّبه أولاً على فلاشة فيها ملفات لا تهمّك، قبل أن تعتمد عليه في ما يهمّك.

الشرح الكامل: [دليل الاستخدام](https://almhdy24.github.io/athar/guide.html)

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
