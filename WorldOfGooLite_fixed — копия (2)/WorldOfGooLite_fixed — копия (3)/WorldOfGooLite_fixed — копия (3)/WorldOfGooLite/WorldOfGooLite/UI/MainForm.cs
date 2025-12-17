using System;
using System.Drawing;
using System.Windows.Forms;
using WorldOfGooLite.Game;

namespace WorldOfGooLite.UI
{
    public sealed class MainForm : Form
    {
        private readonly Panel _host = new Panel();
        private readonly MainMenuView _menu = new MainMenuView();
        private readonly LevelSelectView _levelSelect = new LevelSelectView();
        private readonly GameView _game = new GameView();

        public MainForm()
        {
            Text = "World of Goo Lite";
            WindowState = FormWindowState.Maximized;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(18, 18, 22);
            KeyPreview = true;

            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            UpdateStyles();

            _host.Dock = DockStyle.Fill;
            _host.BackColor = BackColor;
            _host.Margin = Padding.Empty;
            _host.Padding = Padding.Empty;
            Controls.Add(_host);

            _menu.Dock = DockStyle.Fill;
            _levelSelect.Dock = DockStyle.Fill;
            _game.Dock = DockStyle.Fill;

            _host.Controls.Add(_menu);
            _host.Controls.Add(_levelSelect);
            _host.Controls.Add(_game);

            _menu.PlayClicked += () => ShowLevelSelect();
            _menu.ExitClicked += () => Close();

            _levelSelect.BackClicked += () => ShowMenu();
            _levelSelect.LevelSelected += level => StartLevel(level);

            _game.ExitRequested += () => ShowLevelSelect();

            KeyDown += OnKeyDown;

            ShowMenu();
        }

        // Prevent background erase flicker (we paint whole surfaces / controls handle their own painting).
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // intentionally empty
        }

        // Reduce flicker for child controls in borderless fullscreen.
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x02000000; // WS_EX_COMPOSITED
                return cp;
            }
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F11)
            {
                ToggleFullscreen();
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }

            if (e.KeyCode == Keys.Escape)
            {
                if (_game.Visible)
                {
                    ShowLevelSelect();
                }
                else if (_levelSelect.Visible)
                {
                    ShowMenu();
                }
                else
                {
                    Close();
                }
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        private void ToggleFullscreen()
        {
            bool isFs = WindowState == FormWindowState.Maximized && FormBorderStyle == FormBorderStyle.None;
            if (isFs)
            {
                WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.Sizable;
                ClientSize = new Size(1280, 720);
            }
            else
            {
                WindowState = FormWindowState.Maximized;
                FormBorderStyle = FormBorderStyle.None;
            }
        }

        private void ShowMenu()
        {
            _menu.Visible = true;
            _levelSelect.Visible = false;
            _game.Visible = false;
            _menu.BringToFront();
            _menu.Focus();
        }

        private void ShowLevelSelect()
        {
            _menu.Visible = false;
            _levelSelect.RefreshUnlocks();
            _levelSelect.Visible = true;
            _game.Visible = false;
            _levelSelect.BringToFront();
            _levelSelect.Focus();
        }

        private void StartLevel(Level level)
        {
            _menu.Visible = false;
            _levelSelect.Visible = false;
            _game.Visible = true;
            _game.BringToFront();
            Text = $"World of Goo Lite — Level {level.Index}";
            _game.StartLevel(level);
            _game.FocusGame();
        }

        private void InitializeComponent()
        {
            this.SuspendLayout();
            // 
            // MainForm
            // 
            this.ClientSize = new System.Drawing.Size(1167, 607);
            this.Name = "MainForm";
            this.ResumeLayout(false);

        }
    }
}


