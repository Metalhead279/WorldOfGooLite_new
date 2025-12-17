using System.Drawing;
using WorldOfGooLite.Util;

namespace WorldOfGooLite.Game
{
    public sealed class PipeGoal
    {
        public RectangleF Bounds;
        // SuctionRadius is used for "no-drag zone" and tight effects near the opening.
        public float SuctionRadius = 70f;
        // When a runner gets within this distance to the opening, it "flies off" the structure and gets sucked in.
        public float SuckOffRadius = 150f;
        public float ActivationRadius = 260f; // pipe activates when structure is close (in hemisphere under the opening)
        public float PullRadius = 285f;       // "тяга снизу": speeds up runners within this radius

        // New mechanic: when the structure enters the hemisphere under the pipe opening,
        // construction nodes in that area are attracted towards the opening.
        public float AttractionRadius = 260f;
        public float AttractionStrength = 4200f; // stronger suction (scaled by inverse mass in GameController)
        public bool Activated;

        public int Target;
        public int Collected;

        // Entrance is the bottom opening (profile pipe)
        public PointF Entrance => new PointF(Bounds.X + Bounds.Width * 0.5f, Bounds.Bottom - Bounds.Height * 0.08f);

        public void Reset(int target)
        {
            Target = target;
            Collected = 0;
        }

        public bool IsComplete => Collected >= Target;
    }
}
