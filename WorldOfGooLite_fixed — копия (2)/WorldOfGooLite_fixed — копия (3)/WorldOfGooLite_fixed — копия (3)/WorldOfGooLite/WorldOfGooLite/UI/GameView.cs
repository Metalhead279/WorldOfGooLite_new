using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using WorldOfGooLite.Game;
using WorldOfGooLite.Physics;
using WorldOfGooLite.Render;

namespace WorldOfGooLite.UI
{
    public sealed class GameView : UserControl
    {
        private readonly GameController _gc = new GameController();
        private readonly Renderer _renderer = new Renderer();

        private readonly Timer _timer = new Timer();
        private readonly Stopwatch _sw = new Stopwatch();
        private bool _customCursorHidden;

        public event Action ExitRequested;

        public GameView()
        {
            Dock = DockStyle.Fill;
            BackColor = Color.Black;
            TabStop = true;

            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            UpdateStyles();

            _timer.Interval = 16;
            _timer.Tick += (s, e) => TickFrame();

            MouseDown += OnMouseDown;
            MouseUp += OnMouseUp;
            MouseMove += OnMouseMove;
            KeyDown += OnKeyDown;
        }

        public void StartLevel(Level level)
        {
            if (level == null) return;
            _gc.LoadLevel(level, ClientSize.Width > 0 && ClientSize.Height > 0 ? ClientSize : Screen.PrimaryScreen.Bounds.Size);
            EnsureRunning(true);
            Invalidate();
        }

        public void FocusGame()
        {
            Focus();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            EnsureRunning(Visible);
            SetCustomCursorEnabled(Visible);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            // Ensure we restore OS cursor on disposal.
            SetCustomCursorEnabled(false);
            EnsureRunning(false);
            base.OnHandleDestroyed(e);
        }

        private void SetCustomCursorEnabled(bool enabled)
        {
            // WinForms on .NET Framework doesn't have Cursors.None in all versions,
            // so we hide/show the OS cursor instead.
            if (enabled)
            {
                if (!_customCursorHidden)
                {
                    Cursor.Hide();
                    _customCursorHidden = true;
                }
            }
            else
            {
                if (_customCursorHidden)
                {
                    Cursor.Show();
                    _customCursorHidden = false;
                }
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (ClientSize.Width > 0 && ClientSize.Height > 0)
                _gc.Resize(ClientSize);
        }

        private void EnsureRunning(bool run)
        {
            if (run)
            {
                if (!_timer.Enabled)
                {
                    _sw.Restart();
                    _timer.Start();
                }
            }
            else
            {
                if (_timer.Enabled)
                    _timer.Stop();
                _sw.Stop();
            }
        }

        // Prevent background erase flicker (we draw the whole frame).
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // intentionally empty
        }

        private void TickFrame()
        {
            if (!Visible) return;
            if (_gc.Level == null) return;

            float dt = (float)_sw.Elapsed.TotalSeconds;
            _sw.Restart();
            dt = Math.Min(dt, 0.05f);

            _gc.Update(dt);

            if (_gc.LevelCompleted)
            {
                int max = Levels.All.Length;
                int unlocked = SaveSystem.LoadHighestUnlocked(max);
                if (_gc.Level.Index >= unlocked && _gc.Level.Index < max)
                    SaveSystem.SaveHighestUnlocked(_gc.Level.Index + 1);
            }

            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            _renderer.Draw(e.Graphics, _gc);
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            _gc.Input.MouseScreen = new PointF(e.X, e.Y);
            _gc.Input.MouseWorld = _gc.ScreenToWorld(_gc.Input.MouseScreen);

            if (_gc.Input.DraggingNode != null)
            {
                _gc.Input.HoverConnectTargets = _gc.FindConnectTargetsWithinRadius(_gc.Input.DraggingNode, 260f);
                int slots = Math.Max(0, _gc.Input.DraggingNode.MaxConnections - _gc.Input.DraggingNode.ActiveConnectionsCount);
                if (_gc.Input.HoverConnectTargets.Count > slots)
                    _gc.Input.HoverConnectTargets.RemoveRange(slots, _gc.Input.HoverConnectTargets.Count - slots);
            }
            else
            {
                _gc.Input.HoverConnectTargets.Clear();
            }
        }

        private void OnMouseDown(object sender, MouseEventArgs e)
        {
            if (_gc.Level == null) return;
            PointF worldPt = _gc.ScreenToWorld(new PointF(e.X, e.Y));

            if (e.Button == MouseButtons.Left)
            {
                if (!_gc.LevelCompleted)
                {
                    // Clickable level buttons (e.g. level 5 wall button).
                    if (_gc.TryPressButton(worldPt))
                    {
                        Focus();
                        return;
                    }

                    var n = _gc.FindNodeAt(worldPt, 4f);
                    if (n != null && n.State != GooState.Sucked)
                    {
                        // If it's a balloon, break the initial ground tether when the player grabs it,
                        // so it can be moved freely away from the start position.
                        if (n.Type == GooType.HeliumBalloon)
                            _gc.World.Balloons.BreakGroundTether(n);

                        _gc.Input.DragReturnEdge = n.CurrentEdge;
                        _gc.Input.DragReturnT = n.EdgeProgress;
                        _gc.Input.DragHasReturnEdge = (n.State == GooState.Free && n.RunsOnStructure && n.CurrentEdge != null && !n.CurrentEdge.Broken && !n.CurrentEdge.Breaking);

                        if (n.State == GooState.InStructure)
                            _gc.BeginDragFromStructure(n);

                        n.RunsOnStructure = false;
                        _gc.Input.DraggingNode = n;
                        _gc.Input.HoverConnectTargets = _gc.FindConnectTargetsWithinRadius(n, 260f);
                        Focus();
                    }
                }
            }
            else if (e.Button == MouseButtons.Right)
            {
                if (!_gc.LevelCompleted)
                {
                    var node = _gc.FindNodeAt(worldPt, 8f);
                    if (node != null && node.State == GooState.InStructure)
                    {
                        _gc.DisconnectNode(node);
                    }
                    else
                    {
                        var j = _gc.FindNearestJoint(worldPt, 28f);
                        if (j != null) j.BeginBreak();
                    }
                }
            }
        }

        private void OnMouseUp(object sender, MouseEventArgs e)
        {
            if (_gc.Level == null) return;

            if (e.Button == MouseButtons.Left)
            {
                if (_gc.Input.DraggingNode != null && !_gc.LevelCompleted)
                {
                    bool placed = _gc.TryPlaceDraggedAsStructure(_gc.Input.DraggingNode, _gc.Input.HoverConnectTargets);
                    if (!placed)
                    {
                        // Balloons should NOT auto-snap to the construction. Other goo keep the old behavior.
                        if (_gc.Input.DraggingNode.Type != GooType.HeliumBalloon)
                        {
                            if (!_gc.TryStartRunOnStructure(_gc.Input.DraggingNode))
                                _gc.ReturnDraggedToStructureRun(_gc.Input.DraggingNode, _gc.Input.DragReturnEdge, _gc.Input.DragReturnT, _gc.Input.DragHasReturnEdge);
                        }
                    }
                }

                _gc.Input.DraggingNode = null;
                _gc.Input.HoverConnectTargets.Clear();
                _gc.Input.DragReturnEdge = null;
                _gc.Input.DragReturnT = 0f;
                _gc.Input.DragHasReturnEdge = false;
            }
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (_gc.Level == null) return;

            if (e.KeyCode == Keys.R)
            {
                _gc.LoadLevel(_gc.Level, ClientSize);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Space && _gc.LevelCompleted)
            {
                var all = Levels.All;
                int next = _gc.Level.Index;
                if (next < all.Length)
                {
                    _gc.LoadLevel(all[next], ClientSize);
                }
                else
                {
                    ExitRequested?.Invoke();
                }
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }
    }
}


