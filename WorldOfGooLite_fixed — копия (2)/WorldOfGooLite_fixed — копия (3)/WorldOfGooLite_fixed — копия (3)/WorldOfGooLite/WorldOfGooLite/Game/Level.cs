using System;
using System.Collections.Generic;
using System.Drawing;
using WorldOfGooLite.Physics;

namespace WorldOfGooLite.Game
{
    public sealed class Level
    {
        public int Index;
        public string Name;

        public PipeGoal Pipe = new PipeGoal();

        // Goo puddle (screen/world coordinates after scaling). Used for rendering + free-goo behavior.
        public RectangleF GooPuddleBounds;

        public Action<PhysicsWorld> BuildWorld;
        public Action<PhysicsWorld, float> DynamicUpdate; // moving platforms, wind zones, etc.

        // Spawn pool positions (free goo to pick)
        public List<(GooType type, PointF pos)> GooPool = new List<(GooType, PointF)>();

        // Simple interactive buttons/objects (visual + click).
        public List<WallButton> Buttons = new List<WallButton>();

        // Solid filled blocks (visual-only). For physics, corresponding terrain segments are still used.
        public List<RectangleF> SolidBlocks = new List<RectangleF>();

        // Level mask polygon (base coordinates, scaled in GameController.ResetLevel).
        // Everything OUTSIDE this polygon is considered non-playable and is filled black in rendering.
        public List<PointF> MaskPolygon = new List<PointF>();

        public int Target => Pipe.Target;
    }
}
