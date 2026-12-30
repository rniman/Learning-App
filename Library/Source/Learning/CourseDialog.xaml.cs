using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace Learning;

public partial class CourseDialog : Window
{
    private readonly ShelfViewModel _shelf;
    private readonly CourseFolder? _course;
    private string _suggestion = "";

    public CourseDialog(MainWindow owner, ShelfViewModel shelf, CourseFolder? course)
    {
        _course = course;
        _shelf = shelf;
        InitializeComponent();
        Owner = owner;
        Resources.MergedDictionaries.Add(owner.Resources);
        Title = course == null ? "과목 추가" : "이름 변경";
        Submit.Content = course == null ? "추가" : "저장";
        Hint.Text = course == null
            ? "빈 폴더를 만든 뒤 Codex에서 학습 계획을 설계하세요."
            : "표시 이름은 서재에만 적용됩니다. 학습 문서는 그대로 유지됩니다.";
        MoveFolder.Visibility = course == null ? Visibility.Collapsed : Visibility.Visible;
        FolderLabel.Visibility = course == null ? Visibility.Visible : Visibility.Collapsed;
        Folder.IsReadOnly = course != null;
        Folder.Text = course?.Name ?? "";
        Display.Text = course?.Title ?? "";
        Loaded += (_, _) => { Display.Focus(); Display.SelectAll(); };
    }

    private void SuggestFolder(object sender, TextChangedEventArgs e)
    {
        if (_course != null || Folder.Text != _suggestion) return;
        var invalid = Path.GetInvalidFileNameChars();
        _suggestion = new string(Display.Text.Trim().Select(c => invalid.Contains(c) ? '-' : c).ToArray()).Trim('.');
        Folder.Text = _suggestion;
    }

    private void ToggleFolder(object sender, RoutedEventArgs e)
    {
        bool edit = MoveFolder.IsChecked == true;
        Warning.Visibility = edit ? Visibility.Visible : Visibility.Collapsed;
        Folder.IsReadOnly = !edit;
        if (!edit) Folder.Text = _course!.Name;
        else { Folder.Focus(); Folder.SelectAll(); }
    }

    private void UpdatePath(object sender, TextChangedEventArgs e) =>
        Preview.Text = $@"{_shelf.CoursesPath}\{Folder.Text}";

    private void Save(object sender, RoutedEventArgs e)
    {
        try
        {
            _shelf.SaveCourse(_course, Display.Text, Folder.Text);
            DialogResult = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
            Error.Text = ex.Message;
        }
    }
}
