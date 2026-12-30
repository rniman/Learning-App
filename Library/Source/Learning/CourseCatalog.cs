using System.IO;

namespace Learning;

public sealed record CourseFolder(string Name, string FullPath, CourseInfo Info)
{
    internal ShelfEntry Entry { get; init; } = new(Name);
    internal DateTime CreatedUtc { get; init; }
    public string Title => Entry.DisplayName ?? Info.Title ?? Name;
    public bool CustomCover => Entry.Cover != null;
    public override string ToString() => Title;
}

public sealed class CourseCatalog(string root)
{
    public string CoursesPath { get; } = Path.Combine(Path.GetFullPath(root), "courses");
    internal LibraryStore Store { get; } = new(Path.GetFullPath(root));
    public string? SettingsError { get; private set; }

    public static string ResolveRoot(string appDirectory)
    {
        // AppContext.BaseDirectory points to Library/App in a release and
        // Library/Source/Learning/bin/... when launched from the IDE.
        for (var dir = new DirectoryInfo(appDirectory); dir.Parent != null; dir = dir.Parent)
        {
            if (dir.Parent.Name.Equals("Library", StringComparison.OrdinalIgnoreCase) &&
                (dir.Name.Equals("App", StringComparison.OrdinalIgnoreCase) ||
                 dir.Name.Equals("Source", StringComparison.OrdinalIgnoreCase)))
                return dir.Parent.Parent!.FullName;
        }
        return Path.GetFullPath(appDirectory);
    }

    public IReadOnlyList<CourseFolder> Read(DateOnly? today = null)
    {
        SettingsError = null;
        List<ShelfEntry> entries;
        try { entries = Store.Read(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SettingsError = $"서재 설정을 읽을 수 없습니다. {ex.Message}";
            entries = [];
        }
        return ReadFolders(entries, today);
    }

    internal IReadOnlyList<CourseFolder> ReadFolders(List<ShelfEntry> entries, DateOnly? today = null)
    {
        var order = entries.Select((entry, i) => (entry.Folder, i))
            .ToDictionary(pair => pair.Folder, pair => pair.i, StringComparer.OrdinalIgnoreCase);
        var courses = new DirectoryInfo(CoursesPath);
        var localDate = today ?? DateOnly.FromDateTime(DateTime.Now);
        try
        {
            var attributes = File.GetAttributes(CoursesPath);
            if ((attributes & FileAttributes.Directory) == 0)
                throw new IOException("courses 경로에 같은 이름의 파일이 있습니다.");
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("courses 폴더가 링크로 연결되어 있습니다.");

            var options = new EnumerationOptions
            {
                IgnoreInaccessible = false,
                RecurseSubdirectories = false,
                AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint
            };
            return courses.EnumerateDirectories("*", options)
                .Where(d => !d.Name.StartsWith('.'))
                .OrderBy(d => order.GetValueOrDefault(d.Name, int.MaxValue))
                .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                .Select(d => new CourseFolder(d.Name, d.FullName, CourseReadme.Read(d, localDate))
                {
                    CreatedUtc = d.CreationTimeUtc,
                    Entry = order.TryGetValue(d.Name, out int index)
                        ? entries[index] with { Folder = d.Name } : new(d.Name)
                })
                .ToArray();
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            // A fresh clone can omit the empty courses directory.
            return [];
        }
    }
}
