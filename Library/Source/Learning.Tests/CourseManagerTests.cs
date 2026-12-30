using System.ComponentModel;
using System.Windows.Media.Imaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Learning.Tests;

[TestClass, DoNotParallelize]
public sealed class CourseManagerTests
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("LearningShelf-");
    private CourseCatalog Catalog => new(_root.FullName);
    private CourseManager Manager => new(Catalog);
    private string Index => Path.Combine(_root.FullName, "Library", "Data", "library.json");
    private CourseFolder One => Catalog.Read().Single();

    [TestCleanup]
    public void Cleanup() => _root.Delete(true);

    [TestMethod]
    public void AddCreatesOnlyEmptyFolderAndUsesDisplayNameInSetup()
    {
        Manager.Add("C# 입문", "intro");
        Assert.IsEmpty(Directory.GetFileSystemEntries(One.FullPath));
        Assert.AreEqual("준비 중", One.Info.Status);
        var request = LessonRequest.Create(One, false);
        StringAssert.Contains(request.Prompt, "\"C# 입문\"");
        StringAssert.Contains(request.Prompt, "courses/intro/");
        Assert.IsFalse(File.ReadAllText(Index).Contains(_root.FullName));
    }

    [TestMethod]
    public void InvalidPathsNeverCreateAnything()
    {
        foreach (var name in new[] { "", " ", ".", "..", "..\\x", "a/b", "D:\\test", ".git", "a:b",
            "a.", "a ", "nul", "LPT1.log", "con .txt", "aux", "COM²", "?" })
            Assert.Throws<IOException>(() => Manager.Add("테스트", name));
        Assert.IsEmpty(_root.GetFileSystemInfos());
    }

    [STATestMethod]
    public void AddingAndRenamingKeepTheRightLessonAndDraft()
    {
        var shelf = new ShelfViewModel(Catalog, _ => Assert.Fail());
        shelf.SaveCourse(null, "공부", "study");
        Assert.AreEqual("Codex에서 설계", shelf.Lesson!.Request.ButtonLabel);
        Assert.AreEqual("study", shelf.SelectedCourse!.Name);
        shelf.Lesson.MemoText = "질문";
        shelf.Lesson.IncludeMemo = false;
        shelf.SaveCourse(shelf.SelectedCourse, "제목", "renamed");
        Assert.AreEqual("renamed", shelf.SelectedCourse!.Name);
        Assert.AreEqual("질문", shelf.Lesson!.MemoText);
        Assert.IsFalse(shelf.Lesson.IncludeMemo);
        StringAssert.Contains(shelf.Lesson.Request.Prompt, "courses/renamed/");
        shelf.Lesson.MemoText = "미저장 질문";
        File.WriteAllText(Path.Combine(One.FullPath, "memo.md"), "외부 변경");
        Assert.Throws<IOException>(() => shelf.SaveCourse(null, "새 과목", "other"));
        Assert.AreEqual("미저장 질문", shelf.Lesson.MemoText);
        Assert.AreEqual("renamed", One.Name);
    }

    [STATestMethod]
    public void OriginalCoverSurvivesFolderRenameAndLockedImport()
    {
        Manager.Add("여름", "summer");
        var images = _root.CreateSubdirectory("Library/Image");
        var path = Path.Combine(images.FullName, "summer.png");
        var fallback = CoverConverter.Load(One);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(fallback));
        using (var file = File.Create(path)) encoder.Save(file);
        Manager.Rename(One, "가을", "fall");
        Assert.AreNotSame(fallback, CoverConverter.Load(One));
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Throws<IOException>(() => Manager.ChangeCover(One, path));
        Assert.IsFalse(One.CustomCover);
        Manager.ChangeCover(One, path);
        Manager.ChangeCover(One, null);
        Assert.AreNotSame(fallback, CoverConverter.Load(One));
        Assert.IsTrue(File.Exists(path));
    }

    [TestMethod]
    public void RenamePreservesContentAndOrderAndExternalFoldersStillAppear()
    {
        Manager.Add("하나", "a");
        Manager.Add("둘", "b");
        var courses = Catalog.Read();
        Manager.Reorder(courses[1], courses[0]);
        var b = Catalog.Read()[0];
        File.WriteAllText(Path.Combine(b.FullPath, "README.md"), "# 원래 제목");
        File.WriteAllText(Path.Combine(b.FullPath, "memo.md"), "질문");
        Manager.Rename(b, "표시", "b");
        Assert.AreEqual("표시", Catalog.Read()[0].Title);
        Manager.Rename(Catalog.Read()[0], "원래 제목", "new");
        Directory.CreateDirectory(Path.Combine(Catalog.CoursesPath, "abc"));
        courses = Catalog.Read();
        CollectionAssert.AreEqual(new[] { "new", "a", "abc" }, courses.Select(c => c.Name).ToArray());
        Assert.AreEqual("질문", File.ReadAllText(Path.Combine(courses[0].FullPath, "memo.md")));
        Assert.AreEqual("# 원래 제목", File.ReadAllText(Path.Combine(courses[0].FullPath, "README.md")));
        File.WriteAllText(Path.Combine(courses[0].FullPath, "README.md"), "# 변경");
        Assert.AreEqual("변경", Catalog.Read()[0].Title);
    }

    [TestMethod]
    public void CollisionLockAndCorruptSettingsPreserveFiles()
    {
        Manager.Add("테스트", "a");
        var a = One;
        var original = File.ReadAllText(Index);
        File.WriteAllText(Path.Combine(Catalog.CoursesPath, "file"), "keep");
        Assert.Throws<IOException>(() => Manager.Add("충돌", "A"));
        Assert.Throws<IOException>(() => Manager.Rename(a, "충돌", "file"));
        using (File.Open(Index, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Throws<IOException>(() => Manager.Rename(a, "실패", "b"));
        using (File.Create(Path.Combine(a.FullPath, "locked")))
            Assert.Throws<Win32Exception>(() => Manager.Rename(a, "실패", "b"));
        Assert.AreEqual(original, File.ReadAllText(Index));
        File.WriteAllText(Index, """[{"folder":"a","cover":"../file"}]""");
        var shelf = new ShelfViewModel(Catalog, _ => Assert.Fail());
        Assert.IsNotNull(shelf.Error);
        Assert.AreEqual("a", shelf.Courses.Single().Title);
        Assert.Throws<IOException>(() => Manager.Add("실패", "b"));
        Assert.IsFalse(Directory.Exists(Path.Combine(Catalog.CoursesPath, "b")));
    }

    [TestMethod]
    public void CancelAndChangedPathNeverDelete()
    {
        Manager.Add("보존", "test");
        var target = One;
        var original = File.ReadAllText(Index);
        Assert.IsFalse(Manager.Delete(target, message =>
        {
            StringAssert.Contains(message, "정말로 삭제하시겠습니까?");
            StringAssert.Contains(message, target.FullPath);
            StringAssert.Contains(message, "보존");
            StringAssert.Contains(message, "Git");
            return false;
        }));
        Assert.Throws<IOException>(() => Manager.Delete(target with { FullPath = _root.FullName },
            _ => throw new AssertFailedException()));
        Assert.Throws<IOException>(() => Manager.Delete(target, _ =>
        {
            File.SetAttributes(target.FullPath, FileAttributes.Hidden);
            return true;
        }));
        Assert.IsTrue(Directory.Exists(target.FullPath));
        Assert.AreEqual(original, File.ReadAllText(Index));
    }

    [STATestMethod]
    public void DropAcceptsOneImageFileOnly()
    {
        var drop = new System.Windows.DataObject();
        string path = Path.Combine(_root.FullName, "과목.JPG");
        drop.SetFileDropList(new() { path });
        Assert.AreEqual(path, CoverConverter.DroppedImage(drop));
        drop.SetFileDropList(new() { path, path });
        Assert.IsNull(CoverConverter.DroppedImage(drop));
        drop.SetFileDropList(new() { Path.Combine(_root.FullName, "README.md") });
        Assert.IsNull(CoverConverter.DroppedImage(drop));
        Assert.IsNull(CoverConverter.DroppedImage(new System.Windows.DataObject("Learning.CourseCard", "course")));
    }

    [STATestMethod]
    [DataRow(".png")]
    [DataRow(".jpg")]
    [DataRow(".webp")]
    public void CoverImportRenameAndReset(string extension)
    {
        Manager.Add("과목", "first");
        var source = Path.Combine(_root.FullName, "source" + extension);
        if (extension == ".webp")
            File.WriteAllBytes(source, Convert.FromBase64String("UklGRiIAAABXRUJQVlA4IBYAAAAwAQCdASoBAAEADsD+JaQAA3AAAAAA"));
        else
        {
            BitmapEncoder encoder = extension == ".png" ? new PngBitmapEncoder() : new JpegBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(CoverConverter.Load(One)));
            using var stream = File.Create(source);
            encoder.Save(stream);
        }
        var bytes = File.ReadAllBytes(source);
        var fallback = CoverConverter.Load(One);
        Manager.ChangeCover(One, source);
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(source));
        File.WriteAllText(source, "not a real image");
        Assert.Throws<IOException>(() => Manager.ChangeCover(One, source));
        Manager.Rename(One, "바꿈", "second");
        Assert.IsTrue(One.CustomCover);
        Assert.AreNotSame(fallback, CoverConverter.Load(One));
        Manager.ChangeCover(One, null);
        Assert.AreSame(fallback, CoverConverter.Load(One));
    }

    [STATestMethod]
    [TestCategory("RecycleBin")]
    public void RecycleAndRestoreOnlyGeneratedFixture()
    {
        if (Environment.GetEnvironmentVariable("LEARNING_TEST_RECYCLE") != "1")
            Assert.Inconclusive("휴지통 통합 검증은 LEARNING_TEST_RECYCLE=1로 실행합니다.");
        string name = "Learning-RecycleTest-" + Guid.NewGuid().ToString("N");
        Manager.Add("임시 과목", name);
        var target = One;
        Assert.AreEqual(Path.Combine(_root.FullName, "courses", name), target.FullPath);
        var memo = Path.Combine(target.FullPath, "memo.md");
        File.WriteAllText(memo, name);
        try
        {
            Assert.IsTrue(Manager.Delete(target, _ => true));
            Assert.IsEmpty(Catalog.Read());
            Assert.IsFalse(File.ReadAllText(Index).Contains(name));
        }
        finally
        {
            if (!Directory.Exists(target.FullPath)) RestoreFixture(name, memo);
        }
        Assert.AreEqual(name, File.ReadAllText(memo));
        Assert.AreEqual(name, One.Name);
    }

    private void RestoreFixture(string name, string memo)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
        dynamic bin = shell.NameSpace(10);
        foreach (dynamic item in bin.Items())
        {
            if ((string)item.Name != name) continue;
            Assert.AreEqual(Catalog.CoursesPath, (string)item.ExtendedProperty("System.Recycle.DeletedFrom"));
            item.InvokeVerb("undelete");
            break;
        }
        Assert.IsTrue(SpinWait.SpinUntil(() => File.Exists(memo), TimeSpan.FromSeconds(6)));
    }
}
