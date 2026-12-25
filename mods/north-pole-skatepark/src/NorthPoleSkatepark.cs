using System;
using System.Collections.Generic;
using UnityEngine;
using SantaKit;
using P = SantaKit.Palette;
using S = SantaKit.Shapes;

public class NorthPoleSkatepark : SantaMod
{
    public override void OnEnable() { Add(new Skatepark()); }
}

class Skatepark : Map
{
    const float Half = 62;
    static readonly Color[] neon = { new Color(1, .15f, .35f), new Color(.1f, .9f, 1), new Color(.75f, .25f, 1), new Color(.2f, 1, .45f) };
    readonly List<Light> lamps = new List<Light>();

    public Skatepark()
    {
        Id = "north-pole-skatepark";
        Name = "North Pole Skatepark";
        Description = "Bowl, ramps and neon";
        KillHeight = -35;
        Sky = Sky.Night();
        Sky.Aurora = true;
        Sky.Snow = true;
    }

    // x, z, direction it rises in, length, width, height
    static readonly float[][] ramps = { new[] { 33f, -5, -1, 0, 8, 9, 3.4f }, new[] { -33f, 5, 1, 0, 8, 9, 3.4f },
        new[] { 5f, 33, 0, -1, 8, 9, 3.4f }, new[] { -5f, -33, 0, 1, 8, 9, 3.4f }, new[] { 33f, 18, 0, -1, 7, 7, 2.6f },
        new[] { -33f, -18, 0, 1, 7, 7, 2.6f } };

    static readonly Color green = new Color(.55f, .72f, .62f);
    static bool Stripe(float v, float width) { return Mathf.FloorToInt((v + 200) / width) % 2 == 0; }

    static float Ground(float x, float z)
    {
        Color c;
        return Shape(x, z, out c);
    }

    static Color Paint(float x, float z)
    {
        Color c;
        Shape(x, z, out c);
        return c;
    }

    // The whole floor is one formula: a bowl in the middle, a quarter pipe round the edge, two tables and six kickers.
    static float Shape(float x, float z, out Color c)
    {
        c = Stripe(x, 4) == Stripe(z, 4) ? P.Snow : P.White;
        float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)), r = Mathf.Sqrt(x * x + z * z);
        if (edge > 53)
        {
            c = green;
            return 4.4f;
        }
        if (edge > 44)
        {
            float t = (edge - 44) / 9;
            if (Stripe(Mathf.Abs(x) > Mathf.Abs(z) ? z : x, 4)) c = P.Red;
            return 6 * t * t;
        }
        if (r < 15)
        {
            c = P.Ice;
            float k = Mathf.Cos(Mathf.PI / 2 * r / 15);
            return -5 * k * k;
        }
        float h = 0, table = Mathf.Max(Mathf.Abs(Mathf.Abs(x) - 28), Mathf.Abs(Mathf.Abs(z) - 30));
        if (table < 9 && x > 0 != z > 0)
        {
            h = Mathf.Min(2.6f, (9 - table) * .6f);
            c = green;
        }
        foreach (var k in ramps)
        {
            float along = (x - k[0]) * k[2] + (z - k[1]) * k[3], side = Mathf.Abs((x - k[0]) * k[3] - (z - k[1]) * k[2]);
            if (along < 0 || along > k[4] || side > k[5] / 2) continue;
            float y = k[6] * Mathf.Pow(along / k[4], 1.4f);
            if (y > h)
            {
                h = y;
                c = Stripe(along, 1.5f) ? P.Red : P.White;
            }
        }
        return h;
    }

    public override void Build(MapBuilder b)
    {
        lamps.Clear();
        b.Terrain(Half, 1, Ground, Paint);
        var t = b.Root;
        for (int s = -1; s <= 1; s += 2)
        {
            S.Box(t, s * (Half - .5f), -2.2f, 0, 1, 13, 2 * Half, P.Ice);
            S.Box(t, 0, -2.2f, s * (Half - .5f), 2 * Half, 13, 1, P.Ice);
        }
        S.Box(t, 0, -12, 0, 2 * Half, 8, 2 * Half, P.White);
        S.Box(t, 0, -20, 0, 90, 9, 90, P.Ice);
        S.Box(t, 0, -30, 0, 50, 12, 50, P.White);
        float[,] gifts = { { 20, -22, 3 }, { -20, 22, 3 }, { 40, 40, 3.4f }, { -40, -40, 3.4f }, { 23, 22, 2.4f }, { -23, -22, 2.4f },
            { 0, -40, 2.6f }, { 0, 40, 2.6f } };
        Color[] paper = { P.Red, P.Green, P.Gold, P.Pink };
        for (int i = 0; i < 8; i++)
            b.Gift(new Vector3(gifts[i, 0], Ground(gifts[i, 0], gifts[i, 1]), gifts[i, 1]), gifts[i, 2], paper[i % 4], paper[(i + 2) % 4]);
        int n = 0;
        for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                var at = new Vector3(57.5f * x, 4.4f, 57.5f * z);
                if (x == z) b.CandyCane(at, 20, x > 0 ? 180 : 0);
                else b.Tree(at, 18);
                lamps.Add(b.Light(new Vector3(50 * x, 15, 50 * z), neon[n], 62, .75f));
                Fx.Halo(t, new Vector3(57.5f * x, 25, 57.5f * z), 12, P.Alpha(neon[n], .16f));
                n++;
            }
        b.Light(new Vector3(0, 2, 0), new Color(.2f, .75f, 1), 24, .6f);
        b.Light(new Vector3(28, 7, -30), P.Orange, 26);
        b.Light(new Vector3(-28, 7, 30), P.Orange, 26);
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.PI / 2, yaw = i % 2 == 0 ? 0 : 90;
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var along = new Vector3(d.z, 0, d.x);
            Fx.Neon(t, d * 53.2f + Vector3.up * 6.15f, new Vector3(.22f, .22f, 104), neon[i], yaw);
            Fx.Neon(t, d * 57 + Vector3.up * 7.45f, new Vector3(.14f, .14f, 40), P.Gold, yaw);
            Fx.Neon(t, d * 61.9f + Vector3.up * 4.4f, new Vector3(.2f, .2f, 124), neon[i], yaw);
            S.Box(t, d.x * 57, 7.2f, d.z * 57, .4f, .4f, 40, P.Gold, 0, yaw);
            for (int k = -2; k <= 2; k++)
            {
                var p = d * 57 + along * k * 10;
                S.Box(t, p.x, 5.8f, p.z, .3f, 3, .3f, P.Grey);
            }
        }
        for (int i = 0; i < 40; i++)
        {
            float a = i * Mathf.PI / 20, c = (i + 1) * Mathf.PI / 20;
            var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 15.1f;
            var q = new Vector3(Mathf.Cos(c), 0, Mathf.Sin(c)) * 15.1f;
            Fx.Neon(t, (p + q) / 2 + Vector3.up * .05f, new Vector3(.16f, .08f, (q - p).magnitude), P.Cyan,
                Mathf.Atan2(q.x - p.x, q.z - p.z) * Mathf.Rad2Deg);
        }
        for (int i = 0; i < 20; i++)
        {
            float a = i * 18 * Mathf.Deg2Rad;
            b.Spawn(At(a, 40));
        }
        b.Present(At(0, 0), true);
        for (int i = 0; i < 9; i++) b.Present(At((i * 40 + 22.5f) * Mathf.Deg2Rad, i % 2 == 0 ? 22 : 38));
    }

    static Vector3 At(float angle, float r)
    {
        float x = Mathf.Cos(angle) * r, z = Mathf.Sin(angle) * r;
        return new Vector3(x, Ground(x, z), z);
    }

    public override void Tick(float dt)
    {
        for (int i = 0; i < lamps.Count; i++)
            if (lamps[i]) lamps[i].intensity = .75f + .2f * Mathf.Sin(Time.time * 1.7f + i * 1.6f);
    }
}
