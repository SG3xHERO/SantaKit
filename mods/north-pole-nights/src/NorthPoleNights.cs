using System.Collections.Generic;
using UnityEngine;
using SantaKit;
using P = SantaKit.Palette;

public class NorthPoleNights : SantaMod
{
    Sky sky;
    Setting snow, aurora, lights;
    GameObject root;
    bool lit;

    public override void OnEnable()
    {
        snow = Settings.Toggle("snow", "Snowfall", true);
        aurora = Settings.Toggle("aurora", "Northern lights", true);
        lights = Settings.Toggle("lights", "Fairy lights in the trees", true);
        sky = Sky.Night();
        sky.OnlyOriginalMap = true;
        snow.Changed = aurora.Changed = () =>
        {
            sky.Snow = snow.On;
            sky.Aurora = aurora.On;
            Sky.Refresh();
        };
        sky.Snow = snow.On;
        sky.Aurora = aurora.On;
        Add(sky);
        lights.Changed = () => { if (root) Object.Destroy(root); lit = false; };
    }

    public override void OnDisable()
    {
        if (root) Object.Destroy(root);
    }

    public override void OnMatchStart() { lit = false; }

    public override void OnUpdate(float dt)
    {
        if (Maps.Current != null)
        {
            if (root) Object.Destroy(root);
            lit = false;
            return;
        }
        if (!lit && lights.On)
        {
            lit = true;
            Decorate();
        }
    }

    static readonly Color[] glow = { new Color(1, .15f, .35f), new Color(.1f, .9f, 1), new Color(.75f, .25f, 1), new Color(.2f, 1, .45f) };

    void Decorate()
    {
        root = new GameObject("Fairy lights");
        var t = root.transform;
        int lamps = 0;
        foreach (var r in Object.FindObjectsOfType<MeshRenderer>())
        {
            if (!r.sharedMaterial || !r.sharedMaterial.name.StartsWith("PineTree") || r.bounds.size.y < 3) continue;
            var b = r.bounds;
            if (new Vector2(b.center.x, b.center.z).magnitude > 130) continue;
            Fx.Halo(t, b.center + Vector3.up * (b.extents.y + .5f), 4, new Color(1, .75f, .25f, .28f));
            for (int i = 0; i < 14; i++)
            {
                float h = i / 14f, rad = (1 - h) * Mathf.Max(b.extents.x, b.extents.z) * .95f + .2f;
                Fx.Halo(t, new Vector3(b.center.x + Mathf.Cos(i * 2.4f) * rad, b.min.y + b.size.y * (.18f + h * .75f),
                    b.center.z + Mathf.Sin(i * 2.4f) * rad), .8f, P.Alpha(P.Hue(i * .27f), .6f));
            }
            if (lamps < 8)
                Fx.Lamp(t, b.center + Vector3.up * b.extents.y * .4f - new Vector3(b.center.x, 0, b.center.z).normalized * 4, glow[lamps++ % 4], 18,
                    .55f);
        }
    }
}
