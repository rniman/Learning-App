using System.IO;
using System.Text;

namespace Learning;

// One instance per open course. Null means the file did not yet exist.
internal sealed class CourseMemo(string folder)
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly string _path = Path.Combine(folder, "memo.md");
    private string? _original;

    public string Load()
    {
        _original = ReadCurrent();
        return _original ?? "";
    }

    public void ValidateFolder()
    {
        var parent = Directory.GetParent(folder)!.FullName;
        if (!Directory.Exists(folder) || !Directory.Exists(parent) ||
            File.GetAttributes(parent).HasFlag(FileAttributes.ReparsePoint) ||
            File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("과목 폴더가 이동되었거나 링크로 변경되었습니다.");
    }

    private string? ReadCurrent()
    {
        ValidateFolder();
        try
        {
            if ((File.GetAttributes(_path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
                throw new IOException("memo.md가 일반 파일이 아닙니다.");
            return File.ReadAllText(_path, Utf8);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    public void Save(string text)
    {
        ValidateFolder();
        if (_original == null && string.IsNullOrWhiteSpace(text)) return;
        var temporary = Path.Combine(folder, $".memo-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporary, text, Utf8);
            // Check immediately before replacement. A new file must never replace another writer's file.
            var current = ReadCurrent();
            if (current != text)
            {
                if (current != _original)
                    throw new IOException("다른 곳에서 메모가 바뀌었습니다. 입력 내용을 복사한 뒤 파일을 다시 읽어 주세요.");
                File.Move(temporary, _path, overwrite: _original != null);
            }
            _original = text;
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
