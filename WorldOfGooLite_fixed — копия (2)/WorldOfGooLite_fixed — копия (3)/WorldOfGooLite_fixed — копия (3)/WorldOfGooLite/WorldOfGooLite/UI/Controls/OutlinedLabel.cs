using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace WorldOfGooLite.UI.Controls
{
    public sealed class OutlinedLabel : Control
    {
        public ContentAlignment TextAlign { get; set; } = ContentAlignment.MiddleCenter;

        public float OutlineWidth { get; set; } = 4f;
        public Color OutlineColor { get; set; } = Color.FromArgb(220, 0, 0, 0);
        public Color ShadowColor { get; set; } = Color.FromArgb(150, 0, 0, 0);
        public Point ShadowOffset { get; set; } = new Point(3, 3);

        public Color GradientTop { get; set; } = Color.FromArgb(255, 255, 255, 255);
        public Color GradientBottom { get; set; } = Color.FromArgb(255, 210, 210, 230);

        public OutlinedLabel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 28f, FontStyle.Bold);
            TextAlign = ContentAlignment.MiddleCenter;
            TabStop = false;
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // transparent
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            string text = Text ?? string.Empty;
            if (text.Length == 0) return;

            RectangleF rect = ClientRectangle;

            using (var path = BuildTextPath(g, rect))
            {
                // Shadow
                using (var shadow = (GraphicsPath)path.Clone())
                {
                    using (var m = new Matrix())
                    {
                        m.Translate(ShadowOffset.X, ShadowOffset.Y);
                        shadow.Transform(m);
                    }
                    using (var brShadow = new SolidBrush(ShadowColor))
                        g.FillPath(brShadow, shadow);
                }

                // Fill (gradient)
                using (var br = new LinearGradientBrush(rect, GradientTop, GradientBottom, LinearGradientMode.Vertical))
                    g.FillPath(br, path);

                // Outline
                using (var pen = new Pen(OutlineColor, OutlineWidth) { LineJoin = LineJoin.Round })
                    g.DrawPath(pen, path);
            }
        }

        private GraphicsPath BuildTextPath(Graphics g, RectangleF rect)
        {
            var path = new GraphicsPath();

            // Measure approximate size (for alignment).
            SizeF sz = g.MeasureString(Text ?? string.Empty, Font);

            float x = rect.X;
            float y = rect.Y;

            // Horizontal alignment
            if (TextAlign == ContentAlignment.TopCenter || TextAlign == ContentAlignment.MiddleCenter || TextAlign == ContentAlignment.BottomCenter)
                x = rect.X + (rect.Width - sz.Width) * 0.5f;
            else if (TextAlign == ContentAlignment.TopRight || TextAlign == ContentAlignment.MiddleRight || TextAlign == ContentAlignment.BottomRight)
                x = rect.Right - sz.Width;

            // Vertical alignment
            if (TextAlign == ContentAlignment.MiddleLeft || TextAlign == ContentAlignment.MiddleCenter || TextAlign == ContentAlignment.MiddleRight)
                y = rect.Y + (rect.Height - sz.Height) * 0.5f;
            else if (TextAlign == ContentAlignment.BottomLeft || TextAlign == ContentAlignment.BottomCenter || TextAlign == ContentAlignment.BottomRight)
                y = rect.Bottom - sz.Height;

            var fmt = StringFormat.GenericDefault;
            fmt.Alignment = StringAlignment.Near;
            fmt.LineAlignment = StringAlignment.Near;

            float emSize = g.DpiY * Font.SizeInPoints / 72f;
            path.AddString(Text ?? string.Empty, Font.FontFamily, (int)Font.Style, emSize, new PointF(x, y), fmt);
            return path;
        }
    }
}


