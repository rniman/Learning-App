using Microsoft.Win32;
using System.IO;
using System.Windows;

namespace Learning;

public partial class SettingsDialog : Window
{
    private readonly ShelfViewModel _shelf;
    private readonly CancellationTokenSource _closed = new();
    private string? _manual;
    private CodexConnection _connection = null!;
    private ConnectionCheck _check;
    private bool _prefill;

    public SettingsDialog(MainWindow owner, ShelfViewModel shelf)
    {
        InitializeComponent();
        Owner = owner;
        Closed += (_, _) =>
        {
            _closed.Cancel();
            _closed.Dispose();
        };
        _shelf = shelf;
        Resources.MergedDictionaries.Add(owner.Resources);
        VersionLabel.Text = $"Learning {typeof(App).Assembly.GetName().Version?.ToString(3)}";
        MaxHeight = SystemParameters.WorkArea.Height;
        Loaded += (_, _) => MaxHeight = Math.Max(ActualHeight, SystemParameters.WorkArea.Bottom - Top);
        LoadValues(shelf.Settings);
    }

    private void LoadValues(AppSettings settings)
    {
        SystemTheme.IsChecked = settings.Theme == AppTheme.System;
        LightTheme.IsChecked = settings.Theme == AppTheme.Light;
        DarkTheme.IsChecked = settings.Theme == AppTheme.Dark;
        Refresh.IsChecked = settings.RefreshOnStart;
        _prefill = settings.PrefillPrompt;
        Memo.IsChecked = settings.ReferenceMemo;
        Minimize.IsChecked = settings.MinimizeAfterLaunch;
        SetConnection(settings.CliPath, settings);
    }

    private void SetConnection(string? path, AppSettings? saved = null)
    {
        _manual = path;
        _connection = CodexConnection.Detect(path);
        _check = saved?.CheckedMode == _connection.Mode ? saved.LastCheck : ConnectionCheck.Pending;
        Verification.Visibility = Visibility.Collapsed;
        SaveError.Text = "";
        Status.Text = _connection.Status(_check);
        ModeText.Text = _connection.Mode switch
        {
            CodexMode.Link => "자동 감지 · 새 채팅 링크",
            CodexMode.Cli => path == null ? "자동 감지 · Codex CLI" : "직접 지정 · Codex CLI",
            _ => path == null ? "Codex를 찾지 못했습니다." : "지정한 경로를 사용할 수 없습니다."
        };
        Description.Text = _connection.Mode switch
        {
            CodexMode.Link => "Codex가 꺼져 있으면 감지한 CLI로 작업 폴더를 먼저 엽니다. 새 채팅의 프로젝트를 확인한 뒤 직접 전송하세요.",
            CodexMode.Cli => "CLI는 작업 폴더만 엽니다. 시작 메시지는 복사해 붙여 넣으세요. 데스크톱 앱이 없으면 설치 화면이 열릴 수 있습니다.",
            _ => path == null ? "설치 후 자동 감지를 누르거나 CLI 경로를 선택하세요." : CodexConnection.InvalidCli
        };
        Prefill.IsEnabled = _connection.Mode != CodexMode.Cli;
        Prefill.IsChecked = Prefill.IsEnabled && _prefill;
        var cli = _connection.Mode == CodexMode.Link ? CodexConnection.FindCli() : null;
        UseDetected.Visibility = cli == null ? Visibility.Collapsed : Visibility.Visible;
        UseDetected.ToolTip = cli;
        CliFile.Visibility = _connection.CliPath == null ? Visibility.Collapsed : Visibility.Visible;
        CliFile.Text = _connection.CliPath ?? "";
        TestMessage.Text = "테스트는 별도 폴더를 엽니다. Codex에서 작성 중인 내용은 먼저 보관하세요.";
    }

    private void Reset(object sender, RoutedEventArgs e) => LoadValues(new AppSettings());
    private void Detect(object sender, RoutedEventArgs e) => SetConnection(null);
    private void ChooseDetected(object sender, RoutedEventArgs e) => SetConnection(CodexConnection.FindCli());
    private void PrefillChanged(object sender, RoutedEventArgs e)
    {
        _prefill = Prefill.IsChecked == true;
        SetConnection(_manual);
    }

    private void Browse(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Codex CLI의 codex.exe 선택",
            Filter = "Codex CLI (codex.exe)|codex.exe",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true) SetConnection(dialog.FileName);
    }

    private async void Test(object sender, RoutedEventArgs e)
    {
        SetConnection(_manual);
        bool draft = _connection.Mode == CodexMode.Link && Prefill.IsChecked == true;
        string workspace = Path.Combine(_shelf.Root, "Library", "연동 테스트");
        if (!Directory.Exists(workspace)) workspace = _shelf.Root;
        const string prompt = "Learning 연결 테스트입니다. 전송하지 마세요.";
        var request = new LessonRequest("연결 테스트", workspace, prompt);
        try
        {
            ConnectionActions.IsEnabled = SaveButton.IsEnabled = ResetButton.IsEnabled = Prefill.IsEnabled = false;
            TestMessage.Text = "Codex에 열기를 요청하고 있습니다…";
            await _connection.LaunchAsync(request, draft, _closed.Token);
            TestMessage.Text = draft
                ? $"새 채팅에서 아래 작업 폴더와 전송 전 초안을 확인하세요.\n{workspace}\n“{prompt}”"
                : $"초안 없이 다음 폴더가 열렸는지 확인하세요.\n{workspace}";
            Confirm.Visibility = draft ? Visibility.Visible : Visibility.Collapsed;
            Partial.Content = draft ? "일부만 확인" : "폴더 확인";
            Verification.Visibility = Visibility.Visible;
            Verification.BringIntoView();
        }
        catch (OperationCanceledException) when (_closed.IsCancellationRequested) { }
        catch (Exception ex) when (CodexConnection.LaunchError(ex))
        {
            _check = ConnectionCheck.Failed;
            TestMessage.Text = ex.Message;
        }
        finally
        {
            Status.Text = _connection.Status(_check);
            ConnectionActions.IsEnabled = SaveButton.IsEnabled = ResetButton.IsEnabled = true;
            Prefill.IsEnabled = _connection.Mode != CodexMode.Cli;
        }
    }

    private void Verify(object sender, RoutedEventArgs e)
    {
        _check = sender == Confirm ? ConnectionCheck.Confirmed :
            sender == Partial ? ConnectionCheck.Partial : ConnectionCheck.Failed;
        Status.Text = _connection.Status(_check);
        TestMessage.Text = _check switch
        {
            ConnectionCheck.Confirmed => "새 채팅, 작업 폴더와 초안을 확인했습니다.",
            ConnectionCheck.Partial => "폴더나 초안이 다르면 시작 메시지 복사와 폴더 열기를 이용하세요.",
            _ => "자동 감지나 CLI 찾아보기로 다시 연결할 수 있습니다."
        };
        Verification.Visibility = Visibility.Collapsed;
    }

    private void Save(object sender, RoutedEventArgs e)
    {
        try
        {
            _shelf.SaveSettings(new AppSettings
            {
                Theme = DarkTheme.IsChecked == true ? AppTheme.Dark :
                    LightTheme.IsChecked == true ? AppTheme.Light : AppTheme.System,
                RefreshOnStart = Refresh.IsChecked == true,
                PrefillPrompt = _prefill,
                ReferenceMemo = Memo.IsChecked == true,
                MinimizeAfterLaunch = Minimize.IsChecked == true,
                CliPath = _manual,
                LastCheck = _check,
                CheckedMode = _connection.Mode
            });
            DialogResult = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SaveError.Text = ex.Message;
        }
    }
}
