using System.ComponentModel;
using System.Web;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Learning.Tests;

[TestClass]
public sealed class LessonTests
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("Learning-수업 #1 & ");
    private string Folder(string name) => Path.Combine(_root.FullName, "courses", name);
    private string Memo(string name) => Path.Combine(Folder(name), "memo.md");

    [TestCleanup]
    public void Cleanup() => _root.Delete(true);

    private ShelfViewModel Shelf()
    {
        Directory.CreateDirectory(Folder("a"));
        Directory.CreateDirectory(Folder("b"));
        return new ShelfViewModel(new CourseCatalog(_root.FullName), _ => Assert.Fail());
    }

    private CourseFolder Course(string state, bool study = false)
    {
        const string name = "C# 기초 & 실습 100%";
        var dir = Directory.CreateDirectory(Folder(name));
        if (study)
        {
            var skill = Directory.CreateDirectory(Path.Combine(_root.FullName, ".agents", "skills", "study"));
            File.WriteAllText(Path.Combine(skill.FullName, "SKILL.md"), "# Test skill");
            File.WriteAllText(Path.Combine(dir.FullName, ".study-config.json"), "{}");
        }
        return new CourseFolder(name, dir.FullName, new CourseInfo(name, state));
    }

    [TestMethod]
    [DataRow("예정", "Codex에서 시작")]
    [DataRow("진행 중", "Codex에서 이어하기")]
    [DataRow("일시정지", "Codex에서 재개")]
    public async Task StudyLinkOnlyIncludesWorkspaceAndUnsentPrompt(string state, string label)
    {
        var course = Course(state, study: true);
        var session = new LessonSession(course);
        Assert.AreEqual(label, session.Request.ButtonLabel);
        Assert.AreEqual("$study study start", session.Request.Prompt);
        session.MemoText = "메모 원문은 링크에 담지 않습니다 # & +";
        var calls = new List<string>();
        await session.StartAsync(request =>
        {
            calls.Add(request.Link(true));
            return Task.FromResult("접수");
        });
        var link = new Uri(calls.Single());
        var query = HttpUtility.ParseQueryString(link.Query);
        Assert.AreEqual("codex", link.Scheme);
        Assert.AreEqual("new", link.Host);
        Assert.AreEqual(2, query.Count);
        Assert.AreEqual(course.FullPath, query["path"]);
        Assert.AreEqual(session.Request.Prompt, query["prompt"]);
        StringAssert.Contains(session.Request.Prompt, "memo.md");
        Assert.IsFalse(session.Request.Prompt.Contains(session.MemoText));
        Assert.AreEqual(session.MemoText, File.ReadAllText(Memo(course.Name)));
        session.IncludeMemo = false;
        Assert.AreEqual("$study study start", session.Request.Prompt);
    }

    [TestMethod]
    public void CourseSetupUsesRootAndExistingRelativeFolder()
    {
        var course = Course("준비 중");
        var request = LessonRequest.Create(course, true);
        Assert.AreEqual(_root.FullName, request.Workspace);
        Assert.IsFalse(request.Prompt.Contains("$study"));
        StringAssert.Contains(request.Prompt, "AGENTS.md");
        StringAssert.Contains(request.Prompt, "plan.md");
        StringAssert.Contains(request.Prompt, $"courses/{course.Name}/memo.md");
    }

    [TestMethod]
    public void InstalledStudySkillEnablesSetupAndExistingSessionRequiresTheSkill()
    {
        var setup = Course("준비 중", study: true);
        File.Delete(Path.Combine(setup.FullPath, ".study-config.json"));
        StringAssert.StartsWith(LessonRequest.Create(setup, false).Prompt, "$study study init");
        var course = Course("진행 중", study: true);
        File.Delete(Path.Combine(_root.FullName, ".agents", "skills", "study", "SKILL.md"));
        StringAssert.Contains(LessonRequest.Create(course, false).Prompt, "plan.md");
    }

    [TestMethod]
    [DataRow("진행 중", false, "plan.md")]
    [DataRow("예정", false, "log.md")]
    [DataRow("완료", true, "복습")]
    [DataRow("정보 확인 필요", false, "점검")]
    public void RequestFollowsStatusAndStudyConfiguration(string status, bool study, string expected)
    {
        var course = Course(status, study);
        var request = LessonRequest.Create(course, false);
        Assert.AreEqual(course.FullPath, request.Workspace);
        StringAssert.Contains(request.Prompt, expected);
        Assert.IsFalse(request.Prompt.Contains("memo.md"));
    }

    [TestMethod]
    public void SelectionRefreshAndReopenKeepMemosSeparate()
    {
        var shelf = Shelf();
        shelf.SelectCommand.Execute(shelf.Courses[0]);
        Assert.IsFalse(File.Exists(Memo("a")));
        shelf.Lesson!.MemoText = "첫 번째 메모\r\n다음 줄";
        shelf.SelectCommand.Execute(shelf.Courses[1]);
        Assert.AreEqual("첫 번째 메모\r\n다음 줄", File.ReadAllText(Memo("a")));
        Assert.AreEqual("", shelf.Lesson!.MemoText);
        shelf.Lesson.MemoText = "두 번째 메모";
        shelf.Lesson.IncludeMemo = false;
        shelf.RefreshCommand.Execute(null);
        Assert.IsFalse(shelf.Lesson!.IncludeMemo);
        Assert.AreEqual("두 번째 메모", shelf.Lesson.MemoText);
        shelf.CloseCommand.Execute(null);
        var reopened = Shelf();
        reopened.SelectCommand.Execute(reopened.Courses[0]);
        Assert.AreEqual("첫 번째 메모\r\n다음 줄", reopened.Lesson!.MemoText);
        reopened.Lesson.MemoText = "";
        reopened.CloseCommand.Execute(null);
        Assert.AreEqual("", File.ReadAllText(Memo("a")));
        Assert.AreEqual("두 번째 메모", File.ReadAllText(Memo("b")));
    }

    [TestMethod]
    public async Task ExternalEditKeepsDraftAndBlocksNavigationUntilResolved()
    {
        var shelf = Shelf();
        File.WriteAllText(Memo("a"), "원래 내용");
        shelf.SelectCommand.Execute(shelf.Courses[0]);
        var session = shelf.Lesson!;
        session.MemoText = "입력 중";
        File.WriteAllText(Memo("a"), "외부 수정");
        shelf.RefreshCommand.Execute(null);
        shelf.SelectCommand.Execute(shelf.Courses[1]);
        shelf.CloseCommand.Execute(null);
        await session.StartAsync(_ => throw new AssertFailedException());
        Assert.AreSame(session, shelf.Lesson);
        Assert.IsTrue(session.IsDirty);
        Assert.IsNotNull(session.MemoError);
        Assert.AreEqual("외부 수정", File.ReadAllText(Memo("a")));
        string? copied = null;
        session.Copy(s => copied = s, memo: true);
        Assert.AreEqual("입력 중", copied);
        Assert.IsEmpty(Directory.GetFiles(Folder("a"), "*.tmp"));
        session.Reload();
        Assert.AreEqual("외부 수정", session.MemoText);
        Assert.IsFalse(session.IsDirty);
    }

    [TestMethod]
    public void SaveCanBeRetriedAfterFileIsUnlocked()
    {
        var shelf = Shelf();
        File.WriteAllText(Memo("a"), "원본");
        shelf.SelectCommand.Execute(shelf.Courses[0]);
        var session = shelf.Lesson!;
        session.MemoText = "수정본";
        using (File.Open(Memo("a"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.IsFalse(session.TrySave());
            Assert.AreEqual("수정본", session.MemoText);
        }
        Assert.AreEqual("원본", File.ReadAllText(Memo("a")));
        Assert.IsTrue(session.TrySave());
        Assert.AreEqual("수정본", File.ReadAllText(Memo("a")));
    }

    [TestMethod]
    public void UnreadableMemoIsNotOverwrittenAndCanBeReloaded()
    {
        var course = Course("진행 중", true);
        var path = Memo(course.Name);
        File.WriteAllText(path, "기존 메모");
        LessonSession session;
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            session = new LessonSession(course);
            Assert.IsTrue(session.ReadOnly);
            Assert.IsNotNull(session.MemoError);
            session.MemoText = "잠금 중 입력";
            Assert.IsFalse(session.IsDirty);
        }
        session.Reload();
        Assert.IsFalse(session.ReadOnly);
        Assert.AreEqual("기존 메모", session.MemoText);
    }

    [TestMethod]
    public void WhitespaceDoesNotCreateANewMemo()
    {
        var course = Course("진행 중", true);
        var session = new LessonSession(course) { MemoText = "   " };
        Assert.IsTrue(session.TrySave());
        Assert.IsFalse(File.Exists(Memo(course.Name)));
        Assert.IsFalse(session.HasMemo);
        Assert.AreEqual("$study study start", session.Request.Prompt);
    }

    [TestMethod]
    public async Task ExternalMemoIsReviewedBeforeOpeningAndMissingFolderNeverLaunches()
    {
        var course = Course("예정");
        var session = new LessonSession(course);
        File.WriteAllText(Memo(course.Name), "외부에서 추가");
        await session.StartAsync(_ => throw new AssertFailedException());
        Assert.AreEqual("외부에서 추가", session.MemoText);
        Assert.IsNotNull(session.Notice);
        Directory.Move(course.FullPath, Folder("이동"));
        await session.StartAsync(_ => throw new AssertFailedException());
        Assert.IsFalse(Directory.Exists(course.FullPath));
    }

    [TestMethod]
    public async Task FailedLinkStillOffersExactPromptWithoutSendingAnotherRequest()
    {
        var course = Course("진행 중", true);
        var session = new LessonSession(course);
        int calls = 0;
        await session.StartAsync(_ => { calls++; throw new Win32Exception(1155); });
        Assert.AreEqual(1, calls);
        StringAssert.Contains(session.Notice!, "복사");
        string? prompt = null;
        session.Copy(s => prompt = s, memo: false);
        Assert.AreEqual("$study study start", prompt);
        Assert.IsFalse(File.Exists(Memo(course.Name)));
    }

    [STATestMethod, DoNotParallelize]
    public void EditorAutosavesAndClosingFlushesPendingChanges()
    {
        var shelf = Shelf();
        var window = new MainWindow(shelf, false) { Opacity = 0, ShowInTaskbar = false, ShowActivated = false };
        try
        {
            window.Show();
            shelf.SelectCommand.Execute(shelf.Courses[0]);
            window.UpdateLayout();
            var editor = (TextBox)window.FindName("MemoEditor");
            editor.Text = "테스트";
            editor.AppendText(" 메모");
            var frame = new DispatcherFrame();
            var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            timeout.Tick += (_, _) => frame.Continue = false;
            shelf.Lesson!.PropertyChanged += (_, _) =>
            {
                if (!shelf.Lesson.IsDirty) frame.Continue = false;
            };
            timeout.Start();
            Dispatcher.PushFrame(frame);
            timeout.Stop();
            Assert.AreEqual("테스트 메모", File.ReadAllText(Memo("a")));
            shelf.SelectCommand.Execute(shelf.Courses[1]);
            window.UpdateLayout();
            Assert.AreEqual("", editor.Text);
            editor.Text = "종료 직전";
        }
        finally { window.Close(); }
        Assert.AreEqual("종료 직전", File.ReadAllText(Memo("b")));
        Assert.AreEqual("테스트 메모", File.ReadAllText(Memo("a")));
    }
}
