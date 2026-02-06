using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using MediaColor = System.Windows.Media.Color;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using PicTool.Models;

namespace PicTool.Core;

public class PngExporter
{
    public void ExportElements(
        BitmapSource sourceImage,
        List<DetectedElement> elements,
        string outputDirectory,
        string namingPattern,
        MediaColor backgroundColor,
        int colorTolerance,
        bool removeBackground)
    {
        if (!Directory.Exists(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
        }

        int index = 1;
        foreach (var element in elements.Where(e => e.IsSelected))
        {
            var fileName = FormatFileName(namingPattern, index, element.Name);
            var filePath = Path.Combine(outputDirectory, $"{fileName}.png");

            ExportElement(sourceImage, element, filePath, backgroundColor, colorTolerance, removeBackground);
            index++;
        }
    }

    private void ExportElement(
        BitmapSource sourceImage,
        DetectedElement element,
        string filePath,
        MediaColor backgroundColor,
        int colorTolerance,
        bool removeBackground)
    {
        var width = (int)element.Bounds.Width;
        var height = (int)element.Bounds.Height;

        var cropped = new CroppedBitmap(sourceImage, new Int32Rect(
            (int)element.Bounds.X,
            (int)element.Bounds.Y,
            width,
            height));

        BitmapSource processedImage = cropped;

        // 如果元素有裁剪标记，先检测实际边缘并裁剪
        if (element.HasTrimmedBounds)
        {
            processedImage = TrimEdgePixels(processedImage, backgroundColor, colorTolerance);
        }

        if (removeBackground)
        {
            // 获取元素在原图中的位置，用于判断背景连通性
            processedImage = RemoveConnectedBackground(processedImage, backgroundColor, colorTolerance);
        }

        SavePng(processedImage, filePath);
    }

    /// <summary>
    /// 检测并裁剪掉边缘的杂色像素（从四边向内找到第一个非背景色像素）
    /// </summary>
    private BitmapSource TrimEdgePixels(BitmapSource source, MediaColor backgroundColor, int tolerance)
    {
        var width = source.PixelWidth;
        var height = source.PixelHeight;
        var stride = width * 4;
        var pixels = new byte[height * stride];

        source.CopyPixels(pixels, stride, 0);

        // 检测实际内容边缘
        int top = 0, bottom = height - 1, left = 0, right = width - 1;

        // 从上向下扫描，找到第一个非背景色行
        for (int y = 0; y < height; y++)
        {
            if (!IsRowAllBackground(pixels, width, height, stride, y, backgroundColor, tolerance))
            {
                top = y;
                break;
            }
        }

        // 从下向上扫描，找到第一个非背景色行
        for (int y = height - 1; y >= 0; y--)
        {
            if (!IsRowAllBackground(pixels, width, height, stride, y, backgroundColor, tolerance))
            {
                bottom = y;
                break;
            }
        }

        // 从左向右扫描，找到第一个非背景色列
        for (int x = 0; x < width; x++)
        {
            if (!IsColumnAllBackground(pixels, width, height, stride, x, backgroundColor, tolerance))
            {
                left = x;
                break;
            }
        }

        // 从右向左扫描，找到第一个非背景色列
        for (int x = width - 1; x >= 0; x--)
        {
            if (!IsColumnAllBackground(pixels, width, height, stride, x, backgroundColor, tolerance))
            {
                right = x;
                break;
            }
        }

        // 确保边界有效（至少保留1像素）
        if (right <= left) right = left;
        if (bottom <= top) bottom = top;

        // 从实际边缘向内去掉1像素
        int trimLeft = Math.Min(left + 1, right);
        int trimTop = Math.Min(top + 1, bottom);
        int trimRight = Math.Max(right - 1, trimLeft);
        int trimBottom = Math.Max(bottom - 1, trimTop);

        int newWidth = trimRight - trimLeft + 1;
        int newHeight = trimBottom - trimTop + 1;

        // 如果裁剪后尺寸有效，执行裁剪
        if (newWidth > 0 && newHeight > 0 && (newWidth < width || newHeight < height))
        {
            return new CroppedBitmap(source, new Int32Rect(trimLeft, trimTop, newWidth, newHeight));
        }

        return source;
    }

    private bool IsRowAllBackground(byte[] pixels, int width, int height, int stride, int row, MediaColor backgroundColor, int tolerance)
    {
        for (int x = 0; x < width; x++)
        {
            int index = row * stride + x * 4;
            byte b = pixels[index];
            byte g = pixels[index + 1];
            byte r = pixels[index + 2];

            if (Math.Abs(r - backgroundColor.R) > tolerance ||
                Math.Abs(g - backgroundColor.G) > tolerance ||
                Math.Abs(b - backgroundColor.B) > tolerance)
            {
                return false;
            }
        }
        return true;
    }

    private bool IsColumnAllBackground(byte[] pixels, int width, int height, int stride, int col, MediaColor backgroundColor, int tolerance)
    {
        for (int y = 0; y < height; y++)
        {
            int index = y * stride + col * 4;
            byte b = pixels[index];
            byte g = pixels[index + 1];
            byte r = pixels[index + 2];

            if (Math.Abs(r - backgroundColor.R) > tolerance ||
                Math.Abs(g - backgroundColor.G) > tolerance ||
                Math.Abs(b - backgroundColor.B) > tolerance)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// 仅去除与边缘连通的背景色（使用洪水填充算法）
    /// </summary>
    private BitmapSource RemoveConnectedBackground(BitmapSource source, MediaColor backgroundColor, int tolerance)
    {
        var width = source.PixelWidth;
        var height = source.PixelHeight;
        var stride = width * 4;
        var pixels = new byte[height * stride];

        source.CopyPixels(pixels, stride, 0);

        // 创建访问标记数组
        bool[,] visited = new bool[width, height];
        bool[,] isBackground = new bool[width, height];

        // 使用队列进行洪水填充，从边缘开始
        var queue = new Queue<(int x, int y)>();

        // 添加所有边缘像素到队列
        for (int x = 0; x < width; x++)
        {
            queue.Enqueue((x, 0)); // 上边缘
            queue.Enqueue((x, height - 1)); // 下边缘
        }
        for (int y = 1; y < height - 1; y++)
        {
            queue.Enqueue((0, y)); // 左边缘
            queue.Enqueue((width - 1, y)); // 右边缘
        }

        // 洪水填充：标记所有与边缘连通的背景色像素
        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();

            if (x < 0 || x >= width || y < 0 || y >= height)
                continue;

            if (visited[x, y])
                continue;

            visited[x, y] = true;

            int index = y * stride + x * 4;
            byte b = pixels[index];
            byte g = pixels[index + 1];
            byte r = pixels[index + 2];

            // 检查是否匹配背景色
            if (Math.Abs(r - backgroundColor.R) <= tolerance &&
                Math.Abs(g - backgroundColor.G) <= tolerance &&
                Math.Abs(b - backgroundColor.B) <= tolerance)
            {
                isBackground[x, y] = true;

                // 将相邻像素加入队列
                queue.Enqueue((x - 1, y));
                queue.Enqueue((x + 1, y));
                queue.Enqueue((x, y - 1));
                queue.Enqueue((x, y + 1));
            }
        }

        // 应用透明度：仅将与边缘连通的背景设为透明
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int index = y * stride + x * 4;

                if (isBackground[x, y])
                {
                    pixels[index + 3] = 0; // 透明
                }
                else
                {
                    pixels[index + 3] = 255; // 不透明
                }
            }
        }

        return BitmapSource.Create(
            width,
            height,
            source.DpiX,
            source.DpiY,
            PixelFormats.Bgra32,
            null,
            pixels,
            stride);
    }

    private void SavePng(BitmapSource image, string filePath)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));

        using var stream = new FileStream(filePath, FileMode.Create);
        encoder.Save(stream);
    }

    private string FormatFileName(string pattern, int index, string elementName)
    {
        var name = pattern
            .Replace("{index}", index.ToString())
            .Replace("{index:000}", index.ToString("D3"))
            .Replace("{name}", elementName);

        foreach (char c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }

        return name;
    }

    public BitmapSource GeneratePreview(
        BitmapSource sourceImage,
        DetectedElement element,
        MediaColor backgroundColor,
        int colorTolerance,
        bool removeBackground)
    {
        var width = (int)element.Bounds.Width;
        var height = (int)element.Bounds.Height;

        var cropped = new CroppedBitmap(sourceImage, new Int32Rect(
            (int)element.Bounds.X,
            (int)element.Bounds.Y,
            width,
            height));

        if (removeBackground)
        {
            return RemoveConnectedBackground(cropped, backgroundColor, colorTolerance);
        }
        else
        {
            return cropped;
        }
    }

    /// <summary>
    /// 生成所有选中元素的组合预览图
    /// </summary>
    public BitmapSource GenerateAllElementsPreview(
        BitmapSource sourceImage,
        List<DetectedElement> elements,
        MediaColor backgroundColor,
        int colorTolerance,
        bool removeBackground)
    {
        var selectedElements = elements.Where(e => e.IsSelected).ToList();
        if (selectedElements.Count == 0) return sourceImage;

        if (selectedElements.Count == 1)
        {
            return GeneratePreview(sourceImage, selectedElements[0], backgroundColor, colorTolerance, removeBackground);
        }

        // 计算网格布局
        int count = selectedElements.Count;
        int cols = (int)Math.Ceiling(Math.Sqrt(count));
        int rows = (int)Math.Ceiling((double)count / cols);

        // 添加间距
        int padding = 10;

        // 计算画布总尺寸（基于实际元素尺寸）
        int canvasWidth = 0;
        int canvasHeight = 0;

        // 计算每列的最大宽度和每行的最大高度
        var colWidths = new int[cols];
        var rowHeights = new int[rows];

        int index = 0;
        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                if (index >= selectedElements.Count) break;

                var element = selectedElements[index];
                int elemWidth = (int)element.Bounds.Width;
                int elemHeight = (int)element.Bounds.Height;

                colWidths[col] = Math.Max(colWidths[col], elemWidth);
                rowHeights[row] = Math.Max(rowHeights[row], elemHeight);

                index++;
            }
        }

        // 计算总画布尺寸
        canvasWidth = colWidths.Sum() + (cols + 1) * padding;
        canvasHeight = rowHeights.Sum() + (rows + 1) * padding;

        // 限制最大尺寸
        int maxCanvasSize = 800;
        double scale = 1.0;
        if (canvasWidth > maxCanvasSize || canvasHeight > maxCanvasSize)
        {
            scale = Math.Min((double)maxCanvasSize / canvasWidth, (double)maxCanvasSize / canvasHeight);
            canvasWidth = (int)(canvasWidth * scale);
            canvasHeight = (int)(canvasHeight * scale);
        }

        // 创建画布
        var stride = canvasWidth * 4;
        var canvasPixels = new byte[canvasHeight * stride];

        // 填充透明背景
        for (int i = 0; i < canvasPixels.Length; i += 4)
        {
            canvasPixels[i] = 0;     // B
            canvasPixels[i + 1] = 0; // G
            canvasPixels[i + 2] = 0; // R
            canvasPixels[i + 3] = 0; // A (透明)
        }

        // 绘制每个元素
        index = 0;
        for (int row = 0; row < rows; row++)
        {
            // 计算当前行的Y位置（基础位置，不包含居中偏移）
            int rowBaseY = padding;
            for (int r = 0; r < row; r++)
            {
                rowBaseY += rowHeights[r] + padding;
            }

            for (int col = 0; col < cols; col++)
            {
                if (index >= selectedElements.Count) break;

                var element = selectedElements[index];
                var preview = GeneratePreview(sourceImage, element, backgroundColor, colorTolerance, removeBackground);

                int elemWidth = preview.PixelWidth;
                int elemHeight = preview.PixelHeight;
                int elemStride = elemWidth * 4;
                var elemPixels = new byte[elemHeight * elemStride];
                preview.CopyPixels(elemPixels, elemStride, 0);

                // 计算当前列的X位置（基础位置）
                int colBaseX = padding;
                for (int c = 0; c < col; c++)
                {
                    colBaseX += colWidths[c] + padding;
                }

                // 在单元格中居中
                int destX = colBaseX + (colWidths[col] - elemWidth) / 2;
                int destY = rowBaseY + (rowHeights[row] - elemHeight) / 2;

                // 应用整体缩放
                if (scale < 1.0)
                {
                    destX = (int)(destX * scale);
                    destY = (int)(destY * scale);
                    elemWidth = (int)(elemWidth * scale);
                    elemHeight = (int)(elemHeight * scale);
                }

                // 复制像素到画布（使用缩放后的尺寸）
                DrawScaledImage(canvasPixels, stride, canvasWidth, canvasHeight,
                    elemPixels, elemStride, elemWidth, elemHeight,
                    destX, destY);

                index++;
            }
        }

        return BitmapSource.Create(
            canvasWidth,
            canvasHeight,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            canvasPixels,
            stride);
    }

    /// <summary>
    /// 将源图像绘制到目标位置（支持缩放）
    /// </summary>
    private void DrawScaledImage(
        byte[] destPixels, int destStride, int destWidth, int destHeight,
        byte[] srcPixels, int srcStride, int srcWidth, int srcHeight,
        int destX, int destY)
    {
        // 计算原始图像尺寸（从像素数组）
        int originalSrcHeight = srcPixels.Length / srcStride;
        int originalSrcWidth = srcStride / 4;

        // 计算缩放比例
        double scaleX = (double)originalSrcWidth / srcWidth;
        double scaleY = (double)originalSrcHeight / srcHeight;

        // 绘制到目标位置
        for (int y = 0; y < srcHeight; y++)
        {
            int finalDestY = destY + y;
            if (finalDestY < 0 || finalDestY >= destHeight) continue;

            for (int x = 0; x < srcWidth; x++)
            {
                int finalDestX = destX + x;
                if (finalDestX < 0 || finalDestX >= destWidth) continue;

                // 计算源像素位置（最近邻采样）
                int srcPixelX = Math.Min((int)(x * scaleX), originalSrcWidth - 1);
                int srcPixelY = Math.Min((int)(y * scaleY), originalSrcHeight - 1);

                int srcIndex = srcPixelY * srcStride + srcPixelX * 4;
                int destIndex = finalDestY * destStride + finalDestX * 4;

                if (srcIndex + 3 < srcPixels.Length && destIndex + 3 < destPixels.Length)
                {
                    byte srcAlpha = srcPixels[srcIndex + 3];
                    if (srcAlpha > 0)
                    {
                        destPixels[destIndex] = srcPixels[srcIndex];
                        destPixels[destIndex + 1] = srcPixels[srcIndex + 1];
                        destPixels[destIndex + 2] = srcPixels[srcIndex + 2];
                        destPixels[destIndex + 3] = srcPixels[srcIndex + 3];
                    }
                }
            }
        }
    }
}
