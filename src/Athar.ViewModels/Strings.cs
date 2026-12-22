using Athar.Core.Model;

namespace Athar.ViewModels;

/// <summary>
/// Every user-visible string lives here (Arabic now; one place to add English later).
/// Tone: calm, short, simple Modern Standard Arabic, no technical jargon.
/// </summary>
public static class Strings
{
    public const string AppName = "أثر";
    public const string Tagline = "استرجع ملفاتك المحذوفة";

    // --- rules banner (shown first, always)
    public const string RulesTitle = "قبل أن تبدأ";
    public const string Rule1 = "توقّف عن استخدام القرص الذي حُذف منه ملفك. قد تفقده نهائيًا إذا حفظت ملفًا جديدًا.";
    public const string Rule2 = "تفقّد سلة المحذوفات أولًا. لعلّ ملفك ما زال هناك.";
    public const string Rule3 = "احفظ الملفات المسترجعة على قرص آخر أو فلاشة أخرى.";

    // --- step titles
    public const string Step1 = "اختيار القرص";
    public const string Step2 = "الفحص";
    public const string Step3 = "النتائج";
    public const string Step4 = "الاسترجاع";

    public const string ChooseTitle = "أين كانت ملفاتك قبل الحذف؟";
    public const string ChooseHint = "أين كان ملفك؟ اختر القرص أو الفلاشة.";
    public const string OpenImage = "فتح نسخة القرص";
    public const string RefreshDrives = "تحديث القائمة";
    public const string CreateImage = "إنشاء نسخة من القرص";
    public const string CreateImageHint = "إذا كان القرص بطيئًا أو تالفًا، فانسخه مرة واحدة ثم افحص النسخة.";
    public const string SystemDriveNote = "هذا قرص النظام. شغّل أثر من فلاشة وتجنّب تثبيت أي برامج عليه.";
    public const string NotReadyNote = "القرص غير جاهز أو تعذّر تحديد نظام الملفات. جرّب الفحص العميق.";
    public const string DeepOnlyNote = "يتيح هذا الإصدار الفحص العميق فقط لهذا القرص.";
    public const string UnsupportedBitLocker = "القرص مقفل باستخدام BitLocker. ألغِ القفل ثم حاول مرة أخرى.";
    public const string UnsupportedReFS = "لا يدعم أثر نظام الملفات ReFS.";
    public const string ScanButton = "ابدأ الفحص";

    public const string ScanningTitle = "جارٍ فحص القرص…";
    public const string Cancel = "إلغاء";
    public const string PhaseOpening = "يفتح أثر القرص…";
    public const string PhaseIndex = "يقرأ أثر فهرس الملفات…";
    public const string PhaseAnalysing = "يفحص أثر محتوى الملفات…";
    public const string PhaseDeep = "يبحث أثر في المساحة الفارغة…";
    public const string FoundCount = "الملفات التي وجدها أثر";
    public const string Elapsed = "الوقت المنقضي";

    public const string ResultsTitle = "الملفات التي وجدها أثر";
    public const string DeepScanOffer = "لم تجد ملفك؟ جرّب الفحص العميق. يستغرق وقتًا أطول وقد يجد ملفات أخرى.";
    public const string DeepScanButton = "فحص عميق";
    public const string SearchPlaceholder = "ابحث باسم الملف أو المجلد";
    public const string ShowEverything = "إظهار الكل، حتى ملفات النظام والمعدومة";
    public const string FilterChance = "فرصة الاسترجاع";
    public const string FilterCategory = "نوع الملف";
    public const string ChanceAny = "كل الفرص عدا المعدومة";
    public const string ChanceMedium = "متوسطة أو عالية";
    public const string ChanceHigh = "عالية فقط";
    public const string SelectAllVisible = "تحديد الملفات الظاهرة";
    public const string ClearSelection = "إلغاء التحديد";
    public const string ColName = "الاسم";
    public const string ColFolder = "المجلد الأصلي";
    public const string ColSize = "الحجم";
    public const string ColDate = "آخر تعديل";
    public const string ColChance = "فرصة الاسترجاع";
    public const string NoResults = "لا توجد ملفات مطابقة";
    public const string NoResultsHint = "غيّر خيارات البحث أو اختر «إظهار الكل، حتى ملفات النظام والمعدومة» أو «فحص عميق».";
    public const string PreviewTitle = "معاينة";
    public const string PreviewNone = "انقر على صورة لمعاينتها.";
    public const string PreviewTooBig = "الصورة كبيرة جدًا ولا يمكن معاينتها.";
    public const string PreviewFailed = "تعذّرت معاينة الصورة.";
    public const string PreviewLost = "لا تتوفر معاينة لهذه الصورة.";

    public const string SaveTo = "مكان الحفظ";
    public const string Browse = "اختيار مجلد…";
    public const string RecoverButton = "استرجاع الملفات المحددة";
    public const string DestinationNone = "اختر مجلدًا على قرص آخر لحفظ ملفاتك.";
    public const string DestinationOk = "مكان الحفظ مناسب.";

    public const string RecoveringTitle = "جارٍ استرجاع الملفات…";
    public const string DoneTitle = "انتهى الاسترجاع";
    public const string DoneCancelled = "توقّف الاسترجاع. الملفات التي استرجعتها حتى الآن محفوظة.";
    public const string OpenFolder = "فتح المجلد";
    public const string OpenReport = "فتح التقرير";
    public const string NewScan = "فحص جديد";
    public const string BackToResults = "العودة إلى النتائج";
    public const string DoneVerified = "ملفات تحقّق منها أثر";
    public const string DoneUnverified = "ملفات لم يتحقّق منها أثر";
    public const string DoneSuspect = "ملفات قد تكون تالفة";
    public const string DoneFailed = "ملفات تعذّر استرجاعها";

    // --- errors
    public const string ErrAdmin = "تعذّر فتح القرص. انقر بزر الفأرة الأيمن على أيقونة أثر واختر «تشغيل كمسؤول».";
    public const string ErrBusy = "تعذّر فتح القرص لأن برنامجًا آخر يستخدمه الآن.";
    public const string ErrOpen = "تعذّر فتح القرص: ";
    public const string ErrBadDisk = "تعذّرت قراءة أجزاء كثيرة من القرص. لا تكرّر الفحص. اختر «إنشاء نسخة من القرص» أو استعن بمختص.";
    public const string ErrNtfs = "تعذّرت قراءة فهرس الملفات. جرّب الفحص العميق.";
    public const string ErrUnexpected = "واجه أثر خطأً غير متوقع: ";

    // --- file categories
    public static string CategoryName(FileCategory c) => c switch
    {
        FileCategory.Images => "صور",
        FileCategory.Documents => "مستندات",
        FileCategory.Video => "مقاطع فيديو",
        FileCategory.Audio => "ملفات صوتية",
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
        _ => "معدومة",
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
        ChanceReason.ContentVerified => "لم تشغل ملفات أخرى مكان الملف، ويبدو محتواه سليمًا.",
        ChanceReason.ResidentData => "الملف صغير، ومحتواه محفوظ بالكامل في فهرس الملفات.",
        ChanceReason.NotProbed => "لم تشغل ملفات أخرى مكان الملف. لا يمكن التحقّق من محتواه قبل استرجاعه.",
        ChanceReason.PartlyOverwritten => $"تشغل ملفات أخرى نحو {Math.Max(1, (int)Math.Round(reused * 100))}% من مساحة الملف، لذا قد يكون تالفًا.",
        ChanceReason.MostlyOverwritten => "تشغل ملفات أخرى معظم مساحة الملف. من المستبعد استرجاعه سليمًا.",
        ChanceReason.WipedContent => "لم يبقَ في مكان الملف سوى أصفار. يحدث هذا كثيرًا بعد الحذف من أقراص SSD.",
        ChanceReason.HeaderMismatch => "محتوى الملف لا يطابق نوعه. ربما حلّت بيانات أخرى محلّه.",
        ChanceReason.Unsupported => "هذا الملف مضغوط أو مشفّر باستخدام NTFS. لا يدعم هذا الإصدار استرجاعه.",
        ChanceReason.BrokenMap => "المعلومات التي تحدّد مكان الملف على القرص ناقصة أو تالفة.",
        _ => "",
    };

    public static string RecoveryStatusName(RecoveryStatus s) => s switch
    {
        RecoveryStatus.Verified => "تحقّق منه أثر",
        RecoveryStatus.Unverified => "لم يتحقّق منه أثر",
        RecoveryStatus.Suspect => "قد يكون تالفًا",
        _ => "تعذّر استرجاعه",
    };
}
