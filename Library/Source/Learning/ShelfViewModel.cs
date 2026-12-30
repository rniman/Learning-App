using System.ComponentModel;
using System.IO;
using System.Windows.Input;

namespace Learning;

public sealed class ShelfViewModel : INotifyPropertyChanged
{
    private readonly CourseCatalog _catalog;
    private readonly Action<string> _openFolder;
    private readonly SettingsStore _settingsStore;

    public ShelfViewModel(CourseCatalog catalog, Action<string> openFolder)
    {
        _catalog = catalog;
        _settingsStore = new SettingsStore(catalog.Store);
        Settings = _settingsStore.Load();
        Manager = new CourseManager(catalog);
        _openFolder = openFolder;
        RefreshCommand = new Command(_ => Refresh());
        OpenCommand = new Command(item => Open(item as CourseFolder));
        SelectCommand = new Command(item => Select(item as CourseFolder));
        CloseCommand = new Command(_ => Select(null));
        WaitingForRefresh = !Settings.RefreshOnStart;
        if (!WaitingForRefresh) Refresh();
    }

    public IReadOnlyList<CourseFolder> Courses { get; private set; } = [];
    public CourseManager Manager { get; }
    public string CoursesPath => _catalog.CoursesPath;
    public AppSettings Settings { get; private set; }
    public string Root => Directory.GetParent(CoursesPath)!.FullName;
    private string? _error;
    public string? Error { get => _error ?? _settingsStore.Warning; private set => _error = value; }
    public bool WaitingForRefresh { get; private set; }
    public bool IsEmpty => Courses.Count == 0 && _error == null;
    public string EmptyTitle => WaitingForRefresh ? "서재를 불러오려면 새로고침하세요" : "아직 과목이 없습니다";
    public string EmptyHint => WaitingForRefresh ? "F5를 누르면 과목과 학습 기록을 읽습니다." : "과목 추가를 눌러 첫 과목의 빈 폴더를 만드세요.";
    public CourseFolder? SelectedCourse { get; private set; }
    public LessonSession? Lesson { get; private set; }
    public bool HasSelection => SelectedCourse != null;
    public string Summary => string.Join("   ·   ", Courses.GroupBy(c => c.Info.Status)
        .OrderByDescending(group => group.Key == "진행 중")
        .Select(group => $"{group.Key} {group.Count()}"));
    public ICommand RefreshCommand { get; }
    public ICommand OpenCommand { get; }
    public ICommand SelectCommand { get; }
    public ICommand CloseCommand { get; }
    public event PropertyChangedEventHandler? PropertyChanged;

    public void SaveSettings(AppSettings value)
    {
        _settingsStore.Save(value);
        var previous = Settings;
        Settings = value;
        if (previous.ReferenceMemo != value.ReferenceMemo && Lesson != null)
            Lesson.IncludeMemo = value.ReferenceMemo;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Settings)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Error)));
        if (WaitingForRefresh && value.RefreshOnStart) Refresh();
    }

    private void Select(CourseFolder? course)
    {
        if (course == null && !HasSelection) return;
        if (Lesson?.TrySave() == false) return;
        SelectedCourse = course == SelectedCourse ? null : course;
        Lesson = SelectedCourse == null ? null : new LessonSession(SelectedCourse, Settings.ReferenceMemo);
        Error = _catalog.SettingsError;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Lesson)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedCourse)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasSelection)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Error)));
    }

    public void SaveCourse(CourseFolder? course, string title, string folder)
    {
        if (Lesson?.TrySave() == false) throw new IOException("메모를 먼저 저장해 주세요.");
        if (course == null) Manager.Add(title, folder);
        else Manager.Rename(course, title, folder);
        var path = course == null || course == SelectedCourse ? Path.Combine(CoursesPath, folder) : null;
        Refresh(path, course == null);
    }

    private void Refresh(string? selectionPath = null, bool added = false)
    {
        if (Lesson?.TrySave() == false) return;
        WaitingForRefresh = false;
        try
        {
            Courses = _catalog.Read();
            Error = _catalog.SettingsError;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Courses = [];
            Error = $"과목 목록을 읽을 수 없습니다. {ex.Message}";
        }
        if ((selectionPath ?? SelectedCourse?.FullPath) is string path)
        {
            SelectedCourse = Courses.FirstOrDefault(c =>
                StringComparer.OrdinalIgnoreCase.Equals(c.FullPath, path));
            Lesson = SelectedCourse == null ? null :
                new LessonSession(SelectedCourse, added ? Settings.ReferenceMemo : Lesson!.IncludeMemo);
        }
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    private void Open(CourseFolder? course)
    {
        if (course == null) return;
        try
        {
            if (!Directory.Exists(course.FullPath))
                throw new DirectoryNotFoundException("과목 폴더가 이동되었거나 삭제됐습니다.");
            _openFolder(course.FullPath);
            Error = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
            Error = $"{ex.Message} 새로고침 후 다시 시도하세요.";
        }
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Error)));
    }

    private sealed class Command(Action<object?> execute) : ICommand
    {
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => execute(parameter);
        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }
}
