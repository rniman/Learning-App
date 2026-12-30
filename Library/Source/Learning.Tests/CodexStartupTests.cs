using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Learning.Tests;

[TestClass]
public sealed class CodexStartupTests
{
    private readonly CodexConnection _link = new(CodexMode.Link, null);
    private readonly LessonRequest _request = new("시작", Path.Combine(Path.GetTempPath(), "courses", "Sample"), "$study study start");
    private readonly List<(CodexMode Mode, string Folder, bool Draft)> _calls = [];

    private Task<string> Record(CodexConnection target, LessonRequest request, bool prefill, CancellationToken token)
    {
        _calls.Add((target.Mode, request.Workspace, prefill && target.Mode == CodexMode.Link));
        return Task.FromResult(target.Mode.ToString());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ClosedDesktopGetsFolderFirstThenOneLinkWhenReady(bool prefill)
    {
        var ready = false;
        var startup = new CodexStartup(() => ready, () => "codex.exe", Record, TimeSpan.FromSeconds(3));
        var pending = startup.OpenAsync(_link, _request, prefill);
        Assert.IsFalse(pending.IsCompleted);
        Assert.AreEqual((CodexMode.Cli, _request.Workspace, false), _calls.Single());
        ready = true;
        Assert.AreEqual("Link", await pending);
        Assert.HasCount(2, _calls);
        Assert.AreEqual((CodexMode.Link, _request.Workspace, prefill), _calls[1]);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task RunningDesktopOrAbsentCliUsesOriginalLinkOnly(bool running)
    {
        var startup = new CodexStartup(() => running,
            () => running ? throw new AssertFailedException() : null, Record, TimeSpan.Zero);
        await startup.OpenAsync(_link, _request, true);
        Assert.AreEqual((CodexMode.Link, _request.Workspace, true), _calls.Single());
    }

    [TestMethod]
    public async Task ManualCliNeverOpensASecondChat()
    {
        var startup = new CodexStartup(() => throw new AssertFailedException(),
            () => throw new AssertFailedException(), Record, TimeSpan.Zero);
        await startup.OpenAsync(new(CodexMode.Cli, "codex.exe"), _request, true);
        Assert.AreEqual((CodexMode.Cli, _request.Workspace, false), _calls.Single());
    }

    [TestMethod]
    public async Task NoDelayedDraftAfterSwitchingCourseOrClosingDialog()
    {
        using var cancel = new CancellationTokenSource();
        var startup = new CodexStartup(() => false, () => "codex.exe", Record, TimeSpan.FromSeconds(3));
        var pending = startup.OpenAsync(_link, _request, true, cancel.Token);
        cancel.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => pending);
        Assert.AreEqual(CodexMode.Cli, _calls.Single().Mode);
    }

    [TestMethod]
    public async Task TimeoutNeverRetriesOrSendsADraft()
    {
        var startup = new CodexStartup(() => false, () => "codex.exe", Record, TimeSpan.Zero);
        await Assert.ThrowsAsync<IOException>(() => startup.OpenAsync(_link, _request, true));
        Assert.AreEqual(CodexMode.Cli, _calls.Single().Mode);
    }

    [TestMethod]
    public async Task FailedCliDoesNotSendLink()
    {
        var startup = new CodexStartup(() => false, () => "codex.exe", (connection, request, flag, token) =>
        {
            Record(connection, request, flag, token);
            throw new IOException("CLI failed");
        }, TimeSpan.Zero);
        await Assert.ThrowsAsync<IOException>(() => startup.OpenAsync(_link, _request, true));
        Assert.AreEqual(CodexMode.Cli, _calls.Single().Mode);
    }
}
