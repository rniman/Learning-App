using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Learning.Tests;

[TestClass, DoNotParallelize]
public sealed class ShelfLayoutTests
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("LearningLayout-");

    [TestCleanup]
    public void Cleanup() => _root.Delete(true);

    [STATestMethod]
    public void MissingAndCorruptImagesUseEmbeddedCoverAndFilesAreReleased()
    {
        var path = Path.Combine(_root.FullName, "courses", "과목");
        Directory.CreateDirectory(path);
        var folder = new CourseCatalog(_root.FullName).Read().Single();
        var fallback = CoverConverter.Load(folder);
        Assert.IsTrue(fallback.IsFrozen);
        var images = Directory.CreateDirectory(Path.Combine(_root.FullName, "Library", "Image"));
        var file = Path.Combine(images.FullName, "과목.png");
        File.WriteAllText(file, "not an image");
        Assert.AreSame(fallback, CoverConverter.Load(folder));

        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(fallback));
        using (var stream = File.Create(file)) png.Save(stream);
        var cover = CoverConverter.Load(folder);
        Assert.AreNotSame(fallback, cover);
        File.Delete(file);
        Assert.AreSame(fallback, CoverConverter.Load(folder));
    }

    [STATestMethod]
    [DataRow(false, 1.0)]
    [DataRow(false, 1.25)]
    [DataRow(false, 1.5)]
    [DataRow(true, 1.0)]
    [DataRow(true, 1.25)]
    [DataRow(true, 1.5)]
    public void CardsAndDetailsAdaptToAvailableWidth(bool dark, double scale)
    {
        foreach (var name in new[] { "a", "b", "c" })
        {
            var folder = Directory.CreateDirectory(Path.Combine(_root.FullName, "courses", name));
            File.WriteAllText(Path.Combine(folder.FullName, "README.md"), """
                ---
                title: 긴 제목을 가진 테스트 과목 · 학습 서재에서 읽는 기초 프로그래밍과 자료 구조
                status: active
                progress: { type: count, completed: 8, total: 25 }
                schedule: { type: ongoing }
                next: 테스트 과제
                ---
                """);
        }
        var shelf = new ShelfViewModel(new CourseCatalog(_root.FullName), _ => Assert.Fail());
        var window = new MainWindow(shelf, dark)
        {
            ShowActivated = false, ShowInTaskbar = false, Opacity = 0,
            WindowStyle = WindowStyle.None, Width = 1080, Height = 650
        };
        try
        {
            window.Show();
            var root = (Grid)window.Content;
            var details = (Border)window.FindName("DetailsPane");
            var list = (ItemsControl)window.FindName("CourseList");
            var grid = Descendants(list).OfType<UniformGrid>().Single();
            Assert.AreEqual(3, grid.Columns);
            Assert.AreEqual(Visibility.Collapsed, details.Visibility);
            Assert.AreEqual(dark, ((SolidColorBrush)window.Background).Color.R < 128);
            foreach (var width in new[] { 1080, 730, 430 })
            {
                window.Width = width;
                window.UpdateLayout();
                Assert.AreEqual(Math.Max(1, (int)(list.ActualWidth / 280)), grid.Columns);
                Assert.AreEqual(3, Descendants(grid).OfType<Button>().Count());
                Assert.IsTrue(Descendants(grid).OfType<TextBlock>().Any(t => t.Text == shelf.Courses[0].Title && t.ActualHeight > 30));
                shelf.SelectCommand.Execute(shelf.Courses[0]);
                window.UpdateLayout();
                Assert.AreEqual(1, grid.Columns);
                Assert.IsTrue(details.IsVisible);
                Assert.AreEqual(width < 760 ? 1 : 0, Grid.GetRow(details));
                Assert.IsTrue(details.ActualWidth > 300);
                Assert.IsTrue(Descendants(details).OfType<TextBlock>().Any(t => t.Text == "테스트 과제"));
                var bitmap = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth * scale),
                    (int)Math.Ceiling(root.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
                bitmap.Render(root);
                shelf.CloseCommand.Execute(null);
                window.UpdateLayout();
            }
        }
        finally { window.Close(); }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject element)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
        {
            var child = VisualTreeHelper.GetChild(element, i);
            yield return child;
            foreach (var item in Descendants(child)) yield return item;
        }
    }
}
