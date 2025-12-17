using System.Drawing;

namespace WorldOfGooLite.Physics
{
    /// <summary>
    /// Green rigid goo: behaves like BlackRigid, but is rendered green and can form slightly longer links.
    /// Kept as a separate class by request, with a declaration/structure максимально схожими с базовым узлом.
    /// </summary>
    public sealed class GreenRigidStripedGooNode : GooNode
    {
        public GreenRigidStripedGooNode(int id, PointF pos)
            : base(id, GooType.GreenRigidStriped, pos)
        {
            // Intentionally identical to BlackRigid defaults.
            Radius = 12f;
            Mass = 1.25f;
        }
    }
}


