using System.Drawing;

namespace WorldOfGooLite.Physics
{
    public sealed class Forces
    {
        public PointF Gravity = new PointF(0f, 900f); // px/s^2
        public float LinearDrag = 0.04f;              // velocity damping
        public float GlobalDamping = 0.985f;          // verlet velocity scale

        public PointF Wind = new PointF(0f, 0f);
    }
}
