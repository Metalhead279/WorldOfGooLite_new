using System;
using System.Drawing;
using System.Windows.Forms;
using WorldOfGooLite.UI.Controls;

namespace WorldOfGooLite.UI
{
    public sealed class MainMenuView : UserControl
    {
        private readonly MenuButton _btnPlay = new MenuButton();
        private readonly MenuButton _btnExit = new MenuButton();
        private readonly OutlinedLabel _title = new OutlinedLabel();

        public event Action PlayClicked;
        public event Action ExitClicked;

        public MainMenuView()
        {
            Dock = DockStyle.Fill;
            BackColor = Color.FromArgb(18, 18, 22);

            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            UpdateStyles();

            TabStop = true;

            _title.Text = "WORLD OF GOO LITE";
            _title.ForeColor = Color.White;
            _title.Font = new Font("Segoe UI", 52f, FontStyle.Bold);
            _title.TextAlign = ContentAlignment.MiddleCenter;
            _title.Size = new Size(1000, 140);
            _title.Location = new Point(0, 0);
            _title.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            _btnPlay.Text = "PLAY";
            _btnPlay.Font = new Font("Segoe UI", 30f, FontStyle.Bold);
            _btnPlay.ForeColor = Color.White;
            _btnPlay.Size = new Size(420, 96);
            _btnPlay.Anchor = AnchorStyles.None;
            _btnPlay.Click += (s, e) => PlayClicked?.Invoke();

            _btnExit.Text = "EXIT";
            _btnExit.Font = new Font("Segoe UI", 24f, FontStyle.Bold);
            _btnExit.ForeColor = Color.White;
            _btnExit.Size = new Size(420, 88);
            _btnExit.Anchor = AnchorStyles.None;
            _btnExit.Click += (s, e) => ExitClicked?.Invoke();

            Controls.Add(_title);
            Controls.Add(_btnPlay);
            Controls.Add(_btnExit);

            Load += (s, e) => CenterControls();
            Resize += (s, e) => CenterControls();
        }

        // Prevent background erase flicker.
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // intentionally empty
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

        private void CenterControls()
        {
            int centerX = ClientSize.Width / 2;
            int centerY = ClientSize.Height / 2;

            _title.Width = Math.Max(700, ClientSize.Width - 40);
            _title.Location = new Point(centerX - _title.Width / 2, centerY - 280);
            _btnPlay.Location = new Point(centerX - _btnPlay.Width / 2, centerY - 30);
            _btnExit.Location = new Point(centerX - _btnExit.Width / 2, centerY + 100);
        }
    }
}


