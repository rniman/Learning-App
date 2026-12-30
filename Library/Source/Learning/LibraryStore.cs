using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Learning;

// Array order is shelf order. Only folder names and image keys travel between PCs.
internal sealed record ShelfEntry(string Folder, string? DisplayName = null,
    string? Original = null, string? Cover = null);

internal sealed class LibraryStore(string root)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public string DirectoryFor(string child, bool create = false)
    {
        var path = root;
        foreach (var segment in new[] { "Library", child })
        {
            path = Path.Combine(path, segment);
            if (create) Directory.CreateDirectory(path);
            if (Directory.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException($"{segment} 폴더가 링크로 연결되어 있습니다.");
        }
        return path;
    }

    private string Index => Path.Combine(DirectoryFor("Data"), "library.json");

    public List<ShelfEntry> Read()
    {
        try
        {
            var file = Index;
            if ((File.GetAttributes(file) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                throw new IOException("library.json이 일반 파일이 아닙니다.");
            var entries = JsonSerializer.Deserialize<List<ShelfEntry>>(File.ReadAllBytes(file), Json);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (entries == null || entries.Any(e => e == null || !CourseManager.ValidFolder(e.Folder)
                || !names.Add(e.Folder) || (e.Original != null && !CourseManager.ValidFolder(e.Original))
                || (e.Cover != null && !Guid.TryParseExact(e.Cover, "N", out _))
                || (e.DisplayName != null && !CourseManager.ValidTitle(e.DisplayName))))
                throw new JsonException();
            return entries;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return [];
        }
        catch (JsonException ex)
        {
            throw new IOException("Library/Data/library.json의 형식을 확인해 주세요. 기존 설정을 유지했습니다.", ex);
        }
    }

    // Stage and check the settings before touching a course. Publish only after success.
    public void Save(List<ShelfEntry> entries, Action? apply = null, Action? undo = null)
    {
        var data = DirectoryFor("Data", create: true);
        var file = Index;
        var temp = Path.Combine(data, $".library-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(entries, Json));
            bool exists = File.Exists(file);
            using (var check = exists ? File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None) : null)
            {
                apply?.Invoke();
            }
            try { File.Move(temp, file, overwrite: exists); }
            catch
            {
                undo?.Invoke();
                if (apply != null && undo == null)
                    throw new IOException("폴더가 휴지통으로 이동했지만 서재 설정을 저장하지 못했습니다. F5로 목록을 확인하세요.");
                throw;
            }
        }
        finally { File.Delete(temp); }
    }
}
