using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace Learning;

public sealed class ColumnCountConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is double width ? Math.Max(1, (int)(width / 280)) : 1;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class CoverConverter : IValueConverter
{
    private static readonly Lazy<BitmapSource> DefaultCover = new(() =>
    {
        using var stream = typeof(CoverConverter).Assembly.GetManifestResourceStream("Learning.DefaultCover.png")!;
        return Decode(stream);
    });

    public static BitmapSource Load(CourseFolder course)
    {
        var root = Directory.GetParent(course.FullPath)!.Parent!.FullName;
        string images;
        try { images = new LibraryStore(root).DirectoryFor("Image"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return DefaultCover.Value; }
        var original = course.Entry.Original ?? course.Name;
        var files = Extensions.Select(suffix => original + suffix);
        if (course.Entry.Cover is string id) files = files.Prepend(id + ".png");
        foreach (var file in files)
        {
            var path = Path.Combine(images, file);
            if (!File.Exists(path)) continue;
            try
            {
                if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) continue;
                using var stream = File.OpenRead(path);
                return Decode(stream);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
                NotSupportedException or FormatException or ArgumentException or
                System.Runtime.InteropServices.COMException)
            {
                // A missing decoder, truncated image or locked file only affects this cover.
            }
        }
        return DefaultCover.Value;
    }

    private static readonly string[] Extensions = [".png", ".jpg", ".jpeg", ".webp"];

    private static bool Supports(string file) =>
        Extensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase);

    public static string? DroppedImage(IDataObject data) =>
        data.GetDataPresent(DataFormats.FileDrop, false) &&
        data.GetData(DataFormats.FileDrop, false) is string[] { Length: 1 } files && Supports(files[0])
            ? files[0] : null;

    internal static byte[] Import(string path)
    {
        if (!Supports(path)) throw new IOException("PNG, JPG 또는 WebP 이미지를 선택하세요.");
        using var source = File.OpenRead(path);
        if (source.Length > 32 * 1024 * 1024) throw new IOException("32MB 이하의 이미지를 선택하세요.");
        Span<byte> header = stackalloc byte[12];
        if (source.Length < header.Length) throw new IOException("이미지 파일이 비어 있거나 손상되었습니다.");
        source.ReadExactly(header);
        bool matches = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => header.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            ".webp" => header.StartsWith("RIFF"u8) && header[8..].SequenceEqual("WEBP"u8),
            _ => header[0] == 255 && header[1] == 216 && header[2] == 255
        };
        if (!matches) throw new IOException("확장자와 이미지 형식이 일치하지 않습니다.");
        source.Position = 0;
        try
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(Decode(source)));
            using var result = new MemoryStream();
            encoder.Save(result);
            return result.ToArray();
        }
        catch (Exception ex) when (ex is NotSupportedException or FormatException or ArgumentException or
            InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            throw new IOException("이미지를 읽을 수 없습니다. 파일과 Windows 이미지 코덱을 확인하세요.", ex);
        }
    }

    private static BitmapSource Decode(Stream stream)
    {
        var frame = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        int width = frame.PixelWidth, height = frame.PixelHeight;
        if ((long)width * height > 50_000_000)
            throw new IOException("5천만 화소 이하의 이미지를 선택하세요.");
        stream.Position = 0;
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        if (width >= height && width > 960) bitmap.DecodePixelWidth = 960;
        else if (height > 960) bitmap.DecodePixelHeight = 960;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is CourseFolder course ? Load(course) : DependencyProperty.UnsetValue;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class SelectedCourseConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values[0] is CourseFolder course && course.Equals(values[1]);

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
