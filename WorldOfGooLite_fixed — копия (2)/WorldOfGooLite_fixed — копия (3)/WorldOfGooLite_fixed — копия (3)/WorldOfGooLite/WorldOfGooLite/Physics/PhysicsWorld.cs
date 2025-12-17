using System;
using System.Collections.Generic;
using System.Drawing;
using WorldOfGooLite.Render;
using WorldOfGooLite.Util;

namespace WorldOfGooLite.Physics
{
    public sealed class PhysicsWorld
    {
        public readonly Forces Forces = new Forces();
        public readonly Terrain Terrain = new Terrain();
        public readonly HeliumBalloonSystem Balloons = new HeliumBalloonSystem();

        public readonly List<GooNode> Nodes = new List<GooNode>();
        public readonly List<GooJoint> Joints = new List<GooJoint>();

        public RectangleF WorldBounds = new RectangleF(0, 0, 1280, 720);
        
        // Масштаб для координат уровней (базовое разрешение 1280x720)
        public float ScaleX = 1f;
        public float ScaleY = 1f;

        public int SolverIterations = 10;
        public float NodeFriction = 0.18f; // ground/walls
        public float BallFriction = 0.12f; // goo-goo

        private int _nextNodeId = 1;
        
        // Вспомогательные функции для масштабирования координат
        public PointF ScalePoint(PointF p)
        {
            return new PointF(p.X * ScaleX, p.Y * ScaleY);
        }
        
        public RectangleF ScaleRect(RectangleF r)
        {
            return new RectangleF(r.X * ScaleX, r.Y * ScaleY, r.Width * ScaleX, r.Height * ScaleY);
        }

        public void Clear()
        {
            Nodes.Clear();
            Joints.Clear();
            _nextNodeId = 1;
            Terrain.Clear();
            Balloons.Clear();
        }

        /// <summary>
        /// Спавн без масштабирования (используйте, если координаты уже в экранных пикселях).
        /// </summary>
        public GooNode SpawnRaw(GooType type, PointF pos)
        {
            var n = CreateNode(_nextNodeId++, type, pos);
            Nodes.Add(n);
            return n;
        }

        public GooNode Spawn(GooType type, PointF pos)
        {
            // Масштабируем позицию, если масштаб установлен
            PointF scaledPos = ScaleX != 1f || ScaleY != 1f ? ScalePoint(pos) : pos;
            var n = CreateNode(_nextNodeId++, type, scaledPos);
            Nodes.Add(n);
            return n;
        }

        private static GooNode CreateNode(int id, GooType type, PointF pos)
        {
            switch (type)
            {
                case GooType.GreenRigidStriped:
                    return new GreenRigidStripedGooNode(id, pos);
                default:
                    return new GooNode(id, type, pos);
            }
        }
        
        // Обёртки для Terrain с автоматическим масштабированием
        public void AddSolidTerrain(PointF a, PointF b)
        {
            Terrain.AddSolid(ScalePoint(a), ScalePoint(b));
        }
        
        public void AddSpikeTerrain(PointF a, PointF b)
        {
            Terrain.AddSpike(ScalePoint(a), ScalePoint(b));
        }
        
        public void AddLavaTerrain(PointF a, PointF b)
        {
            Terrain.AddLava(ScalePoint(a), ScalePoint(b));
        }

        public GooJoint Connect(GooNode a, GooNode b)
        {
            if (a == null || b == null) return null;
            if (a == b) return null;
            if (!a.CanConnect || !b.CanConnect) return null;

            // prevent duplicate
            for (int i = 0; i < a.Connections.Count; i++)
                if (a.Connections[i].Other(a) == b && !a.Connections[i].Broken && !a.Connections[i].Breaking)
                    return null;

            float dist = MathUtil.Distance(a.Position, b.Position);

            JointParams(a.Type, b.Type, dist, out float rest, out float maxLen, out float stiff, out float breakStretch, out float elasticity, out float thickness);

            if (dist > maxLen) return null;

            var j = new GooJoint(a, b, rest, stiff, breakStretch, maxLen, elasticity, thickness);
            Joints.Add(j);
            a.Connections.Add(j);
            b.Connections.Add(j);

            // Подключили гу к конструкции -> он больше не "в луже"
            // (патрулирование выключаем и переводим в InStructure)
            if (a.State == GooState.Free)
            {
                a.State = GooState.InStructure;
                a.WasInStructure = true;
                a.PatrolRadius = 0f;
            }
            if (b.State == GooState.Free)
            {
                b.State = GooState.InStructure;
                b.WasInStructure = true;
                b.PatrolRadius = 0f;
            }

            return j;
        }

        private static void JointParams(GooType a, GooType b, float dist, out float rest, out float maxLen, out float stiff, out float breakStretch, out float elasticity, out float thickness)
        {
            // Baseline inspired by WoG feel (tune-friendly).
            bool anyGreen = (a == GooType.GreenFlexible) || (b == GooType.GreenFlexible);
            bool anyRolling = (a == GooType.Rolling) || (b == GooType.Rolling);
            bool bothBlack = (a == GooType.BlackRigid) && (b == GooType.BlackRigid);
            bool anyGreenRigid = (a == GooType.GreenRigidStriped) || (b == GooType.GreenRigidStriped);
            bool anyBalloon = (a == GooType.HeliumBalloon) || (b == GooType.HeliumBalloon);

            rest = dist; // initial rest equals placement length -> taut
            if (anyBalloon)
            {
                // Balloon string: long, soft, thin.
                maxLen = 260f;
                stiff = 0.55f;
                breakStretch = 1.25f;
                elasticity = 1.10f;
                thickness = 2.4f;
            }
            else if (anyRolling)
            {
                maxLen = 140f;
                stiff = 0.75f;
                breakStretch = 1.35f;
                elasticity = 0.85f;
                thickness = 3f;
            }
            else if (anyGreenRigid)
            {
                // Behaves like BlackRigid, but can connect a little farther.
                // User request: increase max link length further by x1.2 (205 -> 246).
                maxLen = 246f;
                stiff = 0.95f;
                breakStretch = 1.55f;
                elasticity = 0.35f;
                thickness = 4f;
            }
            else if (bothBlack)
            {
                maxLen = 190f;
                stiff = 0.95f;
                breakStretch = 1.55f;
                elasticity = 0.35f;
                thickness = 4f;
            }
            else if (anyGreen)
            {
                maxLen = 220f;
                stiff = 0.78f;
                breakStretch = 1.35f;
                elasticity = 0.95f;
                thickness = 3.5f;
            }
            else
            {
                maxLen = 200f;
                stiff = 0.85f;
                breakStretch = 1.45f;
                elasticity = 0.65f;
                thickness = 3.5f;
            }
        }

        public void Step(float dt, Particles particles, Action<GooNode> onNodeDestroyed)
        {
            // Balloon forces (buoyancy + payload lift).
            Balloons.PreStep(this, dt);

            // integrate
            for (int i = 0; i < Nodes.Count; i++)
                Nodes[i].Integrate(dt, Forces);

            // update breaking animations before solving
            for (int j = 0; j < Joints.Count; j++)
                Joints[j].UpdateBreak(dt);

            // suction update happens outside (needs pipe position), but we still want collisions/joints to ignore sucked nodes
            // collisions with terrain
            // - InStructure: collide
            // - Free puddle goo (PatrolRadius>0) and edge runners (RunsOnStructure): no collide
            // - Free falling goo (PatrolRadius==0 && !RunsOnStructure): collide so they can "fall"
            for (int i = 0; i < Nodes.Count; i++)
            {
                GooNode n = Nodes[i];
                if (n.State == GooState.Sucked) continue;
                if (n.State == GooState.Free && (n.PatrolRadius > 0f || n.RunsOnStructure)) continue;

                Terrain.ResolveCircle(n, NodeFriction, out bool hitSolid, out HazardType hazard);
                // No "dust/splashes" on ground contact (visual noise).
                // if (hitSolid) particles.EmitDust(n.Position, 3);

                if (hazard == HazardType.Spike || hazard == HazardType.Lava)
                {
                    // destroy node
                    onNodeDestroyed?.Invoke(n);
                    n.PendingRemove = true;
                    particles.EmitSparks(n.Position, 14);
                }
            }

            // solver iterations: joints + goo-goo separation + terrain again
            for (int it = 0; it < SolverIterations; it++)
            {
                // joints
                for (int j = 0; j < Joints.Count; j++)
                    Joints[j].Solve();

                // goo-goo collisions
                // - puddle goo passes through everything
                // - edge runners pass through everything (kinematic)
                // - falling free goo collides
                for (int i = 0; i < Nodes.Count; i++)
                {
                    GooNode a = Nodes[i];
                    if (a.State == GooState.Sucked) continue;
                    if (a.State == GooState.Free && (a.PatrolRadius > 0f || a.RunsOnStructure)) continue;
                    for (int k = i + 1; k < Nodes.Count; k++)
                    {
                        GooNode b = Nodes[k];
                        if (b.State == GooState.Sucked) continue;
                        if (b.State == GooState.Free && (b.PatrolRadius > 0f || b.RunsOnStructure)) continue;

                        // Balloons: avoid strong sideways "explosions" when multiple balloons overlap.
                        // They are allowed to overlap each other (visual-only), so skip balloon↔balloon collisions.
                        if (a.Type == GooType.HeliumBalloon && b.Type == GooType.HeliumBalloon)
                            continue;

                        float rr = a.Radius + b.Radius;
                        PointF d = MathUtil.Sub(b.Position, a.Position);
                        float distSq = MathUtil.LengthSq(d);
                        if (distSq < rr * rr && distSq > 1e-8f)
                        {
                            float dist = (float)Math.Sqrt(distSq);
                            PointF nrm = MathUtil.Mul(d, 1f / dist);
                            float pen = rr - dist;

                            float invA = 1f / Math.Max(0.001f, a.Mass);
                            float invB = 1f / Math.Max(0.001f, b.Mass);
                            float invSum = invA + invB;

                            PointF push = MathUtil.Mul(nrm, pen);
                            a.Position = MathUtil.Sub(a.Position, MathUtil.Mul(push, invA / invSum));
                            b.Position = MathUtil.Add(b.Position, MathUtil.Mul(push, invB / invSum));

                            // tangential friction: reduce relative tangential velocity
                            PointF va = MathUtil.Sub(a.Position, a.PreviousPosition);
                            PointF vb = MathUtil.Sub(b.Position, b.PreviousPosition);
                            PointF rel = MathUtil.Sub(vb, va);
                            PointF tan = MathUtil.Perp(nrm);
                            float vt = MathUtil.Dot(rel, tan);
                            PointF dv = MathUtil.Mul(tan, vt * BallFriction);
                            a.PreviousPosition = MathUtil.Add(a.PreviousPosition, MathUtil.Mul(dv, 0.5f));
                            b.PreviousPosition = MathUtil.Sub(b.PreviousPosition, MathUtil.Mul(dv, 0.5f));
                        }
                    }
                }

                // terrain again for stability
                for (int i = 0; i < Nodes.Count; i++)
                {
                    GooNode n = Nodes[i];
                    if (n.State == GooState.Sucked) continue;
                    if (n.State == GooState.Free && (n.PatrolRadius > 0f || n.RunsOnStructure)) continue;
                    Terrain.ResolveCircle(n, NodeFriction, out _, out _);
                }
            }

            // Balloon tethers (string to ground).
            Balloons.ApplyTethers(this);

            // Anchors: keep the starting base fixed so the whole structure never "teleports" back to start.
            // We make anchored nodes hard-fixed to their anchor position to avoid sudden global snaps.
            for (int i = 0; i < Nodes.Count; i++)
            {
                var n = Nodes[i];
                if (n == null) continue;
                if (n.State != GooState.InStructure) continue;
                if (!n.Anchored) continue;
                n.Position = n.AnchorPosition;
                n.PreviousPosition = n.AnchorPosition;
            }

            // remove broken joints
            for (int i = Joints.Count - 1; i >= 0; i--)
            {
                var j = Joints[i];
                if (j.Broken)
                {
                    j.A.Connections.Remove(j);
                    j.B.Connections.Remove(j);
                    
                    // Any runner that was on this edge should immediately hop to the nearest valid edge,
                    // so it doesn't "disappear" by falling into hazards for a frame.
                    for (int n = 0; n < Nodes.Count; n++)
                    {
                        var gn = Nodes[n];
                        if (gn == null) continue;
                        if (gn.CurrentEdge != j) continue;
                        if (!TryHopRunnerToNearestEdge(gn, j))
                        {
                            gn.CurrentEdge = null;
                            gn.EdgeProgress = 0f;
                            gn.RunsOnStructure = false;
                            // falling physics: keep PatrolRadius=0
                        }
                    }
                    
                    Joints.RemoveAt(i);
                    particles.EmitSparks(MathUtil.Mul(MathUtil.Add(j.A.Position, j.B.Position), 0.5f), 10);
                }
            }

            // Проверяем узлы без соединений и возвращаем их в состояние Free
            for (int i = 0; i < Nodes.Count; i++)
            {
                var n = Nodes[i];
                if (n.State == GooState.InStructure && n.Connections.Count == 0)
                {
                    n.State = GooState.Free;
                    n.CurrentEdge = null;
                    n.EdgeProgress = 0f;
                    n.RunsOnStructure = false;
                    // IMPORTANT gameplay rule: detached structure nodes must NOT start "patrolling".
                    // They will be pulled back to the structure (handled by GameController),
                    // so keep PatrolRadius disabled.
                    n.PatrolRadius = 0f;
                }
            }

            // remove nodes pending remove (and their joints)
            for (int i = Nodes.Count - 1; i >= 0; i--)
            {
                var n = Nodes[i];
                if (!n.PendingRemove) continue;

                for (int c = n.Connections.Count - 1; c >= 0; c--)
                    n.Connections[c].Broken = true;

                Nodes.RemoveAt(i);
            }
        }

        private bool TryHopRunnerToNearestEdge(GooNode runner, GooJoint brokenEdge)
        {
            if (runner == null) return false;

            GooJoint best = null;
            float bestT = 0f;
            PointF bestP = runner.Position;
            float bestD2 = float.MaxValue;

            for (int i = 0; i < Joints.Count; i++)
            {
                var e = Joints[i];
                if (e == null) continue;
                if (e == brokenEdge) continue;
                if (e.Broken || e.Breaking) continue;

                // Never hop onto balloon strings.
                if (e.A.Type == GooType.HeliumBalloon || e.B.Type == GooType.HeliumBalloon)
                    continue;

                // Only consider stable edges (ignore sucked endpoints).
                if (e.A.State == GooState.Sucked || e.B.State == GooState.Sucked) continue;

                float t;
                PointF c = MathUtil.ClosestPointOnSegment(runner.Position, e.A.Position, e.B.Position, out t);
                float d2 = MathUtil.DistanceSq(runner.Position, c);
                if (d2 < bestD2)
                {
                    bestD2 = d2;
                    best = e;
                    bestT = t;
                    bestP = c;
                }
            }

            if (best == null || bestD2 == float.MaxValue)
                return false;

            runner.RunsOnStructure = true;
            runner.CurrentEdge = best;
            runner.EdgeProgress = MathUtil.Clamp(bestT, 0f, 1f);
            runner.MovingForward = true;
            runner.Position = bestP;
            runner.PreviousPosition = bestP;
            runner.PatrolRadius = 0f;
            return true;
        }
    }
}
