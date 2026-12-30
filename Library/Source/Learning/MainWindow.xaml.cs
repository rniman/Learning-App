using Microsoft.Win32;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Learning;

public partial class MainWindow : Window
{
    private readonly ShelfViewModel _shelf;
    private CourseFolder? _firstClick;
    private CancellationTokenSource? _starting;

    public MainWindow() : this(new ShelfViewModel(
        new CourseCatalog(CourseCatalog.ResolveRoot(AppContext.BaseDirectory)), OpenFolder))
    {
    }

    public MainWindow(ShelfViewModel shelf, bool? dark = null)
    {
        _shelf = shelf;
        InitializeComponent();
        ApplyTheme(dark);
        DataContext = shelf;
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        _shelf.PropertyChanged += ShelfChanged;
        Closed += (_, _) =>
        {
            _shelf.PropertyChanged -= ShelfChanged;
            _starting?.Cancel();
        };
        LayoutRoot.SizeChanged += (_, _) => ArrangeShelf();
        ShelfPane.SizeChanged += (_, _) =>
        {
            RefreshLabel.Visibility = ShelfPane.ActualWidth < 490 ? Visibility.Collapsed : Visibility.Visible;
            AddLabel.Visibility = ShelfPane.ActualWidth < 400 ? Visibility.Collapsed : Visibility.Visible;
        };
        ArrangeShelf();
    }

    private static void OpenFolder(string path)
    {
        using var explorer = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_shelf.Lesson?.TrySave() == false && !ConfirmDiscard())
            e.Cancel = true;
        base.OnClosing(e);
    }

    private bool ConfirmDiscard() => MessageBox.Show(this,
        "저장하지 못한 입력 내용이 사라집니다. 메모를 복사하려면 취소하세요.\n\n저장하지 않은 변경을 버릴까요?",
        "메모 확인", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) == MessageBoxResult.OK;

    private void ReloadMemo(object sender, RoutedEventArgs e)
    {
        if (_shelf.Lesson is { } lesson && (!lesson.IsDirty || ConfirmDiscard()))
            lesson.Reload();
    }

    private void RetryMemo(object sender, RoutedEventArgs e) => _shelf.Lesson?.TrySave();
    private void CopyMemo(object sender, RoutedEventArgs e) => _shelf.Lesson?.Copy(Clipboard.SetText, memo: true);
    private void CopyPrompt(object sender, RoutedEventArgs e) => _shelf.Lesson?.Copy(Clipboard.SetText, memo: false);

    private void ShowPreview(object sender, RoutedEventArgs e)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (PromptPreview.IsExpanded) PromptPreview.BringIntoView();
        }, DispatcherPriority.Loaded);
    }

    private async void StartLesson(object sender, RoutedEventArgs e)
    {
        if (_shelf.Lesson is not { } lesson || !StartButton.IsEnabled) return;
        var settings = _shelf.Settings;
        using var starting = new CancellationTokenSource();
        _starting = starting;
        StartButton.IsEnabled = false;
        try
        {
            var launched = await lesson.StartAsync(request =>
                CodexConnection.Detect(settings.CliPath).LaunchAsync(request, settings.PrefillPrompt, starting.Token));
            if (launched && settings.MinimizeAfterLaunch && lesson == _shelf.Lesson && IsVisible)
                WindowState = WindowState.Minimized;
        }
        catch (OperationCanceledException) when (starting.IsCancellationRequested) { }
        finally
        {
            _starting = null;
            StartButton.IsEnabled = true;
        }
    }

    private void ShowSettings(object sender, RoutedEventArgs e)
    {
        if (new SettingsDialog(this, _shelf).ShowDialog() == true) ApplyTheme();
    }

    private void ApplyTheme(bool? dark = null)
    {
        dark ??= _shelf.Settings.Theme switch
        {
            AppTheme.Dark => true,
            AppTheme.Light => false,
            _ => UsesDarkTheme()
        };
        var theme = dark.Value ? "Dark" : "Light";
        Resources.MergedDictionaries[0] = new ResourceDictionary
        {
            Source = new Uri($"/Learning;component/{theme}.xaml", UriKind.Relative)
        };
    }

    private static bool UsesDarkTheme()
    {
        try
        {
            return Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1) is 0;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
        {
            return false;
        }
    }

    private void ShelfChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (null or nameof(ShelfViewModel.SelectedCourse))) return;
        _starting?.Cancel();
        ArrangeShelf();
        PromptPreview.IsExpanded = false;
        DetailsScroll.ScrollToHome();
        if (_shelf.SelectedCourse is { } selection)
        {
            Dispatcher.InvokeAsync(() =>
            {
                if (CourseList.ItemContainerGenerator.ContainerFromItem(selection) is FrameworkElement item)
                    item.BringIntoView();
            }, DispatcherPriority.Loaded);
        }
    }

    private void ArrangeShelf()
    {
        bool stacked = LayoutRoot.ActualWidth < 760;
        bool open = _shelf.HasSelection;
        var sideWidth = Math.Clamp(LayoutRoot.ActualWidth * 0.39, 340, 450);
        SideColumn.Width = new GridLength(open && !stacked ? sideWidth : 0);
        BottomRow.Height = open && stacked ? new GridLength(1.15, GridUnitType.Star) : new GridLength(0);
        ShelfPane.Margin = open && stacked ? new Thickness(12, 12, 12, 6) : new Thickness(22, 26, 22, 16);
        Summary.Visibility = open && stacked ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetRow(DetailsPane, stacked ? 1 : 0);
        Grid.SetColumn(DetailsPane, stacked ? 0 : 1);
        DetailsPane.BorderThickness = stacked ? new Thickness(0, 1, 0, 0) : new Thickness(1, 0, 0, 0);
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);
        // The first press can reflow the grid before the second press lands.
        if (e.ClickCount == 2 && _firstClick != null)
        {
            e.Handled = true;
            _shelf.OpenCommand.Execute(_firstClick);
            _firstClick = null;
            return;
        }
        _firstClick = (ItemsControl.ContainerFromElement(CourseList, e.OriginalSource as DependencyObject)
            as FrameworkElement)?.DataContext as CourseFolder;
        _press = e.GetPosition(this);
    }
}
