using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using WorldOfGooLite.Game;
using WorldOfGooLite.Physics;
using WorldOfGooLite.Util;

namespace WorldOfGooLite.Render
{
    internal sealed class Renderer
    {
        private readonly Font _font = new Font("Segoe UI", 10f, FontStyle.Regular);
        private readonly Font _fontBig = new Font("Segoe UI", 14f, FontStyle.Bold);

        private static readonly Lazy<Image> _levelBackground = new Lazy<Image>(LoadLevelBackground, true);
        private Bitmap _bgCache;
        private Size _bgCacheSize;

        public void Draw(Graphics g, GameController gc)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // World-space rendering under camera transform (zoom + pan).
            var st = g.Save();
            ApplyCameraTransform(g, gc);

            DrawBackground(g, gc.ViewSize);
            DrawOutsideLevelFill(g, gc);

            // Keep a terrain reference for puddle fitting (visual-only).
            _lastTerrainForPuddleHint = gc.World.Terrain;

            DrawSolidBlocks(g, gc.Level);
            DrawTerrain(g, gc.World.Terrain);
            DrawPipe(g, gc.Level.Pipe);
            DrawLevelButtons(g, gc.Level);

            DrawJoints(g, gc.World);
            DrawNodes(g, gc.World);

            gc.Particles.Draw(g);

            // User request: water should render IN FRONT of goo and structures (visual-only).
            DrawGooPuddle(g, gc.Level.GooPuddleBounds);

            // Ghost is a world overlay (uses MouseWorld), so draw it under the camera transform.
            DrawGhost(g, gc);

            g.Restore(st);

            // HUD is screen-space (no camera transform).
            DrawHud(g, gc);

            // Custom cursor is screen-space and always on top (visual-only).
            DrawCustomCursor(g, gc);
        }

        private static void ApplyCameraTransform(Graphics g, GameController gc)
        {
            if (gc == null) return;
            float z = Math.Max(0.25f, gc.CameraZoom);
            float ox = gc.CameraOffset.X;
            float oy = gc.CameraOffset.Y;
            g.Transform = new Matrix(z, 0, 0, z, -ox * z, -oy * z);
        }

        private static void DrawLevelButtons(Graphics g, Level level)
        {
            if (level?.Buttons == null || level.Buttons.Count == 0) return;

            for (int i = 0; i < level.Buttons.Count; i++)
            {
                var b = level.Buttons[i];
                if (b == null) continue;

                RectangleF r = b.Bounds;
                // Small round button with gray fill.
                float s = Math.Min(r.Width, r.Height);
                float cx = r.X + r.Width * 0.5f;
                float cy = r.Y + r.Height * 0.5f;
                RectangleF rr = new RectangleF(cx - s * 0.5f, cy - s * 0.5f, s, s);

                Color fill = b.Pressed ? Color.FromArgb(255, 120, 120, 130) : Color.FromArgb(255, 185, 185, 195);
                using (var br = new SolidBrush(fill))
                    g.FillEllipse(br, rr);
                using (var pen = new Pen(Color.FromArgb(255, 0, 0, 0), 2f))
                    g.DrawEllipse(pen, rr);
            }
        }

        private static void DrawSolidBlocks(Graphics g, Level level)
        {
            if (level?.SolidBlocks == null || level.SolidBlocks.Count == 0) return;
            using (var br = new SolidBrush(Color.FromArgb(255, 0, 0, 0)))
            {
                for (int i = 0; i < level.SolidBlocks.Count; i++)
                {
                    RectangleF r = level.SolidBlocks[i];
                    if (r.Width <= 0.5f || r.Height <= 0.5f) continue;
                    g.FillRectangle(br, r);
                }
            }
        }

        private void DrawBackground(Graphics g, Size viewSize)
        {
            if (viewSize.Width <= 0 || viewSize.Height <= 0)
            {
                g.Clear(Color.FromArgb(18, 18, 22));
                return;
            }

            var bg = _levelBackground.Value;
            if (bg == null)
            {
                g.Clear(Color.FromArgb(18, 18, 22));
                return;
            }

            EnsureBackgroundCache(bg, viewSize);
            if (_bgCache == null)
            {
                g.Clear(Color.FromArgb(18, 18, 22));
                return;
            }

            // Fast path: just blit a pre-scaled bitmap (no per-frame scaling).
            g.DrawImageUnscaled(_bgCache, 0, 0);
        }

        private void EnsureBackgroundCache(Image bg, Size viewSize)
        {
            if (bg == null) return;
            if (viewSize.Width <= 0 || viewSize.Height <= 0) return;

            if (_bgCache != null && _bgCacheSize == viewSize)
                return;

            _bgCache?.Dispose();
            _bgCache = null;
            _bgCacheSize = viewSize;

            try
            {
                var bmp = new Bitmap(viewSize.Width, viewSize.Height, PixelFormat.Format32bppPArgb);
                using (var gg = Graphics.FromImage(bmp))
                {
                    gg.SmoothingMode = SmoothingMode.None;
                    gg.InterpolationMode = InterpolationMode.HighQualityBicubic; // done once on resize
                    gg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    gg.CompositingQuality = CompositingQuality.HighQuality;

                    var target = new Rectangle(0, 0, viewSize.Width, viewSize.Height);
                    ImageUtil.DrawCover(gg, bg, target);

                    // Bake the dark overlay into the cache for readability.
                    using (var overlay = new SolidBrush(Color.FromArgb(55, 0, 0, 0)))
                        gg.FillRectangle(overlay, target);
                }

                _bgCache = bmp;
            }
            catch
            {
                _bgCache?.Dispose();
                _bgCache = null;
            }
        }

        private static Image LoadLevelBackground()
        {
            // Loads lazily and fails gracefully (game still runs with a solid color).
            // The file is expected next to the EXE (auto-copied from project Assets/ on build).
            return ImageUtil.TryLoadFromBaseDirectory("Assets", "levels_background.png");
        }

        private void DrawGooPuddle(Graphics g, RectangleF puddle)
        {
            if (puddle.Width <= 1f || puddle.Height <= 1f) return;

            // User request:
            // - water should be a TRAPEZOID matching the pit shape
            // - the top edge of this trapezoid should be "cut" by a sine wave

            // Derive pit trapezoid directly from terrain so it fits perfectly.
            // Fallback to a simple approximation if detection fails.
            PointF topLeft, topRight, bottomLeft, bottomRight;
            if (!TryGetPitTrapezoidFromTerrain(_lastTerrainForPuddleHint, puddle, out topLeft, out topRight, out bottomLeft, out bottomRight))
            {
                // Approximate pit trapezoid from puddle bounds (fallback).
                float topInset = puddle.Width * 0.12f;
                float bottomInset = puddle.Width * 0.26f;
                topLeft = new PointF(puddle.Left + topInset, puddle.Top);
                topRight = new PointF(puddle.Right - topInset, puddle.Top);
                bottomLeft = new PointF(puddle.Left + bottomInset, puddle.Bottom);
                bottomRight = new PointF(puddle.Right - bottomInset, puddle.Bottom);
            }

            // Ensure ordering (left/right)
            if (topLeft.X > topRight.X) { var t = topLeft; topLeft = topRight; topRight = t; }
            if (bottomLeft.X > bottomRight.X) { var t = bottomLeft; bottomLeft = bottomRight; bottomRight = t; }

            float topY = (topLeft.Y + topRight.Y) * 0.5f;
            float bottomY = (bottomLeft.Y + bottomRight.Y) * 0.5f;
            float pitH = Math.Max(1f, bottomY - topY);

            // Surface slightly below the pit top, clamped so the wave never goes above the top edge.
            float baseY = topY + pitH * 0.10f;
            float amp = Math.Max(3f, pitH * 0.055f);
            float minSurfaceY = topY + 2f;
            int steps = Math.Max(24, (int)(Math.Abs(topRight.X - topLeft.X) / 8f));

            // One long wave across the trapezoid top width
            var wave = new PointF[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float x = topLeft.X + (topRight.X - topLeft.X) * (i / (float)steps);
                float phase01 = (x - topLeft.X) / Math.Max(1f, (topRight.X - topLeft.X));
                // More frequent wave: multiple periods across the pit width.
                const float waveCycles = 4.0f;
                float phase = (float)(phase01 * Math.PI * 2.0 * waveCycles);
                float y = baseY + (float)Math.Sin(phase) * amp;
                if (y < minSurfaceY) y = minSurfaceY;
                wave[i] = new PointF(x, y);
            }

            // Build water polygon: wave -> down right wall -> bottom -> up left wall
            using (var waterPath = new GraphicsPath())
            {
                waterPath.AddLines(wave);
                waterPath.AddLine(wave[wave.Length - 1], new PointF(bottomRight.X, bottomRight.Y + 2f));
                waterPath.AddLine(new PointF(bottomRight.X, bottomRight.Y + 2f), new PointF(bottomLeft.X, bottomLeft.Y + 2f));
                waterPath.AddLine(new PointF(bottomLeft.X, bottomLeft.Y + 2f), wave[0]);
                waterPath.CloseFigure();

                using (var br = new SolidBrush(Color.FromArgb(155, 0, 0, 0)))
                    g.FillPath(br, waterPath);
            }

            // Surface wave line
            using (var penWave = new Pen(Color.FromArgb(230, 0, 0, 0), 2.5f))
            {
                penWave.StartCap = LineCap.Round;
                penWave.EndCap = LineCap.Round;
                g.DrawLines(penWave, wave);
            }
        }

        private static bool TryGetPitTrapezoidFromTerrain(Terrain t, RectangleF puddleHint, out PointF topLeft, out PointF topRight, out PointF bottomLeft, out PointF bottomRight)
        {
            topLeft = topRight = bottomLeft = bottomRight = default;

            // We infer the pit shape from terrain segments around the puddle area:
            // - find the deepest horizontal solid segment (pit bottom)
            // - find two sloped solid segments connected to its endpoints (walls)
            if (t == null || t.Segments == null || t.Segments.Count == 0)
                return false;

            const float horizEps = 2.0f;
            const float pointTol = 1.0f;

            Segment bottomSeg = default;
            bool foundBottom = false;
            float bestY = float.MinValue;
            float bestLen2 = 0f;

            // Search only around the puddle hint (so we pick the actual pit and not some other low segment).
            RectangleF search = RectangleF.Inflate(puddleHint, puddleHint.Width * 0.60f, puddleHint.Height * 0.60f);
            float minX = search.Left;
            float maxX = search.Right;

            for (int i = 0; i < t.Segments.Count; i++)
            {
                var s = t.Segments[i];
                if (!s.Solid) continue;
                float dy = Math.Abs(s.B.Y - s.A.Y);
                if (dy > horizEps) continue;

                // Must be in the puddle/pit vicinity.
                if (!search.Contains(s.A) && !search.Contains(s.B))
                    continue;

                float y = (s.A.Y + s.B.Y) * 0.5f;
                if (y < puddleHint.Top - 5f) continue;
                if (y > puddleHint.Bottom + 120f) continue;

                // Require some overlap in X with the hint region.
                float sx0 = Math.Min(s.A.X, s.B.X);
                float sx1 = Math.Max(s.A.X, s.B.X);
                if (sx1 < minX || sx0 > maxX) continue;

                float len2 = MathUtil.DistanceSq(s.A, s.B);
                if (!foundBottom || y > bestY || (Math.Abs(y - bestY) < 1f && len2 > bestLen2))
                {
                    bottomSeg = s;
                    bestY = y;
                    bestLen2 = len2;
                    foundBottom = true;
                }
            }

            if (!foundBottom)
                return false;

            // Order bottom endpoints left/right
            PointF bl = bottomSeg.A.X <= bottomSeg.B.X ? bottomSeg.A : bottomSeg.B;
            PointF br = bottomSeg.A.X <= bottomSeg.B.X ? bottomSeg.B : bottomSeg.A;

            // Find walls: segments connected to bottom endpoints and going upward/outward.
            bool foundLeftWall = TryFindWall(t, bl, true, pointTol, out PointF tl);
            bool foundRightWall = TryFindWall(t, br, false, pointTol, out PointF tr);
            if (!foundLeftWall || !foundRightWall)
                return false;

            topLeft = tl;
            topRight = tr;
            bottomLeft = bl;
            bottomRight = br;
            return true;
        }

        // Terrain reference used for puddle fit (visual-only).
        private Terrain _lastTerrainForPuddleHint;

        private static bool TryFindWall(Terrain t, PointF bottomPoint, bool isLeft, float tol, out PointF topPoint)
        {
            topPoint = default;
            float bestTopY = float.MaxValue;
            bool found = false;

            for (int i = 0; i < t.Segments.Count; i++)
            {
                var s = t.Segments[i];
                if (!s.Solid) continue;

                bool aMatch = MathUtil.DistanceSq(s.A, bottomPoint) <= tol * tol;
                bool bMatch = MathUtil.DistanceSq(s.B, bottomPoint) <= tol * tol;
                if (!aMatch && !bMatch) continue;

                PointF other = aMatch ? s.B : s.A;
                // must go upward
                if (other.Y >= bottomPoint.Y - 0.5f) continue;
                // must go outward
                if (isLeft && other.X >= bottomPoint.X - 0.5f) continue;
                if (!isLeft && other.X <= bottomPoint.X + 0.5f) continue;

                if (other.Y < bestTopY)
                {
                    bestTopY = other.Y;
                    topPoint = other;
                    found = true;
                }
            }

            return found;
        }

        private void DrawTerrain(Graphics g, Terrain t)
        {
            // User request: level edges should be (almost) black.
            using (var penSolid = new Pen(Color.FromArgb(235, 10, 10, 12), 6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var penSpike = new Pen(Color.FromArgb(235, 10, 10, 12), 4.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var penLava = new Pen(Color.FromArgb(235, 10, 10, 12), 6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                for (int i = 0; i < t.Segments.Count; i++)
                {
                    var s = t.Segments[i];
                    if (s.Solid) g.DrawLine(penSolid, s.A, s.B);
                    else if (s.Hazard == HazardType.Spike) g.DrawLine(penSpike, s.A, s.B);
                    else if (s.Hazard == HazardType.Lava) g.DrawLine(penLava, s.A, s.B);
                }
            }
        }

        private void DrawPipe(Graphics g, PipeGoal pipe)
        {
            RectangleF r = pipe.Bounds;
            // Mario-like pipe in PROFILE:
            // - pipe is HANGING from the ceiling area
            // - opening is at the BOTTOM
            float w = r.Width;
            float h = r.Height;

            // Visual request: pipe top should "go into the ceiling".
            // Draw the BODY from the very top of the screen to the pipe bottom, while keeping the rim/opening sizes
            // based on the original pipe height (so gameplay proportions stay the same).
            RectangleF body = new RectangleF(r.X, 0f, r.Width, Math.Max(1f, r.Bottom));
            // Expansion (rim) must be where the opening is (bottom)
            RectangleF rim = new RectangleF(r.X - w * 0.14f, r.Bottom - h * 0.26f, w * 1.28f, h * 0.26f);
            float inset = w * 0.16f;
            float openH = h * 0.18f;
            RectangleF opening = new RectangleF(r.X + inset, r.Bottom - openH, w - inset * 2f, openH);

            // suction "тяга" below (visual)
            if (pipe.Activated)
            {
                var e = pipe.Entrance;
                RectangleF funnel = new RectangleF(e.X - pipe.PullRadius * 0.55f, e.Y + h * 0.15f, pipe.PullRadius * 1.1f, pipe.PullRadius * 0.85f);
                using (var gp = new GraphicsPath())
                {
                    gp.AddEllipse(funnel);
                    using (var pgb = new PathGradientBrush(gp))
                    {
                        pgb.CenterPoint = new PointF(funnel.X + funnel.Width * 0.5f, funnel.Y + funnel.Height * 0.25f);
                        pgb.CenterColor = Color.FromArgb(35, 120, 220, 255);
                        pgb.SurroundColors = new[] { Color.FromArgb(0, 120, 220, 255) };
                        g.FillPath(pgb, gp);
                    }
                }
            }

            // body gradient (slight 3D) - BLACK pipe
            using (var lg = new LinearGradientBrush(body, Color.FromArgb(255, 55, 55, 60), Color.FromArgb(255, 15, 15, 18), LinearGradientMode.Horizontal))
                g.FillRectangle(lg, body);

            // bottom rim (wider lip) - darker + glossy
            using (var lgRim = new LinearGradientBrush(rim, Color.FromArgb(255, 70, 70, 78), Color.FromArgb(255, 10, 10, 12), LinearGradientMode.Horizontal))
                g.FillRectangle(lgRim, rim);

            // bottom opening (profile): NO black filled rectangle. Just a cutout outline + inner shadow.
            RectangleF innerShadow = new RectangleF(opening.X, opening.Y, opening.Width, opening.Height * 0.55f);
            using (var brInner = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
                g.FillRectangle(brInner, innerShadow);

            // outlines
            using (var penDark = new Pen(Color.FromArgb(240, 0, 0, 0), 3f))
            {
                g.DrawRectangle(penDark, body.X, body.Y, body.Width, body.Height);
                g.DrawRectangle(penDark, rim.X, rim.Y, rim.Width, rim.Height);
                g.DrawRectangle(penDark, opening.X, opening.Y, opening.Width, opening.Height);
            }
            // subtle highlight (gray, not white stripe)
            using (var penHi = new Pen(Color.FromArgb(70, 255, 255, 255), 2f))
                g.DrawLine(penHi, body.X + w * 0.22f, body.Y + 6, body.X + w * 0.22f, body.Bottom - 6);

            // HUD text
            using (var brText = new SolidBrush(Color.FromArgb(255, 240, 240, 250)))
            {
                // Counter near the pipe (not only in HUD)
                string s = $"{pipe.Collected}/{pipe.Target}";
                SizeF sz = g.MeasureString(s, _fontBig);
                float tx = r.Right + 10f;
                float ty = r.Bottom - rim.Height - sz.Height * 0.6f;
                g.DrawString(s, _fontBig, brText, tx, ty);
            }
        }

        private void DrawJoints(Graphics g, PhysicsWorld w)
        {
            for (int i = 0; i < w.Joints.Count; i++)
            {
                var j = w.Joints[i];
                // User request: connections should be almost black.
                Color c = Color.FromArgb(200, 12, 12, 14);

                float thickness = j.Thickness + j.Tension01 * 2.5f;
                if (j.Breaking)
                {
                    // slightly thicker + fade out near the end
                    thickness += 2.0f;
                    float fade = 1f - j.BreakProgress01;
                    int a = (int)(c.A * MathUtil.Clamp(0.35f + fade * 0.65f, 0f, 1f));
                    c = Color.FromArgb(a, c.R, c.G, c.B);
                }

                // Balloon connection should be drawn as a thin string, not as a thick construction link.
                if (j.A.Type == GooType.HeliumBalloon || j.B.Type == GooType.HeliumBalloon)
                {
                    DrawBalloonString(g, j.A.Position, j.B.Position, c);
                    continue;
                }

                // User request: link should be wider near nodes and thinner in the middle (visual only).
                // thickness here is treated as the "mid" width baseline.
                thickness *= 2f; // make connections ~2x thicker overall
                float midW = Math.Max(1.5f, thickness * 0.65f);
                float endW = Math.Max(midW + 2f, thickness * 1.55f);

                // New green rigid type: striped connections BETWEEN THEM (visual-only).
                if (j.A.Type == GooType.GreenRigidStriped && j.B.Type == GooType.GreenRigidStriped)
                {
                    Color c1 = Color.FromArgb(c.A, 95, 210, 120);   // light green
                    Color c2 = Color.FromArgb(c.A, 35, 125, 65);    // dark green (less dark)
                    DrawStripedTaperedLink(g, j.A.Position, j.B.Position, endW, midW, c1, c2);
                }
                else
                {
                    DrawTaperedLink(g, j.A.Position, j.B.Position, endW, midW, c);
                }
            }
        }

        private static void DrawBalloonString(Graphics g, PointF a, PointF b, Color c)
        {
            // Thin "thread" line for balloon connections.
            int alpha = Math.Min(240, (int)c.A);
            using (var pen = new Pen(Color.FromArgb(alpha, 0, 0, 0), 1.6f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, a, b);
            }
        }

        private static void DrawTaperedLink(Graphics g, PointF a, PointF b, float endWidth, float midWidth, Color c)
        {
            float dx = b.X - a.X;
            float dy = b.Y - a.Y;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len <= 1e-3f) return;

            float inv = 1f / len;
            float ux = dx * inv;
            float uy = dy * inv;
            // perpendicular (left)
            float px = -uy;
            float py = ux;

            float endHalf = Math.Max(0.5f, endWidth * 0.5f);
            float midHalf = Math.Max(0.5f, midWidth * 0.5f);

            // Keep the "taper" stable on short links
            float minHalf = Math.Max(1f, len * 0.18f);
            endHalf = Math.Min(endHalf, minHalf);
            midHalf = Math.Min(midHalf, endHalf);

            // Midpoint (can be tweaked to 0.5; leaving center for now)
            float mx = (a.X + b.X) * 0.5f;
            float my = (a.Y + b.Y) * 0.5f;

            var p1 = new PointF(a.X + px * endHalf, a.Y + py * endHalf);
            var p2 = new PointF(mx + px * midHalf, my + py * midHalf);
            var p3 = new PointF(b.X + px * endHalf, b.Y + py * endHalf);
            var p4 = new PointF(b.X - px * endHalf, b.Y - py * endHalf);
            var p5 = new PointF(mx - px * midHalf, my - py * midHalf);
            var p6 = new PointF(a.X - px * endHalf, a.Y - py * endHalf);

            using (var br = new SolidBrush(c))
            {
                g.FillPolygon(br, new[] { p1, p2, p3, p4, p5, p6 });

                // Rounded caps on ends so it looks organic.
                g.FillEllipse(br, a.X - endHalf, a.Y - endHalf, endHalf * 2f, endHalf * 2f);
                g.FillEllipse(br, b.X - endHalf, b.Y - endHalf, endHalf * 2f, endHalf * 2f);
            }
        }

        private static void DrawStripedTaperedLink(Graphics g, PointF a, PointF b, float endWidth, float midWidth, Color c1, Color c2)
        {
            float dx = b.X - a.X;
            float dy = b.Y - a.Y;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len <= 1e-3f) return;

            float inv = 1f / len;
            float ux = dx * inv;
            float uy = dy * inv;
            float px = -uy;
            float py = ux;

            float endHalf = Math.Max(0.5f, endWidth * 0.5f);
            float midHalf = Math.Max(0.5f, midWidth * 0.5f);

            // Same stability clamp as solid tapered link.
            float minHalf = Math.Max(1f, len * 0.18f);
            endHalf = Math.Min(endHalf, minHalf);
            midHalf = Math.Min(midHalf, endHalf);

            // Stripe sizing (roughly constant in pixels).
            float stripeLen = 12f;
            int segs = Math.Max(6, (int)(len / stripeLen));
            segs = Math.Min(segs, 28);

            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs;
                float t1 = (i + 1) / (float)segs;

                float x0 = a.X + dx * t0;
                float y0 = a.Y + dy * t0;
                float x1 = a.X + dx * t1;
                float y1 = a.Y + dy * t1;

                float h0 = HalfWidthAtT(t0, endHalf, midHalf);
                float h1 = HalfWidthAtT(t1, endHalf, midHalf);

                var pL0 = new PointF(x0 + px * h0, y0 + py * h0);
                var pL1 = new PointF(x1 + px * h1, y1 + py * h1);
                var pR1 = new PointF(x1 - px * h1, y1 - py * h1);
                var pR0 = new PointF(x0 - px * h0, y0 - py * h0);

                Color cc = (i % 2 == 0) ? c1 : c2;
                using (var br = new SolidBrush(cc))
                    g.FillPolygon(br, new[] { pL0, pL1, pR1, pR0 });
            }

            // End caps (use dark stripe color for a cleaner border).
            using (var brCap = new SolidBrush(c2))
            {
                g.FillEllipse(brCap, a.X - endHalf, a.Y - endHalf, endHalf * 2f, endHalf * 2f);
                g.FillEllipse(brCap, b.X - endHalf, b.Y - endHalf, endHalf * 2f, endHalf * 2f);
            }

            float HalfWidthAtT(float t, float endHalfW, float midHalfW)
            {
                if (t <= 0.5f)
                {
                    float k = t / 0.5f;
                    return endHalfW + (midHalfW - endHalfW) * k;
                }
                else
                {
                    float k = (t - 0.5f) / 0.5f;
                    return midHalfW + (endHalfW - midHalfW) * k;
                }
            }
        }

        private void DrawNodes(Graphics g, PhysicsWorld w)
        {
            for (int i = 0; i < w.Nodes.Count; i++)
            {
                var n = w.Nodes[i];

                if (n.Type == GooType.HeliumBalloon)
                {
                    DrawHeliumBalloon(g, w, n);
                    continue;
                }

                // Colors by type (visual-only).
                Color baseC = Color.FromArgb(255, 10, 10, 12);
                Color centerC = Color.FromArgb(255, 45, 45, 50); // small highlight, still dark
                if (n.Type == GooType.GreenRigidStriped)
                {
                    baseC = Color.FromArgb(255, 18, 90, 40);     // dark green
                    centerC = Color.FromArgb(255, 120, 230, 150); // highlight
                }

                RectangleF r = new RectangleF(n.Position.X - n.Radius, n.Position.Y - n.Radius, n.Radius * 2f, n.Radius * 2f);

                using (var gp = new GraphicsPath())
                {
                    gp.AddEllipse(r);
                    using (var pgb = new PathGradientBrush(gp))
                    {
                        pgb.CenterColor = centerC;
                        pgb.SurroundColors = new[] { baseC };
                        g.FillPath(pgb, gp);
                    }
                }

                DrawGooEyes(g, n);

                using (var pen = new Pen(Color.FromArgb(220, 0, 0, 0), 1.5f))
                    g.DrawEllipse(pen, r);
            }
        }

        private static void DrawHeliumBalloon(Graphics g, PhysicsWorld w, GooNode n)
        {
            // String to ground anchor (if registered).
            if (w?.Balloons != null && w.Balloons.TryGetTether(n, out PointF anchor, out _))
            {
                using (var penString = new Pen(Color.FromArgb(220, 0, 0, 0), 2f))
                {
                    penString.StartCap = LineCap.Round;
                    penString.EndCap = LineCap.Round;
                    g.DrawLine(penString, anchor, n.Position);
                }
                // small "peg" at the anchor
                using (var brPeg = new SolidBrush(Color.FromArgb(255, 0, 0, 0)))
                    g.FillEllipse(brPeg, anchor.X - 3f, anchor.Y - 3f, 6f, 6f);
            }

            float r = n.Radius * 1.15f;
            RectangleF body = new RectangleF(n.Position.X - r, n.Position.Y - r, r * 2f, r * 2f);

            // Balloon gradient fill (muted red).
            using (var gp = new GraphicsPath())
            {
                gp.AddEllipse(body);
                using (var pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterPoint = new PointF(body.X + body.Width * 0.40f, body.Y + body.Height * 0.35f);
                    pgb.CenterColor = Color.FromArgb(255, 255, 180, 190);
                    pgb.SurroundColors = new[] { Color.FromArgb(255, 175, 45, 60) };
                    g.FillPath(pgb, gp);
                }
            }

            // Outline
            using (var pen = new Pen(Color.FromArgb(230, 0, 0, 0), 2f))
                g.DrawEllipse(pen, body);

            // Knot (small dark triangle-ish)
            PointF knot = new PointF(n.Position.X, n.Position.Y + r * 0.85f);
            using (var br = new SolidBrush(Color.FromArgb(255, 0, 0, 0)))
            {
                g.FillEllipse(br, knot.X - 2.2f, knot.Y - 2.2f, 4.4f, 4.4f);
            }
        }

        private static void DrawGooEyes(Graphics g, GooNode n)
        {
            // Eyes are purely visual and must not affect gameplay.
            float radius = n.Radius;
            if (radius <= 1f) return;

            // Look direction priority:
            // 1) If goo runs on a structure edge, look along that edge (purely visual).
            // 2) Otherwise, look by motion (Position - PreviousPosition).
            // Default look direction (to the right) to satisfy definite assignment and avoid any chance of NaNs.
            float ux = 1f, uy = 0f;
            bool gotDir = false;

            if (n.RunsOnStructure && n.CurrentEdge != null && n.CurrentEdge.A != null && n.CurrentEdge.B != null)
            {
                PointF a = n.CurrentEdge.A.Position;
                PointF b = n.CurrentEdge.B.Position;
                float ex = b.X - a.X;
                float ey = b.Y - a.Y;
                if (!n.MovingForward) { ex = -ex; ey = -ey; }
                float elen = (float)Math.Sqrt(ex * ex + ey * ey);
                if (elen > 1e-3f)
                {
                    float inv = 1f / elen;
                    ux = ex * inv;
                    uy = ey * inv;
                    gotDir = true;
                }
            }

            if (!gotDir)
            {
                // Fallback: motion direction.
                float dx = n.Position.X - n.PreviousPosition.X;
                float dy = n.Position.Y - n.PreviousPosition.Y;
                float len = (float)Math.Sqrt(dx * dx + dy * dy);

                if (len > 0.35f)
                {
                    float inv = 1f / len;
                    ux = dx * inv;
                    uy = dy * inv;
                }
                else
                {
                    ux = 1f;
                    uy = 0f;
                }
            }

            // Perpendicular for left/right separation
            float px = -uy;
            float py = ux;

            float sep = radius * 0.28f;
            float forward = radius * 0.10f;
            float up = -radius * 0.10f; // slightly above center

            float eyeR = Math.Max(1.2f, radius * 0.17f);
            float pupilR = Math.Max(0.8f, eyeR * 0.45f);
            float pupilOff = eyeR * 0.25f;

            PointF leftEye = new PointF(
                n.Position.X + px * sep + ux * forward,
                n.Position.Y + py * sep + uy * forward + up
            );
            PointF rightEye = new PointF(
                n.Position.X - px * sep + ux * forward,
                n.Position.Y - py * sep + uy * forward + up
            );

            Color eyeWhite = Color.FromArgb(235, 245, 245, 248);
            Color pupil = Color.FromArgb(235, 0, 0, 0);

            using (var brWhite = new SolidBrush(eyeWhite))
            using (var brPupil = new SolidBrush(pupil))
            {
                // whites
                g.FillEllipse(brWhite, leftEye.X - eyeR, leftEye.Y - eyeR, eyeR * 2f, eyeR * 2f);
                g.FillEllipse(brWhite, rightEye.X - eyeR, rightEye.Y - eyeR, eyeR * 2f, eyeR * 2f);

                // pupils (slightly towards gaze)
                float poX = ux * pupilOff;
                float poY = uy * pupilOff;
                g.FillEllipse(brPupil, leftEye.X - pupilR + poX, leftEye.Y - pupilR + poY, pupilR * 2f, pupilR * 2f);
                g.FillEllipse(brPupil, rightEye.X - pupilR + poX, rightEye.Y - pupilR + poY, pupilR * 2f, pupilR * 2f);
            }
        }

        private void DrawOutsideLevelFill(Graphics g, GameController gc)
        {
            float vw = gc.ViewSize.Width;
            float vh = gc.ViewSize.Height;
            if (vw <= 1f || vh <= 1f) return;

            // True level mask: everything OUTSIDE the playable polygon is filled solid black.
            // The playable polygon is defined per-level in Levels.cs (Level.MaskPolygon) and scaled in GameController.ResetLevel.
            var level = gc.Level;
            if (level?.MaskPolygon == null || level.MaskPolygon.Count < 3) return;

            using (var br = new SolidBrush(Color.FromArgb(255, 0, 0, 0)))
            using (var path = new GraphicsPath(FillMode.Winding))
            using (var outside = new Region(new RectangleF(0, 0, vw, vh)))
            {
                path.AddPolygon(level.MaskPolygon.ToArray());
                outside.Exclude(path);
                g.FillRegion(br, outside);
            }

            // Draw thin side boundaries up to the top edge for clarity (based on polygon min/max X).
            float minX = float.MaxValue, maxX = float.MinValue;
            for (int i = 0; i < level.MaskPolygon.Count; i++)
            {
                var p = level.MaskPolygon[i];
                minX = Math.Min(minX, p.X);
                maxX = Math.Max(maxX, p.X);
            }
            using (var pen = new Pen(Color.FromArgb(235, 10, 10, 12), 3f))
            {
                float left = MathUtil.Clamp(minX, 0, vw);
                float right = MathUtil.Clamp(maxX, 0, vw);
                if (left > 0) g.DrawLine(pen, left, 0, left, vh);
                if (right < vw) g.DrawLine(pen, right, 0, right, vh);
            }
        }

        private static RectangleF GetTerrainTightBounds(Terrain t)
        {
            if (t == null || t.Segments == null || t.Segments.Count == 0)
                return RectangleF.Empty;

            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < t.Segments.Count; i++)
            {
                var s = t.Segments[i];
                minX = Math.Min(minX, Math.Min(s.A.X, s.B.X));
                minY = Math.Min(minY, Math.Min(s.A.Y, s.B.Y));
                maxX = Math.Max(maxX, Math.Max(s.A.X, s.B.X));
                maxY = Math.Max(maxY, Math.Max(s.A.Y, s.B.Y));
            }

            if (minX == float.MaxValue) return RectangleF.Empty;
            return RectangleF.FromLTRB(minX, minY, maxX, maxY);
        }

        private void DrawHud(Graphics g, GameController gc)
        {
            using (var br = new SolidBrush(Color.FromArgb(240, 235, 235, 245)))
            {
                g.DrawString($"Level {gc.Level.Index}", _fontBig, br, 12, 10);
                g.DrawString($"Goal: Collect {gc.Level.Pipe.Target} goo — Left drag to build | Right click breaks nearest joint | R restart | Esc menu",
                    _font, br, 12, 36);
            }

            if (gc.LevelCompleted)
            {
                using (var brBg = new SolidBrush(Color.FromArgb(170, 0, 0, 0)))
                    g.FillRectangle(brBg, 0, 0, gc.ViewSize.Width, gc.ViewSize.Height);

                using (var br = new SolidBrush(Color.FromArgb(255, 240, 255, 240)))
                {
                    g.DrawString("LEVEL COMPLETE!", _fontBig, br, gc.ViewSize.Width * 0.5f - 90, gc.ViewSize.Height * 0.5f - 40);
                    g.DrawString("Press Space to continue", _font, br, gc.ViewSize.Width * 0.5f - 80, gc.ViewSize.Height * 0.5f - 10);
                }
            }
        }

        private void DrawCustomCursor(Graphics g, GameController gc)
        {
            if (gc?.Input == null) return;
            PointF p = gc.Input.MouseScreen;
            if (p.X < -1000 || p.Y < -1000) return;

            // Hover if we're on any goo node or balloon (visual only).
            GooNode hover = gc.FindNodeAt(gc.Input.MouseWorld, 12f);
            bool isHover = hover != null && hover.State != GooState.Sucked;

            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (!isHover)
            {
                // Idle: one volumetric black droplet.
                DrawDroplet(g, p, 22f, 0f);
            }
            else
            {
                // Hover: four small droplets in a cross, with a gap at center.
                // Make it much larger than a goo node (goo diameter ~24px).
                float r = 12f;
                float gap = 22f; // center gap; total diameter ~= 2*(gap+r) ~= 68px
                DrawDroplet(g, new PointF(p.X, p.Y - gap), r, 0f);
                DrawDroplet(g, new PointF(p.X, p.Y + gap), r, 180f);
                DrawDroplet(g, new PointF(p.X - gap, p.Y), r, -90f);
                DrawDroplet(g, new PointF(p.X + gap, p.Y), r, 90f);
            }
        }

        private static void DrawDroplet(Graphics g, PointF center, float size, float rotationDeg)
        {
            // A simple teardrop: circle + point, then rotated around center.
            float r = size;
            float bodyR = r * 0.70f;
            float tipLen = r * 0.95f;

            using (var path = new GraphicsPath())
            {
                // Circle part slightly above center so tip has space.
                PointF c = new PointF(center.X, center.Y - r * 0.12f);
                path.AddEllipse(c.X - bodyR, c.Y - bodyR, bodyR * 2f, bodyR * 2f);

                // Tip triangle (downwards by default).
                PointF tip = new PointF(center.X, center.Y + tipLen);
                PointF left = new PointF(center.X - bodyR * 0.72f, center.Y + bodyR * 0.20f);
                PointF right = new PointF(center.X + bodyR * 0.72f, center.Y + bodyR * 0.20f);
                path.AddPolygon(new[] { left, tip, right });
                path.CloseFigure();

                using (var m = new Matrix())
                {
                    if (Math.Abs(rotationDeg) > 1e-3f)
                    {
                        m.RotateAt(rotationDeg, center);
                        path.Transform(m);
                    }
                }

                // User request: solid black droplet.
                using (var br = new SolidBrush(Color.FromArgb(255, 0, 0, 0)))
                    g.FillPath(br, path);

                // Gloss highlight (rotated with the droplet).
                using (var hiPath = new GraphicsPath())
                using (var brHi = new SolidBrush(Color.FromArgb(110, 215, 215, 215))) // light gray highlight
                {
                    RectangleF hi = new RectangleF(center.X - r * 0.30f, center.Y - r * 0.45f, r * 0.30f, r * 0.30f);
                    hiPath.AddEllipse(hi);
                    if (Math.Abs(rotationDeg) > 1e-3f)
                    {
                        using (var hm = new Matrix())
                        {
                            hm.RotateAt(rotationDeg, center);
                            hiPath.Transform(hm);
                        }
                    }
                    g.FillPath(brHi, hiPath);
                }

                // White contour (requested).
                using (var pen = new Pen(Color.FromArgb(235, 255, 255, 255), 2.0f))
                {
                    pen.LineJoin = LineJoin.Round;
                    g.DrawPath(pen, path);
                }
            }
        }

        private void DrawGhost(Graphics g, GameController gc)
        {
            if (gc.Input.DraggingNode == null) return;

            GooNode dn = gc.Input.DraggingNode;
            if (dn.State == GooState.Sucked) return;

            // draw mouse tether
            using (var pen = new Pen(Color.FromArgb(100, 255, 255, 255), 2f) { DashStyle = DashStyle.Dash })
                g.DrawLine(pen, dn.Position, gc.Input.MouseWorld);

            // highlight ALL potential connection targets
            var targets = gc.Input.HoverConnectTargets;
            if (targets != null && targets.Count > 0)
            {
                using (var penRing = new Pen(Color.FromArgb(190, 255, 255, 140), 3f))
                using (var penLine = new Pen(Color.FromArgb(170, 255, 255, 140), 2f))
                {
                    for (int i = 0; i < targets.Count; i++)
                    {
                        var t = targets[i];
                        if (t == null) continue;
                        float rr = t.Radius + 6f;
                        g.DrawEllipse(penRing, t.Position.X - rr, t.Position.Y - rr, rr * 2f, rr * 2f);
                        g.DrawLine(penLine, dn.Position, t.Position);
                    }
                }
            }
        }
    }
}
