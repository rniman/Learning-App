using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]

namespace Learning.Tests;

[TestClass]
public sealed class ShelfTests
{
    private readonly DirectoryInfo _temporary = Directory.CreateTempSubdirectory("Learning-");
    private string Root => Path.Combine(_temporary.FullName, "새 서재 #1");
    private string Courses => Path.Combine(Root, "courses");

    [TestCleanup]
    public void Cleanup() => _temporary.Delete(true);

    [TestMethod]
    [DataRow("Library/App")]
    [DataRow("Library/Source/Learning/bin/Debug/net10.0-windows")]
    public void ResolvesRootWithoutDependingOnWorkingDirectory(string relativeLocation)
    {
        var baseDirectory = Path.Combine(Root, relativeLocation);
        var found = CourseCatalog.ResolveRoot(baseDirectory);
        Assert.AreEqual(Root, found);
        Assert.AreEqual(Courses, new CourseCatalog(found).CoursesPath);
    }

    [TestMethod]
    public void MissingAndEmptyCoursesAreReadOnly()
    {
        Directory.CreateDirectory(Root);
        var shelf = new ShelfViewModel(new CourseCatalog(Root), _ => Assert.Fail());
        Assert.IsTrue(shelf.IsEmpty);
        Assert.IsFalse(Directory.Exists(Courses));
        Directory.CreateDirectory(Courses);
        shelf.RefreshCommand.Execute(null);
        Assert.IsTrue(shelf.IsEmpty);
        Assert.IsNull(shelf.Error);
        Assert.IsEmpty(Directory.GetFileSystemEntries(Courses));
    }

    [TestMethod]
    public void IncludesEmptyFoldersAndIgnoresFilesAndNestedOrHiddenFolders()
    {
        Directory.CreateDirectory(Path.Combine(Courses, "project", "Scratch"));
        Directory.CreateDirectory(Path.Combine(Courses, "C# 입문"));
        Directory.CreateDirectory(Path.Combine(Courses, "intro"));
        Directory.CreateDirectory(Path.Combine(Courses, ".git"));
        var hidden = Directory.CreateDirectory(Path.Combine(Courses, "hidden"));
        hidden.Attributes |= FileAttributes.Hidden;
        File.WriteAllText(Path.Combine(Courses, "README.md"), "test");

        var result = new CourseCatalog(Root).Read();
        CollectionAssert.AreEqual(new[] { "C# 입문", "intro", "project" }, result.Select(c => c.Name).ToArray());
        Assert.AreEqual(Path.Combine(Courses, "C# 입문"), result[0].FullPath);
    }

    [TestMethod]
    public void RefreshAndOpenFollowFolderChanges()
    {
        var opened = new List<string>();
        var shelf = new ShelfViewModel(new CourseCatalog(Root), opened.Add);
        var first = Directory.CreateDirectory(Path.Combine(Courses, "첫 과목"));
        shelf.RefreshCommand.Execute(null);
        var course = shelf.Courses.Single();
        shelf.OpenCommand.Execute(course);
        Assert.AreEqual(first.FullName, opened.Single());

        var moved = Path.Combine(Courses, "다음 과목");
        Directory.Move(first.FullName, moved);
        shelf.OpenCommand.Execute(course);
        Assert.IsNotNull(shelf.Error);
        Assert.HasCount(1, opened);
        shelf.RefreshCommand.Execute(null);
        Assert.IsNull(shelf.Error);
        Assert.AreEqual(moved, shelf.Courses.Single().FullPath);
    }

    [TestMethod]
    public void InvalidCoursesPathIsNotAnEmptyShelf()
    {
        Directory.CreateDirectory(Root);
        File.WriteAllText(Courses, "keep");
        var shelf = new ShelfViewModel(new CourseCatalog(Root), _ => Assert.Fail());
        Assert.IsFalse(shelf.IsEmpty);
        Assert.IsNotNull(shelf.Error);
        Assert.AreEqual("keep", File.ReadAllText(Courses));
    }

    [TestMethod]
    public void SelectingSwitchingAndClosingDoNotOpenExplorer()
    {
        Directory.CreateDirectory(Path.Combine(Courses, "a"));
        Directory.CreateDirectory(Path.Combine(Courses, "b"));
        var opened = new List<string>();
        var shelf = new ShelfViewModel(new CourseCatalog(Root), opened.Add);
        Assert.AreEqual("준비 중 2", shelf.Summary);
        Assert.IsFalse(shelf.HasSelection);
        shelf.SelectCommand.Execute(shelf.Courses[0]);
        Assert.IsTrue(shelf.HasSelection);
        shelf.SelectCommand.Execute(shelf.Courses[1]);
        Assert.AreSame(shelf.Courses[1], shelf.SelectedCourse);
        shelf.SelectCommand.Execute(shelf.Courses[1]);
        Assert.IsFalse(shelf.HasSelection);
        shelf.SelectCommand.Execute(shelf.Courses[0]);
        shelf.CloseCommand.Execute(null);
        Assert.IsNull(shelf.SelectedCourse);
        Assert.IsEmpty(opened);
    }

    [TestMethod]
    public void RefreshKeepsSelectionByPathAndClosesWhenFolderDisappears()
    {
        var path = Directory.CreateDirectory(Path.Combine(Courses, "b")).FullName;
        var shelf = new ShelfViewModel(new CourseCatalog(Root), _ => Assert.Fail());
        shelf.SelectCommand.Execute(shelf.Courses.Single());
        File.WriteAllText(Path.Combine(path, "README.md"), "# 새 제목");
        Directory.CreateDirectory(Path.Combine(Courses, "a"));
        shelf.RefreshCommand.Execute(null);
        Assert.AreEqual("새 제목", shelf.SelectedCourse?.Title);
        Assert.AreSame(shelf.Courses[1], shelf.SelectedCourse);
        Directory.Move(path, Path.Combine(Root, "archived"));
        shelf.RefreshCommand.Execute(null);
        Assert.IsFalse(shelf.HasSelection);
    }
}
