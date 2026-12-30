using Microsoft.Win32;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Learning;

public partial class MainWindow
{
    private Point _press;
    private CourseFolder? _dragging;
    private const string CardFormat = "Learning.CourseCard";

    private void AddCourse(object sender, RoutedEventArgs e) => EditName(null);

    private void EditName(CourseFolder? course)
    {
        if (_shelf.Lesson?.TrySave() != false)
            new CourseDialog(this, _shelf, course).ShowDialog();
    }

    private void OpenCardMenu(object sender, ContextMenuEventArgs e)
    {
        var button = (Button)sender;
        PopulateMenu(button.ContextMenu, (CourseFolder)button.DataContext);
    }

    private void ManageSelected(object sender, RoutedEventArgs e)
    {
        if (_shelf.SelectedCourse is not { } course) return;
        var menu = new ContextMenu { PlacementTarget = (Button)sender, Placement = PlacementMode.Bottom };
        PopulateMenu(menu, course);
        menu.IsOpen = true;
    }

    private void PopulateMenu(ContextMenu menu, CourseFolder course)
    {
        menu.Items.Clear();
        void Add(string label, Action action, bool enabled = true)
        {
            var item = new MenuItem { Header = label, IsEnabled = enabled };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }

        var courses = _shelf.Courses;
        int index = courses.ToList().IndexOf(course);
        Add("이름 변경…", () => EditName(course));
        menu.Items.Add(new Separator());
        Add("표지 변경…", () => ChooseCover(course));
        Add("기본 표지로 복원", () => ChangeCover(course, null), course.CustomCover);
        menu.Items.Add(new Separator());
        Add("앞으로 이동", () => Reorder(course, courses[index - 1]), index > 0);
        Add("뒤로 이동", () => Reorder(course, courses[index + 1]), index >= 0 && index + 1 < courses.Count);
        menu.Items.Add(new Separator());
        Add("과목 삭제…", () => Apply(() => _shelf.Manager.Delete(course, message =>
            MessageBox.Show(this, message, "과목 삭제", MessageBoxButton.OKCancel,
                MessageBoxImage.Warning, MessageBoxResult.Cancel) == MessageBoxResult.OK)));
    }

    private void ChooseCover(CourseFolder course)
    {
        var dialog = new OpenFileDialog
        {
            Title = $"{course.Title} 표지 변경",
            Filter = "표지 이미지 (*.png, *.jpg, *.jpeg, *.webp)|*.png;*.jpg;*.jpeg;*.webp",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true) ChangeCover(course, dialog.FileName);
    }

    private bool Apply(Func<bool> change)
    {
        if (_shelf.Lesson?.TrySave() == false) return false;
        try
        {
            if (!change()) return false;
            _shelf.RefreshCommand.Execute(null);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception or COMException)
        {
            _shelf.RefreshCommand.Execute(null);
            MessageBox.Show(this, ex.Message, "과목 관리", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }

    private bool ChangeCover(CourseFolder course, string? file) =>
        Apply(() => { _shelf.Manager.ChangeCover(course, file); return true; });

    private bool Reorder(CourseFolder source, CourseFolder target) =>
        Apply(() => { _shelf.Manager.Reorder(source, target); return true; });

    private void DragCard(object sender, MouseEventArgs e)
    {
        if (sender is not Button { IsMouseCaptured: true, DataContext: CourseFolder course } button ||
            e.LeftButton != MouseButtonState.Pressed || _firstClick != course || _dragging != null) return;
        var offset = e.GetPosition(this) - _press;
        if (Math.Abs(offset.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(offset.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        button.ReleaseMouseCapture();
        _firstClick = null;
        _dragging = course;
        try { DragDrop.DoDragDrop(button, new DataObject(CardFormat, course.Name), DragDropEffects.Move); }
        finally { _dragging = null; }
    }

    private DragDropEffects DropEffect(IDataObject data, CourseFolder target, out string? file)
    {
        file = null;
        if (_dragging != null)
            return _dragging != target && data.GetDataPresent(CardFormat, false) ?
                DragDropEffects.Move : DragDropEffects.None;
        file = CoverConverter.DroppedImage(data);
        return file == null ? DragDropEffects.None : DragDropEffects.Copy;
    }

    private void OverCard(object sender, DragEventArgs e)
    {
        var button = (Button)sender;
        e.Effects = DropEffect(e.Data, (CourseFolder)button.DataContext, out _) & e.AllowedEffects;
        button.Tag = e.Effects == DragDropEffects.None ? null : "DropTarget";
        e.Handled = true;
    }

    private void LeaveCard(object sender, DragEventArgs e) => ((Button)sender).Tag = null;

    private void DropOnCard(object sender, DragEventArgs e)
    {
        var button = (Button)sender;
        button.Tag = null;
        var target = (CourseFolder)button.DataContext;
        var effect = DropEffect(e.Data, target, out string? file) & e.AllowedEffects;
        e.Handled = true;
        e.Effects = DragDropEffects.None;
        if (effect == DragDropEffects.Move && Reorder(_dragging!, target)) e.Effects = effect;
        if (effect == DragDropEffects.Copy && ChangeCover(target, file)) e.Effects = effect;
    }
}
