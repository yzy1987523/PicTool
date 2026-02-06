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
            var bitmapWithAlpha = RemoveBackground(cropped, backgroundColor, colorTolerance);
            SavePng(bitmapWithAlpha, filePath);
        }
        else
        {
            SavePng(cropped, filePath);
        }
    }

    private BitmapSource RemoveBackground(BitmapSource source, MediaColor backgroundColor, int tolerance)
    {
        var width = source.PixelWidth;
        var height = source.PixelHeight;
        var stride = width * 4;
        var pixels = new byte[height * stride];

        source.CopyPixels(pixels, stride, 0);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int index = y * stride + x * 4;
                byte b = pixels[index];
                byte g = pixels[index + 1];
                byte r = pixels[index + 2];

                if (Math.Abs(r - backgroundColor.R) <= tolerance &&
                    Math.Abs(g - backgroundColor.G) <= tolerance &&
                    Math.Abs(b - backgroundColor.B) <= tolerance)
                {
                    pixels[index + 3] = 0;
                }
                else
                {
                    pixels[index + 3] = 255;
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
            return RemoveBackground(cropped, backgroundColor, colorTolerance);
        }
        else
        {
            return cropped;
        }
    }
}
