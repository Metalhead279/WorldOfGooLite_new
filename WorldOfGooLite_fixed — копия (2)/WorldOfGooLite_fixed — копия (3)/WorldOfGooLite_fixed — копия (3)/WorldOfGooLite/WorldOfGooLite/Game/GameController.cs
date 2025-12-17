using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using WorldOfGooLite.Physics;
using WorldOfGooLite.Render;
using WorldOfGooLite.Util;

namespace WorldOfGooLite.Game
{
    internal sealed class GameController
    {
        // Max radius used to search for connectable structure nodes.
        // Must be >= any per-pair max link length, otherwise "close but won't connect" can happen.
        private const float AttachRadius = 260f;

        public readonly PhysicsWorld World = new PhysicsWorld();
        public readonly Particles Particles = new Particles();

        public Level Level { get; private set; }
        public Size ViewSize { get; private set; }

        public bool LevelCompleted { get; private set; }

        public readonly InputState Input = new InputState();

        // Camera (purely visual; physics stays in world coordinates).
        public float CameraZoom { get; private set; } = 2.0f; // zoom so viewport covers ~1/4 area
        public PointF CameraOffset { get; private set; } = new PointF(0f, 0f); // top-left of viewport in world coords
        private RectangleF _maskBounds = RectangleF.Empty;

        private float _time;
        private float _accum;
        private const float FixedDt = 1f / 60f;

        public void LoadLevel(Level level, Size viewSize)
        {
            Level = level;
            ViewSize = viewSize;
            ResetLevel();
        }

        public void Resize(Size viewSize)
        {
            ViewSize = viewSize;
            // Обновляем WorldBounds при изменении размера окна
            World.WorldBounds = new RectangleF(0, 0, viewSize.Width, viewSize.Height);
        }

        public void ResetLevel()
        {
            LevelCompleted = false;
            _time = 0f;
            _accum = 0f;

            World.Clear();
            Particles.Clear();
            // Используем реальный размер экрана для WorldBounds
            World.WorldBounds = new RectangleF(0, 0, ViewSize.Width, ViewSize.Height);
            
            // Вычисляем масштаб на основе базового разрешения 1280x720
            const float baseWidth = 1280f;
            const float baseHeight = 720f;
            World.ScaleX = ViewSize.Width / baseWidth;
            World.ScaleY = ViewSize.Height / baseHeight;
            
            World.Forces.Wind = new PointF(0, 0);
            Level.BuildWorld?.Invoke(World);

            // IMPORTANT: BuildWorld defines pipe bounds in base (1280x720) coordinates.
            // Do NOT use previously scaled values here (restart would double-scale and "lose" the pipe).
            Level.Pipe.Bounds = World.ScaleRect(Level.Pipe.Bounds);

            // Scale level buttons (defined in base coordinates inside BuildWorld).
            if (Level.Buttons != null && Level.Buttons.Count > 0)
            {
                for (int i = 0; i < Level.Buttons.Count; i++)
                {
                    var b = Level.Buttons[i];
                    if (b == null) continue;
                    b.Bounds = World.ScaleRect(b.Bounds);
                }
            }

            // Scale solid blocks (visual-only).
            if (Level.SolidBlocks != null && Level.SolidBlocks.Count > 0)
            {
                for (int i = 0; i < Level.SolidBlocks.Count; i++)
                    Level.SolidBlocks[i] = World.ScaleRect(Level.SolidBlocks[i]);
            }

            // Scale level mask polygon (defined in base coordinates inside BuildWorld).
            if (Level.MaskPolygon != null && Level.MaskPolygon.Count > 0)
            {
                for (int i = 0; i < Level.MaskPolygon.Count; i++)
                    Level.MaskPolygon[i] = World.ScalePoint(Level.MaskPolygon[i]);
            }

            // Cache mask bounds and reset camera.
            _maskBounds = ComputeMaskBounds(Level);
            
            // Масштабируем пул гу (GooPool заполняется в BuildWorld)
            var scaledGooPool = new List<(GooType type, PointF pos)>();
            foreach ((GooType type, PointF pos) in Level.GooPool)
            {
                scaledGooPool.Add((type, World.ScalePoint(pos)));
            }
            Level.GooPool.Clear();
            Level.GooPool.AddRange(scaledGooPool);

            // Вычисляем параметры лужи из всех позиций пула и создаем Free гу
            if (Level.GooPool.Count > 0)
            {
                float sumX = 0f, sumY = 0f;
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                foreach ((GooType type, PointF pos) in Level.GooPool)
                {
                    sumX += pos.X;
                    sumY += pos.Y;
                    minX = Math.Min(minX, pos.X);
                    minY = Math.Min(minY, pos.Y);
                    maxX = Math.Max(maxX, pos.X);
                    maxY = Math.Max(maxY, pos.Y);
                }
                PointF poolCenter = new PointF(sumX / Level.GooPool.Count, sumY / Level.GooPool.Count);
                
                // Границы лужи (небольшой паддинг)
                float pad = 22f * Math.Min(World.ScaleX, World.ScaleY);
                var poolBounds = RectangleF.FromLTRB(minX - pad, minY - pad, maxX + pad, maxY + pad);
                Level.GooPuddleBounds = poolBounds;
                
                // Pool goo must not exist "free-floating": they are runners on structure edges.
                // Find a base edge to run on: joint between anchored nodes (in puddle).
                GooJoint baseEdge = null;
                for (int j = 0; j < World.Joints.Count; j++)
                {
                    var jj = World.Joints[j];
                    if (jj == null || jj.Broken) continue;
                    if (jj.A.Anchored && jj.B.Anchored)
                    {
                        baseEdge = jj;
                        break;
                    }
                }

                int idx = 0;
                foreach ((GooType type, PointF pos) in Level.GooPool)
                {
                    var node = World.SpawnRaw(type, pos); // initial pos doesn't matter much, we snap to edge
                    node.State = GooState.Free;
                    node.PatrolRadius = 0f;
                    node.PoolBounds = poolBounds;
                    node.PoolCenter = poolCenter;

                    if (baseEdge != null)
                    {
                        node.RunsOnStructure = true;
                        node.CurrentEdge = baseEdge;
                        float t = (Level.GooPool.Count <= 1) ? 0.5f : (float)idx / (Level.GooPool.Count - 1);
                        node.EdgeProgress = MathUtil.Clamp(t, 0f, 1f);
                        node.MovingForward = (node.Id % 2 == 0);
                        PointF a = baseEdge.A.Position;
                        PointF b = baseEdge.B.Position;
                        PointF p = new PointF(a.X + (b.X - a.X) * node.EdgeProgress, a.Y + (b.Y - a.Y) * node.EdgeProgress);
                        node.Position = p;
                        node.PreviousPosition = p;
                    }
                    else
                    {
                        // fallback: snap to nearest edge and run
                        node.Position = pos;
                        node.PreviousPosition = pos;
                        TryStartRunOnStructure(node);
                    }
                    idx++;
                }
            }

            // Camera start: center on the goo puddle (requested).
            // If puddle bounds are not available, fall back to mask bounds center.
            {
                float z = Math.Max(0.25f, CameraZoom);
                float vw = ViewSize.Width / z;
                float vh = ViewSize.Height / z;

                // Default: center on puddle.
                RectangleF puddle = Level.GooPuddleBounds;
                RectangleF arena = _maskBounds;
                if (puddle.Width <= 1f || puddle.Height <= 1f) puddle = arena;
                if (arena.Width <= 1f || arena.Height <= 1f) arena = World.WorldBounds;
                if (puddle.Width <= 1f || puddle.Height <= 1f) puddle = World.WorldBounds;

                // Level 4: horizontally center the arena (between walls), vertically center the puddle.
                float cx = (Level.Index == 4)
                    ? (arena.Left + arena.Width * 0.5f)
                    : (puddle.Left + puddle.Width * 0.5f);

                float cy = puddle.Top + puddle.Height * 0.5f;

                CameraOffset = new PointF(cx - vw * 0.5f, cy - vh * 0.5f);
                ClampCameraToBounds();
            }
        }

        public void Update(float dt)
        {
            if (Level == null) return;

            _time += dt;
            Level.DynamicUpdate?.Invoke(World, _time);

            UpdateCamera(dt);

            // mouse drag applies a soft positional pull to dragged node
            if (Input.DraggingNode != null && !LevelCompleted)
                ApplyMouseDrag(Input.DraggingNode, Input.MouseWorld, dt);
            else if (!LevelCompleted)
                AutoRunFreeGooOnStructure();

            // Pipe activation: only when the built structure is close enough
            var pipe = Level.Pipe;
            PointF entrance = pipe.Entrance;

            pipe.Activated = IsStructureCloseToHemisphereUnderPoint(entrance, pipe.ActivationRadius);

            // When activated, runners bias movement towards the pipe
            if (pipe.Activated)
            {
                for (int i = 0; i < World.Nodes.Count; i++)
                {
                    var n = World.Nodes[i];
                    if (n == null) continue;
                    if (n.State != GooState.Free) continue;
                    if (!n.RunsOnStructure) continue;
                    if (n.State == GooState.Sucked) continue;
                    if (Input.DraggingNode == n) continue;
                    n.HasRunTarget = true;
                    n.RunTarget = entrance;
                    // "тяга снизу": closer runners get higher speed towards pipe
                    float d = MathUtil.Distance(n.Position, entrance);
                    float t = 1f - MathUtil.Clamp(d / Math.Max(1f, pipe.PullRadius), 0f, 1f);
                    n.MoveSpeed = (90f + 90f * t) * 2f;
                }
            }
            else
            {
                for (int i = 0; i < World.Nodes.Count; i++)
                {
                    var n = World.Nodes[i];
                    if (n == null) continue;
                    if (n.State != GooState.Free) continue;
                    n.HasRunTarget = false;
                    n.MoveSpeed = 80f;
                }
            }

            // suction check before step: only for runners and only when activated
            if (pipe.Activated)
            {
                for (int i = 0; i < World.Nodes.Count; i++)
                {
                    var n = World.Nodes[i];
                    if (n == null) continue;
                    if (n.State == GooState.Sucked) continue;
                    if (n.State != GooState.Free) continue;
                    if (!n.RunsOnStructure) continue;
                    if (Input.DraggingNode == n) continue;

                    float d = MathUtil.Distance(n.Position, entrance);
                    // "fly off structure" once close enough to the opening
                    if (d <= pipe.SuckOffRadius)
                    {
                        n.RunsOnStructure = false;
                        n.CurrentEdge = null;
                        n.BeginSuck(entrance);
                        Particles.EmitSlurp(n.Position, 10);
                    }
                }
            }

            // fixed update
            _accum += dt;
            int safety = 0;
            while (_accum >= FixedDt && safety++ < 6)
            {
                if (!LevelCompleted)
                {
                    // Pipe attraction: pulls construction nodes toward the opening when inside the hemisphere under it.
                    if (pipe.Activated)
                        ApplyPipeAttraction(entrance, pipe, FixedDt);

                    World.Step(FixedDt, Particles, (n) =>
                    {
                        // when destroyed, if it's the dragged one, release
                        if (Input.DraggingNode == n)
                            Input.DraggingNode = null;
                    });

                    // Solid pipe: prevent nodes from passing through pipe body (balloons are excluded).
                    ResolvePipeCollisions(pipe);

                    // Clamp all nodes inside the side boundaries so nothing can "fly out" of the level.
                    ClampNodesToSideBounds();

                    // Never allow "orphan" goo: if something got detached and is now a free-falling node,
                    // pull it back to the nearest structure edge and resume running.
                    PullDetachedFreeGooToStructure(FixedDt);

                    // update suction animations and count
                    for (int i = 0; i < World.Nodes.Count; i++)
                    {
                        var n = World.Nodes[i];
                        if (n.State == GooState.Sucked)
                        {
                            n.UpdateSuck(entrance, FixedDt);
                        }
                    }

                    // remove nodes that finished sucking
                    for (int i = World.Nodes.Count - 1; i >= 0; i--)
                    {
                        var n = World.Nodes[i];
                        if (!n.PendingRemove) continue;
                        // Count EXACTLY when the node is removed from the world (can't double-count).
                        if (n.State == GooState.Sucked)
                        {
                            pipe.Collected++;
                            Particles.EmitSlurp(entrance, 12);
                        }
                        World.Nodes.RemoveAt(i);
                    }

                    if (pipe.IsComplete)
                        LevelCompleted = true;
                }

                Particles.Update(FixedDt, World.Forces.Gravity);
                _accum -= FixedDt;
            }
        }

        public PointF ScreenToWorld(PointF screen)
        {
            float z = Math.Max(0.25f, CameraZoom);
            return new PointF(CameraOffset.X + screen.X / z, CameraOffset.Y + screen.Y / z);
        }

        public PointF WorldToScreen(PointF world)
        {
            float z = Math.Max(0.25f, CameraZoom);
            return new PointF((world.X - CameraOffset.X) * z, (world.Y - CameraOffset.Y) * z);
        }

        private void UpdateCamera(float dt)
        {
            if (ViewSize.Width <= 0 || ViewSize.Height <= 0) return;

            // Pan when cursor approaches screen edges.
            const float edgePx = 110f;
            float z = Math.Max(0.25f, CameraZoom);
            float maxSpeedPx = 650f;
            float maxSpeedWorld = maxSpeedPx / z;

            float vx = 0f, vy = 0f;
            float mx = Input.MouseScreen.X;
            float my = Input.MouseScreen.Y;

            if (mx < edgePx) vx -= (1f - MathUtil.Clamp(mx / edgePx, 0f, 1f));
            else if (mx > ViewSize.Width - edgePx) vx += (1f - MathUtil.Clamp((ViewSize.Width - mx) / edgePx, 0f, 1f));

            if (my < edgePx) vy -= (1f - MathUtil.Clamp(my / edgePx, 0f, 1f));
            else if (my > ViewSize.Height - edgePx) vy += (1f - MathUtil.Clamp((ViewSize.Height - my) / edgePx, 0f, 1f));

            // Normalize diagonal.
            float vlen = (float)Math.Sqrt(vx * vx + vy * vy);
            if (vlen > 1e-3f)
            {
                vx /= vlen;
                vy /= vlen;
            }

            if (Math.Abs(vx) > 1e-4f || Math.Abs(vy) > 1e-4f)
            {
                CameraOffset = new PointF(
                    CameraOffset.X + vx * maxSpeedWorld * dt,
                    CameraOffset.Y + vy * maxSpeedWorld * dt
                );
                ClampCameraToBounds();
            }
        }

        private void ClampCameraToBounds()
        {
            float z = Math.Max(0.25f, CameraZoom);
            float vw = ViewSize.Width / z;
            float vh = ViewSize.Height / z;

            RectangleF b = _maskBounds;
            if (b.Width <= 1f || b.Height <= 1f)
                b = World.WorldBounds;

            float minX, maxX, minY, maxY;

            // If the viewport is larger than the bounds, allow a range that still keeps the whole bounds visible,
            // instead of forcing exact centering (important for "start at puddle" feel).
            if (vw >= b.Width)
            {
                minX = b.Right - vw; // shift rightmost so bounds right touches viewport right
                maxX = b.Left;       // shift leftmost so bounds left touches viewport left
            }
            else
            {
                minX = b.Left;
                maxX = b.Right - vw;
            }

            if (vh >= b.Height)
            {
                minY = b.Bottom - vh;
                maxY = b.Top;
            }
            else
            {
                minY = b.Top;
                maxY = b.Bottom - vh;
            }

            CameraOffset = new PointF(
                MathUtil.Clamp(CameraOffset.X, minX, maxX),
                MathUtil.Clamp(CameraOffset.Y, minY, maxY)
            );
        }

        private static RectangleF ComputeMaskBounds(Level level)
        {
            if (level?.MaskPolygon == null || level.MaskPolygon.Count == 0) return RectangleF.Empty;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < level.MaskPolygon.Count; i++)
            {
                var p = level.MaskPolygon[i];
                minX = Math.Min(minX, p.X);
                minY = Math.Min(minY, p.Y);
                maxX = Math.Max(maxX, p.X);
                maxY = Math.Max(maxY, p.Y);
            }
            if (minX == float.MaxValue) return RectangleF.Empty;
            return RectangleF.FromLTRB(minX, minY, maxX, maxY);
        }

        private void PullDetachedFreeGooToStructure(float dt)
        {
            if (Level == null) return;

            // If there is no structure, there's nothing to return to.
            bool hasStructure = false;
            for (int i = 0; i < World.Nodes.Count; i++)
            {
                var sn = World.Nodes[i];
                if (sn != null && sn.State == GooState.InStructure) { hasStructure = true; break; }
            }
            if (!hasStructure) return;

            float scale = Math.Min(World.ScaleX, World.ScaleY);
            float pullSpeed = 720f * Math.Max(0.75f, scale); // px/sec
            float snapDist = 46f * Math.Max(0.75f, scale);   // px

            for (int i = 0; i < World.Nodes.Count; i++)
            {
                var n = World.Nodes[i];
                if (n == null) continue;
                if (n.State == GooState.Sucked) continue;
                if (n.State != GooState.Free) continue;
                if (n == Input.DraggingNode) continue;
                // Balloons are allowed to float freely (they should NOT be pulled to the construction).
                if (n.Type == GooType.HeliumBalloon) continue;

                // Gameplay rule (per user request):
                // Free goo should ALWAYS be attracted back to the construction (even if it was originally a puddle goo).
                // So, disable any puddle patrol and treat it as detached.
                if (n.PatrolRadius > 0f)
                {
                    n.PatrolRadius = 0f;
                }

                // Already running on structure -> fine.
                if (n.RunsOnStructure && n.CurrentEdge != null && !n.CurrentEdge.Broken && !n.CurrentEdge.Breaking)
                    continue;

                GooJoint bestEdge = null;
                float bestT = 0f;
                PointF bestP = n.Position;
                float bestD2 = float.MaxValue;

                // Find closest point on any structure edge.
                for (int j = 0; j < World.Joints.Count; j++)
                {
                    var e = World.Joints[j];
                    if (e == null) continue;
                    // Prefer non-breaking edges, but still allow returning toward a breaking edge
                    // (so a detached goo doesn't get "stuck" during break animation).
                    if (e.Broken) continue;
                    if (e.A.State != GooState.InStructure || e.B.State != GooState.InStructure) continue;
                    // Never treat balloon strings as "walkable" construction edges.
                    if (IsBalloonEdge(e)) continue;

                    float t;
                    PointF c = MathUtil.ClosestPointOnSegment(n.Position, e.A.Position, e.B.Position, out t);
                    float d2 = MathUtil.DistanceSq(n.Position, c);
                    if (d2 < bestD2)
                    {
                        bestD2 = d2;
                        bestEdge = e;
                        bestT = t;
                        bestP = c;
                    }
                }

                // If there are no edges (e.g. everything is breaking), fall back to nearest structure node.
                if (bestEdge == null || bestD2 == float.MaxValue)
                {
                    GooNode bestNode = null;
                    float bestNodeD2 = float.MaxValue;
                    for (int k = 0; k < World.Nodes.Count; k++)
                    {
                        var sn = World.Nodes[k];
                        if (sn == null) continue;
                        if (sn.State != GooState.InStructure) continue;
                        float d2 = MathUtil.DistanceSq(n.Position, sn.Position);
                        if (d2 < bestNodeD2) { bestNodeD2 = d2; bestNode = sn; }
                    }
                    if (bestNode == null || bestNodeD2 == float.MaxValue) continue;
                    bestP = bestNode.Position;
                    bestD2 = bestNodeD2;
                }

                float d = (float)Math.Sqrt(bestD2);
                if (d <= snapDist)
                {
                    // Prefer starting a proper run on a valid structure edge.
                    n.Position = bestP;
                    n.PreviousPosition = bestP;
                    n.RunsOnStructure = false;
                    n.CurrentEdge = null;
                    n.EdgeProgress = 0f;
                    n.HasRunTarget = false;

                    // 1) Try to start running on an existing edge.
                    if (TryStartRunOnStructure(n))
                        continue;

                    // 2) If there are no usable edges (e.g. an edge just got removed and we're below the structure),
                    // auto-attach to the nearest structure node(s) so the goo returns to the construction instead of hovering/falling.
                    if (TryAutoAttach(n))
                        continue;

                    // If for some reason there is still no valid edge, keep it glued to the nearest point.
                    n.Position = bestP;
                    n.PreviousPosition = bestP;
                    continue;
                }

                // Kinematic pull (no inertia): move toward nearest edge point.
                PointF dir = MathUtil.Normalize(MathUtil.Sub(bestP, n.Position));
                if (MathUtil.LengthSq(dir) < 1e-6f) continue;

                float step = pullSpeed * dt;
                if (step > d - snapDist)
                    step = Math.Max(0f, d - snapDist);

                PointF next = MathUtil.Add(n.Position, MathUtil.Mul(dir, step));
                next.X = Math.Max(n.Radius, Math.Min(next.X, ViewSize.Width - n.Radius));
                next.Y = Math.Max(n.Radius, Math.Min(next.Y, ViewSize.Height - n.Radius));

                n.Position = next;
                n.PreviousPosition = next;
            }
        }

        private bool IsStructureCloseToPoint(PointF p, float radius)
        {
            float r2 = radius * radius;

            // nodes
            for (int i = 0; i < World.Nodes.Count; i++)
            {
                var n = World.Nodes[i];
                if (n == null) continue;
                if (n.State != GooState.InStructure) continue;
                if (MathUtil.DistanceSq(p, n.Position) <= r2) return true;
            }

            // edges
            for (int i = 0; i < World.Joints.Count; i++)
            {
                var j = World.Joints[i];
                if (j == null) continue;
                if (j.Broken || j.Breaking) continue;
                if (j.A.State != GooState.InStructure || j.B.State != GooState.InStructure) continue;
                if (IsBalloonEdge(j)) continue;
                float t;
                var c = MathUtil.ClosestPointOnSegment(p, j.A.Position, j.B.Position, out t);
                if (MathUtil.DistanceSq(p, c) <= r2) return true;
            }

            return false;
        }

        private bool IsStructureCloseToHemisphereUnderPoint(PointF p, float radius)
        {
            float r2 = radius * radius;

            // nodes
            for (int i = 0; i < World.Nodes.Count; i++)
            {
                var n = World.Nodes[i];
                if (n == null) continue;
                if (n.State != GooState.InStructure) continue;
                if (n.Position.Y < p.Y) continue; // only under the opening
                if (MathUtil.DistanceSq(p, n.Position) <= r2) return true;
            }

            // edges
            for (int i = 0; i < World.Joints.Count; i++)
            {
                var j = World.Joints[i];
                if (j == null) continue;
                if (j.Broken || j.Breaking) continue;
                if (j.A.State != GooState.InStructure || j.B.State != GooState.InStructure) continue;
                if (IsBalloonEdge(j)) continue;
                float t;
                var c = MathUtil.ClosestPointOnSegment(p, j.A.Position, j.B.Position, out t);
                if (c.Y < p.Y) continue; // only under the opening
                if (MathUtil.DistanceSq(p, c) <= r2) return true;
            }

            return false;
        }

        private void ApplyPipeAttraction(PointF entrance, PipeGoal pipe, float dt)
        {
            float r = Math.Max(1f, pipe.AttractionRadius);
            float r2 = r * r;

            for (int i = 0; i < World.Nodes.Count; i++)
            {
                var n = World.Nodes[i];
                if (n == null) continue;
                if (n.State != GooState.InStructure) continue;
                if (n.Anchored) continue;
                if (n.Type == GooType.HeliumBalloon) continue;
                if (n.State == GooState.Sucked) continue;

                // hemisphere under the opening
                if (n.Position.Y < entrance.Y) continue;

                float d2 = MathUtil.DistanceSq(n.Position, entrance);
                if (d2 > r2) continue;

                float d = (float)Math.Sqrt(Math.Max(1e-6f, d2));
                float t = 1f - MathUtil.Clamp(d / r, 0f, 1f);

                PointF dir = MathUtil.Normalize(MathUtil.Sub(entrance, n.Position));
                if (MathUtil.LengthSq(dir) < 1e-6f) continue;

                // acceleration: stronger when closer, scaled by inverse mass to feel like a "force".
                float invMass = 1f / Math.Max(0.15f, n.Mass);
                float accel = pipe.AttractionStrength * (t * t) * invMass;
                accel = Math.Min(accel, 7500f);

                n.ExtraAcceleration = MathUtil.Add(n.ExtraAcceleration, MathUtil.Mul(dir, accel));
            }
        }

        private void ResolvePipeCollisions(PipeGoal pipe)
        {
            if (pipe == null) return;
            RectangleF r = pipe.Bounds;
            if (r.Width <= 1f || r.Height <= 1f) return;

            for (int i = 0; i < World.Nodes.Count; i++)
            {
                var n = World.Nodes[i];
                if (n == null) continue;
                if (n.State == GooState.Sucked) continue;
                if (Input.DraggingNode == n) continue; // dragging can move through; still blocked by suction zone
                if (n.Type == GooType.HeliumBalloon) continue; // balloons may float over the pipe

                if (ResolveCircleAgainstRect(n, r))
                {
                    // If it was a runner, detach so the kinematic edge-motion won't snap it back into the pipe.
                    if (n.RunsOnStructure)
                    {
                        n.RunsOnStructure = false;
                        n.CurrentEdge = null;
                        n.EdgeProgress = 0f;
                    }
                }
            }
        }

        private static bool ResolveCircleAgainstRect(GooNode n, RectangleF rect)
        {
            float cx = n.Position.X;
            float cy = n.Position.Y;
            float r = n.Radius;

            // Find closest point on rectangle to circle center.
            float qx = MathUtil.Clamp(cx, rect.Left, rect.Right);
            float qy = MathUtil.Clamp(cy, rect.Top, rect.Bottom);

            float dx = cx - qx;
            float dy = cy - qy;
            float d2 = dx * dx + dy * dy;

            // If center is inside rect, dx=dy=0. Choose minimal axis push-out.
            if (d2 < 1e-8f && rect.Contains(n.Position))
            {
                float leftPen = (cx - rect.Left);
                float rightPen = (rect.Right - cx);
                float topPen = (cy - rect.Top);
                float bottomPen = (rect.Bottom - cy);

                // Push out along the nearest side.
                float min = leftPen;
                int side = 0; // 0 left, 1 right, 2 top, 3 bottom
                if (rightPen < min) { min = rightPen; side = 1; }
                if (topPen < min) { min = topPen; side = 2; }
                if (bottomPen < min) { min = bottomPen; side = 3; }

                switch (side)
                {
                    case 0: cx = rect.Left - r; break;
                    case 1: cx = rect.Right + r; break;
                    case 2: cy = rect.Top - r; break;
                    case 3: cy = rect.Bottom + r; break;
                }

                n.Position = new PointF(cx, cy);
                n.PreviousPosition = n.Position;
                return true;
            }

            if (d2 >= r * r) return false;

            float d = (float)Math.Sqrt(Math.Max(1e-8f, d2));
            float inv = 1f / d;
            float nx = dx * inv;
            float ny = dy * inv;

            float pen = r - d;
            cx += nx * pen;
            cy += ny * pen;

            n.Position = new PointF(cx, cy);
            n.PreviousPosition = n.Position;
            return true;
        }

        private void ClampNodesToSideBounds()
        {
            float vw = ViewSize.Width;
            float vh = ViewSize.Height;
            if (vw <= 1f || vh <= 1f) return;

            RectangleF level = World.Terrain.Bounds;
            if (level.Width <= 1f || level.Height <= 1f) return;

            float playLeft = MathUtil.Clamp(level.Left, 0, vw);
            float playRight = MathUtil.Clamp(level.Right, 0, vw);

            for (int i = 0; i < World.Nodes.Count; i++)
            {
                var n = World.Nodes[i];
                if (n == null) continue;
                if (n.State == GooState.Sucked) continue;

                float minX = playLeft + n.Radius;
                float maxX = playRight - n.Radius;
                if (maxX <= minX) continue;

                float x = MathUtil.Clamp(n.Position.X, minX, maxX);
                if (Math.Abs(x - n.Position.X) > 1e-3f)
                {
                    n.Position = new PointF(x, n.Position.Y);
                    n.PreviousPosition = n.Position;
                }
            }
        }

        private void ApplyMouseDrag(GooNode node, PointF mouse, float dt)
        {
            if (node.State == GooState.Sucked) return;
            if (node.State == GooState.InStructure) return; // нельзя таскать конструкцию целиком
            // Balloons can be dragged anywhere; no "leash" to the construction.
            bool isBalloon = node.Type == GooType.HeliumBalloon;

            // Ограничиваем позицию мыши границами экрана
            mouse.X = Math.Max(0, Math.Min(mouse.X, ViewSize.Width));
            mouse.Y = Math.Max(0, Math.Min(mouse.Y, ViewSize.Height));

            // Big "leash" around the structure: distance is measured to the nearest NODE/EDGE,
            // so the allowed radius is the same at each end of a long construction.
            // If you try to drag too far from the structure, it slips off and returns.

            // hard avoid pipe suction zone (can't carry a goo into the pipe)
            if (Level != null)
            {
                PointF entrance = Level.Pipe.Entrance;
                float avoidR = Level.Pipe.SuctionRadius + 55f;
                float d = MathUtil.Distance(mouse, entrance);
                if (d < avoidR)
                {
                    PointF dir = MathUtil.Normalize(MathUtil.Sub(mouse, entrance));
                    if (MathUtil.LengthSq(dir) < 1e-6f) dir = new PointF(1f, 0f);
                    mouse = MathUtil.Add(entrance, MathUtil.Mul(dir, avoidR));
                }
            }

            float leash = 420f * Math.Min(World.ScaleX, World.ScaleY); // big but finite
            leash = Math.Max(220f, leash);

            // Distance to nearest structure node / edge
            float bestD2 = float.MaxValue;
            for (int i = 0; i < World.Nodes.Count; i++)
            {
                var sn = World.Nodes[i];
                if (sn == null) continue;
                if (sn.State != GooState.InStructure) continue;
                float d2 = MathUtil.DistanceSq(mouse, sn.Position);
                if (d2 < bestD2) bestD2 = d2;
            }
            for (int j = 0; j < World.Joints.Count; j++)
            {
                var edge = World.Joints[j];
                if (edge == null) continue;
                if (edge.Broken || edge.Breaking) continue;
                // only edges of structure
                if (edge.A.State != GooState.InStructure || edge.B.State != GooState.InStructure) continue;
                if (IsBalloonEdge(edge)) continue;
                float t;
                PointF c = MathUtil.ClosestPointOnSegment(mouse, edge.A.Position, edge.B.Position, out t);
                float d2 = MathUtil.DistanceSq(mouse, c);
                if (d2 < bestD2) bestD2 = d2;
            }

            if (bestD2 == float.MaxValue)
                bestD2 = 0f; // no structure? allow

            if (!isBalloon && bestD2 > leash * leash)
            {
                // slip off: return to structure run immediately
                ReturnDraggedToStructureRun(node, Input.DragReturnEdge, Input.DragReturnT, Input.DragHasReturnEdge);
                Input.DraggingNode = null;
                Input.HoverConnectTargets.Clear();
                Input.DragReturnEdge = null;
                Input.DragReturnT = 0f;
                Input.DragHasReturnEdge = false;
                return;
            }

            // Free гу должны легко перемещаться мышью: без инерции и разлёта
            node.RunsOnStructure = false;
            node.CurrentEdge = null;
            node.EdgeProgress = 0f;
            node.PatrolRadius = 0f; // отключаем "лужу" пока тащим

            node.Position = mouse;
            node.PreviousPosition = mouse;

            // Ограничиваем позицию гу границами экрана
            node.Position.X = Math.Max(node.Radius, Math.Min(node.Position.X, ViewSize.Width - node.Radius));
            node.Position.Y = Math.Max(node.Radius, Math.Min(node.Position.Y, ViewSize.Height - node.Radius));
            node.PreviousPosition = node.Position;
        }

        private void AutoRunFreeGooOnStructure()
        {
            if (Level == null) return;
            // Free goo should not remain "free-floating": always run on edges unless being dragged.

            for (int i = 0; i < World.Nodes.Count; i++)
            {
                var n = World.Nodes[i];
                if (n == null) continue;
                if (n.State != GooState.Free) continue;
                if (n == Input.DraggingNode) continue;
                if (n.State == GooState.Sucked) continue;
                if (n.Type == GooType.HeliumBalloon) continue;

                // вне лужи — не двигаемся по плоскости, только по ребрам
                if (!n.RunsOnStructure)
                {
                    TryStartRunOnStructure(n);
                }
            }
        }

        public GooNode FindNodeAt(PointF p, float radius)
        {
            float r2 = radius * radius;
            for (int i = World.Nodes.Count - 1; i >= 0; i--)
            {
                var n = World.Nodes[i];
                if (n.State == GooState.Sucked) continue;
                float d2 = MathUtil.DistanceSq(n.Position, p);
                if (d2 <= (n.Radius + radius) * (n.Radius + radius))
                    return n;
            }
            return null;
        }

        public bool TryPressButton(PointF p)
        {
            if (Level == null) return false;
            if (Level.Buttons == null || Level.Buttons.Count == 0) return false;

            for (int i = 0; i < Level.Buttons.Count; i++)
            {
                var b = Level.Buttons[i];
                if (b == null) continue;
                if (!b.HitTest(p)) continue;
                b.Pressed = !b.Pressed;
                return true;
            }
            return false;
        }

        public GooJoint FindNearestJoint(PointF p, float maxDist)
        {
            GooJoint best = null;
            float bestD2 = maxDist * maxDist;
            for (int i = 0; i < World.Joints.Count; i++)
            {
                var j = World.Joints[i];
                if (j == null) continue;
                // Only consider valid structure edges for running/attachment.
                if (j.Broken || j.Breaking) continue;
                if (j.A.State != GooState.InStructure || j.B.State != GooState.InStructure) continue;
                if (IsBalloonEdge(j)) continue;
                // distance to segment AB
                float t;
                var c = MathUtil.ClosestPointOnSegment(p, j.A.Position, j.B.Position, out t);
                float d2 = MathUtil.DistanceSq(p, c);
                if (d2 < bestD2)
                {
                    bestD2 = d2;
                    best = j;
                }
            }
            return best;
        }

        private static bool IsBalloonEdge(GooJoint j)
        {
            return j != null && (j.A.Type == GooType.HeliumBalloon || j.B.Type == GooType.HeliumBalloon);
        }

        public GooNode FindConnectTarget(GooNode dragged, float maxLen)
        {
            if (dragged == null) return null;
            if (!dragged.CanConnect) return null;

            GooNode best = null;
            float bestD = maxLen;

            for (int i = 0; i < World.Nodes.Count; i++)
            {
                var n = World.Nodes[i];
                if (n == dragged) continue;
                if (!n.CanConnect) continue;
                if (n.State == GooState.Sucked) continue;
                // Подключаемся только к уже готовой конструкции
                if (n.State != GooState.InStructure) continue;

                // must already be part of structure OR dragged itself is in pool: allow connection to any node
                float d = MathUtil.Distance(dragged.Position, n.Position);
                if (d < bestD)
                {
                    float maxPair = GetMaxPairConnectLength(dragged.Type, n.Type);
                    if (d <= Math.Min(maxLen, maxPair))
                    {
                        best = n;
                        bestD = d;
                    }
                }
            }
            return best;
        }

        private static float GetMaxPairConnectLength(GooType a, GooType b)
        {
            bool anyGreen = (a == GooType.GreenFlexible) || (b == GooType.GreenFlexible);
            bool anyRolling = (a == GooType.Rolling) || (b == GooType.Rolling);
            bool bothBlack = (a == GooType.BlackRigid) && (b == GooType.BlackRigid);
            bool anyGreenRigid = (a == GooType.GreenRigidStriped) || (b == GooType.GreenRigidStriped);
            bool anyBalloon = (a == GooType.HeliumBalloon) || (b == GooType.HeliumBalloon);

            // Balloon strings are intentionally longer.
            if (anyBalloon) return 260f;
            if (anyRolling) return 140f;
            // User request: increase max link length further by x1.2 (205 -> 246).
            if (anyGreenRigid) return 246f;
            if (bothBlack) return 190f;
            if (anyGreen) return 220f;
            return 200f;
        }

        public List<GooNode> FindConnectTargetsWithinRadius(GooNode dragged, float radius)
        {
            var res = new List<GooNode>();
            if (dragged == null) return res;
            if (!dragged.CanConnect) return res;

            float r = radius;

            for (int i = 0; i < World.Nodes.Count; i++)
            {
                var n = World.Nodes[i];
                if (n == null) continue;
                if (n == dragged) continue;
                if (n.State != GooState.InStructure) continue;
                if (n.State == GooState.Sucked) continue;
                if (!n.CanConnect) continue;

                float d = MathUtil.Distance(dragged.Position, n.Position);
                if (d > r) continue;
                float maxPair = GetMaxPairConnectLength(dragged.Type, n.Type);
                if (d > maxPair) continue;

                res.Add(n);
            }

            res.Sort((a, b) =>
            {
                float da = MathUtil.DistanceSq(dragged.Position, a.Position);
                float db = MathUtil.DistanceSq(dragged.Position, b.Position);
                return da.CompareTo(db);
            });
            return res;
        }

        public bool TryAutoAttach(GooNode dragged)
        {
            if (dragged == null) return false;
            // try attach to up to 2 nearby nodes (like WoG "snap in")
            int desired = dragged.Type == GooType.Rolling ? 1 : 2;
            int made = 0;

            for (int attempt = 0; attempt < desired; attempt++)
            {
                GooNode target = FindConnectTarget(dragged, AttachRadius);
                if (target == null) break;
                var j = World.Connect(dragged, target);
                if (j != null) made++;
                else break;
            }

            return made > 0;
        }

        public void DisconnectNode(GooNode node)
        {
            if (node == null || node.State != GooState.InStructure) return;

            // Разрываем все соединения узла
            for (int i = node.Connections.Count - 1; i >= 0; i--)
            {
                var j = node.Connections[i];
                if (j == null) continue;

                // Balloon strings should "snap" immediately when you pick up / move the balloon.
                if (node.Type == GooType.HeliumBalloon)
                    j.Broken = true;
                else
                    j.BeginBreak();
            }

            // Если у узла больше нет соединений, возвращаем его в состояние Free
            node.CurrentEdge = null;
            node.EdgeProgress = 0f;
            node.RunsOnStructure = false;
            node.State = GooState.Free; // сразу делаем свободным, чтобы можно было таскать
            node.PatrolRadius = 0f;
            node.Anchored = false;
        }

        public void BeginDragFromStructure(GooNode node)
        {
            if (node == null) return;
            if (node.State != GooState.InStructure) return;
            if (node.State == GooState.Sucked) return;

            // Отцепляем узел (с натяжкой ребер), чтобы его можно было таскать как Free
            DisconnectNode(node);
            node.RunsOnStructure = false;
            node.CurrentEdge = null;
            node.EdgeProgress = 0f;
            node.PreviousPosition = node.Position;
        }

        public bool TryStartRunOnStructure(GooNode node)
        {
            if (node == null) return false;
            if (node.State != GooState.Free) return false;
            // Balloons must never auto-snap to running on structure edges.
            if (node.Type == GooType.HeliumBalloon) return false;

            // Найдём ближайшее ребро конструкции
            float snapR = 45f * Math.Min(World.ScaleX, World.ScaleY);
            snapR = Math.Max(35f, snapR);
            GooJoint best = FindNearestJoint(node.Position, snapR);
            if (best == null) return false;

            float t;
            PointF c = MathUtil.ClosestPointOnSegment(node.Position, best.A.Position, best.B.Position, out t);

            node.RunsOnStructure = true;
            node.State = GooState.Free;
            node.CurrentEdge = best;
            node.EdgeProgress = t;
            node.MovingForward = true;
            node.Position = c;
            node.PreviousPosition = c;
            node.PatrolRadius = 0f;
            return true;
        }

        public bool TryRestoreToPuddle(GooNode node)
        {
            if (node == null) return false;
            if (Level == null) return false;
            if (node.State != GooState.Free) return false;

            var puddle = Level.GooPuddleBounds;
            if (puddle.Width <= 1f || puddle.Height <= 1f) return false;
            if (!puddle.Contains(node.Position)) return false;

            node.RunsOnStructure = false;
            node.CurrentEdge = null;
            node.EdgeProgress = 0f;

            node.PoolBounds = puddle;
            node.PoolCenter = new PointF(puddle.X + puddle.Width * 0.5f, puddle.Y + puddle.Height * 0.75f);
            node.PatrolRadius = 7f * Math.Min(World.ScaleX, World.ScaleY);
            node.PatrolSpeed = 0.55f;
            node.PatrolDirection = (node.Id % 2 == 0);

            // snap inside bounds
            node.Position = new PointF(
                MathUtil.Clamp(node.Position.X, puddle.Left + node.Radius, puddle.Right - node.Radius),
                MathUtil.Clamp(node.Position.Y, puddle.Top + node.Radius, puddle.Bottom - node.Radius)
            );
            node.PreviousPosition = node.Position;
            return true;
        }

        public bool TryPlaceDraggedAsStructure(GooNode dragged, List<GooNode> plannedTargets = null)
        {
            if (dragged == null) return false;
            if (dragged.State == GooState.Sucked) return false;

            // While placing, it's not a runner
            dragged.RunsOnStructure = false;
            dragged.CurrentEdge = null;
            dragged.EdgeProgress = 0f;
            dragged.PatrolRadius = 0f;

            // Attach radius: connect to ALL structure nodes in range (2-3 usually),
            // limited only by MaxConnections / CanConnect.
            var candidates = (plannedTargets != null && plannedTargets.Count > 0)
                ? new List<GooNode>(plannedTargets)
                : FindConnectTargetsWithinRadius(dragged, AttachRadius);
            if (candidates.Count == 0) return false;

            int made = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (!dragged.CanConnect) break;
                var target = candidates[i];
                if (target == null) continue;
                if (target.State != GooState.InStructure) continue;
                if (!target.CanConnect) continue;
                var j = World.Connect(dragged, target);
                if (j != null) made++;
            }

            return made > 0;
        }

        public void ReturnDraggedToStructureRun(GooNode node, GooJoint returnEdge, float returnT, bool hasReturn)
        {
            if (node == null) return;
            if (node.State == GooState.Sucked) return;
            // Balloons should remain free-floating (no forced return to structure).
            if (node.Type == GooType.HeliumBalloon)
            {
                node.State = GooState.Free;
                node.RunsOnStructure = false;
                node.CurrentEdge = null;
                node.EdgeProgress = 0f;
                node.PatrolRadius = 0f;
                return;
            }

            // Must not remain "free-floating": return back to edge running.
            node.State = GooState.Free;
            node.PatrolRadius = 0f;

            GooJoint edge = null;
            float t = 0f;

            if (hasReturn && returnEdge != null && !returnEdge.Broken && !returnEdge.Breaking)
            {
                edge = returnEdge;
                t = MathUtil.Clamp(returnT, 0f, 1f);
            }
            else
            {
                // fallback: start running on nearest existing edge
                if (!TryStartRunOnStructure(node))
                    return;
                return;
            }

            node.RunsOnStructure = true;
            node.CurrentEdge = edge;
            node.EdgeProgress = t;
            node.MovingForward = true;

            // snap to segment point
            PointF a = edge.A.Position;
            PointF b = edge.B.Position;
            PointF p = new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
            node.Position = p;
            node.PreviousPosition = p;
        }
    }

    internal sealed class InputState
    {
        public PointF MouseWorld;
        public PointF MouseScreen;
        public GooNode DraggingNode;
        public List<GooNode> HoverConnectTargets = new List<GooNode>(4);

        // When dragging a runner-goo, if not placed as structure, return it back to its edge.
        public GooJoint DragReturnEdge;
        public float DragReturnT;
        public bool DragHasReturnEdge;
    }
}
