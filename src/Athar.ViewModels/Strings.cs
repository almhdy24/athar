using Athar.Core.Model;

namespace Athar.ViewModels;

/// <summary>
/// Every user-visible string lives here (Arabic now; one place to add English later).
/// Tone: calm, short, simple Modern Standard Arabic, no technical jargon.
/// </summary>
public static class Strings
{
    public const string AppName = "أثر";
    public const string Tagline = "استرجع ملفاتك المحذوفة بأمان";

    // --- rules banner (shown first, always)
    public const string RulesTitle = "قبل أن تبدأ";
    public const string Rule1 = "توقّف عن استخدام القرص الذي حُذف منه الملف؛ كل عملية كتابة قد تمحو ملفك نهائياً.";
    public const string Rule2 = "افتح سلة المحذوفات أولاً؛ قد يكون ملفك هناك.";
    public const string Rule3 = "احفظ الملفات المستردة على قرص آخر أو فلاشة، وليس على نفس القرص.";

    // --- step titles
    public const string Step1 = "اختر المكان";
    public const string Step2 = "الفحص";
    public const string Step3 = "النتائج";
    public const string Step4 = "الاستعادة";

    public const string ChooseTitle = "من أين حُذفت ملفاتك؟";
    public const string ChooseHint = "اختر القرص أو الفلاشة التي كان الملف عليها.";
    public const string OpenImage = "فتح ملف صورة قرص";
    public const string RefreshDrives = "تحديث القائمة";
    public const string CreateImage = "نسخ القرص إلى ملف أولاً";
    public const string CreateImageHint = "للأقراص التالفة أو البطيئة: انسخها مرة واحدة ثم افحص النسخة.";
    public const string SystemDriveNote = "قرص النظام: الأفضل تشغيل أثر من فلاشة، وتجنّب أي تثبيت برامج.";
    public const string NotReadyNote = "القرص غير جاهز أو نظام ملفاته غير معروف. يمكن تجربة الفحص العميق.";
    public const string DeepOnlyNote = "هذا النوع من الأقراص يدعم الفحص العميق فقط في هذا الإصدار.";
    public const string UnsupportedBitLocker = "القرص مشفّر بـ BitLocker. افتح قفله أولاً ثم أعد المحاولة.";
    public const string UnsupportedReFS = "نظام الملفات ReFS غير مدعوم.";
    public const string ScanButton = "ابدأ الفحص";

    public const string ScanningTitle = "جارٍ الفحص…";
    public const string Cancel = "إلغاء";
    public const string PhaseOpening = "أفتح القرص";
    public const string PhaseIndex = "أقرأ فهرس الملفات";
    public const string PhaseAnalysing = "أتحقق من محتوى الملفات";
    public const string PhaseDeep = "أحلّل المساحة الفارغة";
    public const string FoundCount = "عدد الملفات التي وُجدت";
    public const string Elapsed = "الوقت";

    public const string ResultsTitle = "الملفات التي يمكن استرجاعها";
    public const string DeepScanOffer = "لم تجد ملفك؟ جرّب الفحص العميق (أبطأ، لكنه يجد ما لا يجده الفحص السريع).";
    public const string DeepScanButton = "فحص عميق";
    public const string SearchPlaceholder = "ابحث باسم الملف";
    public const string ShowEverything = "إظهار كل شيء (ملفات النظام والملفات الضائعة)";
    public const string FilterChance = "فرصة الاستعادة";
    public const string FilterCategory = "النوع";
    public const string ChanceAny = "الكل (ما عدا الضائعة)";
    public const string ChanceMedium = "متوسطة أو أعلى";
    public const string ChanceHigh = "عالية فقط";
    public const string SelectAllVisible = "تحديد كل الظاهر";
    public const string ClearSelection = "إلغاء التحديد";
    public const string ColName = "الاسم";
    public const string ColFolder = "المجلد الأصلي";
    public const string ColSize = "الحجم";
    public const string ColDate = "آخر تعديل";
    public const string ColChance = "الفرصة";
    public const string NoResults = "لا توجد ملفات بهذه الشروط.";
    public const string NoResultsHint = "غيّر الفلاتر، أو جرّب الفحص العميق.";
    public const string PreviewTitle = "معاينة";
    public const string PreviewNone = "اختر صورة لمعاينتها.";
    public const string PreviewTooBig = "الصورة كبيرة جداً للمعاينة.";
    public const string PreviewFailed = "تعذّرت المعاينة.";
    public const string PreviewLost = "لا يمكن معاينة ملف ضائع.";

    public const string SaveTo = "احفظ الملفات في";
    public const string Browse = "اختيار مجلد…";
    public const string RecoverButton = "استرجع الملفات المحددة";
    public const string DestinationNone = "اختر مجلداً على قرص آخر.";
    public const string DestinationOk = "مكان الحفظ مناسب.";

    public const string RecoveringTitle = "جارٍ استرجاع الملفات…";
    public const string DoneTitle = "انتهت الاستعادة";
    public const string DoneCancelled = "تم إيقاف الاستعادة. الملفات التي اكتملت محفوظة.";
    public const string OpenFolder = "فتح المجلد";
    public const string OpenReport = "فتح التقرير";
    public const string NewScan = "فحص جديد";
    public const string BackToResults = "الرجوع إلى النتائج";
    public const string DoneVerified = "تم التحقق منها";
    public const string DoneUnverified = "بدون تحقق (افتحها وتأكد)";
    public const string DoneSuspect = "مشكوك فيها (قد تكون تالفة)";
    public const string DoneFailed = "فشلت";

    // --- errors
    public const string ErrAdmin = "لا يمكن فتح القرص. شغّل البرنامج كمسؤول (انقر بالزر الأيمن ثم «تشغيل كمسؤول»).";
    public const string ErrBusy = "القرص مستخدم من برنامج آخر ولا يمكن فتحه الآن.";
    public const string ErrOpen = "تعذّر فتح القرص: ";
    public const string ErrBadDisk = "القرص لا يُقرأ جيداً (قطاعات تالفة كثيرة). لا تكرّر الفحص؛ استخدم «نسخ القرص إلى ملف أولاً» أو اعرض القرص على مختص.";
    public const string ErrNtfs = "تعذّرت قراءة فهرس الملفات. يمكن تجربة الفحص العميق.";
    public const string ErrUnexpected = "حدث خطأ غير متوقع: ";

    // --- file categories
    public static string CategoryName(FileCategory c) => c switch
    {
        FileCategory.Images => "صور",
        FileCategory.Documents => "مستندات",
        FileCategory.Video => "فيديو",
        FileCategory.Audio => "صوتيات",
        FileCategory.Archives => "ملفات مضغوطة",
        _ => "أخرى",
    };

    public static string CategoryAll => "الكل";

    // --- chance
    public static string ChanceName(Chance c) => c switch
    {
        Chance.High => "عالية",
        Chance.Medium => "متوسطة",
        Chance.Low => "ضعيفة",
        _ => "ضائع",
    };

    /// <summary>A shape as well as a colour, so the rating never depends on colour alone.</summary>
    public static string ChanceGlyph(Chance c) => c switch
    {
        Chance.High => "●",
        Chance.Medium => "◐",
        Chance.Low => "▲",
        _ => "✕",
    };

    public static string ReasonText(ChanceReason r, double reused) => r switch
    {
        ChanceReason.ContentVerified => "المساحة فارغة ومحتوى الملف يبدو سليماً.",
        ChanceReason.ResidentData => "الملف صغير ومحتواه محفوظ داخل فهرس الملفات.",
        ChanceReason.NotProbed => "المساحة فارغة، لكن لا يمكن التأكد من المحتوى قبل الاستعادة.",
        ChanceReason.PartlyOverwritten => $"حوالي {Math.Max(1, (int)Math.Round(reused * 100))}% من مساحة الملف استُخدمت لملفات أخرى؛ قد يكون تالفاً.",
        ChanceReason.MostlyOverwritten => "معظم مساحة الملف استُخدمت لملفات أخرى؛ الأرجح أنه ضاع.",
        ChanceReason.WipedContent => "مكان الملف ممسوح بالأصفار؛ هذا شائع في أقراص SSD بعد الحذف.",
        ChanceReason.HeaderMismatch => "محتوى الملف لا يطابق نوعه؛ غالباً كُتبت عليه بيانات أخرى.",
        ChanceReason.Unsupported => "الملف مضغوط أو مشفّر بنظام NTFS، وهذا غير مدعوم في هذا الإصدار.",
        ChanceReason.BrokenMap => "خريطة مواقع الملف على القرص تالفة أو ناقصة.",
        _ => "",
    };

    public static string RecoveryStatusName(RecoveryStatus s) => s switch
    {
        RecoveryStatus.Verified => "تم التحقق",
        RecoveryStatus.Unverified => "بدون تحقق",
        RecoveryStatus.Suspect => "مشكوك فيه",
        _ => "فشل",
    };
}
