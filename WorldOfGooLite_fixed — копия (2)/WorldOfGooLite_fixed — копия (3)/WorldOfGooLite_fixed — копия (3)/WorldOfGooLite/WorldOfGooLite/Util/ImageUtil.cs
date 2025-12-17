using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace WorldOfGooLite.Util
{
    internal static class ImageUtil
    {
        private static readonly object _lock = new object();
        private static readonly Dictionary<string, Image> _cache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);

        public static Image TryLoadFromBaseDirectory(params string[] relativeParts)
        {
            try
            {
                if (relativeParts == null || relativeParts.Length == 0) return null;

                string path = AppDomain.CurrentDomain.BaseDirectory;
                for (int i = 0; i < relativeParts.Length; i++)
                    path = Path.Combine(path, relativeParts[i]);

                if (!File.Exists(path)) return null;

                lock (_lock)
                {
                    if (_cache.TryGetValue(path, out var cached))
                        return cached;

                    var img = Image.FromFile(path);
                    _cache[path] = img;
                    return img;
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Draws an image to fully cover the target rectangle while preserving aspect ratio (center-cropped).
        /// </summary>
        public static void DrawCover(Graphics g, Image img, Rectangle target)
        {
            if (g == null || img == null) return;
            if (target.Width <= 0 || target.Height <= 0) return;

            int iw = img.Width;
            int ih = img.Height;
            if (iw <= 0 || ih <= 0) return;

            float targetAspect = target.Width / (float)target.Height;
            float imageAspect = iw / (float)ih;

            Rectangle src;
            if (imageAspect > targetAspect)
            {
                // Wider than target -> crop left/right.
                int newW = (int)Math.Round(ih * targetAspect);
                int x = (iw - newW) / 2;
                src = new Rectangle(x, 0, Math.Max(1, newW), ih);
            }
            else
            {
                // Taller than target -> crop top/bottom.
                int newH = (int)Math.Round(iw / targetAspect);
                int y = (ih - newH) / 2;
                src = new Rectangle(0, y, iw, Math.Max(1, newH));
            }

            g.DrawImage(img, target, src, GraphicsUnit.Pixel);
        }
    }
}


