using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;

namespace Learning;

public sealed class LessonSession : INotifyPropertyChanged
{
    private readonly CourseFolder _course;
    private readonly CourseMemo _memo;
    private readonly DispatcherTimer _autosave = new() { Interval = TimeSpan.FromMilliseconds(650) };
    private string _saved = "";
    private string _text = "";
    private bool _includeMemo;

    public LessonSession(CourseFolder course, bool includeMemo = true)
    {
        _course = course;
        _memo = new CourseMemo(course.FullPath);
        _includeMemo = includeMemo;
        _autosave.Tick += (_, _) => TrySave();
        Reload();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public bool ReadOnly { get; private set; }
    public bool IsDirty => _text != _saved;
    public bool HasMemo => !string.IsNullOrWhiteSpace(_text);
    public string? MemoError { get; private set; }
    public string? Notice { get; private set; }
    public string SaveStatus => ReadOnly ? "읽기 실패" : IsDirty ? "저장 대기 중" : HasMemo ? "저장됨" : "자동 저장";
    public LessonRequest Request { get; private set; } = null!;

    public string MemoText
    {
        get => _text;
        set
        {
            if (ReadOnly || _text == value) return;
            _text = value;
            _autosave.Stop();
            if (IsDirty) _autosave.Start();
            else MemoError = null;
            Update();
        }
    }

    public bool IncludeMemo
    {
        get => _includeMemo;
        set
        {
            _includeMemo = value;
            Update();
        }
    }

    private void Update(string? notice = null, bool reloaded = false)
    {
        Request = LessonRequest.Create(_course, IncludeMemo && HasMemo);
        Notice = notice;
        // Do not push Text back into the editor during typing or IME composition.
        if (reloaded) Changed(nameof(MemoText));
        Changed(nameof(ReadOnly));
        Changed(nameof(IsDirty));
        Changed(nameof(HasMemo));
        Changed(nameof(MemoError));
        Changed(nameof(SaveStatus));
        Changed(nameof(IncludeMemo));
        Changed(nameof(Request));
        Changed(nameof(Notice));
    }

    private void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    // Callers must confirm before explicitly discarding a dirty draft.
    public void Reload()
    {
        _autosave.Stop();
        try
        {
            _text = _saved = _memo.Load();
            ReadOnly = false;
            MemoError = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            ReadOnly = true;
            _text = _saved = "";
            MemoError = $"메모를 읽지 못했습니다. {ex.Message}";
        }
        Update(reloaded: true);
    }

    public bool TrySave()
    {
        _autosave.Stop();
        if (!IsDirty) return true;
        try
        {
            _memo.Save(_text);
            _saved = _text;
            MemoError = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
                                   DecoderFallbackException or EncoderFallbackException)
        {
            MemoError = $"메모가 저장되지 않았습니다. {ex.Message}";
        }
        Update();
        return !IsDirty;
    }

    public async Task<bool> StartAsync(Func<LessonRequest, Task<string>> launch)
    {
        if (!TrySave()) return false;
        try
        {
            _memo.ValidateFolder();
            if (!ReadOnly)
            {
                var latest = _memo.Load();
                if (latest != _saved)
                {
                    _saved = _text = latest;
                    Update("외부에서 바뀐 메모를 불러왔습니다. 확인 후 다시 눌러 주세요.", reloaded: true);
                    return false;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            Update($"과목 폴더와 메모를 확인한 뒤 다시 시도하세요. {ex.Message}");
            return false;
        }
        try
        {
            Update("Codex에서 작업 폴더를 여는 중입니다…");
            Update(await launch(Request));
            return true;
        }
        catch (Exception ex) when (CodexConnection.LaunchError(ex))
        {
            Update($"{ex.Message} 시작 메시지를 복사하고 폴더를 직접 열 수 있습니다.");
            return false;
        }
    }

    public void Copy(Action<string> copy, bool memo)
    {
        try
        {
            copy(memo ? MemoText : Request.Prompt);
            Update(memo ? "메모를 복사했습니다." : "시작 메시지를 복사했습니다.");
        }
        catch (ExternalException)
        {
            Update("클립보드를 사용할 수 없습니다. 내용을 선택해 직접 복사해 주세요.");
        }
    }
}
