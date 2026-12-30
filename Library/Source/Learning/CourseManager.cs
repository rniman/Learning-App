using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace Learning;

public sealed class CourseManager(CourseCatalog catalog)
{
    private readonly LibraryStore _store = catalog.Store;
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    internal static bool ValidFolder(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255 || name != name.Trim() ||
            name.StartsWith('.') || name.EndsWith('.') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return false;

        var stem = name.Split('.')[0].TrimEnd().ToUpperInvariant();
        return stem is not ("CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$") &&
            !(stem.Length == 4 && stem[..3] is "COM" or "LPT" && "0123456789¹²³".Contains(stem[3]));
    }

    internal static bool ValidTitle(string? name) =>
        !string.IsNullOrWhiteSpace(name) && !name.Any(char.IsControl);

    private string PathFor(string name)
    {
        if (!ValidFolder(name))
            throw new IOException("폴더 이름에 Windows 예약어, 경로 구분자, 앞뒤 공백이나 앞뒤 점을 쓸 수 없습니다.");
        var path = Path.GetFullPath(Path.Combine(catalog.CoursesPath, name));
        if (!Names.Equals(Path.GetDirectoryName(path), catalog.CoursesPath))
            throw new IOException("courses 바로 아래의 폴더만 관리할 수 있습니다.");
        return path;
    }

    private static void CheckDirectory(string path)
    {
        const FileAttributes flags = FileAttributes.Directory | FileAttributes.ReparsePoint |
            FileAttributes.Hidden | FileAttributes.System;
        if ((File.GetAttributes(path) & flags) != FileAttributes.Directory)
            throw new IOException("링크, 정션 또는 숨김 폴더는 관리할 수 없습니다.");
    }

    private void Check(CourseFolder course)
    {
        if (!Names.Equals(PathFor(course.Name), course.FullPath))
            throw new IOException("과목 경로가 올바르지 않습니다.");
        CheckDirectory(catalog.CoursesPath);
        CheckDirectory(course.FullPath);
        if (Directory.GetCreationTimeUtc(course.FullPath) != course.CreatedUtc)
            throw new IOException("과목 폴더가 변경되었습니다. 새로고침 후 확인해 주세요.");
    }

    private List<ShelfEntry> Entries() =>
        catalog.ReadFolders(_store.Read()).Select(c => c.Entry).ToList();

    private int Locate(List<ShelfEntry> entries, CourseFolder course)
    {
        Check(course);
        int index = entries.IndexOf(course.Entry);
        if (index < 0 || !Names.Equals(course.Entry.Folder, course.Name))
            throw new IOException("서재가 변경되었습니다. F5로 새로고침한 뒤 다시 시도하세요.");
        return index;
    }

    private string Destination(string name, string? previous = null)
    {
        var path = PathFor(name);
        if (Directory.Exists(catalog.CoursesPath)) CheckDirectory(catalog.CoursesPath);
        if (!Names.Equals(previous, name) && Path.Exists(path))
            throw new IOException("같은 이름의 폴더나 파일이 있습니다. 다른 폴더 이름을 입력하세요.");
        return path;
    }

    private static string? DisplayName(string title, string fallback)
    {
        if (!ValidTitle(title)) throw new IOException("과목 이름을 입력하세요.");
        return title.Trim() == fallback ? null : title.Trim();
    }

    public void Add(string title, string folder)
    {
        var path = Destination(folder);
        var entries = Entries();
        entries.Add(new(folder, DisplayName(title, folder)));
        _store.Save(entries, () =>
        {
            Directory.CreateDirectory(catalog.CoursesPath);
            CheckDirectory(catalog.CoursesPath);
            // CreateDirectoryW fails atomically if another process won the name.
            if (!CreateDirectoryW(path, IntPtr.Zero)) throw new Win32Exception();
        }, () => Directory.Delete(path, recursive: false));
    }

    public void Rename(CourseFolder course, string title, string folder)
    {
        var entries = Entries();
        int index = Locate(entries, course);
        var destination = Destination(folder, course.Name);
        var old = entries[index];
        bool move = folder != course.Name;
        entries[index] = old with
        {
            Folder = folder,
            DisplayName = DisplayName(title, course.Info.Title ?? folder),
            Original = move ? old.Original ?? course.Name : old.Original
        };
        if (!move) _store.Save(entries);
        else _store.Save(entries, () =>
        {
            Check(course);
            Move(course.FullPath, destination);
        }, () => Move(destination, course.FullPath));
    }

    private static void Move(string from, string to)
    {
        // Unlike Directory.Move, MoveFile supports a case-only rename on Windows.
        if (!MoveFileW(from, to)) throw new Win32Exception();
    }

    public void Reorder(CourseFolder source, CourseFolder target)
    {
        var entries = Entries();
        int from = Locate(entries, source), to = Locate(entries, target);
        if (from == to) return;
        entries.RemoveAt(from);
        entries.Insert(to, source.Entry);
        _store.Save(entries);
    }

    public void ChangeCover(CourseFolder course, string? source)
    {
        var entries = Entries();
        int index = Locate(entries, course);
        var id = source == null ? null : Guid.NewGuid().ToString("N");
        entries[index] = course.Entry with { Cover = id };
        if (source == null)
        {
            _store.Save(entries);
            return;
        }

        var image = CoverConverter.Import(source);
        var file = Path.Combine(_store.DirectoryFor("Image", create: true), id + ".png");
        _store.Save(entries, () =>
        {
            using var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write);
            stream.Write(image);
        }, () => File.Delete(file));
    }

    public bool Delete(CourseFolder course, Func<string, bool> confirm)
    {
        Check(course);
        var warning = $"정말로 삭제하시겠습니까?\n\n{course.Title}\n{course.FullPath}\n\n" +
            "이 폴더와 안에 있는 학습 기록, 메모, 실습 파일 및 하위 Git 저장소를 모두 휴지통으로 보냅니다.\n" +
            "Git에 없는 파일은 저장소에서 복구할 수 없습니다.";
        if (!confirm(warning)) return false;

        var entries = Entries();
        entries.RemoveAt(Locate(entries, course));
        _store.Save(entries, () =>
        {
            Check(course);
            RecycleBin.Send(course.FullPath);
        });
        return true;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool CreateDirectoryW(string path, IntPtr security);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool MoveFileW(string from, string to);
}
