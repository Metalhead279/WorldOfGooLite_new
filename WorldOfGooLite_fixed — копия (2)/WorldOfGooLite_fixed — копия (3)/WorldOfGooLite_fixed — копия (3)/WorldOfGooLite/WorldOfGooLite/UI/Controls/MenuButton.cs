using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace WorldOfGooLite.UI.Controls
{
    public sealed class MenuButton : Control
    {
        public float OutlineWidth { get; set; } = 3f;
        public Color OutlineColor { get; set; } = Color.FromArgb(220, 0, 0, 0);
        public Color ShadowColor { get; set; } = Color.FromArgb(150, 0, 0, 0);
        public Point ShadowOffset { get; set; } = new Point(2, 2);

        public Color HoverGlow { get; set; } = Color.FromArgb(200, 255, 255, 255);
        public float HoverGlowWidth { get; set; } = 5f;

        private bool _hover;
        private bool _pressed;

        public MenuButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable |
                     ControlStyles.SupportsTransparentBackColor, true);

            BackColor = Color.Transparent;
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 18f, FontStyle.Bold);
            Cursor = Cursors.Hand;
            TabStop = true;
            Size = new Size(260, 70);
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // transparent
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                _pressed = true;
                Focus();
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_pressed && e.Button == MouseButtons.Left)
            {
                _pressed = false;
                Invalidate();
                if (Enabled && ClientRectangle.Contains(e.Location))
                    OnClick(EventArgs.Empty);
            }
            base.OnMouseUp(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!Enabled) return;
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                OnClick(EventArgs.Empty);
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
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

            // Slight press offset
            float dx = _pressed ? 1.5f : 0f;
            float dy = _pressed ? 1.5f : 0f;

            using (var path = BuildTextPath(g, rect, dx, dy))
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

                // Hover glow (subtle outline behind)
                if ((_hover || Focused) && Enabled)
                {
                    using (var penGlow = new Pen(HoverGlow, HoverGlowWidth) { LineJoin = LineJoin.Round })
                        g.DrawPath(penGlow, path);
                }

                // Fill
                Color fill = Enabled ? ForeColor : Color.FromArgb(140, ForeColor);
                using (var br = new SolidBrush(fill))
                    g.FillPath(br, path);

                // Outline
                using (var pen = new Pen(OutlineColor, OutlineWidth) { LineJoin = LineJoin.Round })
                    g.DrawPath(pen, path);
            }
        }

        private GraphicsPath BuildTextPath(Graphics g, RectangleF rect, float dx, float dy)
        {
            var path = new GraphicsPath();
            string text = Text ?? string.Empty;

            SizeF sz = g.MeasureString(text, Font);
            float x = rect.X + (rect.Width - sz.Width) * 0.5f + dx;
            float y = rect.Y + (rect.Height - sz.Height) * 0.5f + dy;

            float emSize = g.DpiY * Font.SizeInPoints / 72f;
            var fmt = StringFormat.GenericDefault;
            path.AddString(text, Font.FontFamily, (int)Font.Style, emSize, new PointF(x, y), fmt);
            return path;
        }
    }
}


