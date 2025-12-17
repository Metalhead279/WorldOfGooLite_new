using System;
using System.Collections.Generic;
using System.Drawing;
using WorldOfGooLite.Util;

namespace WorldOfGooLite.Physics
{
    public enum HazardType
    {
        None,
        Spike,
        Lava
    }

    public struct Segment
    {
        public PointF A;
        public PointF B;
        public bool Solid;
        public HazardType Hazard;

        public Segment(PointF a, PointF b, bool solid, HazardType hazard)
        {
            A = a; B = b; Solid = solid; Hazard = hazard;
        }
    }

    public sealed class Terrain
    {
        public readonly List<Segment> Segments = new List<Segment>();
        public RectangleF Bounds;

        public void Clear()
        {
            Segments.Clear();
            Bounds = new RectangleF(0, 0, 0, 0);
        }

        public void AddSolid(PointF a, PointF b) => Segments.Add(new Segment(a, b, true, HazardType.None));
        public void AddSpike(PointF a, PointF b) => Segments.Add(new Segment(a, b, false, HazardType.Spike));
        public void AddLava(PointF a, PointF b) => Segments.Add(new Segment(a, b, false, HazardType.Lava));

        public void BuildBounds(float pad = 80f)
        {
            if (Segments.Count == 0)
            {
                Bounds = new RectangleF(0, 0, 800, 600);
                return;
            }
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var s in Segments)
            {
                minX = Math.Min(minX, Math.Min(s.A.X, s.B.X));
                minY = Math.Min(minY, Math.Min(s.A.Y, s.B.Y));
                maxX = Math.Max(maxX, Math.Max(s.A.X, s.B.X));
                maxY = Math.Max(maxY, Math.Max(s.A.Y, s.B.Y));
            }
            Bounds = RectangleF.FromLTRB(minX - pad, minY - pad, maxX + pad, maxY + pad);
        }

        public void ResolveCircle(GooNode n, float friction, out bool hitSolid, out HazardType hitHazard)
        {
            hitSolid = false;
            hitHazard = HazardType.None;

            for (int i = 0; i < Segments.Count; i++)
            {
                Segment s = Segments[i];
                float t;
                PointF closest = MathUtil.ClosestPointOnSegment(n.Position, s.A, s.B, out t);
                PointF to = MathUtil.Sub(n.Position, closest);
                float dist = MathUtil.Length(to);

                if (dist < n.Radius)
                {
                    // Non-solid segments:
                    // - hazards: trigger hazard but do not collide
                    // - non-hazards (e.g. toggled platforms/gates): no collision at all
                    if (!s.Solid)
                    {
                        if (s.Hazard != HazardType.None)
                            hitHazard = s.Hazard;
                        continue;
                    }

                    // push out
                    PointF normal = dist > 1e-6f ? MathUtil.Mul(to, 1f / dist) : MathUtil.Normalize(MathUtil.Perp(MathUtil.Sub(s.B, s.A)));
                    float penetration = n.Radius - dist;
                    n.Position = MathUtil.Add(n.Position, MathUtil.Mul(normal, penetration));
                    hitSolid = true;

                    // friction-like sliding: dampen tangential component of "velocity"
                    // modify previous position to reduce tangential motion
                    PointF vel = MathUtil.Sub(n.Position, n.PreviousPosition);
                    PointF tangent = MathUtil.Perp(normal);
                    float vt = MathUtil.Dot(vel, tangent);
                    PointF velT = MathUtil.Mul(tangent, vt);
                    PointF velN = MathUtil.Sub(vel, velT);
                    velT = MathUtil.Mul(velT, 1f - friction);
                    PointF newVel = MathUtil.Add(velN, velT);
                    n.PreviousPosition = MathUtil.Sub(n.Position, newVel);
                }
            }
        }
    }
}
