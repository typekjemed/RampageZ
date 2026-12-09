using System;
using Microsoft.Xna.Framework;

namespace ZombieSurvival
{
    enum GameState { Menu, Playing, Paused, GameOver, Won }

    class WeaponDef
    {
        public string Name;
        public int MagSize, StartReserve, MaxReserve, Pellets, WallCost;
        public float FireDelay, ReloadTime, BodyDamage;
        public float Spread, MoveSpread, Bloom, MaxBloom, Recoil, MuzzleZ;
        public bool Auto;
    }

    class WeaponState
    {
        public int Id, Mag, Reserve;
    }

    class Zombie
    {
        public Vector3 Pos, Dir, StairFrom, StairTo;
        public float Health, Speed, AttackCd, Anim, Facing, Lateral, TearT, SlowT, StairT, GroanT;
        public int State;     // 0 = walking to / tearing down a barricade, 1 = chasing the player
        public int Target;    // barricade index while State == 0
        public int Layer;     // 0 ground floor, 1 upper floor, 2 roof
        public int OnStair = -1;
        public bool StairUp;
        public Color Shirt, Pants;
    }

    class Door
    {
        public float X, Z, Y;
        public float Width = 3f;
        public bool AlongX;      // the wall this door sits in runs along the X axis
        public int Cost;
        public bool Power;       // opens by itself when the generator is on
        public int A, B;         // the two areas it connects
        public bool Open;
        public float OpenT;
        public BoundingBox Box;
    }

    class Barricade
    {
        public Vector3 Pos, Out, Tan;
        public int Area;
        public bool[] Plank = { true, true, true, true, true };
        public int Count = 5;
        public BoundingBox Box;
    }

    class MysteryBox
    {
        public Vector3 Pos;
        public bool AlongX;
        public int State;        // 0 = closed, 1 = cycling weapons, 2 = weapon ready to take
        public int Weapon, Shown;
        public float T, CycT;
    }

    class WallBuy
    {
        public Vector3 Pos, Facing;
        public int Weapon, Cost;
    }

    /// <summary>A straight staircase whose footprint runs along Z. Walkable height is a smooth ramp over the footprint.</summary>
    class Stair
    {
        public float MinX, MaxX, MinZ, MaxZ;
        public Vector3 Bottom, Top;      // centre-line points at the two ends of the footprint (XZ used)
        public Vector3 Dir;              // unit vector bottom -> top
        public float Len, Y0, Y1;
        public Vector3 BottomEntry, TopExit;   // standing points just outside each end

        public bool Contains(float x, float z)
        {
            return x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;
        }

        public bool ContainsInflated(float x, float z, float inflate)
        {
            return x >= MinX - inflate && x <= MaxX + inflate && z >= MinZ - inflate && z <= MaxZ + inflate;
        }

        public float Height(float x, float z)
        {
            float t = ((x - Bottom.X) * Dir.X + (z - Bottom.Z) * Dir.Z) / Len;
            t = MathHelper.Clamp(t, 0f, 1f);
            return Y0 + (Y1 - Y0) * t;
        }
    }

    class Decal
    {
        public Vector3 Pos, Normal;
        public float Size, Rot;
        public int Variant;
    }

    class Ragdoll
    {
        // 0 head, 1/2 shoulders L/R, 3/4 hips L/R, 5/6 elbows, 7/8 hands, 9/10 knees, 11/12 feet
        public static readonly Vector3[] Pose =
        {
            new Vector3(0f, 1.75f, 0f),
            new Vector3(-0.28f, 1.45f, 0f), new Vector3(0.28f, 1.45f, 0f),
            new Vector3(-0.15f, 0.8f, 0f), new Vector3(0.15f, 0.8f, 0f),
            new Vector3(-0.4f, 1.35f, -0.3f), new Vector3(0.4f, 1.35f, -0.3f),
            new Vector3(-0.4f, 1.35f, -0.7f), new Vector3(0.4f, 1.35f, -0.7f),
            new Vector3(-0.18f, 0.42f, 0f), new Vector3(0.18f, 0.42f, 0f),
            new Vector3(-0.18f, 0.06f, 0f), new Vector3(0.18f, 0.06f, 0f)
        };

        public static readonly int[] Links =
        {
            0, 1, 0, 2, 1, 2, 3, 4, 1, 3, 2, 4, 1, 4, 2, 3,
            1, 5, 5, 7, 2, 6, 6, 8,
            3, 9, 9, 11, 4, 10, 10, 12,
            0, 3, 0, 4
        };

        public Vector3[] P = new Vector3[13];
        public Vector3[] Prev = new Vector3[13];
        public float[] Rest = new float[Links.Length / 2];
        public Color Shirt, Pants;
        public float Age;
    }
}
