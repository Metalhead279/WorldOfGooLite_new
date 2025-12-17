using System;
using System.Drawing;
using WorldOfGooLite.Util;
using WorldOfGooLite.Physics;

namespace WorldOfGooLite.Game
{
    public static class Levels
    {
        public static Level[] All => new[]
        {
            Level1_Tutorial(),
            Level2_Bridge(),
            Level3_Tower(),
            Level4_WindAndMotion(),
            Level5_Puzzle()
        };

        private static Level Level1_Tutorial()
        {
            var lvl = new Level();
            lvl.Index = 1;
            lvl.Name = "";

            lvl.BuildWorld = (w) =>
            {
                lvl.MaskPolygon.Clear();
                // Ground with a "puddle pit" (deepening) on the left
                // Base ground level: y=650. Pit bottom: y=700.
                w.AddSolidTerrain(new PointF(60, 650), new PointF(140, 650));
                w.AddSolidTerrain(new PointF(140, 650), new PointF(180, 700));
                w.AddSolidTerrain(new PointF(180, 700), new PointF(360, 700));
                w.AddSolidTerrain(new PointF(360, 700), new PointF(400, 650));
                w.AddSolidTerrain(new PointF(400, 650), new PointF(1220, 650));
                // Extend side boundaries to the very top of the screen.
                w.AddSolidTerrain(new PointF(60, 650), new PointF(60, 0));
                w.AddSolidTerrain(new PointF(1220, 650), new PointF(1220, 0));
                w.Terrain.BuildBounds();

                // Level mask (playable area) polygon in base coordinates.
                lvl.MaskPolygon.Add(new PointF(60, 0));
                lvl.MaskPolygon.Add(new PointF(60, 650));
                lvl.MaskPolygon.Add(new PointF(140, 650));
                lvl.MaskPolygon.Add(new PointF(180, 700));
                lvl.MaskPolygon.Add(new PointF(360, 700));
                lvl.MaskPolygon.Add(new PointF(400, 650));
                lvl.MaskPolygon.Add(new PointF(1220, 650));
                lvl.MaskPolygon.Add(new PointF(1220, 0));

                // pipe hangs from ceiling (3x narrower, 2x longer)
                lvl.Pipe.Bounds = new RectangleF(1010, 10, 30, 340);
                lvl.Pipe.Reset(target: 6);

                // starter anchors INSIDE the puddle (already connected)
                var a = w.Spawn(GooType.BlackRigid, new PointF(220, 688));
                var b = w.Spawn(GooType.BlackRigid, new PointF(300, 688));
                a.State = GooState.InStructure;
                b.State = GooState.InStructure;
                a.WasInStructure = true;
                b.WasInStructure = true;
                a.Anchored = true; a.AnchorPosition = a.Position;
                b.Anchored = true; b.AnchorPosition = b.Position;
                w.Connect(a, b);

                // pool
                lvl.GooPool.Clear();
                // total goo (including 2 anchored) should be ~18 => pool gives 16
                for (int i = 0; i < 12; i++)
                    lvl.GooPool.Add((GooType.BlackRigid, new PointF(178 + i * 18, 682)));
                for (int i = 0; i < 4; i++)
                    lvl.GooPool.Add((GooType.GreenFlexible, new PointF(190 + i * 26, 668)));
            };

            return lvl;
        }

        private static Level Level2_Bridge()
        {
            var lvl = new Level();
            lvl.Index = 2;
            lvl.Name = "";

            lvl.BuildWorld = (w) =>
            {
                lvl.MaskPolygon.Clear();
                // Left ground with puddle pit
                w.AddSolidTerrain(new PointF(60, 650), new PointF(140, 650));
                w.AddSolidTerrain(new PointF(140, 650), new PointF(180, 700));
                w.AddSolidTerrain(new PointF(180, 700), new PointF(360, 700));
                w.AddSolidTerrain(new PointF(360, 700), new PointF(400, 650));
                w.AddSolidTerrain(new PointF(400, 650), new PointF(460, 650));
                w.AddSolidTerrain(new PointF(820, 650), new PointF(1220, 650));

                // side walls
                // Extend side boundaries to the very top of the screen.
                w.AddSolidTerrain(new PointF(60, 650), new PointF(60, 0));
                w.AddSolidTerrain(new PointF(1220, 650), new PointF(1220, 0));

                // Middle chasm boundaries: vertical "cliffs" downwards (do NOT fill the chasm visually).
                // These give the gap visible/solid edges while keeping the gap itself open.
                w.AddSolidTerrain(new PointF(460, 650), new PointF(460, 760));
                w.AddSolidTerrain(new PointF(820, 650), new PointF(820, 760));

                // a sloped bumper
                w.AddSolidTerrain(new PointF(820, 650), new PointF(900, 600));
                w.Terrain.BuildBounds();

                // Level mask polygon: keep the middle chasm as "inside" (not black).
                // We close the contour through the bottom edge of the screen to prevent the outside mask from leaking in.
                lvl.MaskPolygon.Add(new PointF(60, 0));
                lvl.MaskPolygon.Add(new PointF(60, 650));
                lvl.MaskPolygon.Add(new PointF(140, 650));
                lvl.MaskPolygon.Add(new PointF(180, 700));
                lvl.MaskPolygon.Add(new PointF(360, 700));
                lvl.MaskPolygon.Add(new PointF(400, 650));
                lvl.MaskPolygon.Add(new PointF(460, 650));
                lvl.MaskPolygon.Add(new PointF(460, 720));
                lvl.MaskPolygon.Add(new PointF(820, 720));
                lvl.MaskPolygon.Add(new PointF(820, 650));
                lvl.MaskPolygon.Add(new PointF(1220, 650));
                lvl.MaskPolygon.Add(new PointF(1220, 0));

                // pipe hangs from ceiling (3x narrower, 2x longer)
                lvl.Pipe.Bounds = new RectangleF(1073.3334f, 10, 33.333332f, 360);
                lvl.Pipe.Reset(target: 10);

                // anchors
                // start anchors in puddle
                var leftA = w.Spawn(GooType.GreenRigidStriped, new PointF(220, 688));
                var leftB = w.Spawn(GooType.GreenRigidStriped, new PointF(300, 688));
                leftA.State = leftB.State = GooState.InStructure;
                leftA.WasInStructure = true;
                leftB.WasInStructure = true;
                leftA.Anchored = true; leftA.AnchorPosition = leftA.Position;
                leftB.Anchored = true; leftB.AnchorPosition = leftB.Position;
                w.Connect(leftA, leftB);

                lvl.GooPool.Clear();
                // More goo for a stable bridge (this level is otherwise too punishing).
                for (int i = 0; i < 16; i++)
                    lvl.GooPool.Add((GooType.GreenRigidStriped, new PointF(175 + i * 14, 682)));
                // User request: ALL goo in level 2 must be green.
                for (int i = 0; i < 10; i++)
                    lvl.GooPool.Add((GooType.GreenRigidStriped, new PointF(180 + i * 16, 668)));
                for (int i = 0; i < 2; i++)
                    lvl.GooPool.Add((GooType.GreenRigidStriped, new PointF(210 + i * 28, 655)));
            };

            return lvl;
        }

        private static Level Level3_Tower()
        {
            var lvl = new Level();
            lvl.Index = 3;
            lvl.Name = "";

            lvl.BuildWorld = (w) =>
            {
                lvl.MaskPolygon.Clear();
                // Ground with puddle pit on the left
                w.AddSolidTerrain(new PointF(60, 650), new PointF(140, 650));
                w.AddSolidTerrain(new PointF(140, 650), new PointF(180, 700));
                w.AddSolidTerrain(new PointF(180, 700), new PointF(360, 700));
                w.AddSolidTerrain(new PointF(360, 700), new PointF(400, 650));
                w.AddSolidTerrain(new PointF(400, 650), new PointF(1220, 650));
                // Extend side boundaries to the very top of the screen.
                w.AddSolidTerrain(new PointF(60, 650), new PointF(60, 0));
                w.AddSolidTerrain(new PointF(1220, 650), new PointF(1220, 0));

                // Small mid-screen platform for the balloon bundle.
                // (A separate ledge so balloons start "on a platform" rather than from the ground.)
                w.AddSolidTerrain(new PointF(560, 430), new PointF(720, 430));
                w.Terrain.BuildBounds();

                // Level mask (playable area) polygon in base coordinates.
                lvl.MaskPolygon.Add(new PointF(60, 0));
                lvl.MaskPolygon.Add(new PointF(60, 650));
                lvl.MaskPolygon.Add(new PointF(140, 650));
                lvl.MaskPolygon.Add(new PointF(180, 700));
                lvl.MaskPolygon.Add(new PointF(360, 700));
                lvl.MaskPolygon.Add(new PointF(400, 650));
                lvl.MaskPolygon.Add(new PointF(1220, 650));
                lvl.MaskPolygon.Add(new PointF(1220, 0));

                // Pipe: placed higher and more to the right so it can't be reached by building from the ground.
                // (Requires lifting the structure.)
                lvl.Pipe.Bounds = new RectangleF(1120, 40, 30, 180);
                lvl.Pipe.Reset(target: 5);

                // start anchors in puddle
                var baseA = w.Spawn(GooType.BlackRigid, new PointF(220, 688));
                var baseB = w.Spawn(GooType.BlackRigid, new PointF(300, 688));
                baseA.State = baseB.State = GooState.InStructure;
                baseA.WasInStructure = true;
                baseB.WasInStructure = true;
                baseA.Anchored = true; baseA.AnchorPosition = baseA.Position;
                baseB.Anchored = true; baseB.AnchorPosition = baseB.Position;
                w.Connect(baseA, baseB);

                lvl.GooPool.Clear();
                // Player starting goo: 7 total (reduced by 5 as requested).
                for (int i = 0; i < 7; i++)
                    lvl.GooPool.Add((GooType.BlackRigid, new PointF(190 + i * 18, 682)));

                // Helium balloons (new goo type): bottom-right, tethered to the ground by strings.
                // They can be picked up and connected (but only one connection).
                float groundY = 430f; // platform Y
                float tetherLen = 110f; // 2x shorter string to ground
                float tetherLenScaled = tetherLen * Math.Min(w.ScaleX, w.ScaleY);
                // Spawn them from the same ground point so they look like a balloon bundle.
                PointF bundleAnchor = new PointF(640, groundY); // centered on the platform
                PointF bundleAnchorScaled = w.ScalePoint(bundleAnchor);

                const int balloonCount = 5;
                for (int bi = 0; bi < balloonCount; bi++)
                {
                    // Small offsets so they don't fully overlap visually, but share the same anchor point.
                    float ox = (bi - (balloonCount - 1) * 0.5f) * 10f;
                    float oy = 70f + bi * 4f; // keep within tether length (will clamp if needed)

                    var balloon = w.Spawn(GooType.HeliumBalloon, new PointF(bundleAnchor.X + ox, bundleAnchor.Y - oy));
                    // Start as free object (no puddle patrol), kept by tether + buoyancy.
                    balloon.State = GooState.Free;
                    balloon.PatrolRadius = 0f;
                    // Register tether in scaled coordinates (Spawn/AddSolidTerrain already scale inputs).
                    // Tuned so ~5 balloons can lift a moderate structure (~10 goo).
                    // Slightly less powerful than before.
                    w.Balloons.Register(balloon, bundleAnchorScaled, tetherLenScaled, capacityMass: 2.6f, selfBuoyancyG: 2.0f);
                }
            };

            return lvl;
        }

        private static Level Level4_WindAndMotion()
        {
            var lvl = new Level();
            lvl.Index = 4;
            lvl.Name = "";

            lvl.BuildWorld = (w) =>
            {
                lvl.MaskPolygon.Clear();
                lvl.DynamicUpdate = null;

                // Centered pit/puddle.
                // Base ground level: y=650. Pit bottom: y=700.
                float groundY = 650f;
                float pitBottomY = 690f; // smaller pit
                float pitCenterX = 640f;
                // Narrower space between walls / pit opening.
                float pitTopHalfW = 70f;
                float pitBottomHalfW = 30f;

                float pitLeftTopX = pitCenterX - pitTopHalfW;
                float pitRightTopX = pitCenterX + pitTopHalfW;
                float pitLeftBottomX = pitCenterX - pitBottomHalfW;
                float pitRightBottomX = pitCenterX + pitBottomHalfW;

                w.AddSolidTerrain(new PointF(60, groundY), new PointF(pitLeftTopX, groundY));
                w.AddSolidTerrain(new PointF(pitLeftTopX, groundY), new PointF(pitLeftBottomX, pitBottomY));
                w.AddSolidTerrain(new PointF(pitLeftBottomX, pitBottomY), new PointF(pitRightBottomX, pitBottomY));
                w.AddSolidTerrain(new PointF(pitRightBottomX, pitBottomY), new PointF(pitRightTopX, groundY));
                w.AddSolidTerrain(new PointF(pitRightTopX, groundY), new PointF(1220, groundY));

                // Two side walls slanted outward (~110° look).
                // Placed close to the pit (right next to the puddle).
                // Make the angle ~10° wider (more outward tilt), while keeping the bottom close to the pit.
                // Even steeper outward tilt.
                // Extend these slanted walls to the very top of the screen (Y=0) while preserving the slope.
                {
                    float topY = 0f;
                    PointF bl = new PointF(pitLeftTopX - 1f, groundY);
                    PointF tl = new PointF(pitLeftTopX - 130f, 80f);
                    float tL = (topY - bl.Y) / (tl.Y - bl.Y);
                    PointF tl2 = new PointF(bl.X + (tl.X - bl.X) * tL, topY);
                    w.AddSolidTerrain(bl, tl2);

                    PointF br = new PointF(pitRightTopX + 1f, groundY);
                    PointF tr = new PointF(pitRightTopX + 130f, 80f);
                    float tR = (topY - br.Y) / (tr.Y - br.Y);
                    PointF tr2 = new PointF(br.X + (tr.X - br.X) * tR, topY);
                    w.AddSolidTerrain(br, tr2);

                    // Level mask polygon: playable area is between the two slanted walls + pit/ground.
                    lvl.MaskPolygon.Add(new PointF(tl2.X, 0));
                    lvl.MaskPolygon.Add(bl);
                    lvl.MaskPolygon.Add(new PointF(pitLeftTopX, groundY));
                    lvl.MaskPolygon.Add(new PointF(pitLeftBottomX, pitBottomY));
                    lvl.MaskPolygon.Add(new PointF(pitRightBottomX, pitBottomY));
                    lvl.MaskPolygon.Add(new PointF(pitRightTopX, groundY));
                    lvl.MaskPolygon.Add(br);
                    lvl.MaskPolygon.Add(new PointF(tr2.X, 0));
                }
                w.Terrain.BuildBounds();

                // Pipe centered above the pit, very high.
                float pipeW = 30f;
                // Raise the bottom end a bit by shortening the pipe.
                // Raise the bottom end close to the top edge by shortening the pipe a lot.
                // Slightly lower than before.
                // User request: lift the pipe up by ~1/3 of its length (keep length, shift up).
                lvl.Pipe.Bounds = new RectangleF(pitCenterX - pipeW * 0.5f, 4f, pipeW, 48f);
                lvl.Pipe.Reset(target: 6);

                // starter anchors INSIDE the puddle (already connected)
                var a = w.Spawn(GooType.GreenRigidStriped, new PointF(pitCenterX - 22f, pitBottomY - 12f));
                var b = w.Spawn(GooType.GreenRigidStriped, new PointF(pitCenterX + 22f, pitBottomY - 12f));
                a.State = GooState.InStructure;
                b.State = GooState.InStructure;
                a.WasInStructure = true;
                b.WasInStructure = true;
                a.Anchored = true; a.AnchorPosition = a.Position;
                b.Anchored = true; b.AnchorPosition = b.Position;
                w.Connect(a, b);

                // pool
                lvl.GooPool.Clear();
                // Replace all goo in level 4 with the new green rigid type.
                // User request: give the player 1 less goo.
                // User request: give the player one more less goo.
                // User request: reduce by 2 more.
                for (int i = 0; i < 12; i++)
                    lvl.GooPool.Add((GooType.GreenRigidStriped, new PointF(pitCenterX - 95f + i * 18f, pitBottomY - 18f)));
            };

            return lvl;
        }

        private static Level Level5_Puzzle()
        {
            var lvl = new Level();
            lvl.Index = 5;
            lvl.Name = "";

            lvl.BuildWorld = (w) =>
            {
                lvl.MaskPolygon.Clear();
                // Level 5: smaller puddle, right wall with a button, and a moving platform above the puddle.

                float groundY = 650f;
                float pitBottomY = 690f; // smaller pit

                // Smaller pit/puddle (left side)
                float pitTopLeftX = 150f;   // shifted a bit to the left
                float pitTopRightX = 310f;
                float pitBottomLeftX = 175f;
                float pitBottomRightX = 285f;

                w.AddSolidTerrain(new PointF(60, groundY), new PointF(pitTopLeftX, groundY));
                w.AddSolidTerrain(new PointF(pitTopLeftX, groundY), new PointF(pitBottomLeftX, pitBottomY));
                w.AddSolidTerrain(new PointF(pitBottomLeftX, pitBottomY), new PointF(pitBottomRightX, pitBottomY));
                w.AddSolidTerrain(new PointF(pitBottomRightX, pitBottomY), new PointF(pitTopRightX, groundY));
                w.AddSolidTerrain(new PointF(pitTopRightX, groundY), new PointF(1220, groundY));
                // Extend side boundaries to the very top of the screen.
                w.AddSolidTerrain(new PointF(60, groundY), new PointF(60, 0));
                w.AddSolidTerrain(new PointF(1220, groundY), new PointF(1220, 0));

                // Level mask polygon (outer boundary only; internal walls/platforms are ignored).
                lvl.MaskPolygon.Add(new PointF(60, 0));
                lvl.MaskPolygon.Add(new PointF(60, groundY));
                lvl.MaskPolygon.Add(new PointF(pitTopLeftX, groundY));
                lvl.MaskPolygon.Add(new PointF(pitBottomLeftX, pitBottomY));
                lvl.MaskPolygon.Add(new PointF(pitBottomRightX, pitBottomY));
                lvl.MaskPolygon.Add(new PointF(pitTopRightX, groundY));
                lvl.MaskPolygon.Add(new PointF(1220, groundY));
                lvl.MaskPolygon.Add(new PointF(1220, 0));

                // Moving platform above the puddle region.
                float platformY = 270f;

                // Thick vertical wall to the right of the puddle.
                // Wall #1: from ground up to the platform height.
                float wallX = pitTopRightX + 90f; // closer to the puddle
                float wallTopY = platformY;
                float wallTh = 26f;
                float wallX2 = wallX + wallTh;
                // Wall rectangle (two vertical segments + top + bottom)
                w.AddSolidTerrain(new PointF(wallX, groundY), new PointF(wallX, wallTopY));
                w.AddSolidTerrain(new PointF(wallX2, groundY), new PointF(wallX2, wallTopY));
                w.AddSolidTerrain(new PointF(wallX, wallTopY), new PointF(wallX2, wallTopY));
                w.AddSolidTerrain(new PointF(wallX, groundY), new PointF(wallX2, groundY));

                // Wall #2: same thickness, same offset to the right; reaches the top edge,
                // with a hole/opening at the bottom (gap under the wall).
                float wallGap = wallX - pitTopRightX; // "same distance"
                float wall2X = wallX2 + wallGap;
                float wall2X2 = wall2X + wallTh;
                float wall2TopY = 0f; // to the top of the screen
                float holeH = 140f;   // opening at the bottom
                float wall2BottomY = groundY - holeH;
                w.AddSolidTerrain(new PointF(wall2X, wall2BottomY), new PointF(wall2X, wall2TopY));
                w.AddSolidTerrain(new PointF(wall2X2, wall2BottomY), new PointF(wall2X2, wall2TopY));
                w.AddSolidTerrain(new PointF(wall2X, wall2TopY), new PointF(wall2X2, wall2TopY));

                // Closed: fully blocks the top space from the left boundary up to the wall.
                float platformClosedLeftX = 60f;
                float platformClosedRightX = wallX2 + 2f; // slight overlap so there is no visible gap
                float platformLen = platformClosedRightX - platformClosedLeftX;
                // Platform no longer moves: when button is pressed it simply disappears.

                int platformSegIndex = -1;
                w.AddSolidTerrain(new PointF(platformClosedLeftX, platformY), new PointF(platformClosedRightX, platformY));
                int platformFallbackIndex = w.Terrain.Segments.Count - 1;

                // Button on the wall (clickable)
                lvl.Buttons.Clear();
                var buttonPlatform = new WallButton(new RectangleF(wallX + wallTh * 0.5f - 10f, 360f, 20f, 20f));
                // NOTE: buttonGates will be moved to wall #3 once wall3X is known (see below).
                var buttonGates = new WallButton(new RectangleF(wallX + wallTh * 0.5f - 10f, 395f, 20f, 20f));
                lvl.Buttons.Add(buttonPlatform);
                lvl.Buttons.Add(buttonGates);

                // Solid fills for walls (visual-only).
                lvl.SolidBlocks.Clear();
                lvl.SolidBlocks.Add(new RectangleF(wallX, wallTopY, wallTh, groundY - wallTopY));          // wall #1 (bottom)
                lvl.SolidBlocks.Add(new RectangleF(wall2X, wall2TopY, wallTh, wall2BottomY - wall2TopY));  // wall #2 (top, with bottom hole)

                // Add 4 more walls to the right at the same spacing, alternating bottom/top.
                float prevRight = wall2X2;
                float wall3X = 0f, wall3X2 = 0f;
                float wall4X = 0f, wall4X2 = 0f;
                float wall5X = 0f, wall5X2 = 0f;
                for (int wi = 0; wi < 4; wi++)
                {
                    bool isBottom = (wi % 2 == 0); // bottom, top, bottom, top
                    float wx = prevRight + wallGap;
                    float wx2 = wx + wallTh;

                    if (isBottom)
                    {
                        // bottom wall up to platform
                        w.AddSolidTerrain(new PointF(wx, groundY), new PointF(wx, wallTopY));
                        w.AddSolidTerrain(new PointF(wx2, groundY), new PointF(wx2, wallTopY));
                        w.AddSolidTerrain(new PointF(wx, wallTopY), new PointF(wx2, wallTopY));
                        w.AddSolidTerrain(new PointF(wx, groundY), new PointF(wx2, groundY));
                        lvl.SolidBlocks.Add(new RectangleF(wx, wallTopY, wallTh, groundY - wallTopY));
                    }
                    else
                    {
                        // top wall with bottom hole
                        w.AddSolidTerrain(new PointF(wx, wall2BottomY), new PointF(wx, wall2TopY));
                        w.AddSolidTerrain(new PointF(wx2, wall2BottomY), new PointF(wx2, wall2TopY));
                        w.AddSolidTerrain(new PointF(wx, wall2TopY), new PointF(wx2, wall2TopY));
                        lvl.SolidBlocks.Add(new RectangleF(wx, wall2TopY, wallTh, wall2BottomY - wall2TopY));
                    }

                    prevRight = wx2;

                    // remember first 3 new walls for gate passages (between 2-3, 3-4, 4-5)
                    if (wi == 0) { wall3X = wx; wall3X2 = wx2; }
                    if (wi == 1) { wall4X = wx; wall4X2 = wx2; }
                    if (wi == 2) { wall5X = wx; wall5X2 = wx2; }
                }

                // Move the "gates" (small platforms/partitions) toggle button to wall #3.
                if (wall3X > 1f)
                    buttonGates.Bounds = new RectangleF(wall3X + wallTh * 0.5f - 10f, 395f, 20f, 20f);

                // After all terrain segments are created, update bounds.
                w.Terrain.BuildBounds();

                // Pipe: move to the middle of the LAST space between the last wall and the right edge.
                float pipeW = 30f;
                float lastWallRight = prevRight;
                float rightEdge = 1220f;
                float centerX = (lastWallRight + rightEdge) * 0.5f;
                lvl.Pipe.Bounds = new RectangleF(centerX - pipeW * 0.5f, 10f, pipeW, 340f);
                lvl.Pipe.Reset(target: 6);

                // Resolve platform segment index robustly (avoid moving a wall segment by mistake).
                // Segments are already scaled when added (via AddSolidTerrain).
                float yS = platformY * w.ScaleY;
                float x0S = platformClosedLeftX * w.ScaleX;
                float x1S = platformClosedRightX * w.ScaleX;
                float bestScore = float.MaxValue;
                const float yEps = 1.5f;
                for (int si = 0; si < w.Terrain.Segments.Count; si++)
                {
                    var seg = w.Terrain.Segments[si];
                    if (!seg.Solid) continue;
                    if (Math.Abs(seg.A.Y - yS) > yEps || Math.Abs(seg.B.Y - yS) > yEps) continue;
                    float sx0 = Math.Min(seg.A.X, seg.B.X);
                    float sx1 = Math.Max(seg.A.X, seg.B.X);
                    float score = Math.Abs(sx0 - x0S) + Math.Abs(sx1 - x1S);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        platformSegIndex = si;
                    }
                }
                if (platformSegIndex < 0) platformSegIndex = platformFallbackIndex;

                float prevTime = 0f;

                // Gate partitions (3 passages: between walls 2-3, 3-4, 4-5; each has 3 partitions: top/mid/bottom).
                // They are toggled by the second button (two states described by the user).
                int[] gateSegIdx = new int[9]; // [pass*3 + slot]
                for (int i = 0; i < gateSegIdx.Length; i++) gateSegIdx[i] = -1;

                float gapPad = 3f;
                // User request:
                // - bottom partitions at the lower edge of walls 2 and 4 (i.e. wall2BottomY)
                // - top partitions at the upper edge of wall 3 (i.e. platformY / wallTopY)
                // - middle partitions exactly centered between them
                float yTop = wallTopY;
                float yBot = wall2BottomY;
                float yMid = (yTop + yBot) * 0.5f;

                // helper to add 3 horizontal partitions in a passage, returning their indices
                int AddGate(int baseIndex, float leftX, float rightX)
                {
                    float x0 = leftX + gapPad;
                    float x1 = rightX - gapPad;
                    int idx0 = w.Terrain.Segments.Count;
                    w.AddSolidTerrain(new PointF(x0, yTop), new PointF(x1, yTop));
                    int idx1 = w.Terrain.Segments.Count;
                    w.AddSolidTerrain(new PointF(x0, yMid), new PointF(x1, yMid));
                    int idx2 = w.Terrain.Segments.Count;
                    w.AddSolidTerrain(new PointF(x0, yBot), new PointF(x1, yBot));
                    gateSegIdx[baseIndex + 0] = idx0;
                    gateSegIdx[baseIndex + 1] = idx1;
                    gateSegIdx[baseIndex + 2] = idx2;
                    return baseIndex + 3;
                }

                int nextBase = 0;
                // passage 1: between wall #2 (right edge wall2X2) and wall #3 (left edge wall3X)
                nextBase = AddGate(nextBase, wall2X2, wall3X);
                // passage 2: between wall #3 (right edge wall3X2) and wall #4 (left edge wall4X)
                nextBase = AddGate(nextBase, wall3X2, wall4X);
                // passage 3: between wall #4 (right edge wall4X2) and wall #5 (left edge wall5X)
                AddGate(nextBase, wall4X2, wall5X);

                lvl.DynamicUpdate = (world, time) =>
                {
                    float dt = time - prevTime;
                    if (dt < 0f || dt > 0.25f) dt = 0.016f;
                    prevTime = time;

                    // Platform: disappear when button is pressed.
                    if (platformSegIndex >= 0 && platformSegIndex < world.Terrain.Segments.Count)
                    {
                        var ps = world.Terrain.Segments[platformSegIndex];
                        ps.Solid = !buttonPlatform.Pressed;
                        world.Terrain.Segments[platformSegIndex] = ps;
                    }

                    // Toggle gate partitions by buttonGates (two states).
                    // State 1:
                    // - passage1: top+bottom
                    // - passage2: middle
                    // - passage3: top+bottom
                    // State 2:
                    // - passage1: middle
                    // - passage2: top+bottom
                    // - passage3: middle
                    bool s2 = buttonGates.Pressed;
                    for (int gi = 0; gi < gateSegIdx.Length; gi++)
                    {
                        int segI = gateSegIdx[gi];
                        if (segI < 0 || segI >= world.Terrain.Segments.Count) continue;
                        int pass = gi / 3;  // 0..2
                        int slot = gi % 3;  // 0 top, 1 mid, 2 bot

                        bool active;
                        if (!s2)
                        {
                            active = (pass == 0 && (slot == 0 || slot == 2)) ||
                                     (pass == 1 && slot == 1) ||
                                     (pass == 2 && (slot == 0 || slot == 2));
                        }
                        else
                        {
                            active = (pass == 0 && slot == 1) ||
                                     (pass == 1 && (slot == 0 || slot == 2)) ||
                                     (pass == 2 && slot == 1);
                        }

                        var seg = world.Terrain.Segments[segI];
                        seg.Solid = active;
                        world.Terrain.Segments[segI] = seg;
                    }
                };

                // starter anchors INSIDE the puddle (already connected)
                var a = w.Spawn(GooType.BlackRigid, new PointF((pitBottomLeftX + pitBottomRightX) * 0.5f - 14f, pitBottomY - 10f));
                var b = w.Spawn(GooType.BlackRigid, new PointF((pitBottomLeftX + pitBottomRightX) * 0.5f + 14f, pitBottomY - 10f));
                a.State = GooState.InStructure;
                b.State = GooState.InStructure;
                a.WasInStructure = true;
                b.WasInStructure = true;
                a.Anchored = true; a.AnchorPosition = a.Position;
                b.Anchored = true; b.AnchorPosition = b.Position;
                w.Connect(a, b);

                // pool: keep it tighter so puddle bounds are smaller
                lvl.GooPool.Clear();
                for (int i = 0; i < 10; i++)
                    lvl.GooPool.Add((GooType.BlackRigid, new PointF(pitBottomLeftX + 6f + i * 10f, pitBottomY - 12f)));
                for (int i = 0; i < 4; i++)
                    lvl.GooPool.Add((GooType.GreenFlexible, new PointF(pitBottomLeftX + 10f + i * 16f, pitBottomY - 28f)));

                // Balloon bundle (3) to the right of the puddle.
                PointF bundleAnchor = new PointF(pitTopRightX + 55f, groundY);
                PointF bundleAnchorScaled = w.ScalePoint(bundleAnchor);
                float tetherLen = 90f;
                float tetherLenScaled = tetherLen * Math.Min(w.ScaleX, w.ScaleY);
                const int balloonCount = 3;
                for (int bi = 0; bi < balloonCount; bi++)
                {
                    float ox = (bi - (balloonCount - 1) * 0.5f) * 10f;
                    float oy = 70f + bi * 6f;
                    var balloon = w.Spawn(GooType.HeliumBalloon, new PointF(bundleAnchor.X + ox, bundleAnchor.Y - oy));
                    balloon.State = GooState.Free;
                    balloon.PatrolRadius = 0f;
                    w.Balloons.Register(balloon, bundleAnchorScaled, tetherLenScaled, capacityMass: 2.2f, selfBuoyancyG: 1.9f);
                }
            };

            return lvl;
        }
    }
}
