## أثر {{VERSION}} — استرجاع الملفات المحذوفة لنظام Windows

**التنزيل**
- `Athar-Setup-{{VERSION}}.exe` — المثبّت (عربي/إنجليزي)، يثبّت في Program Files مع اختصار في قائمة ابدأ.
- `Athar.exe` — نسخة محمولة، ملف واحد، لا تحتاج تثبيتاً (Windows 10 1607+ / 11، x64).
- `SHA256SUMS.txt` — بصمات SHA-256 للتحقق من سلامة الملفات.

**اقرأ قبل الاستخدام (بصراحة)**
- ⚠️ **غير موقّع رقمياً**: قد يحذّر SmartScreen أو مضاد الفيروسات عند التشغيل لأول مرة (البرنامج يقرأ القرص مباشرة ويتطلب صلاحيات المسؤول). تحقق من البصمة في `SHA256SUMS.txt`.
- **NTFS فقط في الإصدار 1.0** لاسترجاع الملفات بأسمائها ومجلداتها. أنظمة الملفات الأخرى (FAT32/exFAT وغيرها) يعمل عليها **الفحص العميق** فقط (استرجاع بالمحتوى، بدون أسماء أصلية).
- **لا يضمن استرجاع كل شيء**: بعد TRIM على أقراص SSD أو بعد الكتابة فوق المساحة، قد يكون الملف ضائعاً فعلاً. يعرض أثر تقديراً صادقاً للفرصة وحالة تحقق صادقة بعد الاستعادة (موثّق / غير موثّق / مشكوك فيه / فشل).
- **هذا أول إصدار**: جرّبه أولاً على بيانات غير مهمة (فلاشة تجريبية مثلاً) قبل الاعتماد عليه في بيانات حرجة.
- أثر يقرأ القرص المصدر **للقراءة فقط**، ويرفض الحفظ على نفس القرص الذي تسترجع منه.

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
- **This is the first release**: try it on non-critical data first (e.g. a test USB stick) before relying on it for important files.
- Athar opens the source disk **read-only** and refuses to save recovered files onto the disk being scanned.

Made by **Elmahdi Dev** — https://almhdy24.com · MIT License · Font: IBM Plex Sans Arabic (SIL OFL 1.1)
