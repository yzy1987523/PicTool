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

        if (removeBackground)
        {
            // 获取元素在原图中的位置，用于判断背景连通性
            var bitmapWithAlpha = RemoveConnectedBackground(cropped, backgroundColor, colorTolerance);
            SavePng(bitmapWithAlpha, filePath);
        }
        else
        {
            SavePng(cropped, filePath);
        }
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
            // 计算当前行的Y位置
            int destY = padding;
            for (int r = 0; r < row; r++)
            {
                destY += rowHeights[r] + padding;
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

                // 计算当前列的X位置
                int destX = padding;
                for (int c = 0; c < col; c++)
                {
                    destX += colWidths[c] + padding;
                }

                // 在单元格中居中
                destX += (colWidths[col] - elemWidth) / 2;
                destY += (rowHeights[row] - elemHeight) / 2;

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
    /// 将源图像缩放到目标位置
    /// </summary>
    private void DrawScaledImage(
        byte[] destPixels, int destStride, int destWidth, int destHeight,
        byte[] srcPixels, int srcStride, int srcWidth, int srcHeight,
        int destX, int destY)
    {
        // 如果尺寸相同，直接复制
        if (srcWidth == srcPixels.Length / srcStride / 4 && srcHeight == srcPixels.Length / srcStride)
        {
            // 原始尺寸，直接复制
            for (int y = 0; y < srcHeight && destY + y < destHeight; y++)
            {
                for (int x = 0; x < srcWidth && destX + x < destWidth; x++)
                {
                    if (destX + x < 0 || destY + y < 0) continue;

                    int srcIndex = y * srcStride + x * 4;
                    int destIndex = (destY + y) * destStride + (destX + x) * 4;

                    if (destIndex + 3 < destPixels.Length)
                    {
                        // Alpha 混合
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
        else
        {
            // 需要缩放，使用简单的最近邻采样
            double scaleX = (double)(srcPixels.Length / srcStride / 4) / srcWidth;
            double scaleY = (double)(srcPixels.Length / srcStride) / srcHeight;

            for (int y = 0; y < srcHeight && destY + y < destHeight; y++)
            {
                for (int x = 0; x < srcWidth && destX + x < destWidth; x++)
                {
                    if (destX + x < 0 || destY + y < 0) continue;

                    int srcPixelX = (int)(x * scaleX);
                    int srcPixelY = (int)(y * scaleY);
                    int srcIndex = srcPixelY * srcStride + srcPixelX * 4;
                    int destIndex = (destY + y) * destStride + (destX + x) * 4;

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
}
