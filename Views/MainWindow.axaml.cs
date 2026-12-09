using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using RsyncUi.Models;
using RsyncUi.ViewModels;

namespace RsyncUi.Views;

public partial class MainWindow : Window
{
    private static readonly IBrush ErrorBrush = Brushes.OrangeRed;

    private List<int> _errors = [];
    private List<int> _matches = [];

    // While true the log scrolls to new output; navigating stops that until "End" is clicked or a new run starts.
    private bool _followLog = true;

    public MainWindow()
    {
        InitializeComponent();
        Title = $"rsync UI {AppInfo.Version}";

        DataContextChanged += (_, _) =>
        {
            if (DataContext is INotifyPropertyChanged vm)
            {
                vm.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(MainViewModel.Log))
                        Dispatcher.UIThread.Post(OnLogChanged, DispatcherPriority.Background);
                };
            }
        };

        // Cmd+F (Ctrl+F elsewhere) jumps to the search box.
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.F && (e.KeyModifiers.HasFlag(KeyModifiers.Meta) || e.KeyModifiers.HasFlag(KeyModifiers.Control)))
            {
                SearchBox.Focus();
                SearchBox.SelectAll();
                e.Handled = true;
            }
        };
    }

    private string LogText => LogBox.Text ?? "";

    private void OnLogChanged()
    {
        var text = LogText;
        if (text.Length == 0) _followLog = true; // a new run started

        _errors = LogSearch.FindErrorLines(text);
        _matches = LogSearch.FindAll(text, SearchBox.Text ?? "");
        UpdateErrorStatus(-1);
        UpdateSearchStatus(-1);

        if (_followLog) ScrollToEnd();
    }

    private void ScrollToEnd()
    {
        LogBox.CaretIndex = LogText.Length;
        LogBox.ScrollToLine(Math.Max(0, LogBox.GetLineCount() - 1));
    }

    /// <summary>Selects a range of the log and scrolls it into view.</summary>
    private void Reveal(int start, int length)
    {
        _followLog = false;
        LogBox.CaretIndex = start;
        LogBox.SelectionStart = start;
        LogBox.SelectionEnd = start + length;
        LogBox.ScrollToLine(LogSearch.LineIndexOf(LogText, start));
    }

    // Where navigation continues from: the current selection, or the top if nothing was selected yet.
    private int CurrentPosition =>
        LogBox.SelectionStart == LogBox.SelectionEnd && LogBox.SelectionStart == 0
            ? -1
            : Math.Min(LogBox.SelectionStart, LogBox.SelectionEnd);

    // ----- errors -----

    private void NextError_Click(object? sender, RoutedEventArgs e) =>
        GoToError(LogSearch.Next(_errors, CurrentPosition));

    private void PreviousError_Click(object? sender, RoutedEventArgs e) =>
        GoToError(LogSearch.Previous(_errors, CurrentPosition));

    private void GoToError(int index)
    {
        if (index < 0) return;
        var start = _errors[index];
        Reveal(start, LogSearch.LineLength(LogText, start));
        UpdateErrorStatus(index);
    }

    private void UpdateErrorStatus(int current)
    {
        var any = _errors.Count > 0;
        PreviousErrorButton.IsEnabled = NextErrorButton.IsEnabled = any;
        ErrorStatus.Foreground = any ? ErrorBrush : null;
        ErrorStatus.Text = !any ? "No errors"
            : current >= 0 ? $"Error {current + 1} of {_errors.Count}"
            : _errors.Count == 1 ? "1 error" : $"{_errors.Count:N0} errors";
    }

    // ----- search -----

    private void SearchBox_TextChanged(object? sender, TextChangedEventArgs e)
    {
        _matches = LogSearch.FindAll(LogText, SearchBox.Text ?? "");
        // Search as you type: show the first match at or after the current position.
        GoToMatch(LogSearch.Next(_matches, CurrentPosition - 1));
        if (_matches.Count == 0) UpdateSearchStatus(-1);
    }

    private void SearchBox_KeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter when e.KeyModifiers.HasFlag(KeyModifiers.Shift):
                PreviousMatch_Click(sender, e);
                e.Handled = true;
                break;
            case Key.Enter:
                NextMatch_Click(sender, e);
                e.Handled = true;
                break;
            case Key.Escape:
                SearchBox.Text = "";
                e.Handled = true;
                break;
        }
    }

    private void NextMatch_Click(object? sender, RoutedEventArgs e) =>
        GoToMatch(LogSearch.Next(_matches, CurrentPosition));

    private void PreviousMatch_Click(object? sender, RoutedEventArgs e) =>
        GoToMatch(LogSearch.Previous(_matches, CurrentPosition));

    private void GoToMatch(int index)
    {
        if (index < 0) return;
        Reveal(_matches[index], (SearchBox.Text ?? "").Length);
        UpdateSearchStatus(index);
    }

    private void UpdateSearchStatus(int current)
    {
        var query = SearchBox.Text ?? "";
        SearchStatus.Foreground = query.Length > 0 && _matches.Count == 0 ? ErrorBrush : null;
        SearchStatus.Text = query.Length == 0 ? ""
            : _matches.Count == 0 ? "No matches"
            : current >= 0 ? $"{current + 1} of {_matches.Count:N0}"
            : $"{_matches.Count:N0} matches";
    }

    private void FollowLog_Click(object? sender, RoutedEventArgs e)
    {
        _followLog = true;
        ScrollToEnd();
    }

    // ----- folder pickers -----

    private async void BrowseSource_Click(object? sender, RoutedEventArgs e) => await PickFolderAsync(isSource: true);

    private async void BrowseDestination_Click(object? sender, RoutedEventArgs e) => await PickFolderAsync(isSource: false);

    private async Task PickFolderAsync(bool isSource)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = isSource ? "Select source folder" : "Select destination folder",
            AllowMultiple = false,
        });

        var path = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
        if (path is null || DataContext is not MainViewModel vm) return;

        if (isSource) vm.Source = path;
        else vm.Destination = path;
    }
}
