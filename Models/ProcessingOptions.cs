using System.ComponentModel;
using System.Runtime.CompilerServices;
using MediaColor = System.Windows.Media.Color;
using Colors = System.Windows.Media.Colors;

namespace PicTool.Models;

public class ProcessingOptions : INotifyPropertyChanged
{
    private MediaColor _backgroundColor = Colors.White;
    private int _colorTolerance = 30;
    private int _distanceThreshold = 10;
    private int _minElementSize = 10;
    private string _namingPattern = "element_{index:000}";

    public MediaColor BackgroundColor
    {
        get => _backgroundColor;
        set
        {
            if (_backgroundColor != value)
            {
                _backgroundColor = value;
                OnPropertyChanged();
            }
        }
    }

    public int ColorTolerance
    {
        get => _colorTolerance;
        set
        {
            if (_colorTolerance != value)
            {
                _colorTolerance = value;
                OnPropertyChanged();
            }
        }
    }

    public int DistanceThreshold
    {
        get => _distanceThreshold;
        set
        {
            if (_distanceThreshold != value)
            {
                _distanceThreshold = value;
                OnPropertyChanged();
            }
        }
    }

    public int MinElementSize
    {
        get => _minElementSize;
        set
        {
            if (_minElementSize != value)
            {
                _minElementSize = value;
                OnPropertyChanged();
            }
        }
    }

    public string NamingPattern
    {
        get => _namingPattern;
        set
        {
            if (_namingPattern != value)
            {
                _namingPattern = value;
                OnPropertyChanged();
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
