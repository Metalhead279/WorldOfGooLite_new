using System;
using System.Collections.Generic;
using System.Drawing;
using WorldOfGooLite.Util;

namespace WorldOfGooLite.Physics
{
    /// <summary>
    /// Visual/gameplay system for helium balloons:
    /// - Balloons are tethered to a ground anchor by a "string" (max distance constraint).
    /// - Balloons always try to rise (buoyancy). If connected to the construction, the lift is transmitted
    ///   through the connection "string" (joint tension), without any direct attraction logic.
    /// This class affects only physics state (positions) and should not change interaction rules.
    /// </summary>
    public sealed class HeliumBalloonSystem
    {
        private struct BalloonData
        {
            public GooNode Node;
            public PointF Anchor;
            public float TetherLength;
            public bool GroundTetherActive;

            // How much payload mass (in "Mass" units) a single balloon can roughly hold against gravity.
            public float CapacityMass;

            // Buoyancy multiplier applied to the balloon itself (relative to gravity).
            public float SelfBuoyancyG;
        }

        private readonly Dictionary<int, BalloonData> _balloons = new Dictionary<int, BalloonData>();

        public void Clear() => _balloons.Clear();

        public void Register(GooNode node, PointF anchor, float tetherLength, float capacityMass = 1.2f, float selfBuoyancyG = 1.10f)
        {
            if (node == null) return;
            if (tetherLength <= 1f) tetherLength = 1f;

            _balloons[node.Id] = new BalloonData
            {
                Node = node,
                Anchor = anchor,
                TetherLength = tetherLength,
                GroundTetherActive = true,
                CapacityMass = Math.Max(0.1f, capacityMass),
                // Must be > 1 to always rise against gravity.
                SelfBuoyancyG = MathUtil.Clamp(selfBuoyancyG, 0f, 3.5f)
            };
        }

        public void BreakGroundTether(GooNode node)
        {
            if (node == null) return;
            if (!_balloons.TryGetValue(node.Id, out var data)) return;
            if (!data.GroundTetherActive) return;

            data.GroundTetherActive = false;
            _balloons[node.Id] = data;
        }

        public bool TryGetTether(GooNode node, out PointF anchor, out float tetherLength)
        {
            anchor = default;
            tetherLength = 0f;
            if (node == null) return false;
            if (!_balloons.TryGetValue(node.Id, out var data)) return false;
            if (!data.GroundTetherActive) return false;

            // Only show / apply ground tether when balloon is NOT attached to the construction.
            // This ensures "one string at a time": either to ground (free balloon) or to a node (connected).
            if (GetPayloadNode(node) != null) return false;

            anchor = data.Anchor;
            tetherLength = data.TetherLength;
            return true;
        }

        /// <summary>
        /// Applies per-frame extra accelerations (called before integration).
        /// </summary>
        public void PreStep(PhysicsWorld world, float dt)
        {
            if (world == null) return;
            if (_balloons.Count == 0) return;

            float gy = world.Forces.Gravity.Y;
            float gAbs = Math.Abs(gy);
            if (gAbs < 1e-5f) return;
            float gravitySign = gy >= 0f ? 1f : -1f;

            foreach (var kv in _balloons)
            {
                var data = kv.Value;
                var balloon = data.Node;
                if (balloon == null) continue;
                if (balloon.PendingRemove) continue;
                if (balloon.State == GooState.Sucked) continue;

                // Treat capacity as a "force budget": F = g * capacityMass.
                // Convert to acceleration for the balloon itself: a = F / balloonMass.
                // Lift direction is opposite to gravity.
                float bm = Math.Max(0.001f, balloon.Mass);
                float liftAcc = (gAbs * data.CapacityMass / bm) * data.SelfBuoyancyG;
                balloon.ExtraAcceleration = MathUtil.Add(balloon.ExtraAcceleration, new PointF(0f, -gravitySign * liftAcc));
            }
        }

        /// <summary>
        /// Enforces ground tether constraints (called after solver).
        /// </summary>
        public void ApplyTethers(PhysicsWorld world)
        {
            if (world == null) return;
            if (_balloons.Count == 0) return;

            foreach (var kv in _balloons)
            {
                var data = kv.Value;
                var n = data.Node;
                if (n == null) continue;
                if (n.PendingRemove) continue;
                if (n.State == GooState.Sucked) continue;
                if (!data.GroundTetherActive) continue;

                // If balloon is attached to the construction, don't apply ground tether:
                // the single "string" is the connection joint.
                if (GetPayloadNode(n) != null) continue;

                ConstrainToTether(n, data.Anchor, data.TetherLength);
            }
        }

        private static GooNode GetPayloadNode(GooNode balloon)
        {
            // Balloons can only connect to one joint; take the first active one.
            for (int i = 0; i < balloon.Connections.Count; i++)
            {
                var j = balloon.Connections[i];
                if (j == null) continue;
                if (j.Broken || j.Breaking) continue;
                return j.Other(balloon);
            }
            return null;
        }

        private static void ConstrainToTether(GooNode n, PointF anchor, float tetherLength)
        {
            float dx = n.Position.X - anchor.X;
            float dy = n.Position.Y - anchor.Y;
            float d2 = dx * dx + dy * dy;
            float max = Math.Max(1f, tetherLength);
            float max2 = max * max;
            if (d2 <= max2) return;

            float d = (float)Math.Sqrt(Math.Max(1e-8f, d2));
            float inv = 1f / d;
            float nx = dx * inv;
            float ny = dy * inv;

            PointF clamped = new PointF(anchor.X + nx * max, anchor.Y + ny * max);
            n.Position = clamped;
            n.PreviousPosition = clamped;
        }
    }
}


