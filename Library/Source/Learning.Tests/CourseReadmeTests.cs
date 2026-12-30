using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Learning.Tests;

[TestClass]
public sealed class CourseReadmeTests
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("Learning-");
    private CourseCatalog Catalog => new(_root.FullName);

    [TestCleanup]
    public void Cleanup() => _root.Delete(true);

    private string Write(string name, string text)
    {
        var folder = Directory.CreateDirectory(Path.Combine(Catalog.CoursesPath, name));
        var file = Path.Combine(folder.FullName, "README.md");
        File.WriteAllText(file, text, new UTF8Encoding(true));
        return file;
    }

    private static string Document(string progress, string status = "planned", string schedule = "type: unspecified") =>
        $$"""
        ---
        title: Sample · Python 기초
        status: {{status}}
        progress: { {{progress}} }
        schedule: { {{schedule}} }
        goal: 독립 제작
        last: 조건문 연습
        next: 반복문으로 구구단 만들기
        duration: 30분
        tags: [course]
        ---
        # 원본 제목
        본문의 100%는 진도로 해석하지 않는다.
        """;

    [TestMethod]
    public void CountIsCalculatedAndDocumentsRemainUntouched()
    {
        var path = Write("Sample", Document("type: count, completed: 3, total: 10", "active"));
        var original = File.ReadAllBytes(path);
        var course = Catalog.Read().Single();
        Assert.AreEqual("Sample", course.Name);
        Assert.AreEqual("Sample · Python 기초", course.Title);
        Assert.AreEqual("진행 중", course.Info.Status);
        Assert.AreEqual(30m, course.Info.Percent);
        Assert.AreEqual("3/10회 · 30%", course.Info.ProgressText);
        Assert.AreEqual("반복문으로 구구단 만들기", course.Info.Next);
        Assert.AreEqual("30분", course.Info.Duration);
        Assert.AreEqual("독립 제작", course.Info.Goal);
        Assert.AreEqual("조건문 연습", course.Info.Last);
        Assert.IsNull(course.Info.Issue);
        CollectionAssert.AreEqual(original, File.ReadAllBytes(path));
    }

    [TestMethod]
    public void UnknownIsDistinctFromZeroAndRefreshReadsChanges()
    {
        Write("basics", Document("type: unknown, label: 진단 전"));
        Write("project", Document("type: percent, value: 0, label: 실습"));
        var shelf = new ShelfViewModel(Catalog, _ => Assert.Fail());
        Assert.AreEqual("진단 전", shelf.Courses[0].Info.ProgressText);
        Assert.IsFalse(shelf.Courses[0].Info.HasPercent);
        Assert.AreEqual("실습 · 0%", shelf.Courses[1].Info.ProgressText);
        Assert.AreEqual(0m, shelf.Courses[1].Info.Percent);
        Write("project", Document("type: percent, value: 12.5", "paused", "type: ongoing"));
        shelf.RefreshCommand.Execute(null);
        Assert.AreEqual(12.5m, shelf.Courses[1].Info.Percent);
        Assert.AreEqual("일시정지 · 상시", shelf.Courses[1].Info.StatusLine);
    }

    [TestMethod]
    [DataRow("type: count, completed: 1, total: 0")]
    [DataRow("type: count, completed: -1, total: 3")]
    [DataRow("type: count, completed: 5, total: 3")]
    [DataRow("type: count, completed: 1")]
    [DataRow("type: percent, value: -1")]
    [DataRow("type: percent, value: 100.1")]
    [DataRow("type: percent, value: null")]
    [DataRow("type: other")]
    public void InvalidNumbersNeverBecomeZero(string progress)
    {
        Write("bad", Document(progress));
        var info = Catalog.Read().Single().Info;
        Assert.IsTrue(info.NeedsReview);
        Assert.IsNull(info.Percent);
        Assert.IsNull(info.ProgressText);
        Assert.AreEqual("반복문으로 구구단 만들기", info.Next);
    }

    [TestMethod]
    [DataRow("2027-01-02", "D-2")]
    [DataRow("2026-12-31", "D-Day")]
    [DataRow("2026-12-29", "D+2")]
    public void DeadlineDoesNotOverrideStatus(string deadline, string expected)
    {
        Write("course", Document("type: percent, value: 100", "active", $"type: deadline, deadline: {deadline}"));
        var info = Catalog.Read(new DateOnly(2026, 12, 31)).Single().Info;
        Assert.AreEqual("진행 중", info.Status);
        Assert.AreEqual(expected, info.Schedule);
        Assert.AreEqual(100m, info.Percent);
    }

    [TestMethod]
    public void MalformedAndUnreadableDocumentsDoNotHideHealthyCourses()
    {
        Write("bad", "---\nprogress: [\n---\n# 오류 과목");
        Write("broken", "---\ntitle: 닫히지 않음");
        Write("date", Document("type: unknown", schedule: "type: deadline, deadline: 2027-02-30"));
        Write("duplicate", "---\ntitle: 첫째\ntitle: 둘째\n---");
        Write("invalid", Document("type: unknown", "unexpected"));
        var file = Write("locked", Document("type: percent, value: 10"));
        Write("ok", Document("type: count, completed: 25, total: 25", "completed"));
        using var locked = File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var shelf = new ShelfViewModel(Catalog, _ => Assert.Fail());
        Assert.IsNull(shelf.Error);
        Assert.AreEqual(7, shelf.Courses.Count);
        Assert.AreEqual("오류 과목", shelf.Courses[0].Title);
        Assert.IsTrue(shelf.Courses.Take(6).All(c => c.Info.Status == "정보 확인 필요"));
        Assert.AreEqual("완료", shelf.Courses.Last().Info.Status);
    }

    [TestMethod]
    public void LegacyReadmeKeepsTitleWhileMissingReadmeShowsPreparation()
    {
        Directory.CreateDirectory(Path.Combine(Catalog.CoursesPath, "empty"));
        Write("legacy", "\n# 자료 구조\n\n첫 수업을 준비합니다.");
        var courses = Catalog.Read();
        Assert.AreEqual("empty", courses[0].Title);
        Assert.AreEqual("준비 중", courses[0].Info.Status);
        Assert.AreEqual("자료 구조", courses[1].Title);
        Assert.IsTrue(courses[1].Info.NeedsReview);
        Assert.IsNull(courses[1].Info.Percent);
    }
}
