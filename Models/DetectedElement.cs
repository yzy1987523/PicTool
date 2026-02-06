using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;

namespace PicTool.Models;

public class DetectedElement : INotifyPropertyChanged
{
    private string _name = string.Empty;
    private bool _isSelected = true;
    private Rect _bounds;

    public int Id { get; set; }

    public string Name
    {
        get => _name;
        set
        {
            if (_name != value)
            {
                _name = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged();
                // 通知外部选择状态已改变
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public event EventHandler? SelectionChanged;

    public Rect Bounds
    {
        get => _bounds;
        set
        {
            if (_bounds != value)
            {
                _bounds = value;
                OnPropertyChanged();
            }
        }
    }

    public int X => (int)_bounds.X;
    public int Y => (int)_bounds.Y;
    public int Width => (int)_bounds.Width;
    public int Height => (int)_bounds.Height;

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
