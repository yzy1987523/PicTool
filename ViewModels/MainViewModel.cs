using PicTool.Core;
using PicTool.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MediaColor = System.Windows.Media.Color;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PicTool.ViewModels;

public class MainViewModel : INotifyPropertyChanged
{
    private readonly ElementDetector _detector = new();
    private readonly PngExporter _exporter = new();

    private BitmapSource? _currentImage;
    private string _outputDirectory;
    private string _statusMessage = "就绪";
    private string _imageInfo = "";
    private bool _removeBackground = true;
    private double _zoomLevel = 1.0;
    private double _panX = 0;
    private double _panY = 0;
    private double _exportZoomLevel = 1.0;
    private double _exportPanX = 0;
    private double _exportPanY = 0;
    private DetectedElement? _selectedElement;
    private BitmapSource? _previewImage;
    private CancellationTokenSource? _debounceCts;
    private bool _isPickingColor;

    public ObservableCollection<DetectedElement> DetectedElements { get; } = new();

    public ProcessingOptions Options { get; } = new();

    public BitmapSource? CurrentImage
    {
        get => _currentImage;
        private set
        {
            if (_currentImage != value)
            {
                _currentImage = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ImageWidth));
                OnPropertyChanged(nameof(ImageHeight));
                UpdateImageInfo();
            }
        }
    }

    public int ImageWidth => CurrentImage?.PixelWidth ?? 0;
    public int ImageHeight => CurrentImage?.PixelHeight ?? 0;

    public string OutputDirectory
    {
        get => _outputDirectory;
        set
        {
            if (_outputDirectory != value)
            {
                _outputDirectory = value;
                OnPropertyChanged();
                // 保存设置
                SettingsManager.Save(new AppSettings { OutputDirectory = value });
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set
        {
            if (_statusMessage != value)
            {
                _statusMessage = value;
                OnPropertyChanged();
            }
        }
    }

    public string ImageInfo
    {
        get => _imageInfo;
        set
        {
            if (_imageInfo != value)
            {
                _imageInfo = value;
                OnPropertyChanged();
            }
        }
    }

    public bool RemoveBackground
    {
        get => _removeBackground;
        set
        {
            if (_removeBackground != value)
            {
                _removeBackground = value;
                OnPropertyChanged();
            }
        }
    }

    public double ZoomLevel
    {
        get => _zoomLevel;
        set
        {
            if (Math.Abs(_zoomLevel - value) > 0.001)
            {
                _zoomLevel = Math.Clamp(value, 0.1, 3.0);
                OnPropertyChanged();
            }
        }
    }

    public double PanX
    {
        get => _panX;
        set
        {
            if (Math.Abs(_panX - value) > 0.001)
            {
                _panX = value;
                OnPropertyChanged();
            }
        }
    }

    public double PanY
    {
        get => _panY;
        set
        {
            if (Math.Abs(_panY - value) > 0.001)
            {
                _panY = value;
                OnPropertyChanged();
            }
        }
    }

    public double ExportZoomLevel
    {
        get => _exportZoomLevel;
        set
        {
            if (Math.Abs(_exportZoomLevel - value) > 0.001)
            {
                _exportZoomLevel = Math.Clamp(value, 0.1, 3.0);
                OnPropertyChanged();
            }
        }
    }

    public double ExportPanX
    {
        get => _exportPanX;
        set
        {
            if (Math.Abs(_exportPanX - value) > 0.001)
            {
                _exportPanX = value;
                OnPropertyChanged();
            }
        }
    }

    public double ExportPanY
    {
        get => _exportPanY;
        set
        {
            if (Math.Abs(_exportPanY - value) > 0.001)
            {
                _exportPanY = value;
                OnPropertyChanged();
            }
        }
    }

    public DetectedElement? SelectedElement
    {
        get => _selectedElement;
        set
        {
            if (_selectedElement != value)
            {
                _selectedElement = value;
                OnPropertyChanged();
                UpdatePreview();
            }
        }
    }

    public BitmapSource? PreviewImage
    {
        get => _previewImage;
        private set
        {
            if (_previewImage != value)
            {
                _previewImage = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsPickingColor
    {
        get => _isPickingColor;
        set
        {
            if (_isPickingColor != value)
            {
                _isPickingColor = value;
                OnPropertyChanged();
            }
        }
    }

    public bool HasSelectedElements => DetectedElements.Any(e => e.IsSelected);

    public ICommand OpenImageCommand { get; }
    public ICommand PreviewExportCommand { get; }
    public ICommand ShowExportPreviewCommand { get; }
    public ICommand ZoomInCommand { get; }
    public ICommand ZoomOutCommand { get; }
    public ICommand FitToWindowCommand { get; }
    public ICommand ActualSizeCommand { get; }
    public ICommand AutoDetectBackgroundCommand { get; }
    public ICommand RedetectCommand { get; }
    public ICommand ExportCommand { get; }
    public ICommand BatchProcessCommand { get; }
    public ICommand PickColorCommand { get; }
    public ICommand BrowseOutputCommand { get; }
    public ICommand SelectAllCommand { get; }
    public ICommand SelectNoneCommand { get; }
    public ICommand TrimBordersCommand { get; }
    public ICommand RestoreBordersCommand { get; }

    public MainViewModel()
    {
        // 加载保存的设置
        var settings = SettingsManager.Load();
        _outputDirectory = settings.OutputDirectory;

        OpenImageCommand = new RelayCommand(OpenImage);
        PreviewExportCommand = new RelayCommand(ShowPreviewWindow);
        ShowExportPreviewCommand = new RelayCommand(UpdatePreview, () => HasSelectedElements);
        ZoomInCommand = new RelayCommand(() => ZoomLevel += 0.1);
        ZoomOutCommand = new RelayCommand(() => ZoomLevel -= 0.1);
        FitToWindowCommand = new RelayCommand(FitToWindow);
        ActualSizeCommand = new RelayCommand(() => ZoomLevel = 1.0);
        AutoDetectBackgroundCommand = new RelayCommand(AutoDetectBackground);
        RedetectCommand = new RelayCommand(Redetect, () => CurrentImage != null);
        ExportCommand = new RelayCommand(Export, () => CurrentImage != null && DetectedElements.Any(e => e.IsSelected));
        BatchProcessCommand = new RelayCommand(BatchProcess);
        PickColorCommand = new RelayCommand(PickColor, () => CurrentImage != null);
        BrowseOutputCommand = new RelayCommand(BrowseOutput);
        SelectAllCommand = new RelayCommand(() => SetAllSelection(true));
        SelectNoneCommand = new RelayCommand(() => SetAllSelection(false));
        TrimBordersCommand = new RelayCommand(TrimBorders, () => DetectedElements.Any(e => e.IsSelected));
        RestoreBordersCommand = new RelayCommand(RestoreBorders, () => DetectedElements.Any(e => e.IsSelected && e.HasTrimmedBounds));

        Options.PropertyChanged += async (s, e) =>
        {
            if (e.PropertyName is nameof(ProcessingOptions.ColorTolerance)
                or nameof(ProcessingOptions.DistanceThreshold)
                or nameof(ProcessingOptions.MinElementSize))
            {
                if (CurrentImage != null)
                {
                    // 防抖：取消之前的延迟任务
                    _debounceCts?.Cancel();
                    _debounceCts = new CancellationTokenSource();
                    var token = _debounceCts.Token;
                    
                    try
                    {
                        await Task.Delay(500, token); // 0.5秒延迟
                        if (!token.IsCancellationRequested)
                        {
                            Redetect();
                        }
                    }
                    catch (TaskCanceledException)
                    {
                        // 忽略取消异常
                    }
                }
            }
        };
    }

    private void FitToWindow()
    {
        // 简化实现，实际应根据窗口大小计算
        ZoomLevel = 0.5;
    }

    private void OpenImage()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif|所有文件|*.*",
            Multiselect = false
        };

        if (dialog.ShowDialog() == true)
        {
            LoadImageFromPath(dialog.FileName);
        }
    }

    public void LoadImageFromPath(string filePath)
    {
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(filePath);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();

            CurrentImage = bitmap;
            AutoDetectBackground();
            Redetect();
            StatusMessage = $"已加载: {Path.GetFileName(filePath)}";
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"加载图片失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void AutoDetectBackground()
    {
        if (CurrentImage == null) return;

        try
        {
            var width = CurrentImage.PixelWidth;
            var height = CurrentImage.PixelHeight;
            var pixels = new byte[width * height * 4];
            CurrentImage.CopyPixels(pixels, width * 4, 0);

            var cornerColors = new List<MediaColor>
            {
                GetPixelColor(pixels, 0, 0, width),
                GetPixelColor(pixels, width - 1, 0, width),
                GetPixelColor(pixels, 0, height - 1, width),
                GetPixelColor(pixels, width - 1, height - 1, width)
            };

            var backgroundColor = cornerColors
                .GroupBy(c => new { c.R, c.G, c.B })
                .OrderByDescending(g => g.Count())
                .First()
                .First();

            Options.BackgroundColor = backgroundColor;
            StatusMessage = $"自动检测到背景颜色: R{backgroundColor.R} G{backgroundColor.G} B{backgroundColor.B}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"背景检测失败: {ex.Message}";
        }
    }

    private MediaColor GetPixelColor(byte[] pixels, int x, int y, int width)
    {
        int index = (y * width + x) * 4;
        return MediaColor.FromRgb(pixels[index + 2], pixels[index + 1], pixels[index]);
    }

    private void Redetect()
    {
        if (CurrentImage == null) return;

        try
        {
            StatusMessage = "正在检测元素...";
            var elements = _detector.DetectElements(
                CurrentImage,
                Options.BackgroundColor,
                Options.ColorTolerance,
                Options.DistanceThreshold,
                Options.MinElementSize);

            // 清除旧元素的事件监听
            foreach (var element in DetectedElements)
            {
                element.SelectionChanged -= OnElementSelectionChanged;
            }

            DetectedElements.Clear();
            foreach (var element in elements)
            {
                element.SelectionChanged += OnElementSelectionChanged;
                DetectedElements.Add(element);
            }

            StatusMessage = $"检测到 {elements.Count} 个元素";
        }
        catch (Exception ex)
        {
            StatusMessage = $"检测失败: {ex.Message}";
        }
    }

    private void Export()
    {
        if (CurrentImage == null) return;

        try
        {
            if (!Directory.Exists(OutputDirectory))
            {
                Directory.CreateDirectory(OutputDirectory);
            }

            var selectedElements = DetectedElements.Where(e => e.IsSelected).ToList();
            _exporter.ExportElements(
                CurrentImage,
                selectedElements,
                OutputDirectory,
                Options.NamingPattern,
                Options.BackgroundColor,
                Options.ColorTolerance,
                RemoveBackground);

            StatusMessage = $"已导出 {selectedElements.Count} 个元素到 {OutputDirectory}";
            System.Windows.MessageBox.Show($"成功导出 {selectedElements.Count} 个元素!", "导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"导出失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BatchProcess()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif",
            Multiselect = true
        };

        if (dialog.ShowDialog() != true) return;

        if (!Directory.Exists(OutputDirectory))
        {
            Directory.CreateDirectory(OutputDirectory);
        }

        int totalExported = 0;
        foreach (var filePath in dialog.FileNames)
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(filePath);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                bitmap.Freeze();

                var elements = _detector.DetectElements(
                    bitmap,
                    Options.BackgroundColor,
                    Options.ColorTolerance,
                    Options.DistanceThreshold,
                    Options.MinElementSize);

                var subFolder = Path.Combine(OutputDirectory, Path.GetFileNameWithoutExtension(filePath));
                _exporter.ExportElements(
                    bitmap,
                    elements,
                    subFolder,
                    Options.NamingPattern,
                    Options.BackgroundColor,
                    Options.ColorTolerance,
                    RemoveBackground);

                totalExported += elements.Count;
            }
            catch (Exception ex)
            {
                StatusMessage = $"处理 {Path.GetFileName(filePath)} 失败: {ex.Message}";
            }
        }

        StatusMessage = $"批量处理完成，共导出 {totalExported} 个元素";
        System.Windows.MessageBox.Show($"批量处理完成!\n共处理 {dialog.FileNames.Length} 个文件\n导出 {totalExported} 个元素", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void PickColor()
    {
        if (CurrentImage == null) return;

        // 进入取色模式
        IsPickingColor = true;
        StatusMessage = "请点击图片上的任意位置取色...";
    }

    public void PickColorFromImage(int x, int y)
    {
        if (CurrentImage == null) return;

        try
        {
            var width = CurrentImage.PixelWidth;
            var height = CurrentImage.PixelHeight;

            // 确保坐标在有效范围内
            x = Math.Clamp(x, 0, width - 1);
            y = Math.Clamp(y, 0, height - 1);

            var pixels = new byte[width * height * 4];
            CurrentImage.CopyPixels(pixels, width * 4, 0);

            var color = GetPixelColor(pixels, x, y, width);
            Options.BackgroundColor = color;
            StatusMessage = $"已取色: R{color.R} G{color.G} B{color.B} (位置: {x}, {y})";
        }
        catch (Exception ex)
        {
            StatusMessage = $"取色失败: {ex.Message}";
        }
        finally
        {
            IsPickingColor = false;
        }
    }

    private void BrowseOutput()
    {
        var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "选择输出目录",
            SelectedPath = OutputDirectory
        };

        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            OutputDirectory = dialog.SelectedPath;
        }
    }

    private void ShowPreviewWindow()
    {
        if (SelectedElement == null || CurrentImage == null) return;

        try
        {
            var preview = _exporter.GeneratePreview(
                CurrentImage,
                SelectedElement,
                Options.BackgroundColor,
                Options.ColorTolerance,
                RemoveBackground);

            PreviewImage = preview;

            // 显示预览窗口
            var previewWindow = new Window
            {
                Title = $"导出预览 - {SelectedElement.Name}",
                Width = Math.Min(preview.PixelWidth + 40, 800),
                Height = Math.Min(preview.PixelHeight + 80, 600),
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Content = new Grid
                {
                    Children =
                    {
                        new System.Windows.Controls.Image
                        {
                            Source = preview,
                            Stretch = Stretch.Uniform,
                            Margin = new Thickness(10)
                        }
                    }
                }
            };
            previewWindow.ShowDialog();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"预览生成失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void UpdatePreview()
    {
        // 触发 HasSelectedElements 属性变更通知，确保 UI 更新可见性
        OnPropertyChanged(nameof(HasSelectedElements));

        // 当选择元素改变时更新预览，显示所有选中元素的组合预览
        if (CurrentImage != null && DetectedElements.Any(e => e.IsSelected))
        {
            try
            {
                var preview = _exporter.GenerateAllElementsPreview(
                    CurrentImage,
                    DetectedElements.ToList(),
                    Options.BackgroundColor,
                    Options.ColorTolerance,
                    RemoveBackground);
                PreviewImage = preview;
            }
            catch
            {
                PreviewImage = null;
            }
        }
        else
        {
            PreviewImage = null;
        }
    }

    private void SetAllSelection(bool selected)
    {
        foreach (var element in DetectedElements)
        {
            element.IsSelected = selected;
        }
    }

    private void OnElementSelectionChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(HasSelectedElements));
        UpdatePreview();
    }

    /// <summary>
    /// 检测元素实际边缘并去掉周围1像素
    /// </summary>
    private void TrimBorders()
    {
        if (CurrentImage == null) return;

        var pixels = new byte[CurrentImage.PixelWidth * CurrentImage.PixelHeight * 4];
        CurrentImage.CopyPixels(pixels, CurrentImage.PixelWidth * 4, 0);

        foreach (var element in DetectedElements.Where(e => e.IsSelected))
        {
            // 保存原始边界（如果还没有保存过）
            if (!element.HasTrimmedBounds)
            {
                element.OriginalBounds = element.Bounds;
            }

            // 检测实际边缘
            var (actualLeft, actualTop, actualRight, actualBottom) = DetectActualEdge(
                pixels,
                CurrentImage.PixelWidth,
                CurrentImage.PixelHeight,
                element,
                Options.BackgroundColor,
                Options.ColorTolerance);

            // 从实际边缘向内去掉1像素
            var newLeft = actualLeft + 1;
            var newTop = actualTop + 1;
            var newRight = actualRight - 1;
            var newBottom = actualBottom - 1;

            // 确保边界有效
            if (newRight <= newLeft) newRight = newLeft + 1;
            if (newBottom <= newTop) newBottom = newTop + 1;

            element.Bounds = new Rect(
                newLeft,
                newTop,
                newRight - newLeft,
                newBottom - newTop);
            element.HasTrimmedBounds = true;
        }

        StatusMessage = "已检测边缘并去掉周围1像素";
        UpdatePreview();
        CommandManager.InvalidateRequerySuggested();
    }

    /// <summary>
    /// 检测元素的实际边缘（非背景色的边界）
    /// </summary>
    private (int left, int top, int right, int bottom) DetectActualEdge(
        byte[] pixels,
        int imageWidth,
        int imageHeight,
        DetectedElement element,
        MediaColor backgroundColor,
        int tolerance)
    {
        int left = (int)element.Bounds.Right;
        int top = (int)element.Bounds.Bottom;
        int right = (int)element.Bounds.Left;
        int bottom = (int)element.Bounds.Top;

        int startX = Math.Max(0, (int)element.Bounds.Left);
        int startY = Math.Max(0, (int)element.Bounds.Top);
        int endX = Math.Min(imageWidth, (int)element.Bounds.Right);
        int endY = Math.Min(imageHeight, (int)element.Bounds.Bottom);

        // 扫描所有像素找到实际边缘
        for (int y = startY; y < endY; y++)
        {
            for (int x = startX; x < endX; x++)
            {
                int index = (y * imageWidth + x) * 4;
                byte b = pixels[index];
                byte g = pixels[index + 1];
                byte r = pixels[index + 2];

                // 检查是否是背景色
                bool isBackground = Math.Abs(r - backgroundColor.R) <= tolerance &&
                                   Math.Abs(g - backgroundColor.G) <= tolerance &&
                                   Math.Abs(b - backgroundColor.B) <= tolerance;

                if (!isBackground)
                {
                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x);
                    bottom = Math.Max(bottom, y);
                }
            }
        }

        // 如果没有找到非背景像素，返回原边界
        if (left > right || top > bottom)
        {
            return ((int)element.Bounds.Left, (int)element.Bounds.Top,
                    (int)element.Bounds.Right, (int)element.Bounds.Bottom);
        }

        return (left, top, right + 1, bottom + 1);
    }

    /// <summary>
    /// 还原选中元素的原始边界
    /// </summary>
    private void RestoreBorders()
    {
        foreach (var element in DetectedElements.Where(e => e.IsSelected && e.HasTrimmedBounds))
        {
            element.Bounds = element.OriginalBounds;
            element.HasTrimmedBounds = false;
        }

        StatusMessage = "已还原选中元素的原始边界";
        UpdatePreview();
        CommandManager.InvalidateRequerySuggested();
    }

    private void UpdateImageInfo()
    {
        if (CurrentImage == null)
        {
            ImageInfo = "";
            return;
        }

        ImageInfo = $"{CurrentImage.PixelWidth} x {CurrentImage.PixelHeight}";
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public class RelayCommand : ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add { CommandManager.RequerySuggested += value; }
        remove { CommandManager.RequerySuggested -= value; }
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

    public void Execute(object? parameter) => _execute();
}
