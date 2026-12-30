using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection.PortableExecutable;
using System.Security;
using Microsoft.Win32;

namespace Learning;

public enum CodexMode { Unavailable, Link, Cli }

public sealed record CodexConnection(CodexMode Mode, string? CliPath)
{
    public const string InvalidCli = "Codex CLI의 codex.exe를 선택하세요. 데스크톱 앱 실행 파일은 사용할 수 없습니다.";

    public static bool IsCli(string path)
    {
        try
        {
            if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\") ||
                !Path.GetFileName(path).Equals("codex.exe", StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(path)) return false;
            // The desktop GUI and CLI share the same filename on Windows.
            using var stream = File.OpenRead(path);
            using var pe = new PEReader(stream);
            return !pe.PEHeaders.IsDll && pe.PEHeaders.PEHeader?.Subsystem == Subsystem.WindowsCui;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            BadImageFormatException or ArgumentException or SecurityException or NotSupportedException)
        {
            return false;
        }
    }

    private static bool Registered()
    {
        try
        {
            using var key = Registry.ClassesRoot.OpenSubKey("codex");
            return key?.GetValue("URL Protocol") is string;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }
    }

    private static IEnumerable<string> Candidates()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        yield return Path.Combine(local, "Programs", "OpenAI", "Codex", "bin", "codex.exe");
        foreach (var entry in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            var directory = entry.Trim().Trim('"');
            if (Path.IsPathFullyQualified(directory))
                yield return Path.Combine(directory, "codex.exe");
        }
    }

    public static CodexConnection Detect(string? manual) => Resolve(manual, Registered(), Candidates());
    public static string? FindCli() => Candidates().FirstOrDefault(IsCli);

    public static CodexConnection Resolve(string? manual, bool protocol, IEnumerable<string> candidates)
    {
        if (manual != null)
            return new(IsCli(manual) ? CodexMode.Cli : CodexMode.Unavailable, manual);
        if (protocol) return new(CodexMode.Link, null);
        string? cli = candidates.FirstOrDefault(IsCli);
        return new(cli == null ? CodexMode.Unavailable : CodexMode.Cli, cli);
    }

    public string Status(ConnectionCheck check) => Mode switch
    {
        CodexMode.Unavailable => "연결 안 됨",
        _ when check == ConnectionCheck.Failed => "연결 안 됨",
        CodexMode.Link when check == ConnectionCheck.Confirmed => "연결됨",
        CodexMode.Cli => "제한적 연결",
        _ when check == ConnectionCheck.Partial => "제한적 연결",
        _ => "확인 필요"
    };

    public ProcessStartInfo BuildRequest(LessonRequest request, bool prefill)
    {
        if (!Directory.Exists(request.Workspace)) throw new IOException("작업 폴더를 찾을 수 없습니다.");
        if (Mode == CodexMode.Link)
            return new ProcessStartInfo(request.Link(prefill)) { UseShellExecute = true };
        if (Mode != CodexMode.Cli || CliPath == null || !IsCli(CliPath))
            throw new IOException(CliPath == null ? "설정에서 Codex 연결을 확인하세요." : InvalidCli);
        return new ProcessStartInfo(CliPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(CliPath)!,
            ArgumentList = { "app", request.Workspace }
        };
    }

    public Task<string> LaunchAsync(LessonRequest request, bool prefill, CancellationToken cancellation = default) =>
        CodexStartup.Desktop.OpenAsync(this, request, prefill, cancellation);

    internal async Task<string> LaunchOnceAsync(LessonRequest request, bool prefill, CancellationToken cancellation)
    {
        var start = BuildRequest(request, prefill);
        cancellation.ThrowIfCancellationRequested();
        using var process = Process.Start(start);
        if (Mode == CodexMode.Link)
        {
            var folder = Path.GetFileName(Path.TrimEndingDirectorySeparator(request.Workspace));
            return prefill ? $"새 채팅을 요청했습니다. 프로젝트가 ‘{folder}’인지 확인한 뒤 전송하세요."
                : $"초안 없이 새 채팅을 요청했습니다. 프로젝트가 ‘{folder}’인지 확인하세요.";
        }

        if (process == null) throw new IOException("Codex CLI가 실행되지 않았습니다.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new IOException("CLI 응답이 늦습니다. 다시 시도하기 전에 Codex 창을 확인하세요.");
        }
        if (process.ExitCode != 0) throw new IOException($"Codex CLI 종료 코드 {process.ExitCode}");
        return "CLI로 폴더 열기를 요청했습니다. 시작 메시지를 복사해 붙여 넣으세요.";
    }

    public static bool LaunchError(Exception ex) => ex is IOException or UnauthorizedAccessException or
        Win32Exception or InvalidOperationException or SecurityException or NotSupportedException or ArgumentException;
}
