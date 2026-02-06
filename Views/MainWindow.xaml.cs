using PicTool.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WpfPoint = System.Windows.Point;

namespace PicTool.Views;

public partial class MainWindow : Window
{
    private MainViewModel ViewModel => (MainViewModel)DataContext;
    private bool _isDragging = false;
    private bool _isExportDragging = false;
    private WpfPoint _lastMousePosition;
    private WpfPoint _lastExportMousePosition;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();

        // 监听 IsPickingColor 属性变化，更新鼠标样式
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModel.IsPickingColor))
        {
            UpdateCursor();
        }
    }

    private void UpdateCursor()
    {
        if (ViewModel.IsPickingColor)
        {
            // 取色模式：使用十字光标（滴管样式）
            ImagePreviewBorder.Cursor = System.Windows.Input.Cursors.Cross;
        }
        else
        {
            // 正常模式：使用默认箭头
            ImagePreviewBorder.Cursor = System.Windows.Input.Cursors.Arrow;
        }
    }

    // ========== 图片预览区域事件 ==========
    private void PreviewBorder_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        var border = (Border)sender;
        var mousePos = e.GetPosition(border);

        // 计算缩放前的鼠标位置对应的Canvas坐标
        var canvasPosBefore = new WpfPoint(
            (mousePos.X - ViewModel.PanX) / ViewModel.ZoomLevel,
            (mousePos.Y - ViewModel.PanY) / ViewModel.ZoomLevel
        );

        // 调整缩放级别
        var zoomDelta = e.Delta > 0 ? 0.1 : -0.1;
        var newZoom = ViewModel.ZoomLevel + zoomDelta;
        newZoom = Math.Clamp(newZoom, 0.1, 3.0);

        // 计算新的平移值，使鼠标位置保持不变
        var newPanX = mousePos.X - canvasPosBefore.X * newZoom;
        var newPanY = mousePos.Y - canvasPosBefore.Y * newZoom;

        ViewModel.ZoomLevel = newZoom;
        ViewModel.PanX = newPanX;
        ViewModel.PanY = newPanY;

        e.Handled = true;
    }

    private void PreviewBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var border = (Border)sender;

        // 如果正在取色模式，执行取色
        if (ViewModel.IsPickingColor)
        {
            var mousePos = e.GetPosition(border);

            // 计算在原始图片上的坐标
            var imageX = (int)((mousePos.X - ViewModel.PanX) / ViewModel.ZoomLevel);
            var imageY = (int)((mousePos.Y - ViewModel.PanY) / ViewModel.ZoomLevel);

            ViewModel.PickColorFromImage(imageX, imageY);
            e.Handled = true;
            return;
        }

        // 正常拖拽模式
        _isDragging = true;
        _lastMousePosition = e.GetPosition(border);
        border.CaptureMouse();
        border.Cursor = System.Windows.Input.Cursors.Hand;
        e.Handled = true;
    }

    private void PreviewBorder_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        // 如果正在取色模式，不处理拖拽
        if (ViewModel.IsPickingColor)
        {
            return;
        }

        if (!_isDragging) return;

        var border = (Border)sender;
        var currentPos = e.GetPosition(border);
        var delta = currentPos - _lastMousePosition;

        ViewModel.PanX += delta.X;
        ViewModel.PanY += delta.Y;

        _lastMousePosition = currentPos;
        e.Handled = true;
    }

    private void PreviewBorder_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        // 如果正在取色模式，不处理拖拽释放
        if (ViewModel.IsPickingColor)
        {
            return;
        }

        var border = (Border)sender;
        _isDragging = false;
        border.ReleaseMouseCapture();
        border.Cursor = System.Windows.Input.Cursors.Arrow;
        e.Handled = true;
    }

    // ========== 导出预览区域事件 ==========
    private void ExportPreviewBorder_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        var border = (Border)sender;
        var mousePos = e.GetPosition(border);

        // 计算缩放前的鼠标位置对应的Canvas坐标
        var canvasPosBefore = new WpfPoint(
            (mousePos.X - ViewModel.ExportPanX) / ViewModel.ExportZoomLevel,
            (mousePos.Y - ViewModel.ExportPanY) / ViewModel.ExportZoomLevel
        );

        // 调整缩放级别
        var zoomDelta = e.Delta > 0 ? 0.1 : -0.1;
        var newZoom = ViewModel.ExportZoomLevel + zoomDelta;
        newZoom = Math.Clamp(newZoom, 0.1, 3.0);

        // 计算新的平移值，使鼠标位置保持不变
        var newPanX = mousePos.X - canvasPosBefore.X * newZoom;
        var newPanY = mousePos.Y - canvasPosBefore.Y * newZoom;

        ViewModel.ExportZoomLevel = newZoom;
        ViewModel.ExportPanX = newPanX;
        ViewModel.ExportPanY = newPanY;

        e.Handled = true;
    }

    private void ExportPreviewBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var border = (Border)sender;
        _isExportDragging = true;
        _lastExportMousePosition = e.GetPosition(border);
        border.CaptureMouse();
        border.Cursor = System.Windows.Input.Cursors.Hand;
        e.Handled = true;
    }

    private void ExportPreviewBorder_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isExportDragging) return;

        var border = (Border)sender;
        var currentPos = e.GetPosition(border);
        var delta = currentPos - _lastExportMousePosition;

        ViewModel.ExportPanX += delta.X;
        ViewModel.ExportPanY += delta.Y;

        _lastExportMousePosition = currentPos;
        e.Handled = true;
    }

    private void ExportPreviewBorder_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        var border = (Border)sender;
        _isExportDragging = false;
        border.ReleaseMouseCapture();
        border.Cursor = System.Windows.Input.Cursors.Arrow;
        e.Handled = true;
    }

    // ========== 拖拽导入图片事件 ==========
    private void PreviewArea_DragEnter(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
        {
            var files = (string[]?)e.Data.GetData(System.Windows.DataFormats.FileDrop);
            if (files != null && files.Length > 0 && IsImageFile(files[0]))
            {
                e.Effects = System.Windows.DragDropEffects.Copy;
                DragOverlay.Visibility = Visibility.Visible;
            }
            else
            {
                e.Effects = System.Windows.DragDropEffects.None;
            }
        }
        else
        {
            e.Effects = System.Windows.DragDropEffects.None;
        }
        e.Handled = true;
    }

    private void PreviewArea_DragOver(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
        {
            var files = (string[]?)e.Data.GetData(System.Windows.DataFormats.FileDrop);
            if (files != null && files.Length > 0 && IsImageFile(files[0]))
            {
                e.Effects = System.Windows.DragDropEffects.Copy;
            }
            else
            {
                e.Effects = System.Windows.DragDropEffects.None;
            }
        }
        e.Handled = true;
    }

    private void PreviewArea_Drop(object sender, System.Windows.DragEventArgs e)
    {
        DragOverlay.Visibility = Visibility.Collapsed;

        if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
        {
            var files = (string[]?)e.Data.GetData(System.Windows.DataFormats.FileDrop);
            if (files != null && files.Length > 0)
            {
                var imageFile = files[0];
                if (IsImageFile(imageFile))
                {
                    ViewModel.LoadImageFromPath(imageFile);
                }
            }
        }
        e.Handled = true;
    }

    private bool IsImageFile(string filePath)
    {
        var extension = System.IO.Path.GetExtension(filePath).ToLowerInvariant();
        return extension is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".tiff" or ".webp";
    }
}
