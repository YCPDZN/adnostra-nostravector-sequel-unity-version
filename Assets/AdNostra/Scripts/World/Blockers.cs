using System.Collections.Generic;
using UnityEngine;

namespace AdNostra
{
    // Walls, trees and rocks as flat shapes with a height: boxes (any rotation) and circles, kept in a grid of 16 m
    // cells so collision checks stay cheap however much is built. Characters, the camera and spawning all use them.
    public class Blocker
    {
        public float cx, cz, hx, hz, cos = 1, sin, h, r;
        public bool circle;
        public int stamp;
    }

    public static class Blockers
    {
        const float CELL = 16;
        static readonly Dictionary<long, List<Blocker>> grid = new Dictionary<long, List<Blocker>>();
        static readonly List<Blocker> tmp = new List<Blocker>();
        static int stamp;

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        public static void Clear() { grid.Clear(); }

        static void Insert(Blocker b, float ext)
        {
            int x0 = Mathf.FloorToInt((b.cx - ext) / CELL), x1 = Mathf.FloorToInt((b.cx + ext) / CELL);
            int z0 = Mathf.FloorToInt((b.cz - ext) / CELL), z1 = Mathf.FloorToInt((b.cz + ext) / CELL);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    var k = Key(x, z);
                    if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<Blocker>();
                    l.Add(b);
                }
        }

        // a box w wide (local x) and d deep (local z), turned by yaw radians (Unity's sense), h tall
        public static void Box(Vector3 c, float w, float d, float yaw, float h)
        {
            var b = new Blocker { cx = c.x, cz = c.z, hx = w / 2, hz = d / 2, cos = Mathf.Cos(yaw), sin = Mathf.Sin(yaw), h = h };
            Insert(b, Mathf.Sqrt(b.hx * b.hx + b.hz * b.hz));
        }

        public static void Circle(Vector3 c, float r, float h)
        {
            var b = new Blocker { cx = c.x, cz = c.z, r = r, h = h, circle = true };
            Insert(b, r);
        }

        // the blockers near a point
        static List<Blocker> Near(float x, float z, float r)
        {
            tmp.Clear(); stamp++;
            int x0 = Mathf.FloorToInt((x - r) / CELL), x1 = Mathf.FloorToInt((x + r) / CELL);
            int z0 = Mathf.FloorToInt((z - r) / CELL), z1 = Mathf.FloorToInt((z + r) / CELL);
            for (int gx = x0; gx <= x1; gx++)
                for (int gz = z0; gz <= z1; gz++)
                    if (grid.TryGetValue(Key(gx, gz), out var l))
                        foreach (var b in l) if (b.stamp != stamp) { b.stamp = stamp; tmp.Add(b); }
            return tmp;
        }

        // push a character of radius r out of everything it overlaps
        public static void Resolve(ref Vector3 p, float r)
        {
            var near = Near(p.x, p.z, r + 2);
            for (int i = 0; i < near.Count; i++)
            {
                var b = near[i];
                if (p.y >= b.h) continue;
                float dx = p.x - b.cx, dz = p.z - b.cz;
                if (b.circle)
                {
                    float d = Mathf.Sqrt(dx * dx + dz * dz), m = b.r + r;
                    if (d < m)
                    {
                        if (d < 1e-4f) { dx = 1; dz = 0; d = 1; }
                        p.x = b.cx + dx / d * m; p.z = b.cz + dz / d * m;
                    }
                    continue;
                }
                float lx = dx * b.cos - dz * b.sin, lz = dx * b.sin + dz * b.cos;
                float ex = b.hx + r - Mathf.Abs(lx), ez = b.hz + r - Mathf.Abs(lz);
                if (ex <= 0 || ez <= 0) continue;
                if (ex < ez) lx += Mathf.Sign(lx == 0 ? 1 : lx) * ex; else lz += Mathf.Sign(lz == 0 ? 1 : lz) * ez;
                p.x = b.cx + lx * b.cos + lz * b.sin;
                p.z = b.cz - lx * b.sin + lz * b.cos;
            }
        }

        public static bool Blocked(float x, float z, float r, float y = 0)
        {
            var near = Near(x, z, r + 2);
            foreach (var b in near)
            {
                if (y >= b.h) continue;
                float dx = x - b.cx, dz = z - b.cz;
                if (b.circle) { if (dx * dx + dz * dz < (b.r + r) * (b.r + r)) return true; continue; }
                float lx = dx * b.cos - dz * b.sin, lz = dx * b.sin + dz * b.cos;
                if (Mathf.Abs(lx) < b.hx + r && Mathf.Abs(lz) < b.hz + r) return true;
            }
            return false;
        }

        // walk from a to b and return the last point before a blocker (the camera stays out of walls)
        public static Vector3 Ray(Vector3 a, Vector3 b, float pad = 0.3f)
        {
            const int STEPS = 24;
            Vector3 step = (b - a) / STEPS, q = a;
            for (int i = 0; i < STEPS; i++)
            {
                var n = q + step;
                if (Blocked(n.x, n.z, pad, n.y)) return q;
                q = n;
            }
            return b;
        }
    }
}
