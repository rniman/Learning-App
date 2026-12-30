using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

// The default run never opens a chat. Only the two explicit launch modes do.
internal static class Program
{
    private const string Prompt = "Sample 수업을 준비해 주세요.";

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            switch (args)
            {
                case [] or ["check"]:
                    Check();
                    return 0;
                case ["link", var folder]:
                    var uri = ChatUri(ExistingFolder(folder), Prompt);
                    Console.WriteLine(uri);
                    using (Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }))
                        Console.WriteLine("Windows accepted the URI. Check the workspace and unsent draft in Codex.");
                    return 0;
                case ["cli", var target, var cli]:
                    var path = Path.GetFullPath(cli);
                    if (!File.Exists(path) || !Path.GetFileName(path).Equals("codex.exe", StringComparison.OrdinalIgnoreCase))
                        throw new ArgumentException("Specify the path to the installed codex.exe CLI.");
                    using (var process = Process.Start(CliRequest(path, ExistingFolder(target))))
                    {
                        if (process == null || !process.WaitForExit(15000))
                            throw new InvalidOperationException("CLI result unknown. Check Codex before retrying.");
                        Console.WriteLine($"CLI exit code: {process.ExitCode}. Check the workspace in Codex.");
                        return process.ExitCode;
                    }
                default:
                    Console.Error.WriteLine("Usage: CodexProbe check | link <folder> | cli <folder> <codex.exe>");
                    return 2;
            }
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    private static string ExistingFolder(string folder)
    {
        var fullPath = Path.GetFullPath(folder);
        if (!Directory.Exists(fullPath))
            throw new DirectoryNotFoundException($"Workspace does not exist: {fullPath}");
        return fullPath;
    }

    private static string ChatUri(string path, string prompt) =>
        $"codex://new?path={Uri.EscapeDataString(path)}&prompt={Uri.EscapeDataString(prompt)}";

    private static ProcessStartInfo CliRequest(string executable, string path) =>
        new(executable) { UseShellExecute = false, ArgumentList = { "app", path } };

    private static void Check()
    {
        using var registration = Registry.ClassesRoot.OpenSubKey("codex");
        Console.WriteLine(registration?.GetValue("URL Protocol") is string
            ? "DETECTED codex URL protocol (not a UI test)"
            : "NOT DETECTED codex URL protocol");

        VerifyRequest(Path.Combine(Path.GetTempPath(), "courses", "Sample"), Prompt);
        VerifyRequest(@"D:\학습 자료\courses\C# 기초 & 실습 100%", Prompt + Environment.NewLine + "memo.md를 확인해 주세요. #1 + 2 = 3?");
        try
        {
            ExistingFolder(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()));
            throw new InvalidOperationException("Missing folder accepted");
        }
        catch (DirectoryNotFoundException)
        {
            Console.WriteLine("PASS missing folder rejected");
        }

        CheckFont("Georgia", FontWeights.Bold, "Learning");
        CheckFont("Noto Sans KR", FontWeights.Normal, "반복문 연습 3/10회 · 30%");
        CheckFont("Noto Sans KR", FontWeights.Medium, "진행 중 · 예정");
        CheckFont("Noto Sans KR", FontWeights.Bold, "Python 기초와 연습 문제");
        CheckFont("Cascadia Mono", FontWeights.Normal, Prompt);
        CheckFont("Yu Gothic", FontWeights.Medium, "ねこ ココア 日本語");

    }

    private static void VerifyRequest(string path, string prompt)
    {
        var uri = new Uri(ChatUri(path, prompt));
        var fields = System.Web.HttpUtility.ParseQueryString(uri.Query);
        if (uri.Scheme != "codex" || uri.Host != "new" || uri.Fragment.Length != 0 ||
            fields.Count != 2 || fields["path"] != path || fields["prompt"] != prompt)
            throw new InvalidOperationException($"URI round trip failed: {path}");
        var cli = CliRequest("codex.exe", path);
        if (cli.UseShellExecute || !cli.ArgumentList.SequenceEqual(["app", path]))
            throw new InvalidOperationException("CLI arguments changed");
        Console.WriteLine($"PASS URI round trip and CLI arguments: {path}");
    }

    private static void CheckFont(string family, FontWeight weight, string sample)
    {
        var face = new Typeface(new FontFamily(family), FontStyles.Normal, weight, FontStretches.Normal);
        if (!face.TryGetGlyphTypeface(out var glyphs) ||
            !glyphs.FamilyNames.Values.Contains(family, StringComparer.OrdinalIgnoreCase) ||
            sample.Any(c => !glyphs.CharacterToGlyphMap.TryGetValue(c, out var id) || id == 0))
        {
            Console.WriteLine($"FALLBACK required: {family} {weight}");
            return;
        }
        Console.WriteLine($"PASS {family} {weight} (resolved {glyphs.Weight}): {sample}");
    }
}
