using System.Collections.Generic;
using System.Linq;
using System.Windows;
using MediaColor = System.Windows.Media.Color;
using System.Windows.Media.Imaging;
using PicTool.Models;

namespace PicTool.Core;

public class ElementDetector
{
    public List<DetectedElement> DetectElements(
        BitmapSource image,
        MediaColor backgroundColor,
        int colorTolerance,
        int distanceThreshold,
        int minElementSize)
    {
        var width = image.PixelWidth;
        var height = image.PixelHeight;
        var pixels = new byte[width * height * 4];
        image.CopyPixels(pixels, width * 4, 0);

        var visited = new bool[width, height];
        var components = new List<Component>();

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (!visited[x, y] && !IsBackground(pixels, x, y, width, backgroundColor, colorTolerance))
                {
                    var component = FloodFill(pixels, visited, x, y, width, height, backgroundColor, colorTolerance);
                    if (component != null && component.Width >= minElementSize && component.Height >= minElementSize)
                    {
                        components.Add(component);
                    }
                }
            }
        }

        var mergedElements = MergeNearbyComponents(components, distanceThreshold);

        return mergedElements.Select((e, index) =>
        {
            var element = new DetectedElement
            {
                Id = index + 1,
                Name = $"element_{index + 1:000}",
                Bounds = e.Bounds,
                OriginalBounds = e.Bounds,
                IsSelected = true,
                HasTrimmedBounds = false
            };
            return element;
        }).ToList();
    }

    private bool IsBackground(byte[] pixels, int x, int y, int width, MediaColor backgroundColor, int tolerance)
    {
        int index = (y * width + x) * 4;
        byte b = pixels[index];
        byte g = pixels[index + 1];
        byte r = pixels[index + 2];

        return System.Math.Abs(r - backgroundColor.R) <= tolerance &&
               System.Math.Abs(g - backgroundColor.G) <= tolerance &&
               System.Math.Abs(b - backgroundColor.B) <= tolerance;
    }

    private Component? FloodFill(byte[] pixels, bool[,] visited, int startX, int startY, int width, int height,
        MediaColor backgroundColor, int tolerance)
    {
        var queue = new Queue<(int x, int y)>();
        queue.Enqueue((startX, startY));
        visited[startX, startY] = true;

        int minX = startX, maxX = startX;
        int minY = startY, maxY = startY;
        int pixelCount = 0;

        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            pixelCount++;

            minX = System.Math.Min(minX, x);
            maxX = System.Math.Max(maxX, x);
            minY = System.Math.Min(minY, y);
            maxY = System.Math.Max(maxY, y);

            foreach (var (nx, ny) in GetNeighbors(x, y, width, height))
            {
                if (!visited[nx, ny] && !IsBackground(pixels, nx, ny, width, backgroundColor, tolerance))
                {
                    visited[nx, ny] = true;
                    queue.Enqueue((nx, ny));
                }
            }
        }

        if (pixelCount == 0) return null;

        return new Component
        {
            Bounds = new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1),
            PixelCount = pixelCount
        };
    }

    private IEnumerable<(int x, int y)> GetNeighbors(int x, int y, int width, int height)
    {
        if (x > 0) yield return (x - 1, y);
        if (x < width - 1) yield return (x + 1, y);
        if (y > 0) yield return (x, y - 1);
        if (y < height - 1) yield return (x, y + 1);
    }

    private List<Component> MergeNearbyComponents(List<Component> components, int distanceThreshold)
    {
        if (components.Count <= 1 || distanceThreshold <= 0)
            return components;

        var merged = new List<Component>(components);
        bool mergedAny;

        do
        {
            mergedAny = false;
            var toRemove = new HashSet<int>();
            var newComponents = new List<Component>();

            for (int i = 0; i < merged.Count; i++)
            {
                if (toRemove.Contains(i)) continue;

                var current = merged[i];
                var mergedBounds = current.Bounds;
                var totalPixels = current.PixelCount;

                for (int j = i + 1; j < merged.Count; j++)
                {
                    if (toRemove.Contains(j)) continue;

                    var other = merged[j];
                    if (GetDistanceBetweenRects(mergedBounds, other.Bounds) <= distanceThreshold)
                    {
                        mergedBounds = Rect.Union(mergedBounds, other.Bounds);
                        totalPixels += other.PixelCount;
                        toRemove.Add(j);
                        mergedAny = true;
                    }
                }

                newComponents.Add(new Component
                {
                    Bounds = mergedBounds,
                    PixelCount = totalPixels
                });
            }

            merged = newComponents;
        } while (mergedAny);

        return merged;
    }

    private double GetDistanceBetweenRects(Rect a, Rect b)
    {
        double dx = 0;
        double dy = 0;

        if (a.Right < b.Left)
            dx = b.Left - a.Right;
        else if (b.Right < a.Left)
            dx = a.Left - b.Right;

        if (a.Bottom < b.Top)
            dy = b.Top - a.Bottom;
        else if (b.Bottom < a.Top)
            dy = a.Top - b.Bottom;

        return System.Math.Sqrt(dx * dx + dy * dy);
    }

    private class Component
    {
        public Rect Bounds { get; set; }
        public int PixelCount { get; set; }
        public int Width => (int)Bounds.Width;
        public int Height => (int)Bounds.Height;
    }
}
