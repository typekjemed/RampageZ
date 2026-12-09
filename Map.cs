using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace ZombieSurvival
{
    /*
     * MAP LAYOUT (top view, north = -Z). One building with three floors' worth of space, inside a zombie yard.
     *
     *   area 6 NW depot   | area 7 REACTOR   | area 8 NE hangar
     *   area 3 W offices  | area 4 CENTRE    | area 5 E labs
     *   area 0 SW storage | area 1 START     | area 2 SE garage
     *
     * GROUND FLOOR: you start in area 1. Doors with a price are bought with points (F).
     * Stairs in area 3 (west offices) lead to the UPPER FLOOR, which has the same room layout with open doorways.
     * The generator stands in a random upper-floor room each game. Switching it on opens all electric doors,
     * including the one in front of the stairs to the ROOF (north, area 7). The helicopter waits on the roof.
     */
    public partial class ZombieGame
    {
        const float WallH = 4.5f;
        const float F1 = 4.9f, F2 = 9.8f;     // walkable heights of the upper floor and the roof
        const int BoxCost = 950;

        static readonly float[] LayerY = { 0f, F1, F2 };
        static readonly float[] RX0 = { -32, -14, 14, -32, -14, 14, -32, -14, 14 };
        static readonly float[] RX1 = { -14, 14, 32, -14, 14, 32, -14, 14, 32 };
        static readonly float[] RZ0 = { 10, 10, 10, -12, -12, -12, -32, -32, -32 };
        static readonly float[] RZ1 = { 32, 32, 32, 10, 10, 10, -12, -12, -12 };

        // upper-floor rooms the generator may spawn in (not the stair landing, not the roof-stair room)
        static readonly int[] GenCandidates = { 0, 1, 2, 4, 5, 6, 8 };
        static readonly Vector3[] GenSpots =
        {
            new Vector3(-23f, F1, 21f), new Vector3(0f, F1, 21f), new Vector3(23f, F1, 21f),
            Vector3.Zero,
            new Vector3(0f, F1, -1f), new Vector3(23f, F1, -1f),
            new Vector3(-23f, F1, -22f), Vector3.Zero, new Vector3(23f, F1, -22f)
        };

        readonly List<BoundingBox> staticSolids = new List<BoundingBox>();
        readonly List<BoundingBox> solids = new List<BoundingBox>();   // static + closed doors + generator
        readonly List<Door> doors = new List<Door>();
        readonly List<Barricade> barricades = new List<Barricade>();
        readonly List<MysteryBox> boxes = new List<MysteryBox>();
        readonly List<WallBuy> wallBuys = new List<WallBuy>();
        readonly List<Vector3> lamps = new List<Vector3>();
        readonly Stair[] stairs = new Stair[2];
        Vector3 genPos = new Vector3(0f, F1, 21f);
        int genArea = 1;
        bool powerOn;
        readonly Vector3 heliPos = new Vector3(0f, F2, -10f);
        const float HeliScale = 2.3f;       // the helicopter is drawn 2.3x the size of its model so it towers over the player
        bool heliOn;
        float heliLift;

        readonly MeshBuilder mbDirt = new MeshBuilder(), mbConcrete = new MeshBuilder(), mbCeiling = new MeshBuilder();
        readonly MeshBuilder mbBrick = new MeshBuilder(), mbPlaster = new MeshBuilder(), mbCrate = new MeshBuilder();
        readonly MeshBuilder mbContRed = new MeshBuilder(), mbContBlue = new MeshBuilder(), mbContGreen = new MeshBuilder();
        readonly MeshBuilder mbBarrelR = new MeshBuilder(), mbBarrelB = new MeshBuilder();
        readonly MeshBuilder mbWood = new MeshBuilder(), mbDesk = new MeshBuilder(), mbMetal = new MeshBuilder();
        readonly MeshBuilder mbTiles = new MeshBuilder(), mbTilesLab = new MeshBuilder(), mbCarpet = new MeshBuilder();
        readonly MeshBuilder mbHelipad = new MeshBuilder();

        struct Gap
        {
            public float C, W, H;
            public Gap(float c, float w, float h) { C = c; W = w; H = h; }
        }

        // ============================================================ BUILD

        void BuildWorld()
        {
            const float S = 32f;
            stairs[0] = MakeStair(-22.6f, -20.0f, 3.0f, -6.8f, 0f, F1);      // ground -> upper floor (west offices)
            stairs[1] = MakeStair(-1.3f, 1.3f, -18.2f, -28.0f, F1, F2);      // upper floor -> roof (reactor room)

            // zombie yard + fence
            mbDirt.AddBox(new Vector3(-ArenaHalf, -0.6f, -ArenaHalf), new Vector3(ArenaHalf, 0f, ArenaHalf), 5f);
            const float t = 0.6f, fh = 5f;
            mbConcrete.AddBox(new Vector3(-ArenaHalf - t, 0, -ArenaHalf - t), new Vector3(ArenaHalf + t, fh, -ArenaHalf), 3f);
            mbConcrete.AddBox(new Vector3(-ArenaHalf - t, 0, ArenaHalf), new Vector3(ArenaHalf + t, fh, ArenaHalf + t), 3f);
            mbConcrete.AddBox(new Vector3(-ArenaHalf - t, 0, -ArenaHalf), new Vector3(-ArenaHalf, fh, ArenaHalf), 3f);
            mbConcrete.AddBox(new Vector3(ArenaHalf, 0, -ArenaHalf), new Vector3(ArenaHalf + t, fh, ArenaHalf), 3f);

            // room floors (ground + upper floor) and ceiling lamps
            for (int a = 0; a < 9; a++)
            {
                MeshBuilder mb;
                float tile;
                switch (a)
                {
                    case 0: case 6: mb = mbWood; tile = 4f; break;
                    case 1: case 7: mb = mbConcrete; tile = 6f; break;
                    case 2: case 8: mb = mbMetal; tile = 3f; break;
                    case 3: mb = mbCarpet; tile = 2f; break;
                    case 4: mb = mbTiles; tile = 4f; break;
                    default: mb = mbTilesLab; tile = 4f; break;
                }
                mb.AddBox(new Vector3(RX0[a], -0.1f, RZ0[a]), new Vector3(RX1[a], 0.02f, RZ1[a]), tile);
                SlabWithHole(mb, RX0[a], RX1[a], RZ0[a], RZ1[a], F1, F1 + 0.02f, tile, a == 3 ? stairs[0] : null, false);

                float cx = (RX0[a] + RX1[a]) * 0.5f, cz = (RZ0[a] + RZ1[a]) * 0.5f;
                float w = RX1[a] - RX0[a], d = RZ1[a] - RZ0[a];
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                        lamps.Add(new Vector3(cx + sx * w * 0.25f, WallH - 0.06f, cz + sz * d * 0.25f));
                    lamps.Add(new Vector3(cx + sx * w * 0.25f, F1 + WallH - 0.06f, cz));
                }
            }

            // slab between the floors and the roof slab (both with a stairwell hole)
            SlabWithHole(mbCeiling, -S - 0.25f, S + 0.25f, -S - 0.25f, S + 0.25f, WallH, F1, 4f, stairs[0], true);
            SlabWithHole(mbConcrete, -S - 0.25f, S + 0.25f, -S - 0.25f, S + 0.25f, 9.4f, F2, 6f, stairs[1], true);

            // ---- ground floor walls: outer wall (brick) with barricade openings, inner walls (plaster) with doors
            WallLine(true, S, -S, S, mbBrick, 2.4f, 0f, WallH, Win(-23), Win(-6), Win(6), Win(23));
            WallLine(true, -S, -S, S, mbBrick, 2.4f, 0f, WallH, Win(-23), Win(0), Win(23));
            WallLine(false, -S, -S, S, mbBrick, 2.4f, 0f, WallH, Win(20), Win(-1), Win(-22));
            WallLine(false, S, -S, S, mbBrick, 2.4f, 0f, WallH, Win(20), Win(-1), Win(-22));

            WallLine(true, 10, -S, S, mbPlaster, 4f, 0f, WallH, Dr(-23), Dr(0), Dr(23));
            WallLine(true, -12, -S, S, mbPlaster, 4f, 0f, WallH, Dr(-23), Dr(0), Dr(23));
            WallLine(false, -14, -S, S, mbPlaster, 4f, 0f, WallH, Dr(21), Dr(-1), Dr(-22));
            WallLine(false, 14, -S, S, mbPlaster, 4f, 0f, WallH, Dr(21), Dr(-1), Dr(-22));

            // ---- upper floor walls: solid outer wall, inner walls with open doorways
            WallLine(true, S, -S, S, mbBrick, 2.4f, F1, 9.4f);
            WallLine(true, -S, -S, S, mbBrick, 2.4f, F1, 9.4f);
            WallLine(false, -S, -S, S, mbBrick, 2.4f, F1, 9.4f);
            WallLine(false, S, -S, S, mbBrick, 2.4f, F1, 9.4f);

            WallLine(true, 10, -S, S, mbPlaster, 4f, F1, 9.4f, Dr(-23), Dr(0), Dr(23));
            WallLine(true, -12, -S, S, mbPlaster, 4f, F1, 9.4f, Dr(-23), Dr(0), Dr(23));
            WallLine(false, -14, -S, S, mbPlaster, 4f, F1, 9.4f, Dr(21), Dr(-1), Dr(-22));
            WallLine(false, 14, -S, S, mbPlaster, 4f, F1, 9.4f, Dr(21), Dr(-1), Dr(-22));

            // wall across the mouth of the roof stairs, with the electric door in it
            WallLine(true, -17.95f, -2.8f, 4.0f, mbPlaster, 4f, F1, 9.4f, new Gap(0f, 2.6f, 3.2f));

            // ---- roof parapet
            WallLine(true, S, -S, S, mbBrick, 2.4f, F2, 11.0f);
            WallLine(true, -S, -S, S, mbBrick, 2.4f, F2, 11.0f);
            WallLine(false, -S, -S, S, mbBrick, 2.4f, F2, 11.0f);
            WallLine(false, S, -S, S, mbBrick, 2.4f, F2, 11.0f);

            // The parapet is only 1.2 m high and a jump can clear it (low walls stop counting as obstacles near the top of a jump),
            // so add an invisible, much taller barrier on top of it. It only matters to things standing on the roof.
            float bh = F2 + 8f;
            staticSolids.Add(new BoundingBox(new Vector3(-S - 0.25f, F2, S - 0.25f), new Vector3(S + 0.25f, bh, S + 0.25f)));
            staticSolids.Add(new BoundingBox(new Vector3(-S - 0.25f, F2, -S - 0.25f), new Vector3(S + 0.25f, bh, -S + 0.25f)));
            staticSolids.Add(new BoundingBox(new Vector3(-S - 0.25f, F2, -S - 0.25f), new Vector3(-S + 0.25f, bh, S + 0.25f)));
            staticSolids.Add(new BoundingBox(new Vector3(S - 0.25f, F2, -S - 0.25f), new Vector3(S + 0.25f, bh, S + 0.25f)));

            BuildStair(stairs[0], 9.4f, F1);
            BuildStair(stairs[1], 11.0f, F2);

            // doors: alongX, x, z, cost, power, areaA, areaB (+ height and width for the roof door)
            AddDoor(true, 0, 10, 750, false, 1, 4);
            AddDoor(false, -14, 21, 500, false, 1, 0);
            AddDoor(false, 14, 21, 500, false, 1, 2);
            AddDoor(false, -14, -1, 1000, false, 4, 3);
            AddDoor(false, 14, -1, 1000, false, 4, 5);
            AddDoor(true, 23, -12, 1500, false, 5, 8);
            AddDoor(true, -23, 10, 1000, false, 0, 3);
            AddDoor(true, 23, 10, 1000, false, 2, 5);
            AddDoor(true, 0, -12, 0, true, 4, 7);
            AddDoor(false, -14, -22, 0, true, 7, 6);
            AddDoor(true, -23, -12, 0, true, 3, 6);
            AddDoor(false, 14, -22, 0, true, 7, 8);
            AddDoor(true, 0f, -17.95f, 0, true, 7, 7, F1, 2.6f);   // roof stairs

            // barricades in the outer wall: x, z, outward direction, area
            Vector3 south = new Vector3(0, 0, 1), north = new Vector3(0, 0, -1);
            Vector3 west = new Vector3(-1, 0, 0), east = new Vector3(1, 0, 0);
            AddBarricade(-6, 32, south, 1); AddBarricade(6, 32, south, 1);
            AddBarricade(-23, 32, south, 0); AddBarricade(23, 32, south, 2);
            AddBarricade(-32, 20, west, 0); AddBarricade(-32, -1, west, 3); AddBarricade(-32, -22, west, 6);
            AddBarricade(32, 20, east, 2); AddBarricade(32, -1, east, 5); AddBarricade(32, -22, east, 8);
            AddBarricade(-23, -32, north, 6); AddBarricade(0, -32, north, 7); AddBarricade(23, -32, north, 8);

            // ================= GROUND FLOOR PROPS =================
            // area 1: start hall
            Pillar(-7, 16); Pillar(7, 16);
            Crate(-11, 29, 1.4f, 2); Crate(11, 29); Crate(-12.3f, 27.6f, 1.0f);
            Barrel(-10, 12, false); Barrel(10, 12, true); Barrel(10.9f, 12.8f, false);
            AddWallBuy(-13.68f, 1.6f, 14.5f, new Vector3(1, 0, 0), 2, 1000);
            AddWallBuy(13.68f, 1.6f, 14.5f, new Vector3(-1, 0, 0), 4, 1200);

            // area 0: south-west storage
            AddMysteryBox(-30.3f, 14f, false);
            Pillar(-23, 17);
            Crate(-18, 12); Crate(-19.4f, 12.2f, 1.0f); Crate(-29, 29, 1.4f, 2); Crate(-17, 30);
            Barrel(-27, 12, false); Barrel(-26.1f, 12.8f, true);

            // area 2: south-east garage
            Container(22, 26, true, 0);
            Crate(30, 13, 1.4f, 2); Crate(28.6f, 13.2f, 1.0f); Crate(17, 29);
            Barrel(17, 14, false); Barrel(17.9f, 14.8f, true);
            Pillar(27, 18); Pillar(19, 18);

            // area 4: centre
            Prop(mbConcrete, 0, -1, 3, 1.2f, 3, 3f);
            Pillar(-8, -7); Pillar(8, -7); Pillar(-8, 6); Pillar(8, 6);
            Crate(-11, 8, 1.4f, 2); Crate(11, 8);
            AddMysteryBox(9f, -10.8f, true);
            AddWallBuy(-13.68f, 1.6f, 5f, new Vector3(1, 0, 0), 3, 1800);

            // area 3: west offices (the stairs up are here)
            Prop(mbDesk, -28, 4, 2, 0.9f, 0.9f, 1.5f); Prop(mbDesk, -28, -6, 2, 0.9f, 0.9f, 1.5f);
            Prop(mbDesk, -17, 6, 2, 0.9f, 0.9f, 1.5f); Prop(mbDesk, -17, -8, 2, 0.9f, 0.9f, 1.5f);
            Prop(mbContGreen, -30.8f, 6, 0.9f, 2f, 1.6f, 1.2f); Prop(mbContGreen, -30.8f, -8, 0.9f, 2f, 1.6f, 1.2f);

            // area 5: east labs
            AddMysteryBox(30.4f, 5f, false);
            Prop(mbContBlue, 19, 5, 2.2f, 1f, 0.9f, 1.2f); Prop(mbContBlue, 25, 5, 2.2f, 1f, 0.9f, 1.2f);
            Prop(mbContBlue, 19, -7, 2.2f, 1f, 0.9f, 1.2f); Prop(mbContBlue, 25, -7, 2.2f, 1f, 0.9f, 1.2f);
            Barrel(30, -9, true); Barrel(30.9f, -9.8f, false);
            Pillar(20, -1);

            // area 7: reactor
            mbBarrelB.AddCylinder(0, -22, 1.6f, 0f, 3.6f, 20);
            staticSolids.Add(new BoundingBox(new Vector3(-1.4f, 0, -23.4f), new Vector3(1.4f, 3.6f, -20.6f)));
            Pillar(-8, -16); Pillar(8, -16); Pillar(-8, -28); Pillar(8, -28);
            Crate(11, -14); Crate(-11, -14);
            AddMysteryBox(-9f, -30.9f, true);
            AddWallBuy(13.68f, 1.6f, -17f, new Vector3(-1, 0, 0), 5, 2500);

            // area 6: north-west depot
            Crate(-29, -16, 1.4f, 2); Crate(-27.6f, -16.2f, 1.0f); Crate(-18, -30, 1.4f, 2);
            Barrel(-17, -15, false); Barrel(-17.9f, -15.8f, true);
            Pillar(-23, -22);
            Container(-29, -27, false, 1);

            // area 8: north-east hangar
            Crate(18, -16, 1.4f, 2); Crate(19.4f, -16.2f, 1.0f);
            Barrel(30, -14, false); Barrel(30.9f, -14.8f, true);
            Pillar(20, -26); Pillar(27, -18);

            // ================= UPPER FLOOR PROPS (kept away from room centres, where the generator can appear) =================
            Crate(-29, 13, 1.4f, 2, F1); Barrel(-17, 29, false, F1); Pillar(-17, 13, F1);
            Pillar(-9, 14, F1); Pillar(9, 14, F1); Crate(-11, 29, 1.4f, 1, F1); Crate(11, 29, 1.4f, 2, F1);
            Crate(30, 29, 1.4f, 2, F1); Barrel(17, 13, true, F1); Pillar(29, 13, F1);
            Crate(-30, -9, 1.4f, 2, F1); Barrel(-16, 8, false, F1); Crate(-29, 7, 1.4f, 1, F1);
            Pillar(-8, -8, F1); Pillar(8, -8, F1); Pillar(-8, 7, F1); Pillar(8, 7, F1); Crate(0, -9, 1.4f, 1, F1);
            Crate(30, 8, 1.4f, 2, F1); Barrel(16, -10, false, F1); Crate(29, -9, 1.4f, 1, F1);
            Crate(-30, -30, 1.4f, 2, F1); Barrel(-16, -14, true, F1); Pillar(-30, -14, F1);
            Pillar(-8, -14, F1); Pillar(8, -14, F1); Pillar(8, -28, F1); Pillar(-8, -28, F1); Crate(-11, -20, 1.4f, 2, F1);
            Crate(30, -30, 1.4f, 2, F1); Barrel(16, -30, true, F1); Pillar(30, -14, F1);

            // ================= ROOF: helipad + helicopter body (solid) =================
            mbHelipad.AddBox(new Vector3(-12f, F2, heliPos.Z - 12f), new Vector3(12f, F2 + 0.05f, heliPos.Z + 12f), 0f);
            staticSolids.Add(new BoundingBox(new Vector3(-1.9f, F2, heliPos.Z - 5.8f), new Vector3(1.9f, F2 + 4.4f, heliPos.Z + 4.4f)));

            AddMesh(mbDirt, texDirt);
            AddMesh(mbConcrete, texConcrete);
            AddMesh(mbCeiling, texCeiling);
            AddMesh(mbBrick, texBrick);
            AddMesh(mbPlaster, texPlaster);
            AddMesh(mbCrate, texCrate);
            AddMesh(mbContRed, texContRed);
            AddMesh(mbContBlue, texContBlue);
            AddMesh(mbContGreen, texContGreen);
            AddMesh(mbBarrelR, texBarrelR);
            AddMesh(mbBarrelB, texBarrelB);
            AddMesh(mbWood, texWood);
            AddMesh(mbDesk, texWood);
            AddMesh(mbMetal, texMetal);
            AddMesh(mbTiles, texTiles);
            AddMesh(mbTilesLab, texTilesLab);
            AddMesh(mbCarpet, texCarpet);
            AddMesh(mbHelipad, texHelipad);
        }

        static Gap Win(float c) { return new Gap(c, 2.4f, 2.8f); }
        static Gap Dr(float c) { return new Gap(c, 3.0f, 3.2f); }

        static Stair MakeStair(float minX, float maxX, float zBottom, float zTop, float y0, float y1)
        {
            float cx = (minX + maxX) * 0.5f;
            float dirZ = zTop > zBottom ? 1f : -1f;
            var s = new Stair
            {
                MinX = minX, MaxX = maxX,
                MinZ = MathF.Min(zBottom, zTop), MaxZ = MathF.Max(zBottom, zTop),
                Bottom = new Vector3(cx, 0f, zBottom), Top = new Vector3(cx, 0f, zTop),
                Dir = new Vector3(0f, 0f, dirZ), Len = MathF.Abs(zTop - zBottom), Y0 = y0, Y1 = y1
            };
            s.BottomEntry = s.Bottom - s.Dir * 1.4f;
            s.TopExit = s.Top + s.Dir * 1.4f;
            return s;
        }

        /// <summary>Visible steps, solid side walls and a railing across the lower end on the upper level.</summary>
        void BuildStair(Stair s, float wallTop, float capBase)
        {
            const int steps = 40;
            for (int i = 0; i < steps; i++)
            {
                float t0 = (float)i / steps, t1 = (float)(i + 1) / steps;
                float za = s.Bottom.Z + s.Dir.Z * s.Len * t0, zb = s.Bottom.Z + s.Dir.Z * s.Len * t1;
                float top = s.Y0 + (s.Y1 - s.Y0) * t1;
                mbConcrete.AddBox(new Vector3(s.MinX - 0.1f, s.Y0 - 0.05f, MathF.Min(za, zb)), new Vector3(s.MaxX + 0.1f, top, MathF.Max(za, zb)), 3f);
            }
            AddSolid(new Vector3(s.MinX - 0.25f, s.Y0, s.MinZ), new Vector3(s.MinX, wallTop, s.MaxZ), mbPlaster, 4f);
            AddSolid(new Vector3(s.MaxX, s.Y0, s.MinZ), new Vector3(s.MaxX + 0.25f, wallTop, s.MaxZ), mbPlaster, 4f);
            float cz = s.Bottom.Z - s.Dir.Z * 0.125f;
            AddSolid(new Vector3(s.MinX - 0.25f, capBase, cz - 0.125f), new Vector3(s.MaxX + 0.25f, capBase + 1.1f, cz + 0.125f), mbPlaster, 4f);

            // wall across the back (top end) of the stairs on the lower level, so nobody can walk in under the steps from behind
            float bz = s.Top.Z + s.Dir.Z * 0.125f;
            AddSolid(new Vector3(s.MinX - 0.25f, s.Y0, bz - 0.125f), new Vector3(s.MaxX + 0.25f, s.Y1 - 0.4f, bz + 0.125f), mbPlaster, 4f);
        }

        /// <summary>A horizontal slab with a rectangular hole cut out (the stairwell).</summary>
        void SlabWithHole(MeshBuilder mb, float x0, float x1, float z0, float z1, float y0, float y1, float tile, Stair hole, bool solid)
        {
            void Piece(float ax0, float ax1, float az0, float az1)
            {
                if (ax1 - ax0 < 0.01f || az1 - az0 < 0.01f) return;
                var mn = new Vector3(ax0, y0, az0);
                var mx = new Vector3(ax1, y1, az1);
                mb.AddBox(mn, mx, tile);
                if (solid) staticSolids.Add(new BoundingBox(mn, mx));
            }

            if (hole == null || hole.MaxX <= x0 || hole.MinX >= x1 || hole.MaxZ <= z0 || hole.MinZ >= z1)
            {
                Piece(x0, x1, z0, z1);
                return;
            }
            float hx0 = MathF.Max(hole.MinX - 0.15f, x0), hx1 = MathF.Min(hole.MaxX + 0.15f, x1);
            float hz0 = MathF.Max(hole.MinZ, z0), hz1 = MathF.Min(hole.MaxZ, z1);
            Piece(x0, x1, z0, hz0);
            Piece(x0, x1, hz1, z1);
            Piece(x0, hx0, hz0, hz1);
            Piece(hx1, x1, hz0, hz1);
        }

        void AddMesh(MeshBuilder mb, Texture2D tex)
        {
            Mesh m = mb.Build(GraphicsDevice, tex);
            if (m != null) meshes.Add(m);
        }

        void AddSolid(Vector3 mn, Vector3 mx, MeshBuilder mb, float tile)
        {
            staticSolids.Add(new BoundingBox(mn, mx));
            mb.AddBox(mn, mx, tile);
        }

        /// <summary>A wall along one axis between heights y0 and y1; every opening gets a header above it.</summary>
        void WallLine(bool alongX, float fixedC, float from, float to, MeshBuilder mb, float tile, float y0, float y1, params Gap[] gaps)
        {
            const float t = 0.25f;
            Array.Sort(gaps, (a, b) => a.C.CompareTo(b.C));
            float pos = from - t;
            foreach (Gap g in gaps)
            {
                float g0 = g.C - g.W / 2f, g1 = g.C + g.W / 2f;
                WallSeg(alongX, fixedC, pos, g0, y0, y1, mb, tile);
                WallSeg(alongX, fixedC, g0, g1, y0 + g.H, y1, mb, tile);
                pos = g1;
            }
            WallSeg(alongX, fixedC, pos, to + t, y0, y1, mb, tile);
        }

        void WallSeg(bool alongX, float f, float a, float b, float y0, float y1, MeshBuilder mb, float tile)
        {
            if (b - a < 0.01f || y1 - y0 < 0.01f) return;
            const float t = 0.25f;
            if (alongX) AddSolid(new Vector3(a, y0, f - t), new Vector3(b, y1, f + t), mb, tile);
            else AddSolid(new Vector3(f - t, y0, a), new Vector3(f + t, y1, b), mb, tile);
        }

        void AddDoor(bool alongX, float x, float z, int cost, bool power, int a, int b, float y = 0f, float width = 3f)
        {
            float hx = alongX ? width / 2f : 0.15f, hz = alongX ? 0.15f : width / 2f;
            doors.Add(new Door
            {
                X = x, Z = z, Y = y, Width = width, AlongX = alongX, Cost = cost, Power = power, A = a, B = b,
                Box = new BoundingBox(new Vector3(x - hx, y, z - hz), new Vector3(x + hx, y + 3.2f, z + hz))
            });
        }

        void AddBarricade(float x, float z, Vector3 outDir, int area)
        {
            bool onX = MathF.Abs(outDir.X) > 0.5f;
            float hx = onX ? 0.2f : 1.2f, hz = onX ? 1.2f : 0.2f;
            barricades.Add(new Barricade
            {
                Pos = new Vector3(x, 0f, z), Out = outDir, Tan = new Vector3(-outDir.Z, 0f, outDir.X), Area = area,
                Box = new BoundingBox(new Vector3(x - hx, 0f, z - hz), new Vector3(x + hx, 2.8f, z + hz))
            });
        }

        void AddMysteryBox(float x, float z, bool alongX)
        {
            float hx = alongX ? 0.8f : 0.45f, hz = alongX ? 0.45f : 0.8f;
            staticSolids.Add(new BoundingBox(new Vector3(x - hx, 0, z - hz), new Vector3(x + hx, 0.8f, z + hz)));
            boxes.Add(new MysteryBox { Pos = new Vector3(x, 0f, z), AlongX = alongX });
        }

        void AddWallBuy(float x, float y, float z, Vector3 facing, int weapon, int cost)
        {
            wallBuys.Add(new WallBuy { Pos = new Vector3(x, y, z), Facing = facing, Weapon = weapon, Cost = cost });
        }

        void Prop(MeshBuilder mb, float x, float z, float w, float h, float d, float tile)
        {
            AddSolid(new Vector3(x - w / 2, 0, z - d / 2), new Vector3(x + w / 2, h, z + d / 2), mb, tile);
        }

        void Crate(float x, float z, float size = 1.4f, int stack = 1, float y0 = 0f)
        {
            float hs = size / 2f;
            staticSolids.Add(new BoundingBox(new Vector3(x - hs, y0, z - hs), new Vector3(x + hs, y0 + size * stack, z + hs)));
            for (int i = 0; i < stack; i++)
                mbCrate.AddBox(new Vector3(x - hs, y0 + i * size, z - hs), new Vector3(x + hs, y0 + (i + 1) * size, z + hs), 0f);
        }

        void Container(float x, float z, bool alongX, int color)
        {
            float hx = alongX ? 3f : 1.2f, hz = alongX ? 1.2f : 3f;
            MeshBuilder mb = color == 0 ? mbContRed : (color == 1 ? mbContBlue : mbContGreen);
            AddSolid(new Vector3(x - hx, 0, z - hz), new Vector3(x + hx, 2.6f, z + hz), mb, 2.4f);
        }

        void Pillar(float x, float z, float y0 = 0f)
        {
            AddSolid(new Vector3(x - 0.6f, y0, z - 0.6f), new Vector3(x + 0.6f, y0 + 4f, z + 0.6f), mbConcrete, 3f);
        }

        void Barrel(float x, float z, bool blue, float y0 = 0f)
        {
            const float r = 0.42f, h = 1.0f;
            (blue ? mbBarrelB : mbBarrelR).AddCylinder(x, z, r, y0, h, 14);
            float q = r * 0.85f;
            staticSolids.Add(new BoundingBox(new Vector3(x - q, y0, z - q), new Vector3(x + q, y0 + h, z + q)));
        }

        // ============================================================ STATE

        static int AreaOf(Vector3 p)
        {
            int col = p.X < -14f ? 0 : (p.X < 14f ? 1 : 2);
            int row = p.Z > 10f ? 0 : (p.Z > -12f ? 1 : 2);
            return row * 3 + col;
        }

        BoundingBox GeneratorBox()
        {
            return new BoundingBox(genPos + new Vector3(-1.5f, 0f, -0.8f), genPos + new Vector3(1.5f, 1.8f, 0.8f));
        }

        void RebuildSolids()
        {
            solids.Clear();
            solids.AddRange(staticSolids);
            foreach (Door d in doors)
                if (!d.Open) solids.Add(d.Box);
            solids.Add(GeneratorBox());
        }

        void ResetWorld()
        {
            foreach (Door d in doors) { d.Open = false; d.OpenT = 0f; }
            foreach (Barricade b in barricades)
            {
                for (int i = 0; i < b.Plank.Length; i++) b.Plank[i] = true;
                b.Count = 5;
            }
            foreach (MysteryBox b in boxes) { b.State = 0; b.T = 0f; }
            powerOn = false;
            heliOn = false;
            StopGenHum();
            heliLift = 0f;
            holdProgress = 0f;

            genArea = GenCandidates[rng.Next(GenCandidates.Length)];     // a different room every game
            genPos = GenSpots[genArea];

            decals.Clear();
            RebuildSolids();
            RebuildNav();
            flowT = 0f;
        }

        bool[] ReachableAreas(int start)
        {
            var r = new bool[9];
            r[Math.Clamp(start, 0, 8)] = true;
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (Door d in doors)
                {
                    if (d.Open && r[d.A] != r[d.B]) { r[d.A] = true; r[d.B] = true; changed = true; }
                }
            }
            return r;
        }

        void OpenDoor(Door d)
        {
            d.Open = true;
            RebuildSolids();
            RebuildNav();
            flowT = 0f;
        }

        void TurnOnPower()
        {
            powerOn = true;
            foreach (Door d in doors)
                if (d.Power) d.Open = true;
            RebuildSolids();
            RebuildNav();
            flowT = 0f;
            Say("POWER ON - ELECTRIC DOORS OPEN");
            Snd(sSwitch, 1f);
            StartGenHum();
        }

        void RepairPlank(Barricade b)
        {
            for (int i = 0; i < b.Plank.Length; i++)
            {
                if (!b.Plank[i])
                {
                    b.Plank[i] = true;
                    b.Count++;
                    points += PtsRepair;
                    SndAt(sHammer, b.Pos + new Vector3(0f, 1.3f, 0f), 0.9f, Rand(-0.1f, 0.1f));
                    if (b.Count == 1) { RebuildNav(); flowT = 0f; }
                    return;
                }
            }
        }

        void UpdateDoors(float dt)
        {
            foreach (Door d in doors)
                if (d.Open && d.OpenT < 1f) d.OpenT = Math.Min(1f, d.OpenT + dt * 0.9f);
        }

        int PickBoxWeapon()
        {
            var pool = new List<int>();
            for (int id = 1; id < Defs.Length; id++)
                if (FindOwned(id) < 0) pool.Add(id);
            if (pool.Count == 0)
                for (int id = 1; id < Defs.Length; id++) pool.Add(id);
            return pool[rng.Next(pool.Count)];
        }

        void UpdateBoxes(float dt)
        {
            foreach (MysteryBox b in boxes)
            {
                if (b.State == 1)
                {
                    b.T -= dt;
                    b.CycT -= dt;
                    if (b.CycT <= 0f) { b.Shown = 1 + rng.Next(Defs.Length - 1); b.CycT = 0.12f; SndAt(sTick, b.Pos + new Vector3(0f, 1f, 0f), 0.4f); }
                    if (b.T <= 0f) { b.State = 2; b.T = 12f; b.Shown = b.Weapon; }
                }
                else if (b.State == 2)
                {
                    b.T -= dt;
                    if (b.T <= 0f) b.State = 0;
                }
            }
        }

        // ============================================================ INTERACTION (F key)

        const int IDoor = 1, IGen = 2, IBar = 3, IBoxBuy = 4, IBoxTake = 5, IWall = 6, IHeli = 7;

        struct Interact
        {
            public int Type, Index;
            public string Prompt;
            public Color Col;
            public bool Hold, Valid;
            public float HoldTime;
        }

        Interact curInteract;
        float holdProgress;
        int holdType, holdIdx;

        Interact FindInteract()
        {
            Vector3 eye = Eye, fwd = Forward;
            Interact best = new Interact();
            float bestScore = float.MaxValue;
            Color ok = new Color(120, 230, 120), poor = new Color(230, 150, 80), bad = new Color(225, 70, 60);

            void Consider(Vector3 target, float reach, float minDot, Interact cand)
            {
                if (MathF.Abs(target.Y - eye.Y) > 3.5f) return;      // other floor
                Vector3 d = target - eye;
                float dist = d.Length();
                if (dist > reach || dist < 0.001f) return;
                float dot = Vector3.Dot(d / dist, fwd);
                if (dot < minDot) return;
                float score = dist * (2f - dot);
                if (score < bestScore) { bestScore = score; best = cand; }
            }

            for (int i = 0; i < doors.Count; i++)
            {
                Door d = doors[i];
                if (d.Open) continue;
                var it = new Interact { Type = IDoor, Index = i, Valid = !d.Power };
                if (d.Power) { it.Prompt = "REQUIRES POWER"; it.Col = bad; }
                else { it.Prompt = "F - OPEN DOOR (" + d.Cost + ")"; it.Col = points >= d.Cost ? ok : poor; }
                Consider(new Vector3(d.X, d.Y + 1.5f, d.Z), 4.2f, 0.8f, it);
            }

            if (!powerOn)
            {
                var it = new Interact { Type = IGen, Index = 0, Valid = true, Hold = true, HoldTime = 3f, Prompt = "HOLD F - TURN ON POWER", Col = ok };
                Consider(genPos + new Vector3(0f, 1f, 0f), 3.8f, 0.8f, it);
            }

            for (int i = 0; i < barricades.Count; i++)
            {
                Barricade b = barricades[i];
                if (b.Count >= 5) continue;
                if (Vector3.Dot(pPos - b.Pos, b.Out) > 0f) continue;   // only from inside the building
                var it = new Interact { Type = IBar, Index = i, Valid = true, Hold = true, HoldTime = 0.7f, Prompt = "HOLD F - REPAIR BARRICADE", Col = ok };
                Consider(b.Pos + new Vector3(0f, 1.3f, 0f), 3.4f, 0.75f, it);
            }

            for (int i = 0; i < boxes.Count; i++)
            {
                MysteryBox b = boxes[i];
                if (b.State == 1) continue;
                var it = new Interact { Type = b.State == 0 ? IBoxBuy : IBoxTake, Index = i, Valid = true };
                if (b.State == 0) { it.Prompt = "F - WEAPON BOX (" + BoxCost + ")"; it.Col = points >= BoxCost ? ok : poor; }
                else { it.Prompt = "F - TAKE " + Defs[b.Weapon].Name; it.Col = ok; }
                Consider(b.Pos + new Vector3(0f, 1.0f, 0f), 3.4f, 0.85f, it);
            }

            for (int i = 0; i < wallBuys.Count; i++)
            {
                WallBuy wb = wallBuys[i];
                int owned = FindOwned(wb.Weapon);
                var it = new Interact { Type = IWall, Index = i, Valid = true };
                if (owned >= 0) { int c = wb.Cost / 2; it.Prompt = "F - " + Defs[wb.Weapon].Name + " AMMO (" + c + ")"; it.Col = points >= c ? ok : poor; }
                else { it.Prompt = "F - BUY " + Defs[wb.Weapon].Name + " (" + wb.Cost + ")"; it.Col = points >= wb.Cost ? ok : poor; }
                Consider(wb.Pos, 3.4f, 0.88f, it);
            }

            if (!heliOn)
            {
                var it = new Interact { Type = IHeli, Index = 0, Valid = true, Hold = true, HoldTime = 2.5f, Prompt = "HOLD F - BOARD THE HELICOPTER", Col = ok };
                Consider(heliPos + new Vector3(0f, 3.0f, 0f), 14f, 0.4f, it);
            }

            return best;
        }

        void UpdateInteract(float dt, KeyboardState kb)
        {
            Interact it = FindInteract();
            curInteract = it;
            bool fDown = kb.IsKeyDown(Keys.F);
            bool fPressed = fDown && !prevKb.IsKeyDown(Keys.F);

            if (it.Type != holdType || it.Index != holdIdx)
            {
                holdProgress = 0f;
                holdType = it.Type;
                holdIdx = it.Index;
            }

            if (it.Type == 0) return;
            if (!it.Valid)
            {
                holdProgress = 0f;
                if (fPressed) Say("REQUIRES POWER");
                return;
            }

            if (it.Hold)
            {
                if (fDown)
                {
                    holdProgress += dt;
                    if (holdProgress >= it.HoldTime)
                    {
                        holdProgress = 0f;
                        if (it.Type == IGen) TurnOnPower();
                        else if (it.Type == IBar) RepairPlank(barricades[it.Index]);
                        else if (it.Type == IHeli) WinGame();
                    }
                }
                else holdProgress = 0f;
            }
            else
            {
                holdProgress = 0f;
                if (fPressed) DoInteract(it);
            }
        }

        void DoInteract(Interact it)
        {
            switch (it.Type)
            {
                case IDoor:
                {
                    Door d = doors[it.Index];
                    if (points >= d.Cost)
                    {
                        points -= d.Cost;
                        OpenDoor(d);
                        Snd(sCash, 0.6f);
                        SndAt(sDoor, new Vector3(d.X, d.Y + 1.5f, d.Z), 1f);
                    }
                    else Say("NOT ENOUGH POINTS");
                    break;
                }
                case IBoxBuy:
                {
                    MysteryBox b = boxes[it.Index];
                    if (b.State != 0) break;
                    if (points < BoxCost) { Say("NOT ENOUGH POINTS"); break; }
                    points -= BoxCost;
                    Snd(sCash, 0.6f);
                    SndAt(sBoxOpen, b.Pos + new Vector3(0f, 1f, 0f), 1f);
                    b.State = 1;
                    b.T = 3.6f;
                    b.CycT = 0f;
                    b.Weapon = PickBoxWeapon();
                    break;
                }
                case IBoxTake:
                {
                    MysteryBox b = boxes[it.Index];
                    if (b.State == 2) { GiveWeapon(b.Weapon); b.State = 0; Snd(sRack, 0.7f); }
                    break;
                }
                case IWall:
                {
                    WallBuy wb = wallBuys[it.Index];
                    int owned = FindOwned(wb.Weapon);
                    if (owned >= 0)
                    {
                        int cost = wb.Cost / 2;
                        if (points >= cost) { points -= cost; inv[owned].Reserve = Defs[wb.Weapon].MaxReserve; Snd(sCash, 0.6f); Snd(sRack, 0.6f); }
                        else Say("NOT ENOUGH POINTS");
                    }
                    else
                    {
                        if (points >= wb.Cost) { points -= wb.Cost; GiveWeapon(wb.Weapon); Snd(sCash, 0.6f); }
                        else Say("NOT ENOUGH POINTS");
                    }
                    break;
                }
            }
        }

        // ============================================================ DRAW MAP OBJECTS

        void DrawMapObjects()
        {
            DrawDoors();
            DrawBarricades();
            DrawBoxes();
            DrawWallBuys();
            DrawGenerator();
            DrawLamps();
            DrawHeli();
        }

        void DrawDoors()
        {
            foreach (Door d in doors)
            {
                float slide = d.OpenT * d.OpenT * (3f - 2f * d.OpenT) * (d.Width + 0.1f);
                Vector3 c = new Vector3(d.X, d.Y + 1.6f, d.Z);
                if (d.AlongX) c.X += slide; else c.Z += slide;
                Vector3 size = d.AlongX ? new Vector3(d.Width, 3.2f, 0.3f) : new Vector3(0.3f, 3.2f, d.Width);
                if (d.OpenT < 1f)
                    DrawCube(Matrix.Identity, c, size, texDoor, d.Power ? new Color(190, 200, 255) : Color.White);

                Vector3 col;
                if (d.Open) col = new Vector3(0.1f, 1f, 0.2f);
                else if (d.Power) col = new Vector3(1f, 0.1f, 0.05f);
                else col = new Vector3(1f, 0.6f, 0.1f);
                Vector3 off = d.AlongX ? new Vector3(0f, 0f, 0.28f) : new Vector3(0.28f, 0f, 0f);
                Vector3 ls = d.AlongX ? new Vector3(0.7f, 0.12f, 0.05f) : new Vector3(0.05f, 0.12f, 0.7f);
                Vector3 lp = new Vector3(d.X, d.Y + 3.6f, d.Z);
                DrawGlow(Matrix.Identity, lp + off, ls, col);
                DrawGlow(Matrix.Identity, lp - off, ls, col);
            }
        }

        void DrawBarricades()
        {
            foreach (Barricade b in barricades)
            {
                bool onX = MathF.Abs(b.Out.X) > 0.5f;
                for (int i = 0; i < b.Plank.Length; i++)
                {
                    if (!b.Plank[i]) continue;
                    float y = 0.5f + i * 0.45f;
                    float jitter = ((i * 37) % 5 - 2) * 0.03f;
                    Vector3 p = b.Pos + b.Out * jitter + new Vector3(0f, y, 0f);
                    Vector3 size = onX ? new Vector3(0.12f, 0.3f, 2.6f) : new Vector3(2.6f, 0.3f, 0.12f);
                    DrawCube(Matrix.Identity, p, size, texPlank, Color.White);
                }
            }
        }

        void DrawBoxes()
        {
            foreach (MysteryBox b in boxes)
            {
                Vector3 size = b.AlongX ? new Vector3(1.6f, 0.6f, 0.9f) : new Vector3(0.9f, 0.6f, 1.6f);
                Vector3 lsize = b.AlongX ? new Vector3(1.6f, 0.2f, 0.9f) : new Vector3(0.9f, 0.2f, 1.6f);
                DrawCube(Matrix.Identity, b.Pos + new Vector3(0f, 0.3f, 0f), size, texMystery, Color.White);

                if (b.State == 0)
                {
                    DrawCube(Matrix.Identity, b.Pos + new Vector3(0f, 0.7f, 0f), lsize, texMystery, Color.White);
                    continue;
                }

                Matrix lid = b.AlongX ? Matrix.CreateRotationX(-0.7f) : Matrix.CreateRotationZ(0.7f);
                DrawCubeWorld(Matrix.CreateScale(lsize) * lid * Matrix.CreateTranslation(b.Pos + new Vector3(0f, 0.95f, 0f)), texMystery, Color.White);

                float pulse = 0.75f + 0.25f * MathF.Sin(time * 6f);
                DrawGlow(Matrix.Identity, b.Pos + new Vector3(0f, 2.2f, 0f), new Vector3(0.12f, 3.2f, 0.12f), new Vector3(1f, 0.8f, 0.3f) * pulse);

                int id = b.State == 1 ? b.Shown : b.Weapon;
                Matrix wm = Matrix.CreateScale(1.5f) * Matrix.CreateRotationY(time * 1.5f) *
                            Matrix.CreateTranslation(b.Pos + new Vector3(0f, 1.55f + 0.06f * MathF.Sin(time * 3f), 0f));
                DrawWeaponModel(id, wm, 0f);
            }
        }

        void DrawWallBuys()
        {
            foreach (WallBuy wb in wallBuys)
            {
                bool onX = MathF.Abs(wb.Facing.X) > 0.5f;
                Vector3 size = onX ? new Vector3(0.08f, 1.0f, 1.9f) : new Vector3(1.9f, 1.0f, 0.08f);
                DrawCube(Matrix.Identity, wb.Pos, size, texGun, new Color(45, 45, 52));
                Matrix wm = Matrix.CreateScale(1.5f) * Matrix.CreateRotationY(onX ? 0f : MathHelper.PiOver2) *
                            Matrix.CreateTranslation(wb.Pos + wb.Facing * 0.16f);
                DrawWeaponModel(wb.Weapon, wm, 0f);
            }
        }

        void DrawGenerator()
        {
            Vector3 g = genPos;
            DrawCube(Matrix.Identity, g + new Vector3(0f, 0.9f, 0f), new Vector3(3.0f, 1.8f, 1.6f), texGenerator, Color.White);
            DrawCube(Matrix.Identity, g + new Vector3(-0.9f, 2.0f, 0f), new Vector3(0.5f, 0.4f, 0.5f), texGun, new Color(70, 70, 76));
            Vector3 col = powerOn ? new Vector3(0.1f, 1f, 0.2f) : new Vector3(1f, 0.1f, 0.05f);
            float pulse = powerOn ? 0.7f + 0.3f * MathF.Sin(time * 8f) : 1f;
            DrawGlow(Matrix.Identity, g + new Vector3(0.9f, 1.45f, 0.83f), new Vector3(0.35f, 0.2f, 0.05f), col);
            DrawGlow(Matrix.Identity, g + new Vector3(0f, 2.05f, 0f), new Vector3(0.3f, 0.25f, 0.3f), col * pulse);
        }

        void DrawLamps()
        {
            for (int i = 0; i < lamps.Count; i++)
            {
                float b = 1f;
                if (i % 5 == 0 && !powerOn) b = MathF.Sin(time * 40f + i * 3f) > -0.3f ? 1f : 0.12f;
                DrawGlow(Matrix.Identity, lamps[i], new Vector3(1.8f, 0.08f, 0.5f), new Vector3(1f, 0.95f, 0.8f) * b);
            }
        }

        /// <summary>The escape helicopter: boxes only. Rotors idle on the pad and spin up when you board.</summary>
        void DrawHeli()
        {
            Vector3 hp = heliPos + new Vector3(0f, heliLift, 0f);
            Matrix root = Matrix.CreateScale(HeliScale) * Matrix.CreateTranslation(hp);
            float rotor = time * (heliOn ? 32f : 7f);
            Color body = new Color(88, 104, 88), dark = new Color(40, 44, 40);

            DrawCube(root, new Vector3(0f, 1.2f, 0.2f), new Vector3(1.7f, 1.5f, 3.4f), texGun, body);
            DrawCube(root, new Vector3(0f, 1.1f, -1.9f), new Vector3(1.5f, 1.2f, 1.0f), texGun, body);
            DrawGlow(root, new Vector3(0f, 1.3f, -2.42f), new Vector3(1.3f, 0.75f, 0.08f), new Vector3(0.1f, 0.16f, 0.26f));
            DrawCube(root, new Vector3(0f, 1.5f, 3.4f), new Vector3(0.5f, 0.55f, 3.6f), texGun, body);
            DrawCube(root, new Vector3(0f, 2.15f, 5.0f), new Vector3(0.12f, 1.1f, 0.8f), texGun, body);

            Matrix tail = Matrix.CreateRotationX(rotor * 1.6f) * Matrix.CreateTranslation(0.14f, 2.4f, 5.1f) * root;
            DrawCube(tail, Vector3.Zero, new Vector3(0.04f, 1.3f, 0.12f), texGun, dark);
            DrawCube(tail, Vector3.Zero, new Vector3(0.04f, 0.12f, 1.3f), texGun, dark);

            DrawCube(root, new Vector3(0f, 2.1f, 0.1f), new Vector3(0.25f, 0.4f, 0.25f), texGun, dark);
            Matrix main = Matrix.CreateRotationY(rotor) * Matrix.CreateTranslation(0f, 2.4f, 0.1f) * root;
            DrawCube(main, Vector3.Zero, new Vector3(9.0f, 0.05f, 0.35f), texGun, dark);
            DrawCube(main, Vector3.Zero, new Vector3(0.35f, 0.05f, 9.0f), texGun, dark);

            for (int sx = -1; sx <= 1; sx += 2)
            {
                DrawCube(root, new Vector3(sx * 0.85f, 0.1f, 0.2f), new Vector3(0.12f, 0.1f, 3.6f), texGun, dark);
                DrawCube(root, new Vector3(sx * 0.8f, 0.45f, -0.9f), new Vector3(0.08f, 0.75f, 0.08f), texGun, dark);
                DrawCube(root, new Vector3(sx * 0.8f, 0.45f, 1.2f), new Vector3(0.08f, 0.75f, 0.08f), texGun, dark);
            }

            float blink = MathF.Sin(time * 5f) > 0.4f ? 1f : 0.1f;
            DrawGlow(root, new Vector3(0f, 2.75f, 5.3f), new Vector3(0.15f, 0.15f, 0.15f), new Vector3(1f, 0.1f, 0.05f) * blink);
        }
    }
}
