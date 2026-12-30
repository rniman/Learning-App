using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Learning;

public enum AppTheme { System, Light, Dark }
public enum ConnectionCheck { Pending, Confirmed, Partial, Failed }

public sealed record AppSettings
{
    public AppTheme Theme { get; init; } = AppTheme.System;
    public bool RefreshOnStart { get; init; } = true;
    public bool PrefillPrompt { get; init; } = true;
    public bool ReferenceMemo { get; init; } = true;
    public bool MinimizeAfterLaunch { get; init; }
    public string? CliPath { get; init; }
    public ConnectionCheck LastCheck { get; init; }
    public CodexMode CheckedMode { get; init; }
}

internal sealed class SettingsStore(LibraryStore library)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    private byte[]? _original;
    private bool _damaged;
    public string? Warning { get; private set; }

    private static byte[]? Read(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
                throw new IOException("settings.json이 일반 파일이 아닙니다.");
            return File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public AppSettings Load()
    {
        try
        {
            _original = Read(Path.Combine(library.DirectoryFor("Data"), "settings.json"));
            if (_original == null) return new();
            var settings = JsonSerializer.Deserialize<AppSettings>(_original, Json) ?? throw new JsonException();
            if (settings.CliPath != null && !CodexConnection.IsCli(settings.CliPath))
                Warning = "지정한 Codex CLI를 열 수 없습니다. 설정에서 자동 감지 또는 찾아보기를 선택하세요.";
            return settings;
        }
        catch (JsonException)
        {
            _damaged = true;
            Warning = "settings.json을 읽을 수 없어 기본값으로 시작했습니다. 설정을 저장하면 원본을 백업합니다.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Warning = $"설정에 접근할 수 없어 기본값으로 시작했습니다. {ex.Message}";
        }
        return new();
    }

    public void Save(AppSettings settings)
    {
        if (settings.CliPath != null && !CodexConnection.IsCli(settings.CliPath))
            throw new IOException(CodexConnection.InvalidCli);

        var data = library.DirectoryFor("Data", create: true);
        var file = Path.Combine(data, "settings.json");
        var temp = Path.Combine(data, $".settings-{Guid.NewGuid():N}.tmp");
        var bytes = JsonSerializer.SerializeToUtf8Bytes(settings, Json);
        try
        {
            File.WriteAllBytes(temp, bytes);
            var current = Read(file);
            if (current == null ? _original != null : _original == null || !current.SequenceEqual(_original))
                throw new IOException("설정 파일이 외부에서 바뀌었습니다. 앱을 다시 열어 확인하세요.");
            if (current == null) File.Move(temp, file);
            else File.Replace(temp, file, _damaged ? Path.Combine(data, $"settings.{Guid.NewGuid():N}.bak") : null);
            _original = bytes;
            _damaged = false;
            Warning = null;
        }
        finally { File.Delete(temp); }
    }
}
