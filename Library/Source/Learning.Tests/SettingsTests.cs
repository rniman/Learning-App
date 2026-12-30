using System.Web;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Learning.Tests;

[TestClass, DoNotParallelize]
public sealed class SettingsTests
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("Learning 설정 #1 & ");
    private string Data => Path.Combine(_root.FullName, "Library", "Data");
    private string FilePath => Path.Combine(Data, "settings.json");

    [TestCleanup]
    public void Cleanup() => _root.Delete(true);

    private ShelfViewModel Shelf()
    {
        _root.CreateSubdirectory("courses/학습");
        return new ShelfViewModel(new CourseCatalog(_root.FullName), _ => Assert.Fail());
    }

    [TestMethod]
    public void DefaultsDoNotWriteAndRestartRestoresPreferences()
    {
        var shelf = Shelf();
        Assert.AreEqual(new AppSettings(), shelf.Settings);
        Assert.IsFalse(File.Exists(FilePath));
        Assert.HasCount(1, shelf.Courses);
        var changed = new AppSettings
        {
            Theme = AppTheme.Dark, RefreshOnStart = false, PrefillPrompt = false,
            ReferenceMemo = false, MinimizeAfterLaunch = true,
            CheckedMode = CodexMode.Link, LastCheck = ConnectionCheck.Partial
        };
        shelf.SaveSettings(changed);
        Assert.HasCount(1, shelf.Courses);
        var next = Shelf();
        Assert.AreEqual(changed, next.Settings);
        Assert.IsTrue(next.WaitingForRefresh);
        Assert.IsEmpty(next.Courses);
        next.RefreshCommand.Execute(null);
        Assert.HasCount(1, next.Courses);
        next.SelectCommand.Execute(next.Courses.Single());
        Assert.IsFalse(next.Lesson!.IncludeMemo);
        next.SaveSettings(new());
        Assert.IsTrue(next.Lesson.IncludeMemo);
        Assert.AreEqual(new AppSettings(), Shelf().Settings);
    }

    [TestMethod]
    [DataRow("{bad json")]
    [DataRow("null")]
    [DataRow("{\"theme\":\"unknown\"}")]
    [DataRow("{\"theme\":500}")]
    public void BrokenSettingsLoadDefaultsAndBackupOnlyOnSave(string invalid)
    {
        Directory.CreateDirectory(Data);
        File.WriteAllText(FilePath, invalid);
        var shelf = Shelf();
        Assert.HasCount(1, shelf.Courses);
        Assert.IsNotNull(shelf.Error);
        Assert.AreEqual(new AppSettings(), shelf.Settings);
        Assert.AreEqual(invalid, File.ReadAllText(FilePath));
        Assert.IsEmpty(Directory.GetFiles(Data, "*.bak"));
        shelf.SaveSettings(new() { Theme = AppTheme.Light });
        Assert.IsNull(shelf.Error);
        Assert.AreEqual(invalid, File.ReadAllText(Directory.GetFiles(Data, "*.bak").Single()));
        Assert.AreEqual(AppTheme.Light, Shelf().Settings.Theme);
    }

    [TestMethod]
    public void LockAndExternalEditKeepOriginalAndInMemoryOptions()
    {
        var shelf = Shelf();
        shelf.SaveSettings(new());
        using (File.Open(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var blocked = Shelf();
            Assert.HasCount(1, blocked.Courses);
            Assert.IsNotNull(blocked.Error);
            Assert.Throws<IOException>(() => shelf.SaveSettings(new() { ReferenceMemo = false }));
        }
        File.WriteAllText(FilePath, "{}");
        Assert.Throws<IOException>(() => shelf.SaveSettings(new() { Theme = AppTheme.Dark }));
        Assert.AreEqual(new AppSettings(), shelf.Settings);
        Assert.AreEqual("{}", File.ReadAllText(FilePath));
        Assert.IsEmpty(Directory.GetFiles(Data, "*.tmp"));
    }

    [TestMethod]
    public void MissingCliDoesNotBreakShelfAndAutomaticModeCanRecover()
    {
        Directory.CreateDirectory(Data);
        File.WriteAllText(FilePath, """{"cliPath":"Y:/missing/codex.exe","theme":"Light"}""");
        var shelf = Shelf();
        Assert.IsNotNull(shelf.Error);
        Assert.HasCount(1, shelf.Courses);
        Assert.AreEqual(AppTheme.Light, shelf.Settings.Theme);
        Assert.Throws<IOException>(() => shelf.SaveSettings(shelf.Settings));
        shelf.SaveSettings(shelf.Settings with { CliPath = null });
        Assert.IsNull(Shelf().Error);
    }

    [TestMethod]
    public void UnavailableAndGuiExecutableNeverLaunch()
    {
        var gui = Path.Combine(_root.FullName, "codex.exe");
        File.WriteAllText(gui, "not a program");
        Assert.IsFalse(CodexConnection.IsCli(gui));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Learning.exe"), gui, true);
        Assert.IsFalse(CodexConnection.IsCli(gui));
        Assert.IsFalse(CodexConnection.IsCli("codex.exe"));
        Assert.AreEqual(CodexMode.Unavailable, CodexConnection.Resolve(gui, true, []).Mode);
        var none = CodexConnection.Resolve(null, false, [gui]);
        Assert.AreEqual(CodexMode.Unavailable, none.Mode);
        Assert.AreEqual("연결 안 됨", none.Status(ConnectionCheck.Confirmed));
        Assert.Throws<IOException>(() => none.BuildRequest(new("테스트", _root.FullName, "안녕"), true));
    }

    [TestMethod]
    public void LinkNeedsConfirmationAndPromptCanBeExcluded()
    {
        var connection = CodexConnection.Resolve(null, true, []);
        Assert.AreEqual(CodexMode.Link, connection.Mode);
        Assert.AreEqual("확인 필요", connection.Status(ConnectionCheck.Pending));
        Assert.AreEqual("연결됨", connection.Status(ConnectionCheck.Confirmed));
        Assert.AreEqual("제한적 연결", connection.Status(ConnectionCheck.Partial));
        Assert.AreEqual("연결 안 됨", connection.Status(ConnectionCheck.Failed));
        var request = new LessonRequest("실행", _root.FullName, "C# + 한글 & 100%\n다음");
        foreach (bool prefill in new[] { true, false })
        {
            var start = connection.BuildRequest(request, prefill);
            Assert.IsTrue(start.UseShellExecute);
            var query = HttpUtility.ParseQueryString(new Uri(start.FileName).Query);
            Assert.AreEqual(request.Workspace, query["path"]);
            Assert.AreEqual(prefill ? request.Prompt : null, query["prompt"]);
            Assert.AreEqual(prefill ? 2 : 1, query.Count);
        }
    }

    [TestMethod]
    public void InstalledCliCanBeDetectedAndExplicitlySelected()
    {
        var path = CodexConnection.FindCli();
        if (path == null) Assert.Inconclusive("이 PC에는 Codex CLI가 없습니다.");
        Assert.AreEqual(CodexMode.Link, CodexConnection.Resolve(null, true, [path]).Mode);
        var auto = CodexConnection.Resolve(null, false, ["missing", path]);
        var manual = CodexConnection.Resolve(path, true, []);
        Assert.AreEqual(auto, manual);
        Assert.AreEqual(CodexMode.Cli, manual.Mode);
        Assert.AreEqual("제한적 연결", manual.Status(ConnectionCheck.Confirmed));
        var cli = manual.BuildRequest(new("설계", _root.FullName, "초안 제외"), true);
        Assert.IsFalse(cli.UseShellExecute);
        Assert.IsTrue(cli.CreateNoWindow);
        Assert.AreEqual(path, cli.FileName);
        CollectionAssert.AreEqual(new[] { "app", _root.FullName }, cli.ArgumentList.ToArray());
        Shelf().SaveSettings(new() { CliPath = path });
        Assert.AreEqual(path, Shelf().Settings.CliPath);
    }

    [STATestMethod]
    public void FailedConnectionTestLeavesOtherSettingsUsable()
    {
        Directory.CreateDirectory(Data);
        File.WriteAllText(FilePath, """{"cliPath":"missing.exe"}""");
        var shelf = Shelf();
        var main = new MainWindow(shelf) { Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
        try
        {
            main.Show();
            var dialog = new SettingsDialog(main, shelf) { Opacity = 0, ShowActivated = false };
            try
            {
                dialog.Show();
                ((Button)dialog.FindName("TestButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.AreEqual("연결 안 됨", ((TextBlock)dialog.FindName("Status")).Text);
                Assert.IsFalse(((WrapPanel)dialog.FindName("Verification")).IsVisible);
                Assert.IsTrue(((Button)dialog.FindName("SaveButton")).IsEnabled);
                Assert.HasCount(1, shelf.Courses);
            }
            finally { dialog.Close(); }
        }
        finally { main.Close(); }
    }

    [TestMethod]
    [TestCategory("CodexApp")]
    public async Task RealCliOpensOnlyTheIntegrationTestWorkspace()
    {
        if (Environment.GetEnvironmentVariable("LEARNING_TEST_CODEX_APP") != "1")
            Assert.Inconclusive("설치된 데스크톱 앱 실행 검증은 LEARNING_TEST_CODEX_APP=1로 실행합니다.");
        var root = CourseCatalog.ResolveRoot(AppContext.BaseDirectory);
        var workspace = Path.Combine(root, "Library", "연동 테스트");
        Assert.IsTrue(Directory.Exists(workspace));
        var path = CodexConnection.FindCli();
        Assert.IsNotNull(path);
        var connection = CodexConnection.Detect(path);
        Assert.AreEqual(CodexMode.Cli, connection.Mode);
        string result = await connection.LaunchAsync(new("테스트", workspace, ""), false);
        StringAssert.Contains(result, "CLI");
    }

    [STATestMethod]
    [DataRow(AppTheme.Light)]
    [DataRow(AppTheme.Dark)]
    public void SettingsWindowFollowsSavedOptionsWithoutChangingDraft(AppTheme theme)
    {
        var shelf = Shelf();
        shelf.SaveSettings(new() { Theme = theme, ReferenceMemo = false });
        shelf = Shelf();
        shelf.SelectCommand.Execute(shelf.Courses[0]);
        shelf.Lesson!.MemoText = "원래 메모";
        var main = new MainWindow(shelf) { Opacity = 0, ShowActivated = false, ShowInTaskbar = false, Width = 420 };
        try
        {
            main.Show();
            var dialog = new SettingsDialog(main, shelf) { Opacity = 0, ShowActivated = false };
            try
            {
                dialog.Show();
                Assert.AreEqual(theme == AppTheme.Dark, ((SolidColorBrush)main.Background).Color.R < 128);
                Assert.AreEqual(theme == AppTheme.Dark, ((RadioButton)dialog.FindName("DarkTheme")).IsChecked);
                Assert.IsFalse(((CheckBox)dialog.FindName("Memo")).IsChecked);
                Assert.IsTrue(((Button)dialog.FindName("SaveButton")).IsVisible);
                ((Button)dialog.FindName("ResetButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.IsTrue(((RadioButton)dialog.FindName("SystemTheme")).IsChecked);
            }
            finally { dialog.Close(); }
            Assert.IsFalse(shelf.Settings.ReferenceMemo);
            Assert.IsFalse(shelf.Lesson.IncludeMemo);
            Assert.AreEqual("원래 메모", shelf.Lesson.MemoText);
        }
        finally { main.Close(); }
    }
}
