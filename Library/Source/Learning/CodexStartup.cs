using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace Learning;

// A cold desktop can accept the draft before it can select a workspace.
// Start with a folder-only request and reserve the single deep link for the running app.
internal sealed class CodexStartup(
    Func<bool> windowReady,
    Func<string?> findCli,
    Func<CodexConnection, LessonRequest, bool, CancellationToken, Task<string>> launch,
    TimeSpan readyTimeout)
{
    public static CodexStartup Desktop { get; } = new(
        HasDesktopWindow, CodexConnection.FindCli,
        (connection, request, prefill, token) => connection.LaunchOnceAsync(request, prefill, token),
        TimeSpan.FromSeconds(20));

    public async Task<string> OpenAsync(CodexConnection connection, LessonRequest request,
        bool prefill, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        if (connection.Mode == CodexMode.Link && !windowReady() && findCli() is string cli)
        {
            var folderOnly = new CodexConnection(CodexMode.Cli, cli);
            await launch(folderOnly, request, false, cancellation);
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            wait.CancelAfter(readyTimeout);
            try
            {
                while (!windowReady()) await Task.Delay(200, wait.Token);
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            {
                throw new IOException("Codex 창이 준비되지 않아 초안을 열지 않았습니다. 앱이 열린 후 다시 시도하세요.");
            }
        }
        cancellation.ThrowIfCancellationRequested();
        return await launch(connection, request, prefill, cancellation);
    }

    internal static bool HasDesktopWindow()
    {
        // OpenAI.Codex currently ships ChatGPT.exe. Older releases use Codex.exe.
        using var current = Process.GetCurrentProcess();
        foreach (var name in new[] { "ChatGPT", "Codex" })
        {
            var processes = Process.GetProcessesByName(name);
            try
            {
                foreach (var process in processes)
                {
                    try
                    {
                        if (process.SessionId == current.SessionId && process.MainWindowHandle != IntPtr.Zero &&
                            process.WaitForInputIdle(0)) return true;
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException)
                    {
                        // A helper, console process or a process that has just exited.
                    }
                }
            }
            finally
            {
                foreach (var process in processes) process.Dispose();
            }
        }
        return false;
    }
}
