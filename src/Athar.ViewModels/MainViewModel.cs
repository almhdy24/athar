using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using Athar.Core.IO;
using Athar.Core.Model;
using Athar.Core.Ntfs;
using Athar.Core.Recovery;
using Athar.Core.Safety;
using Athar.Core.Scan;

namespace Athar.ViewModels;

/// <summary>One row of the final summary (a class, not a tuple, so WPF can bind to its properties).</summary>
public sealed record SummaryLine(string Label, int Count);

public enum Step { ChooseSource, Scanning, Results, Recovering, Done }

/// <summary>The whole application state machine. No UI types; everything external goes through <see cref="IPlatform"/>.</summary>
public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly IPlatform _platform;
    private readonly object _incomingGate = new();
    private readonly List<RecoverableItem> _incoming = new();
    private readonly Stopwatch _clock = new();

    private ScanSession? _session;
    private SourceIdentity? _identity;
    private CancellationTokenSource? _cts;
    private int _previewVersion;

    private Step _step = Step.ChooseSource;
    private DriveViewModel? _selectedDrive;
    private string? _error;
    private double _fraction;
    private string _phaseText = "";
    private long _found;
    private string _elapsed = "00:00";
    private bool _deepRunning;
    private bool _deepDone;
    private string _destination = "";
    private string _destinationMessage = Strings.DestinationNone;
    private bool _destinationOk;
    private GuardResult? _locationCheck;
    private int _recDone, _recTotal;
    private string _recName = "";
    private RecoveryResult? _result;
    private byte[]? _previewData;
    private string _previewMessage = Strings.PreviewNone;
    private string _sourceTitle = "";

    public MainViewModel(IPlatform platform)
    {
        _platform = platform;
        Results = new ResultsViewModel();
        Results.SelectionChanged += () => { RevalidateSpace(); RaiseCommands(); };
        Results.PropertyChanged += OnResultsChanged;

        RefreshDrivesCommand = new RelayCommand(RefreshDrives);
        ScanDriveCommand = new RelayCommand(p => _ = ScanDriveAsync(p as DriveViewModel ?? SelectedDrive),
            p => Step == Step.ChooseSource && (p as DriveViewModel ?? SelectedDrive)?.Supported == true);
        OpenImageCommand = new RelayCommand(() => _ = OpenImageAsync(), () => Step == Step.ChooseSource);
        CreateImageCommand = new RelayCommand(() => _ = CreateImageAsync(), () => Step == Step.ChooseSource && SelectedDrive?.Supported == true);
        CancelCommand = new RelayCommand(() => _cts?.Cancel(), () => Step is Step.Scanning or Step.Recovering || DeepRunning);
        DeepScanCommand = new RelayCommand(() => _ = DeepScanAsync(), () => Step == Step.Results && !DeepRunning && _session != null);
        BrowseDestinationCommand = new RelayCommand(BrowseDestination, () => Step == Step.Results);
        RecoverCommand = new RelayCommand(() => _ = RecoverAsync(), () => CanRecover);
        SelectAllCommand = new RelayCommand(() => Results.SelectAllVisible(), () => Step == Step.Results);
        ClearSelectionCommand = new RelayCommand(() => Results.ClearSelection(), () => Step == Step.Results);
        NewScanCommand = new RelayCommand(NewScan);
        BackToResultsCommand = new RelayCommand(() => Step = Step.Results);
        OpenFolderCommand = new RelayCommand(() => { if (_result != null) _platform.OpenInShell(_result.RootFolder); }, () => _result != null);
        OpenReportCommand = new RelayCommand(() => { if (_result?.ReportPath != null) _platform.OpenInShell(_result.ReportPath); }, () => _result?.ReportPath != null);

        RefreshDrives();
    }

    public ResultsViewModel Results { get; }
    public ObservableCollection<DriveViewModel> Drives { get; } = new();

    public RelayCommand RefreshDrivesCommand { get; }
    public RelayCommand ScanDriveCommand { get; }
    public RelayCommand OpenImageCommand { get; }
    public RelayCommand CreateImageCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand DeepScanCommand { get; }
    public RelayCommand BrowseDestinationCommand { get; }
    public RelayCommand RecoverCommand { get; }
    public RelayCommand SelectAllCommand { get; }
    public RelayCommand ClearSelectionCommand { get; }
    public RelayCommand NewScanCommand { get; }
    public RelayCommand BackToResultsCommand { get; }
    public RelayCommand OpenFolderCommand { get; }
    public RelayCommand OpenReportCommand { get; }

    // ------------------------------------------------------------------ bindable state

    public Step Step
    {
        get => _step;
        private set { if (Set(ref _step, value)) { Raise(nameof(StepNumber)); RaiseCommands(); } }
    }

    /// <summary>1..4 for the wizard header (Done counts as step 4).</summary>
    public int StepNumber => Step switch { Step.ChooseSource => 1, Step.Scanning => 2, Step.Results => 3, _ => 4 };

    public DriveViewModel? SelectedDrive { get => _selectedDrive; set { if (Set(ref _selectedDrive, value)) RaiseCommands(); } }
    public string? ErrorMessage { get => _error; private set { if (Set(ref _error, value)) Raise(nameof(HasError)); } }
    public bool HasError => !string.IsNullOrEmpty(_error);
    public string SourceTitle { get => _sourceTitle; private set => Set(ref _sourceTitle, value); }

    public double ScanFraction { get => _fraction; private set => Set(ref _fraction, value); }
    public string PhaseText { get => _phaseText; private set => Set(ref _phaseText, value); }
    public long ItemsFound { get => _found; private set => Set(ref _found, value); }
    public string ElapsedText { get => _elapsed; private set => Set(ref _elapsed, value); }
    public bool DeepRunning { get => _deepRunning; private set { if (Set(ref _deepRunning, value)) RaiseCommands(); } }
    public bool DeepDone { get => _deepDone; private set => Set(ref _deepDone, value); }
    /// <summary>The deep scan is offered when the quick scan is done and the user may not have found the file.</summary>
    public bool ShowDeepOffer => Step == Step.Results && !DeepRunning && !DeepDone;

    public string Destination { get => _destination; private set => Set(ref _destination, value); }
    public string DestinationMessage { get => _destinationMessage; private set => Set(ref _destinationMessage, value); }
    public bool DestinationOk { get => _destinationOk; private set { if (Set(ref _destinationOk, value)) RaiseCommands(); } }
    public bool CanRecover => Step == Step.Results && DestinationOk && Results.SelectedCount > 0;

    public int RecoveryDone { get => _recDone; private set { if (Set(ref _recDone, value)) Raise(nameof(RecoveryFraction)); } }
    public int RecoveryTotal { get => _recTotal; private set { if (Set(ref _recTotal, value)) Raise(nameof(RecoveryFraction)); } }
    public double RecoveryFraction => _recTotal == 0 ? 0 : (double)_recDone / _recTotal;
    public string RecoveringName { get => _recName; private set => Set(ref _recName, value); }

    public RecoveryResult? Result { get => _result; private set { if (Set(ref _result, value)) { Raise(nameof(Summary)); RaiseCommands(); } } }
    public IReadOnlyList<SummaryLine> Summary => _result == null
        ? Array.Empty<SummaryLine>()
        : new[]
        {
            new SummaryLine(Strings.DoneVerified, _result.Count(RecoveryStatus.Verified)),
            new SummaryLine(Strings.DoneUnverified, _result.Count(RecoveryStatus.Unverified)),
            new SummaryLine(Strings.DoneSuspect, _result.Count(RecoveryStatus.Suspect)),
            new SummaryLine(Strings.DoneFailed, _result.Count(RecoveryStatus.Failed)),
        };

    public byte[]? PreviewData { get => _previewData; private set => Set(ref _previewData, value); }
    public string PreviewMessage { get => _previewMessage; private set => Set(ref _previewMessage, value); }

    // ------------------------------------------------------------------ drives

    public void RefreshDrives()
    {
        Drives.Clear();
        foreach (var d in _platform.ListDrives()) Drives.Add(new DriveViewModel(d));
        SelectedDrive = Drives.FirstOrDefault(d => !d.Entry.IsSystem && d.Supported) ?? Drives.FirstOrDefault(d => d.Supported);
    }

    private void RaiseCommands()
    {
        foreach (var c in new[] { ScanDriveCommand, OpenImageCommand, CreateImageCommand, CancelCommand, DeepScanCommand,
                     BrowseDestinationCommand, RecoverCommand, SelectAllCommand, ClearSelectionCommand, OpenFolderCommand, OpenReportCommand })
            c.RaiseCanExecuteChanged();
        Raise(nameof(CanRecover));
        Raise(nameof(ShowDeepOffer));
    }

    // ------------------------------------------------------------------ scanning

    private Task ScanDriveAsync(DriveViewModel? drive)
    {
        if (drive == null) return Task.CompletedTask;
        SelectedDrive = drive;
        return StartScanAsync(() => _platform.OpenDrive(drive.Root), new SourceIdentity(drive.Root), drive.Title);
    }

    private Task OpenImageAsync()
    {
        string? path = _platform.PickImageFile();
        if (string.IsNullOrEmpty(path)) return Task.CompletedTask;
        return StartScanAsync(() => _platform.OpenImage(path), null, Path.GetFileName(path));
    }

    private async Task StartScanAsync(Func<IBlockSource> open, SourceIdentity? identity, string title)
    {
        DisposeSession();
        Results.Clear();
        lock (_incomingGate) _incoming.Clear();
        ErrorMessage = null;
        DeepDone = false;
        DeepRunning = false;
        Destination = "";
        _locationCheck = null;
        DestinationOk = false;
        DestinationMessage = Strings.DestinationNone;
        _identity = identity;
        SourceTitle = title;
        ScanFraction = 0;
        ItemsFound = 0;
        PhaseText = Strings.PhaseOpening;
        ElapsedText = "00:00";
        Step = Step.Scanning;

        _cts = new CancellationTokenSource();
        CancellationToken ct = _cts.Token;
        var progress = new Progress<ScanProgress>(OnScanProgress);
        _clock.Restart();
        IBlockSource? source = null;
        try
        {
            ScanSession session = await Task.Run(() =>
            {
                source = open();
                var s = ScanSession.Open(source);
                s.ItemsAdded += Enqueue;
                s.QuickScan(progress, ct);
                if (s.Volume == null) s.DeepScan(progress, ct); // not NTFS: the deep scan is all there is
                return s;
            }, ct);
            _session = session;
            if (session.Volume == null) DeepDone = true;
            FlushIncoming();
            Step = Step.Results;
        }
        catch (OperationCanceledException)
        {
            source?.Dispose();
            Results.Clear();
            Step = Step.ChooseSource;
        }
        catch (Exception ex)
        {
            source?.Dispose();
            Results.Clear();
            ErrorMessage = MapError(ex);
            Step = Step.ChooseSource;
        }
        finally { _clock.Stop(); }
    }

    private void Enqueue(IReadOnlyList<RecoverableItem> batch)
    {
        lock (_incomingGate) _incoming.AddRange(batch);
    }

    /// <summary>Moves items produced on the scanning thread into the results list (on the UI context).</summary>
    public void FlushIncoming()
    {
        List<RecoverableItem> take;
        lock (_incomingGate)
        {
            if (_incoming.Count == 0) return;
            take = new List<RecoverableItem>(_incoming);
            _incoming.Clear();
        }
        Results.AddRange(take);
    }

    private void OnScanProgress(ScanProgress p)
    {
        ScanFraction = p.Fraction;
        ItemsFound = Math.Max(ItemsFound, p.ItemsFound);
        PhaseText = p.Phase switch
        {
            ScanPhase.ReadingIndex => Strings.PhaseIndex,
            ScanPhase.Analysing => Strings.PhaseAnalysing,
            ScanPhase.DeepScan => Strings.PhaseDeep,
            ScanPhase.Opening => Strings.PhaseOpening,
            _ => PhaseText,
        };
        ElapsedText = Format.Duration(_clock.Elapsed);
        FlushIncoming();
    }

    private async Task DeepScanAsync()
    {
        if (_session == null || DeepRunning) return;
        ErrorMessage = null;
        DeepRunning = true;
        ScanFraction = 0;
        PhaseText = Strings.PhaseDeep;
        _cts = new CancellationTokenSource();
        CancellationToken ct = _cts.Token;
        var progress = new Progress<ScanProgress>(OnScanProgress);
        ScanSession session = _session;
        _clock.Restart();
        try
        {
            await Task.Run(() => session.DeepScan(progress, ct), ct);
            DeepDone = true;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ErrorMessage = MapError(ex); }
        finally
        {
            _clock.Stop();
            FlushIncoming();
            DeepRunning = false;
            RaiseCommands();
        }
    }

    // ------------------------------------------------------------------ imaging

    private async Task CreateImageAsync()
    {
        DriveViewModel? drive = SelectedDrive;
        if (drive == null) return;
        string? path = _platform.PickSaveImagePath();
        if (string.IsNullOrEmpty(path)) return;

        ErrorMessage = null;
        SourceTitle = drive.Title;
        ScanFraction = 0;
        PhaseText = Strings.CreateImage;
        ElapsedText = "00:00";
        Step = Step.Scanning;
        _cts = new CancellationTokenSource();
        CancellationToken ct = _cts.Token;
        var progress = new Progress<double>(f => { ScanFraction = f; ElapsedText = Format.Duration(_clock.Elapsed); });
        _clock.Restart();
        try
        {
            ImageResult r = await Task.Run(() =>
            {
                using IBlockSource src = _platform.OpenDrive(drive.Root);
                return DiskImager.Create(src, path, new SourceIdentity(drive.Root), progress, ct);
            }, ct);
            ErrorMessage = r.Aborted
                ? Strings.ErrBadDisk
                : $"تم إنشاء النسخة: {path}" + (r.BadSectors > 0 ? $" (قطاعات تالفة تم تخطيها: {r.BadSectors})" : "");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ErrorMessage = MapError(ex); }
        finally { _clock.Stop(); Step = Step.ChooseSource; }
    }

    // ------------------------------------------------------------------ destination & recovery

    private void BrowseDestination()
    {
        string? folder = _platform.PickFolder();
        if (string.IsNullOrEmpty(folder)) return;
        Destination = folder;
        // location rules (volume, writable): checked once per choice; free space is re-checked as the selection changes
        _locationCheck = DestinationGuard.Check(folder, _identity, 0);
        RevalidateSpace();
    }

    private void RevalidateSpace()
    {
        if (_locationCheck == null) { DestinationOk = false; return; }
        if (!_locationCheck.Allowed)
        {
            DestinationMessage = _locationCheck.Message;
            DestinationOk = false;
            return;
        }
        long need = Results.SelectedBytes;
        long? free = DestinationGuard.FreeSpace(DestinationGuard.NearestExisting(Destination));
        if (free is long f && need > 0 && f < need + need / 20)
        {
            DestinationMessage = $"المساحة المتاحة ({Format.Size(f)}) لا تكفي للملفات المحددة ({Format.Size(need)}).";
            DestinationOk = false;
            return;
        }
        DestinationMessage = Strings.DestinationOk;
        DestinationOk = true;
    }

    private async Task RecoverAsync()
    {
        if (_session == null || !CanRecover) return;
        List<RecoverableItem> items = Results.SelectedItems();
        ErrorMessage = null;
        RecoveryTotal = items.Count;
        RecoveryDone = 0;
        RecoveringName = "";
        Step = Step.Recovering;
        _cts = new CancellationTokenSource();
        CancellationToken ct = _cts.Token;
        var progress = new Progress<RecoveryProgress>(p => { RecoveryDone = p.Done; RecoveryTotal = p.Total; RecoveringName = p.CurrentName; });
        ScanSession session = _session;
        string dest = Destination;
        SourceIdentity? id = _identity;
        try
        {
            RecoveryResult r = await Task.Run(() =>
                new Recoverer(session).Recover(items, new RecoveryOptions { Destination = dest, Source = id }, progress, ct), CancellationToken.None);
            Result = r;
            Step = Step.Done;
        }
        catch (DestinationRefusedException ex)
        {
            ErrorMessage = ex.Message;
            Step = Step.Results;
        }
        catch (Exception ex)
        {
            ErrorMessage = MapError(ex);
            Step = Step.Results;
        }
    }

    // ------------------------------------------------------------------ preview

    private void OnResultsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ResultsViewModel.Focused)) _ = LoadPreviewAsync(Results.Focused);
        if (e.PropertyName is nameof(ResultsViewModel.SelectedCount)) RaiseCommands();
    }

    private static readonly HashSet<string> PreviewExt = new() { "jpg", "jpeg", "png", "bmp", "gif" };
    private const long PreviewMaxBytes = 20 * 1024 * 1024;

    private async Task LoadPreviewAsync(SelectableItem? s)
    {
        int version = Interlocked.Increment(ref _previewVersion);
        PreviewData = null;
        if (s == null || _session == null || !PreviewExt.Contains(s.Item.Extension)) { PreviewMessage = Strings.PreviewNone; return; }
        if (s.Item.Chance == Chance.Lost) { PreviewMessage = Strings.PreviewLost; return; }
        if (s.Item.Size > PreviewMaxBytes) { PreviewMessage = Strings.PreviewTooBig; return; }

        IBlockSource src = _session.Source;
        RecoverableItem item = s.Item;
        try
        {
            byte[]? data = await Task.Run(() => ItemData.ReadAll(src, item, PreviewMaxBytes));
            if (version != Volatile.Read(ref _previewVersion)) return; // the user moved on
            PreviewData = data;
            PreviewMessage = data == null ? Strings.PreviewFailed : "";
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            if (version == Volatile.Read(ref _previewVersion)) PreviewMessage = Strings.PreviewFailed;
        }
    }

    // ------------------------------------------------------------------ lifecycle

    private void NewScan()
    {
        _cts?.Cancel();
        DisposeSession();
        Results.Clear();
        Result = null;
        ErrorMessage = null;
        Step = Step.ChooseSource;
        RefreshDrives();
    }

    private void DisposeSession()
    {
        if (_session != null) { _session.ItemsAdded -= Enqueue; _session.Dispose(); _session = null; }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        DisposeSession();
    }

    public static string MapError(Exception ex) => ex switch
    {
        Win32Exception { NativeErrorCode: 5 } => Strings.ErrAdmin,
        UnauthorizedAccessException => Strings.ErrAdmin,
        Win32Exception { NativeErrorCode: 32 } => Strings.ErrBusy,
        Win32Exception w => Strings.ErrOpen + w.Message,
        DiskUnreadableException => Strings.ErrBadDisk,
        NtfsException => Strings.ErrNtfs,
        DestinationRefusedException d => d.Message,
        IOException io => Strings.ErrOpen + io.Message,
        _ => Strings.ErrUnexpected + ex.Message,
    };
}
