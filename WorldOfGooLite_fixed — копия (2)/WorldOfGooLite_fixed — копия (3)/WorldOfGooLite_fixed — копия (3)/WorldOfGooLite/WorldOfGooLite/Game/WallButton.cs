using System.Drawing;

namespace WorldOfGooLite.Game
{
    public sealed class WallButton
    {
        public RectangleF Bounds;
        public bool Pressed;

        public WallButton(RectangleF bounds)
        {
            Bounds = bounds;
        }

        public bool HitTest(PointF p) => Bounds.Contains(p);
    }
}


