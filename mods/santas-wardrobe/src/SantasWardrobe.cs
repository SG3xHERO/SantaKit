using System;
using System.Collections.Generic;
using UnityEngine;
using SantaKit;
using P = SantaKit.Palette;
using S = SantaKit.Shapes;

public class SantasWardrobe : SantaMod
{
    public override void OnEnable()
    {
        Dye(Slot.Suit, "Elf Green", new Color(.1f, .62f, .22f));
        Dye(Slot.Suit, "Frost Blue", new Color(.2f, .55f, 1));
        Dye(Slot.Suit, "Royal Purple", new Color(.52f, .16f, .85f));
        Dye(Slot.Suit, "Solid Gold", new Color(1, .74f, .1f));
        Dye(Slot.Suit, "Bubblegum", new Color(1, .36f, .68f));
        Dye(Slot.Suit, "Midnight", new Color(.16f, .17f, .24f));
        Dye(Slot.Suit, "Snow White", new Color(.95f, .96f, 1));
        Dye(Slot.Suit, "Tangerine", new Color(1, .46f, .08f));
        Dye(Slot.Suit, "Teal", new Color(.05f, .66f, .66f));
        Dye(Slot.Trim, "Coal", new Color(.2f, .2f, .23f));
        Dye(Slot.Trim, "Gold", new Color(1, .8f, .3f));
        Dye(Slot.Trim, "Pink", new Color(1, .6f, .8f));
        Dye(Slot.Trim, "Mint", new Color(.6f, 1, .78f));
        Dye(Slot.Trim, "Ginger", new Color(.95f, .55f, .25f));
        Dye(Slot.Trim, "Blue", new Color(.45f, .7f, 1));
        Dye(Slot.Trim, "Lilac", new Color(.78f, .62f, 1));
        Wear(Slot.Hat, "Antlers", Hats.Antlers);
        Wear(Slot.Hat, "Crown", Hats.Crown);
        Wear(Slot.Hat, "Halo", Hats.Halo);
        Wear(Slot.Hat, "Top Hat", Hats.TopHat);
        Wear(Slot.Hat, "Party Hat", Hats.PartyHat);
        Wear(Slot.Hat, "Propeller", Hats.Propeller);
        Wear(Slot.Hat, "Christmas Pudding", Hats.ChristmasPudding);
        Wear(Slot.Face, "Shades", Faces.Shades);
        Wear(Slot.Face, "Red Nose", Faces.RedNose);
        Wear(Slot.Face, "Monocle", Faces.Monocle);
        Wear(Slot.Face, "Eye Patch", Faces.EyePatch);
        Wear(Slot.Face, "Bandit Mask", Faces.BanditMask);
        Wear(Slot.Back, "Cape", Backs.Cape);
        Wear(Slot.Back, "Angel Wings", Backs.AngelWings);
        Wear(Slot.Back, "Jetpack", Backs.Jetpack);
        Wear(Slot.Back, "Stack Of Presents", Backs.StackOfPresents);
        Wear(Slot.Back, "Crossed Canes", Backs.CrossedCanes);
        Trail("Sparkles", (s, p) => Fx.Glow(p + Vector3.up * UnityEngine.Random.value * 2, Vector3.up * .8f, .45f, .9f,
            Color.Lerp(P.Gold, Color.white, UnityEngine.Random.value)));
        Trail("Rainbow", (s, p) => Fx.Glow(p, Vector3.zero, 1.05f, .9f, P.Hue(Time.time * .9f)));
        Trail("Fire", (s, p) =>
        {
            Fx.Glow(p, Vector3.up * 3, .95f, .45f, new Color(1, .42f, .08f));
            if (UnityEngine.Random.value < .4f) Fx.Jet(p, Vector3.up * 5, 1, .14f, .5f, P.Gold);
        });
        Trail("Snow", (s, p) => Fx.Glow(p + Vector3.up * .6f, Vector3.down * .7f + UnityEngine.Random.insideUnitSphere, .32f, 1.2f,
            new Color(.8f, .93f, 1)));
    }

    static string IdOf(Slot slot, string name)
    {
        return "wardrobe/" + slot.ToString().ToLowerInvariant() + "/" + name.ToLowerInvariant().Replace(' ', '-');
    }

    void Dye(Slot slot, string name, Color c) { Add(new Cosmetic(slot, IdOf(slot, name), name) { Color = c }); }

    void Wear(Slot slot, string name, Action<Transform> build)
    {
        Add(new Cosmetic(slot, IdOf(slot, name), name) { Build = (t, s) => build(t) });
    }

    void Trail(string name, Action<Santa, Vector3> draw) { Add(new Cosmetic(Slot.Trail, IdOf(Slot.Trail, name), name) { Trail = draw }); }
}

// Zero is the top of the hat's brim.
static class Hats
{
    public static void Antlers(Transform t)
    {
        for (int s = -1; s <= 1; s += 2)
        {
            S.Box(t, .5f * s, .55f, 0, .13f, 1.1f, .13f, P.Brown, 0, 0, -28 * s);
            S.Box(t, .98f * s, .95f, 0, .7f, .12f, .12f, P.Brown, 0, 0, 30 * s);
            S.Box(t, .62f * s, 1.25f, 0, .11f, .6f, .11f, P.Brown, 0, 0, 12 * s);
            S.Box(t, .55f * s, .62f, .2f, .1f, .1f, .45f, P.Brown, -30, 0, 0);
        }
    }

    public static void Crown(Transform t)
    {
        for (int i = 0; i < 10; i++)
        {
            float a = i * 36 * Mathf.Deg2Rad;
            var p = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * .72f;
            S.Box(t, p.x, .22f, p.z, .47f, .38f, .1f, P.Gold, 0, i * 36, 0);
            if (i % 2 == 0)
            {
                S.Box(t, p.x, .5f, p.z, .24f, .4f, .1f, P.Gold, 0, i * 36, 0);
                S.Ball(t, p.x, .74f, p.z, .19f, i % 4 == 0 ? P.Red : P.Ice);
            }
        }
    }

    public static void Halo(Transform t)
    {
        for (int i = 0; i < 16; i++)
        {
            float a = i * 22.5f * Mathf.Deg2Rad;
            var g = S.Box(t, Mathf.Sin(a) * .72f, 1.35f, Mathf.Cos(a) * .72f, .32f, .1f, .12f, P.Gold, 0, i * 22.5f, 0);
            g.GetComponent<Renderer>().sharedMaterial = S.Glow(new Color(1f, .85f, .35f, .8f));
        }
        Fx.Halo(t, new Vector3(0, 1.35f, 0), 2.6f, new Color(1f, .8f, .3f, .22f));
    }

    public static void TopHat(Transform t)
    {
        S.Cylinder(t, 0, .22f, 0, 2f, .05f * 2, P.Black);
        S.Cylinder(t, 0, .85f, 0, 1.25f, .62f * 2, P.Black);
        S.Cylinder(t, 0, .42f, 0, 1.29f, .12f * 2, P.Red);
        S.Box(t, .5f, .95f, .45f, .08f, .7f, .3f, P.Green, 0, 0, -15);
    }

    public static void PartyHat(Transform t)
    {
        for (int i = 0; i < 8; i++)
            S.Cylinder(t, 0, .2f + i * .17f, 0, 1.15f * (1 - i / 8f) + .06f, .085f * 2, P.Hue(i / 8f));
        S.Ball(t, 0, 1.65f, 0, .38f, P.Pink);
    }

    public static void Propeller(Transform t)
    {
        S.Ball(t, 0, .1f, 0, 1.45f, P.Ice);
        for (int i = 0; i < 4; i++)
            S.Box(t, 0, .45f - .02f * i, 0, .3f, .75f, 1.3f - .1f * i, i % 2 == 0 ? P.Red : P.Gold, 0, i * 45, 0);
        S.Cylinder(t, 0, .95f, 0, .1f, .22f * 2, P.Grey);
        var r = new GameObject("Rotor").transform;
        r.SetParent(t, false);
        r.localPosition = new Vector3(0, 1.2f, 0);
        S.Box(r, .55f, 0, 0, 1.05f, .06f, .26f, P.Red, 18, 0, 0);
        S.Box(r, -.55f, 0, 0, 1.05f, .06f, .26f, P.Gold, -18, 0, 0);
        r.gameObject.AddComponent<Spin>().Rate = new Vector3(0, 900, 0);
    }

    public static void ChristmasPudding(Transform t)
    {
        S.Ball(t, 0, .55f, 0, 1.55f, new Color(.28f, .14f, .07f));
        S.Ball(t, 0, .8f, 0, 1.32f, new Color(1f, .95f, .85f));
        for (int i = 0; i < 5; i++)
        {
            float a = i * 72 * Mathf.Deg2Rad;
            S.Ball(t, Mathf.Sin(a) * .6f, .62f, Mathf.Cos(a) * .6f, .36f, new Color(1f, .95f, .85f));
        }
        S.Ball(t, 0, 1.5f, 0, .3f, P.Red);
        S.Box(t, .25f, 1.45f, 0, .45f, .06f, .25f, P.Green, 0, 0, 20);
        S.Box(t, -.25f, 1.45f, 0, .45f, .06f, .25f, P.Green, 0, 0, -20);
    }
}

// Zero is the middle of the face, looking along +z.
static class Faces
{
    public static void Shades(Transform t)
    {
        S.Box(t, -.3f, 0, .05f, .5f, .3f, .1f, P.Black);
        S.Box(t, .3f, 0, .05f, .5f, .3f, .1f, P.Black);
        S.Box(t, 0, .1f, .05f, 1.3f, .08f, .12f, P.Black);
        S.Box(t, -.36f, .05f, .11f, .05f, .2f, .01f, P.Ice, 0, 0, -35);
        S.Box(t, .24f, .05f, .11f, .05f, .2f, .01f, P.Ice, 0, 0, -35);
        S.Box(t, -.64f, .1f, -.3f, .07f, .08f, .7f, P.Black);
        S.Box(t, .64f, .1f, -.3f, .07f, .08f, .7f, P.Black);
    }

    public static void RedNose(Transform t)
    {
        S.Ball(t, 0, -.2f, .2f, .42f, P.Red);
        Fx.Halo(t, new Vector3(0, -.2f, .42f), 1.1f, new Color(1f, .1f, .08f, .4f));
    }

    public static void Monocle(Transform t)
    {
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30 * Mathf.Deg2Rad;
            S.Box(t, .28f + Mathf.Sin(a) * .24f, Mathf.Cos(a) * .24f, .08f, .14f, .05f, .06f, P.Gold, 0, 0, -i * 30);
        }
        for (int i = 0; i < 6; i++)
            S.Box(t, .53f + i * .01f, -.2f - i * .12f, .05f - i * .02f, .04f, .08f, .04f, P.Gold);
    }

    public static void EyePatch(Transform t)
    {
        S.Box(t, -.3f, 0, .06f, .42f, .36f, .08f, P.Black);
        S.Box(t, 0, .12f, .02f, 1.5f, .07f, .06f, P.Black, 0, 0, 12);
    }

    public static void BanditMask(Transform t)
    {
        S.Box(t, 0, .02f, -.02f, 1.36f, .36f, .12f, P.Black);
        S.Box(t, -.3f, 0, .05f, .22f, .16f, .03f, P.White);
        S.Box(t, .3f, 0, .05f, .22f, .16f, .03f, P.White);
    }
}

// Zero is the middle of the body. The back is at about z = -0.6.
static class Backs
{
    public static void Cape(Transform t)
    {
        var c = new GameObject("Cape").AddComponent<CapeCloth>();
        c.transform.SetParent(t, false);
        c.transform.localPosition = new Vector3(0, .72f, -.55f);
        S.Box(t, -.4f, .75f, -.4f, .22f, .22f, .22f, P.Gold);
        S.Box(t, .4f, .75f, -.4f, .22f, .22f, .22f, P.Gold);
    }

    public static void AngelWings(Transform t)
    {
        for (int s = -1; s <= 1; s += 2)
        {
            var w = new GameObject("Wing").transform;
            w.SetParent(t, false);
            w.localPosition = new Vector3(.2f * s, .35f, -.62f);
            for (int i = 0; i < 5; i++)
                S.Box(w, (.5f + i * .2f) * s, .55f - i * .27f, -.05f * i, 1.45f - i * .18f, .3f, .09f, i % 2 == 0 ? P.White : P.Ice, 0, 14 * s,
                    (34 - i * 15) * s);
            var f = w.gameObject.AddComponent<Flap>();
            f.side = s;
        }
    }

    public static void Jetpack(Transform t)
    {
        for (int s = -1; s <= 1; s += 2)
        {
            S.Cylinder(t, .33f * s, .15f, -.82f, .52f, .55f * 2, P.Grey);
            S.Ball(t, .33f * s, .7f, -.82f, .52f, P.Red);
            S.Cylinder(t, .33f * s, -.5f, -.82f, .4f, .12f * 2, P.Black);
        }
        S.Box(t, 0, .2f, -.72f, .4f, .3f, .3f, P.Black);
        t.gameObject.AddComponent<JetFlames>();
    }

    public static void StackOfPresents(Transform t)
    {
        Color[] c = { P.Red, P.Green, P.Gold };
        float y = -.3f;
        for (int i = 0; i < 3; i++)
        {
            float s = 1f - i * .22f;
            var g = new GameObject("p").transform;
            g.SetParent(t, false);
            g.localPosition = new Vector3(0, y + s / 2, -1.05f);
            g.localEulerAngles = new Vector3(0, i * 17 - 10, 0);
            S.Box(g, 0, 0, 0, s, s, s, c[i]);
            S.Box(g, 0, 0, 0, s * 1.03f, s * 1.03f, s * .2f, c[(i + 2) % 3]);
            S.Box(g, 0, 0, 0, s * .2f, s * 1.03f, s * 1.03f, c[(i + 2) % 3]);
            y += s;
        }
    }

    public static void CrossedCanes(Transform t)
    {
        for (int s = -1; s <= 1; s += 2)
        {
            var g = new GameObject("c").transform;
            g.SetParent(t, false);
            g.localPosition = new Vector3(0, .35f, -.7f - .1f * s);
            g.localEulerAngles = new Vector3(0, 0, 38 * s);
            for (int i = 0; i < 11; i++) S.Box(g, 0, -1.3f + i * .24f, 0, .2f, .24f, .2f, i % 2 == 0 ? P.Red : P.White);
            S.Box(g, .2f * s, 1.24f, 0, .24f, .2f, .2f, P.White);
            S.Box(g, .42f * s, 1.12f, 0, .2f, .4f, .2f, P.Red);
        }
    }
}

class Flap : MonoBehaviour
{
    public int side;

    void Update()
    {
        var m = GetComponentInParent<Santa>();
        float s = m ? m.Speed : 0;
        transform.localEulerAngles = new Vector3(0, (18 + 22 * Mathf.Sin(Time.time * (4 + Mathf.Min(s, 18) * .6f))) * side, 0);
    }
}

class JetFlames : MonoBehaviour
{
    float t;
    Santa m;

    void Update()
    {
        if (Fx.Level == 0) return;
        if (!m) m = GetComponentInParent<Santa>();
        if (!m || (t += Time.deltaTime) < .045f) return;
        t = 0;
        bool go = m.Speed > 9;
        for (int s = -1; s <= 1; s += 2)
            Fx.Glow(transform.TransformPoint(new Vector3(.33f * s, -.68f, -.82f)), -transform.up * (go ? 7 : 2.5f), go ? .55f : .3f, .22f,
                new Color(1f, .5f, .12f));
    }
}

// Five strips that swing with speed.
class CapeCloth : MonoBehaviour
{
    Transform[] seg = new Transform[5];
    float lift;
    Vector3 last;

    void Start()
    {
        var p = transform;
        for (int i = 0; i < 5; i++)
        {
            var g = new GameObject("s").transform;
            g.SetParent(p, false);
            g.localPosition = i == 0 ? Vector3.zero : new Vector3(0, -.4f, 0);
            S.Box(g, 0, -.2f, 0, 1.05f + i * .14f, .42f, .07f, P.Red);
            S.Box(g, 0, -.2f, .05f, .95f + i * .14f, .41f, .05f, P.Gold);
            seg[i] = g;
            p = g;
        }
        last = transform.position;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        var v = (transform.position - last) / dt;
        last = transform.position;
        float f = Mathf.Clamp(Vector3.Dot(v, transform.forward) * 1.1f - v.y * .8f, -3, 22);
        lift = Mathf.Lerp(lift, f, dt * 7);
        for (int i = 0; i < 5; i++)
            seg[i].localEulerAngles = new Vector3((i == 0 ? 6 : 0) + lift + Mathf.Sin(Time.time * (3 + lift * .3f) - i * .9f) * (2 + lift * .35f), 0,
                0);
    }
}
