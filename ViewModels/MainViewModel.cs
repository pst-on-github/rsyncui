using System.Text;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RsyncUi.Models;

namespace RsyncUi.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private const int MaxLogChars = 300_000;

    private readonly StringBuilder _pending = new();
    private readonly object _lock = new();
    private readonly DispatcherTimer _flushTimer;
    private CancellationTokenSource? _cts;
    private readonly AppSettings _settings = AppSettings.Load();

    // Overall progress. Written only from rsync's stdout reader (one thread at a time).
    private bool _dryRun;
    private int _totalFiles;
    private long _totalBytes;
    private int _filesSeen;
    private long _bytesSeen;        // sizes of the files rsync has announced so far
    private long _completedBytes;   // real run: sizes of files already finished
    private long _currentFileSize;  // real run: size of the file being copied
    private long _currentFileBytes; // real run: bytes of it copied so far

    public MainViewModel()
    {
        // rsync can print thousands of lines; collect them and update the UI in batches.
        _flushTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        _flushTimer.Tick += (_, _) => Flush();

        // Most recently used entries, kept between runs. Start with the latest ones filled in.
        SourceHistory = _settings.SourceHistory;
        DestinationHistory = _settings.DestinationHistory;
        FilterHistory = _settings.FilterHistory;
        Source = SourceHistory.FirstOrDefault() ?? "";
        Destination = DestinationHistory.FirstOrDefault() ?? "";
        Filter = FilterHistory.FirstOrDefault() ?? "";
    }

    [ObservableProperty] private IReadOnlyList<string> _sourceHistory = [];
    [ObservableProperty] private IReadOnlyList<string> _destinationHistory = [];
    [ObservableProperty] private IReadOnlyList<string> _filterHistory = [];

    private void RememberInputs()
    {
        // Replacing a ComboBox's items can clear its text, so keep the values and put them back afterwards.
        var (source, destination, filter) = (Source, Destination, Filter);

        _settings.SourceHistory = AppSettings.Push(_settings.SourceHistory, source);
        _settings.DestinationHistory = AppSettings.Push(_settings.DestinationHistory, destination);
        _settings.FilterHistory = AppSettings.Push(_settings.FilterHistory, filter);
        _settings.Save();

        SourceHistory = _settings.SourceHistory;
        DestinationHistory = _settings.DestinationHistory;
        FilterHistory = _settings.FilterHistory;
        (Source, Destination, Filter) = (source, destination, filter);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CommandPreview))]
    private string _rsyncPath = DefaultRsyncPath();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CommandPreview))]
    [NotifyCanExecuteChangedFor(nameof(PreviewCommand))]
    [NotifyCanExecuteChangedFor(nameof(SyncCommand))]
    private string _source = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CommandPreview))]
    [NotifyCanExecuteChangedFor(nameof(PreviewCommand))]
    [NotifyCanExecuteChangedFor(nameof(SyncCommand))]
    private string _destination = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CommandPreview))]
    private string _filter = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CommandPreview))]
    private bool _includeSubfolders = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CommandPreview))]
    private bool _skipMacMetadata = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CommandPreview))]
    private bool _mirror;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CommandPreview))]
    private bool _onlyNewer;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CommandPreview))]
    private bool _sizeOnly;

    [ObservableProperty] private string _log = "";
    [ObservableProperty] private string _progressText = "";
    [ObservableProperty] private double _progressValue;
    [ObservableProperty] private string _overallText = "";
    [ObservableProperty] private double _overallValue;
    [ObservableProperty] private bool _hasOverall;
    [ObservableProperty] private bool _isScanning;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PreviewCommand))]
    [NotifyCanExecuteChangedFor(nameof(SyncCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    private bool _isRunning;

    public string CommandPreview => BuildJob(dryRun: false).CommandLine;

    private static string DefaultRsyncPath()
    {
        // Prefer a Homebrew rsync (newer than the one macOS ships), fall back to the system one.
        foreach (var p in new[] { "/opt/homebrew/bin/rsync", "/usr/local/bin/rsync", "/usr/bin/rsync" })
            if (File.Exists(p)) return p;
        return "/usr/bin/rsync";
    }

    private RsyncJob BuildJob(bool dryRun) => new()
    {
        RsyncPath = RsyncPath,
        Source = ExpandHome(Source.Trim()),
        Destination = ExpandHome(Destination.Trim()),
        Filter = Filter,
        IncludeSubfolders = IncludeSubfolders,
        SkipMacMetadata = SkipMacMetadata,
        Mirror = Mirror,
        OnlyNewer = OnlyNewer,
        SizeOnly = SizeOnly,
        DryRun = dryRun,
    };

    // No shell is involved, so "~" must be expanded here or rsync would create a folder literally named "~".
    private static string ExpandHome(string path) =>
        path == "~" || path.StartsWith("~/")
            ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + path[1..]
            : path;

    private bool CanRun() =>
        !IsRunning && !string.IsNullOrWhiteSpace(Source) && !string.IsNullOrWhiteSpace(Destination);

    private bool CanCancel() => IsRunning;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task PreviewAsync() => RunAsync(dryRun: true);

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task SyncAsync() => RunAsync(dryRun: false);

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel() => _cts?.Cancel();

    private async Task RunAsync(bool dryRun)
    {
        lock (_lock) _pending.Clear();
        Log = "";
        ProgressValue = 0;
        ProgressText = "";
        OverallValue = 0;
        OverallText = "";
        HasOverall = false;
        _dryRun = dryRun;
        _totalFiles = _filesSeen = 0;
        _totalBytes = _bytesSeen = _completedBytes = _currentFileSize = _currentFileBytes = 0;

        if (!File.Exists(RsyncPath))
        {
            Append($"rsync not found at '{RsyncPath}'. Set the correct path (e.g. after 'brew install rsync').");
            Flush();
            return;
        }
        if (!Directory.Exists(ExpandHome(Source.Trim())))
        {
            Append($"Source folder not found: '{Source}'. Is the share still mounted?");
            Flush();
            return;
        }

        RememberInputs();
        var job = BuildJob(dryRun);
        Append("$ " + job.CommandLine);
        Append(dryRun ? "(preview only - nothing is changed)" : "(real run)");
        Append("Legend: >f+++++++ new file | >f..t.... only time differs | >f.s..... size differs | cd+++++++ new folder");
        Append("");

        _cts = new CancellationTokenSource();
        IsRunning = true;
        _flushTimer.Start();
        try
        {
            if (!dryRun)
            {
                // A quick dry run first tells us how much there is to do, for the overall progress bar.
                IsScanning = true;
                HasOverall = true;
                OverallText = "Counting files to transfer…";
                var sizes = await RsyncRunner.ScanAsync(job, _cts.Token);
                _totalFiles = sizes.Count;
                _totalBytes = sizes.Values.Sum();
                IsScanning = false;
                if (_cts.IsCancellationRequested)
                {
                    Append("Cancelled.");
                    ProgressText = "Cancelled.";
                    OverallText = "";
                    return;
                }
                Append($"To transfer: {_totalFiles:N0} files, {FormatBytes(_totalBytes)}");
                Append("");
                UpdateOverall();
            }

            var code = await RsyncRunner.RunAsync(job, OnLine, _cts.Token);
            var message = Describe(code, _cts.IsCancellationRequested);
            Append("");
            if (dryRun)
                Append($"Would transfer {_filesSeen:N0} files, {FormatBytes(_bytesSeen)}.");
            Append(message);
            ProgressText = message;
            if (code == 0)
            {
                ProgressValue = 100;
                if (!dryRun)
                {
                    OverallValue = 100;
                    OverallText = $"Done: {_filesSeen:N0} files, {FormatBytes(_bytesSeen)}";
                }
            }
        }
        catch (Exception ex)
        {
            Append("Error: " + ex.Message);
        }
        finally
        {
            IsScanning = false;
            _flushTimer.Stop();
            Flush();
            IsRunning = false;
            _cts.Dispose();
            _cts = null;
        }
    }

    private void OnLine(string line)
    {
        if (RsyncRunner.TryParseProgress(line, out var percent, out var bytes))
        {
            // Progress lines belong to the file announced last, but openrsync also prints some for
            // other files. Capping at the file's size keeps such lines from inflating the total.
            _currentFileBytes = Math.Min(bytes, _currentFileSize);
            var text = line.Trim();
            Dispatcher.UIThread.Post(() =>
            {
                ProgressValue = percent;
                ProgressText = text;
            });
            UpdateOverall();
            return;
        }

        if (RsyncRunner.TryParseFileItem(line, out _, out var size))
        {
            // A new file starts: the previous one is finished.
            _completedBytes += _currentFileSize;
            _currentFileSize = size;
            _currentFileBytes = 0;
            _filesSeen++;
            _bytesSeen += size;
            UpdateOverall();
        }
        Append(line);
    }

    private void UpdateOverall()
    {
        if (_dryRun) return;
        var done = _completedBytes + _currentFileBytes;
        double pct = _totalBytes > 0 ? 100.0 * done / _totalBytes
                   : _totalFiles > 0 ? 100.0 * _filesSeen / _totalFiles
                   : 100;
        pct = Math.Clamp(pct, 0, 100);
        var text = $"Overall {pct:0}%  –  file {Math.Min(_filesSeen, _totalFiles):N0} of {_totalFiles:N0}  –  {FormatBytes(Math.Min(done, _totalBytes))} of {FormatBytes(_totalBytes)}";
        Dispatcher.UIThread.Post(() =>
        {
            OverallValue = pct;
            OverallText = text;
        });
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = ["bytes", "KB", "MB", "GB", "TB"];
        double v = bytes;
        var i = 0;
        while (v >= 1024 && i < units.Length - 1) { v /= 1024; i++; }
        return i == 0 ? $"{bytes:N0} bytes" : $"{v:0.0} {units[i]}";
    }

    private static string Describe(int code, bool cancelled) => cancelled
        ? "Cancelled."
        : code switch
        {
            0 => "Finished successfully.",
            23 => "Finished, but some files could not be transferred (exit 23). Check the lines starting with '!'.",
            24 => "Finished, but some source files disappeared during the run (exit 24).",
            _ => $"rsync stopped with exit code {code}. Check the lines starting with '!'.",
        };

    private void Append(string line)
    {
        lock (_lock) _pending.AppendLine(line);
    }

    private void Flush()
    {
        string chunk;
        lock (_lock)
        {
            if (_pending.Length == 0) return;
            chunk = _pending.ToString();
            _pending.Clear();
        }

        var text = Log + chunk;
        if (text.Length > MaxLogChars)
            text = text[^MaxLogChars..];
        Log = text;
    }
}
