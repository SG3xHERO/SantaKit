using System;
using UnityEngine;
using SantaKit;

public class JollyDances : SantaMod
{
    public override void OnEnable()
    {
        Dance("Candy Floss", 128, CandyFloss, 1);
        Dance("Ho Ho Hype", 140, HoHoHype, 2);
        Dance("Dab the Halls", 92, DabTheHalls, 3);
        Dance("Nutcracker Robot", 110, NutcrackerRobot, 4);
        Dance("Disco Claus", 120, DiscoClaus, 5);
        Dance("Breakdance Blitzen", 130, BreakdanceBlitzen, 6);
        Dance("Snow Worm", 126, SnowWorm, 7);
        Dance("Sleigh Shuffle", 148, SleighShuffle, 8);
    }

    void Dance(string name, float bpm, Func<float, EmotePose> pose, int tune)
    {
        Add(new Emote("jolly/" + name.ToLowerInvariant().Replace(' ', '-'), name, bpm, pose) { TuneSeed = tune });
    }

    // b counts beats. Sin(b) goes round once every beat.
    static float Sin(float x) { return Mathf.Sin(x * Mathf.PI * 2); }

    static float Cos(float x) { return Mathf.Cos(x * Mathf.PI * 2); }
    static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
    static float Ease(float x) { return Mathf.SmoothStep(0, 1, Mathf.Clamp01(x)); }

    static EmotePose CandyFloss(float b)
    {
        var p = new EmotePose();
        float w = Mathf.Clamp(Sin(b / 2) * 2.2f, -1, 1);
        float z = Mathf.FloorToInt(b / 2) % 2 == 0 ? 1 : -1;
        p.HandLeft = V(-.35f + 1.15f * w, .15f, .75f * z);
        p.HandRight = V(.35f + 1.15f * w, .15f, .75f * z);
        p.Body = V(-.28f * w, 0, 0);
        p.BodyTurn = V(0, 0, 13 * w);
        p.HeadTurn = V(0, 0, -10 * w);
        p.Root = V(0, Mathf.Abs(w) * .08f, 0);
        return p;
    }

    static EmotePose HoHoHype(float b)
    {
        var p = new EmotePose();
        float u;
        u = Mathf.Abs(Sin(b / 2));
        p.Root = V(0, u * .9f, 0);
        p.Turn = V(0, 25 * Sin(b / 8), 0);
        {
            bool l = Mathf.FloorToInt(b) % 2 == 0;
            p.FootLeft = l ? V(0, .5f * u, .7f * u) : Vector3.zero;
            p.FootRight = l ? Vector3.zero : V(0, .5f * u, .7f * u);
            p.HandRight = V(.8f, 2.3f + .45f * Sin(b), .5f);
            p.HandLeft = V(-1f, .5f + .35f * Sin(b), .9f);
            p.BodyTurn = V(-8 * u, 0, l ? 7 : -7);
            p.HeadTurn = V(-12 * u, 0, 0);
        }
        return p;
    }

    static EmotePose DabTheHalls(float b)
    {
        var p = new EmotePose();
        float f = Mathf.Repeat(b / 2, 1);
        int side = Mathf.FloorToInt(b / 2) % 2 == 0 ? 1 : -1;
        float k = Ease(f / .16f) * (1 - Ease((f - .72f) / .2f));
        var far = Vector3.Lerp(V(1.1f * side, .4f, .4f), V(1.9f * side, 2.2f, .35f), k);
        var near = Vector3.Lerp(V(-1.1f * side, .4f, .4f), V(.45f * side, 1.75f, 1f), k);
        p.HandRight = side > 0 ? far : near;
        p.HandLeft = side > 0 ? near : far;
        p.BodyTurn = V(12 * k, 0, 14 * side * k);
        p.HeadTurn = V(38 * k, 34 * side * k, 0);
        p.Root = V(0, -.12f * k, 0);
        return p;
    }

    static EmotePose NutcrackerRobot(float b)
    {
        var p = new EmotePose();
        int n = Mathf.FloorToInt(b * 2);
        float f = Ease(Mathf.Repeat(b * 2, 1) / .3f);
        Func<int, Vector3> R = i =>
        {
            switch (((i % 4) + 4) % 4)
            {
                case 0:
                    return V(1.2f, 1.4f, .2f);
                case 1:
                    return V(1.2f, .3f, 1.1f);
                case 2:
                    return V(1.2f, -.3f, .1f);
                default:
                    return V(.5f, .6f, 1.2f);
            }
        };
        Func<int, Vector3> L = i => { var q = R(i + 2); q.x = -q.x; return q; };
        p.HandRight = Vector3.Lerp(R(n - 1), R(n), f);
        p.HandLeft = Vector3.Lerp(L(n - 1), L(n), f);
        p.BodyTurn = V(0, Mathf.Lerp((n - 1) % 4 * 22 - 33, n % 4 * 22 - 33, f), 0);
        p.HeadTurn = V(0, -Mathf.Lerp((n - 1) % 3 * 28 - 28, n % 3 * 28 - 28, f), 0);
        p.FootLeft = V(0, n % 4 == 0 ? .3f * (1 - f) : 0, 0);
        p.FootRight = V(0, n % 4 == 2 ? .3f * (1 - f) : 0, 0);
        return p;
    }

    static EmotePose DiscoClaus(float b)
    {
        var p = new EmotePose();
        float u;
        u = .5f + .5f * Sin(b / 2);
        p.HandRight = Vector3.Lerp(V(1.6f, 2.7f, .4f), V(-.7f, -.1f, 1f), u);
        p.HandLeft = V(-1.05f, .1f, .25f);
        p.Body = V(.25f * Sin(b / 2), 0, 0);
        p.BodyTurn = V(0, 20 * Sin(b / 2), -9 * Sin(b / 2));
        p.HeadTurn = V(-14 * (1 - u), 12 * Sin(b / 2), 0);
        p.Turn = V(0, 360 * Ease((Mathf.Repeat(b / 8, 1) - .78f) / .2f), 0);
        p.FootLeft = V(0, .2f * Mathf.Max(0, Sin(b / 2)), .2f);
        return p;
    }

    static EmotePose BreakdanceBlitzen(float b)
    {
        var p = new EmotePose();
        float u;
        u = Ease(Mathf.Min(b / 1.08f, 1));
        p.Turn = V(180 * u, b * 300, 0);
        p.Root = V(0, 3.65f * u + .08f * Sin(b), 0);
        p.FootLeft = V(-.65f * u, .2f * Sin(b), .35f * Sin(b / 2));
        p.FootRight = V(.65f * u, -.2f * Sin(b), -.35f * Sin(b / 2));
        p.HandLeft = V(-1.5f, 1.9f, .3f);
        p.HandRight = V(1.5f, 1.9f, -.3f);
        return p;
    }

    static EmotePose SnowWorm(float b)
    {
        var p = new EmotePose();
        float u;
        u = Ease(b / .84f);
        p.Turn = V(84 * u, 0, 0);
        p.Root = V(0, .75f + .28f * Sin(b), -1.2f * u + .35f * Sin(b / 4));
        p.Body = V(0, 0, -.32f * Sin(b));
        p.HeadTurn = V(-34 + 26 * Sin(b - .18f), 0, 0);
        p.FootLeft = p.FootRight = V(0, 0, -.5f * Sin(b - .5f));
        p.HandLeft = V(-1f, 1.7f, .65f + .15f * Sin(b));
        p.HandRight = V(1f, 1.7f, .65f + .15f * Sin(b));
        return p;
    }

    static EmotePose SleighShuffle(float b)
    {
        var p = new EmotePose();
        float u;
        u = Sin(b / 2);
        p.FootLeft = V(0, .35f * Mathf.Max(0, Cos(b / 2)), .75f * u);
        p.FootRight = V(0, .35f * Mathf.Max(0, -Cos(b / 2)), -.75f * u);
        p.HandLeft = V(-.9f, .6f + .3f * Mathf.Abs(u), -.8f * u);
        p.HandRight = V(.9f, .6f + .3f * Mathf.Abs(u), .8f * u);
        p.Root = V(0, .16f * Mathf.Abs(Sin(b / 2)), 0);
        p.BodyTurn = V(9, 12 * u, 0);
        p.HeadTurn = V(-6 + 7 * Sin(b), 0, 0);
        p.Turn = V(0, Mathf.FloorToInt(b / 8) % 2 == 0 ? 35 : -35, 0);
        return p;
    }
}
