using System;
using System.Collections.Generic;
using System.Drawing;
using WorldOfGooLite.Util;

namespace WorldOfGooLite.Physics
{
    public enum GooType
    {
        BlackRigid,
        GreenFlexible,
        GreenRigidStriped,
        Rolling,
        HeliumBalloon
    }

    public enum GooState
    {
        Free,
        InStructure,
        Sucked // moving to pipe
    }

    public class GooNode
    {
        public readonly int Id;
        public GooType Type;
        public GooState State;

        // Once a goo has ever been part of the construction, it must never become a "puddle-only" goo again.
        public bool WasInStructure;

        public PointF Position;
        public PointF PreviousPosition;

        public float Radius;
        public float Mass;

        // Extra per-frame acceleration (visual/gameplay effects). Cleared automatically in Integrate().
        public PointF ExtraAcceleration;

        public readonly List<GooJoint> Connections = new List<GooJoint>(4);

        // Pipe suction animation
        public PointF SuckStart;
        public float SuckT; // 0..1
        public bool PendingRemove;

        // Movement along structure (for goo running on structure)
        public GooJoint CurrentEdge; // текущее ребро по которому движется гу
        public float EdgeProgress; // 0..1 позиция на ребре
        public bool MovingForward; // направление движения
        public float MoveSpeed = 80f; // скорость движения по конструкции
        public bool HasRunTarget;
        public PointF RunTarget;

        // Патрулирование в луже (для Free гу)
        public PointF PoolCenter; // центр патрулирования в луже
        public RectangleF PoolBounds; // границы лужи в экранных координатах
        public float PatrolRadius = 100f; // радиус "шевеления" в луже
        public float PatrolAngle; // текущий угол патрулирования
        public float PatrolSpeed = 0.8f; // скорость патрулирования (радиан/сек)
        public bool PatrolDirection = true; // направление патрулирования (true = по часовой, false = против)

        // ВАЖНО: это прототип. Пока не заставляем узлы конструкции "бегать по ребрам",
        // иначе они начинают разъезжаться/улетать из-за конфликта с solver'ом.
        public bool RunsOnStructure = false;

        // Soft anchor to ground: keeps structure attached but allows small movement/tilt.
        public bool Anchored;
        public PointF AnchorPosition;
        public float AnchorStiffness = 0.92f; // 0..1
        public float AnchorMaxOffset = 28f;   // px, max drift from anchor point

        public GooNode(int id, GooType type, PointF pos)
        {
            Id = id;
            Type = type;
            State = GooState.Free;
            WasInStructure = false;
            Position = pos;
            PreviousPosition = pos;
            AnchorPosition = pos;
            
            // Инициализируем патрулирование для Free гу
            PoolCenter = pos;
            PatrolRadius = 0f; // По умолчанию патрулирование отключено, будет установлено позже
            // Случайный начальный угол для разнообразия
            PatrolAngle = (id % 100) * 0.1f;

            switch (type)
            {
                case GooType.BlackRigid:
                    Radius = 12f;
                    Mass = 1.25f;
                    break;
                case GooType.GreenFlexible:
                    Radius = 12f;
                    Mass = 1.0f;
                    break;
                case GooType.GreenRigidStriped:
                    // Same as BlackRigid (rigid), differs mainly in visual style and connection length.
                    Radius = 12f;
                    Mass = 1.25f;
                    break;
                case GooType.HeliumBalloon:
                    Radius = 18f; // bigger balloon (visual + hitbox)
                    Mass = 0.85f;
                    break;
                default:
                    Radius = 12f;
                    Mass = 1.4f;
                    break;
            }
        }

        public int MaxConnections
        {
            get
            {
                // Balloons can only be attached with a single string.
                if (Type == GooType.HeliumBalloon) return 1;

                // To avoid "can't connect to everyone in radius" early, keep a generous cap.
                // (WoG-like behavior: typically 2-3 connections, but allow up to 6 so nodes don't block.)
                return 6;
            }
        }

        public int ActiveConnectionsCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < Connections.Count; i++)
                {
                    var j = Connections[i];
                    if (j == null) continue;
                    if (j.Broken) continue;
                    if (j.Breaking) continue;
                    c++;
                }
                return c;
            }
        }

        public bool CanConnect => State != GooState.Sucked && ActiveConnectionsCount < MaxConnections;

        public PointF VelocityApprox(float dt)
        {
            return MathUtil.Mul(MathUtil.Sub(Position, PreviousPosition), 1f / Math.Max(1e-6f, dt));
        }

        public void Integrate(float dt, Forces forces)
        {
            if (State == GooState.Sucked)
                return;

            // Consume and clear extra acceleration for this frame.
            PointF extraAcc = ExtraAcceleration;
            ExtraAcceleration = new PointF(0f, 0f);

            // Running on structure edges (kinematic movement).
            // IMPORTANT: if the edge has just become Broken, keep the runner pinned for this frame,
            // so PhysicsWorld can hop it to a nearest valid edge during joint removal.
            if ((State == GooState.Free || State == GooState.InStructure) && RunsOnStructure && CurrentEdge != null)
            {
                if (CurrentEdge.Broken)
                {
                    PreviousPosition = Position;
                    return;
                }

                UpdateStructureMovement(dt);
                return;
            }

            // Если гу в состоянии Free, используем патрулирование в луже
            if (State == GooState.Free)
            {
                // If it's a puddle goo -> stay in puddle.
                if (PatrolRadius > 0f)
                {
                    UpdatePoolPatrol(dt);
                    return;
                }

                // Otherwise: allow physics (falling) until it snaps back to a structure edge.
                // Verlet integration: x' = x + (x - xPrev) * damping + a * dt^2
                PointF freeVel = MathUtil.Sub(Position, PreviousPosition);
                freeVel = MathUtil.Mul(freeVel, forces.GlobalDamping);
                freeVel = MathUtil.Mul(freeVel, 1f - forces.LinearDrag);

                PointF freeAcc = forces.Gravity;
                freeAcc = MathUtil.Add(freeAcc, forces.Wind);
                freeAcc = MathUtil.Add(freeAcc, extraAcc);

                PointF freeNext = MathUtil.Add(Position, freeVel);
                freeNext = MathUtil.Add(freeNext, MathUtil.Mul(freeAcc, dt * dt));

                PreviousPosition = Position;
                Position = freeNext;
                return;
            }

            // Verlet integration: x' = x + (x - xPrev) * damping + a * dt^2
            PointF vel = MathUtil.Sub(Position, PreviousPosition);
            vel = MathUtil.Mul(vel, forces.GlobalDamping);

            // linear drag (approx: scale velocity)
            vel = MathUtil.Mul(vel, 1f - forces.LinearDrag);

            PointF acc = forces.Gravity;
            acc = MathUtil.Add(acc, forces.Wind);
            acc = MathUtil.Add(acc, extraAcc);

            PointF next = MathUtil.Add(Position, vel);
            next = MathUtil.Add(next, MathUtil.Mul(acc, dt * dt));

            PreviousPosition = Position;
            Position = next;
        }

        private void UpdatePoolPatrol(float dt)
        {
            // Проверяем, что "лужа" настроена
            if (PatrolRadius <= 0f)
            {
                // Если патрулирование не настроено, просто остаемся на месте
                PreviousPosition = Position;
                return;
            }

            // Очень мягкое "шевеление" внизу лужи (не бег и не полет)
            PatrolAngle += PatrolSpeed * dt * (PatrolDirection ? 1f : -1f);

            float dx = (float)Math.Sin(PatrolAngle + Id * 0.17f) * PatrolRadius;
            float dy = (float)Math.Sin(PatrolAngle * 0.7f + Id * 0.11f) * (PatrolRadius * 0.25f);

            PointF targetPos = new PointF(PoolCenter.X + dx, PoolCenter.Y + dy);

            // Сильная "пружина" к targetPos (но без разгона)
            Position = new PointF(
                Position.X + (targetPos.X - Position.X) * 0.18f,
                Position.Y + (targetPos.Y - Position.Y) * 0.18f
            );
            PreviousPosition = Position;

            // Жёстко держим внутри границ лужи (если заданы)
            if (PoolBounds.Width > 1f && PoolBounds.Height > 1f)
            {
                float minX = PoolBounds.Left + Radius;
                float maxX = PoolBounds.Right - Radius;
                float minY = PoolBounds.Top + Radius;
                float maxY = PoolBounds.Bottom - Radius;

                Position = new PointF(
                    MathUtil.Clamp(Position.X, minX, maxX),
                    MathUtil.Clamp(Position.Y, minY, maxY)
                );
                PreviousPosition = Position;
            }
        }

        private void UpdateStructureMovement(float dt)
        {
            // If the edge is BREAKING (animation), keep running on it until it's actually removed (Broken).
            // This avoids runners detaching for a few frames and falling away from the structure.
            if (CurrentEdge == null || CurrentEdge.Broken)
            {
                CurrentEdge = null;
                return;
            }

            // Движение по ребру (строго по сегменту между вершинами)
            GooNode a = CurrentEdge.A;
            GooNode b = CurrentEdge.B;

            float edgeLength = MathUtil.Distance(a.Position, b.Position);
            if (edgeLength < 1e-5f)
            {
                CurrentEdge = null;
                return;
            }

            // EdgeProgress всегда 0..1 по направлению A->B, а направление задаём MovingForward
            if (HasRunTarget)
            {
                // move towards the endpoint closer to the target (pipe)
                float da = MathUtil.DistanceSq(a.Position, RunTarget);
                float db = MathUtil.DistanceSq(b.Position, RunTarget);
                MovingForward = db < da; // A->B if B is closer
            }
            float dir = MovingForward ? 1f : -1f;
            float progressDelta = (MoveSpeed * dt) / edgeLength;
            EdgeProgress = MathUtil.Clamp(EdgeProgress + dir * progressDelta, 0f, 1f);

            // Если достигли вершины - выбираем следующее ребро
            if (EdgeProgress <= 0f || EdgeProgress >= 1f)
            {
                GooNode at = EdgeProgress <= 0f ? a : b;
                var next = HasRunTarget ? FindBestEdgeTowardTarget(at, CurrentEdge, RunTarget) : FindNextEdge(at, CurrentEdge);
                if (next != null)
                {
                    // Переходим на новое ребро от текущей вершины
                    CurrentEdge = next;
                    // если мы стоим в A, то движемся A->B, иначе B->A
                    MovingForward = (CurrentEdge.A == at);
                    EdgeProgress = MovingForward ? 0f : 1f;
                }
                else
                {
                    // Тупик: разворачиваемся по текущему ребру
                    MovingForward = !MovingForward;
                }
            }

            // Интерполируем позицию на ребре строго между A и B
            PointF startPos = a.Position;
            PointF endPos = b.Position;
            float t = EdgeProgress;
            Position = new PointF(startPos.X + (endPos.X - startPos.X) * t, startPos.Y + (endPos.Y - startPos.Y) * t);
            PreviousPosition = Position;
        }

        private GooJoint FindNextEdge(GooNode node, GooJoint currentEdge)
        {
            // Ищем первое доступное ребро, отличное от текущего
            foreach (var joint in node.Connections)
            {
                if (!joint.Broken && !joint.Breaking && joint != currentEdge)
                {
                    // Never run on balloon strings.
                    GooNode other = joint.Other(node);
                    if (other != null && other.Type == GooType.HeliumBalloon)
                        continue;
                    return joint;
                }
            }
            return null;
        }

        private GooJoint FindBestEdgeTowardTarget(GooNode node, GooJoint currentEdge, PointF target)
        {
            GooJoint best = null;
            float bestD2 = float.MaxValue;

            for (int i = 0; i < node.Connections.Count; i++)
            {
                var j = node.Connections[i];
                if (j == null) continue;
                if (j == currentEdge) continue;
                if (j.Broken || j.Breaking) continue;

                GooNode other = j.Other(node);
                if (other != null && other.Type == GooType.HeliumBalloon)
                    continue;
                float d2 = MathUtil.DistanceSq(other.Position, target);
                if (d2 < bestD2)
                {
                    bestD2 = d2;
                    best = j;
                }
            }

            // if no alternative, allow returning on current edge by null (caller handles)
            return best;
        }

        public void ApplyPositionDelta(PointF delta)
        {
            Position = MathUtil.Add(Position, delta);
        }

        public void BeginSuck(PointF pipeEntrance)
        {
            if (State == GooState.Sucked) return;
            State = GooState.Sucked;
            SuckStart = Position;
            SuckT = 0f;
            PendingRemove = false;
            // make weightless: keep previous close to avoid velocity artifacts
            PreviousPosition = Position;
        }

        public void UpdateSuck(PointF pipeEntrance, float dt)
        {
            if (State != GooState.Sucked) return;

            // Curved path (quadratic bezier) into the pipe
            SuckT = MathUtil.Clamp(SuckT + dt * 1.4f, 0f, 1f);
            PointF p0 = SuckStart;
            PointF p2 = pipeEntrance;

            // control point offset upward a bit for a pleasant arc
            PointF mid = new PointF((p0.X + p2.X) * 0.5f, (p0.Y + p2.Y) * 0.5f - 80f);
            float t = MathUtil.SmoothStep(SuckT);

            // quadratic bezier: (1-t)^2 p0 + 2(1-t)t p1 + t^2 p2
            float omt = 1f - t;
            PointF a = MathUtil.Mul(p0, omt * omt);
            PointF b = MathUtil.Mul(mid, 2f * omt * t);
            PointF c = MathUtil.Mul(p2, t * t);
            Position = MathUtil.Add(MathUtil.Add(a, b), c);
            PreviousPosition = Position;

            if (SuckT >= 1f)
                PendingRemove = true;
        }
    }
}
