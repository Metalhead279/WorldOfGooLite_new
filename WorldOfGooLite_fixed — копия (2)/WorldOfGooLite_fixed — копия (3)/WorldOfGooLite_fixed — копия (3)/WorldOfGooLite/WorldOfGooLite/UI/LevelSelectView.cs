using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using WorldOfGooLite.Game;
using WorldOfGooLite.Util;
using WorldOfGooLite.UI.Controls;

namespace WorldOfGooLite.UI
{
    public sealed class LevelSelectView : UserControl
    {
        private readonly List<MenuButton> _levelButtons = new List<MenuButton>();
        private readonly OutlinedLabel _title = new OutlinedLabel();
        private readonly MenuButton _back = new MenuButton();
        private static readonly Lazy<Image> _background = new Lazy<Image>(() =>
            ImageUtil.TryLoadFromBaseDirectory("Assets", "levels_background.png"), true);
        private Bitmap _bgCache;
        private Size _bgCacheSize;

        public event Action BackClicked;
        public event Action<Level> LevelSelected;

        public LevelSelectView()
        {
            Dock = DockStyle.Fill;
            BackColor = Color.FromArgb(18, 18, 22);
            ResizeRedraw = true;

            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            UpdateStyles();
            TabStop = true;

            _title.Text = "SELECT LEVEL";
            _title.ForeColor = Color.White;
            _title.Font = new Font("Segoe UI", 44f, FontStyle.Bold);
            _title.Location = new Point(0, 40);
            _title.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _title.TextAlign = ContentAlignment.MiddleCenter;
            _title.Size = new Size(1000, 120);
            Controls.Add(_title);

            _back.Text = "BACK";
            _back.Font = new Font("Segoe UI", 18f, FontStyle.Bold);
            _back.ForeColor = Color.White;
            _back.Size = new Size(200, 64);
            _back.Location = new Point(20, 20);
            _back.Click += (s, e) => BackClicked?.Invoke();
            Controls.Add(_back);

            BuildButtons();

            Load += (s, e) => CenterLevelButtons();
            Resize += (s, e) => CenterLevelButtons();
        }

        public void RefreshUnlocks()
        {
            var levels = Levels.All;
            int unlocked = SaveSystem.LoadHighestUnlocked(levels.Length);
            for (int i = 0; i < _levelButtons.Count && i < levels.Length; i++)
            {
                bool isUnlocked = levels[i].Index <= unlocked;
                var b = _levelButtons[i];
                b.Enabled = isUnlocked;
                b.ForeColor = isUnlocked ? Color.White : Color.FromArgb(170, 200, 200, 210);
            }
        }

        private void BuildButtons()
        {
            var levels = Levels.All;
            _levelButtons.Clear();

            for (int i = 0; i < levels.Length; i++)
            {
                int idx = i;
                var b = new MenuButton();
                b.Text = $"LEVEL {levels[i].Index}";
                b.Font = new Font("Segoe UI", 24f, FontStyle.Bold);
                b.Size = new Size(520, 74);
                b.OutlineWidth = 2.5f;
                b.HoverGlowWidth = 4f;
                b.Click += (s, e) => LevelSelected?.Invoke(levels[idx]);
                Controls.Add(b);
                _levelButtons.Add(b);
            }

            RefreshUnlocks();
        }

        // Prevent background erase flicker.
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // intentionally empty
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var bg = _background.Value;

            if (bg != null)
            {
                EnsureBackgroundCache(bg);
                if (_bgCache != null)
                    g.DrawImageUnscaled(_bgCache, 0, 0);
                else
                    g.Clear(BackColor);
            }
            else
            {
                g.Clear(BackColor);
            }

            // Top bar for title/back: solid black up to the very top of the screen.
            // Make it tall enough to cover title/back including their shadows/outlines so the edge stays perfectly straight.
            int barH = Math.Max(_title.Bottom, _back.Bottom) + 24;
            if (barH < 160) barH = 160;
            if (barH > ClientSize.Height) barH = ClientSize.Height;
            using (var br = new SolidBrush(Color.FromArgb(255, 0, 0, 0)))
                g.FillRectangle(br, 0, 0, ClientSize.Width, barH);

            base.OnPaint(e);
        }

        private void EnsureBackgroundCache(Image bg)
        {
            if (bg == null) return;
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;

            if (_bgCache != null && _bgCacheSize == ClientSize)
                return;

            _bgCache?.Dispose();
            _bgCache = null;
            _bgCacheSize = ClientSize;

            try
            {
                var bmp = new Bitmap(ClientSize.Width, ClientSize.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using (var gg = Graphics.FromImage(bmp))
                {
                    gg.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
                    gg.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    gg.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                    gg.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;

                    var target = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
                    ImageUtil.DrawCover(gg, bg, target);
                    using (var overlay = new SolidBrush(Color.FromArgb(75, 0, 0, 0)))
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

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _bgCache?.Dispose();
                _bgCache = null;
            }
            base.Dispose(disposing);
        }

        // Reduce flicker for child controls.
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x02000000; // WS_EX_COMPOSITED
                return cp;
            }
        }

        private void CenterLevelButtons()
        {
            int w = 520, h = 74, gap = 18;
            int cols = 1;
            int totalWidth = cols * w + (cols - 1) * gap;
            int startX = (ClientSize.Width - totalWidth) / 2;
            int startY = 190;

            for (int i = 0; i < _levelButtons.Count; i++)
            {
                _levelButtons[i].Location = new Point(startX + (i % cols) * (w + gap), startY + (i / cols) * (h + gap));
            }

            // keep title centered and wide
            _title.Width = Math.Max(700, ClientSize.Width - 40);
            _title.Location = new Point((ClientSize.Width - _title.Width) / 2, 40);
        }
    }
}


