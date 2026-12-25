using System.Collections.Generic;
using UnityEngine;
using SantaKit;

public class CookiesAndMilk : SantaMod
{
    class Plate
    {
        public int id;
        public Vector3 at;
        public Transform model;
        public float heard;
    }

    Setting heals, seconds, most;
    readonly List<Plate> plates = new List<Plate>(); // host
    readonly Dictionary<int, Plate> seen = new Dictionary<int, Plate>(); // everyone
    float next, tell;
    int ids;

    public override void OnEnable()
    {
        heals = Settings.Slider("heals", "Health from one plate", 40, 10, 100, 5);
        seconds = Settings.Slider("seconds", "Seconds between plates", 14, 4, 60);
        most = Settings.Slider("most", "Most at the same time", 4, 1, 12);
        Listen("plate", v => Show(Net.ToWhole(v[0]), Net.ToVector(v[1])));
        Listen("eaten", v => Eaten(Net.ToWhole(v[0]), v[1]));
    }

    public override void OnDisable() { Clear(); }
    public override void OnMatchStart() { Clear(); }

    void Clear()
    {
        foreach (var p in seen.Values)
            if (p.model) Object.Destroy(p.model.gameObject);
        seen.Clear();
        plates.Clear();
    }

    // ---- host ----
    public override void OnRoundStart()
    {
        plates.Clear();
        next = 5;
    }

    public override void OnRoundEnd() { plates.Clear(); }

    void PutOne()
    {
        var all = Object.FindObjectsOfType<WeaponDropPoint>();
        if (all.Length == 0) return;
        for (int tries = 0; tries < 12; tries++)
        {
            var o = Random.insideUnitCircle * 12;
            var p = all[Random.Range(0, all.Length)].transform.position + new Vector3(o.x, 2, o.y);
            float d;
            if (!Santa.GroundBelow(p, out d) || d > 7 || d < -3) continue;
            p.y -= d;
            if (Physics.CheckSphere(p + Vector3.up * 2, 1.2f, 1 << LayerMask.NameToLayer("Environment"))) continue;
            if (plates.Exists(x => (x.at - p).magnitude < 14)) continue;
            plates.Add(new Plate { id = ++ids, at = p });
            tell = 0;
            return;
        }
    }

    public override void OnHostTick(float dt)
    {
        if (!GameModeManager.Instance.IsRoundActive()) return;
        if ((next -= dt) < 0)
        {
            next = seconds.Value;
            if (plates.Count < most.Index) PutOne();
        }
        if ((tell -= dt) < 0)
        {
            tell = 2;
            foreach (var p in plates) Send("plate", p.id, p.at);
        }
        foreach (var s in Santa.Living())
            for (int i = plates.Count - 1; i >= 0; i--)
            {
                if ((s.transform.position - plates[i].at).magnitude > 2.6f || Combat.Heal(s, heals.Index) == 0) continue;
                Send("eaten", plates[i].id, s.Key);
                plates.RemoveAt(i);
            }
    }

    // ---- everyone ----
    void Show(int id, Vector3 at)
    {
        Plate p;
        if (!seen.TryGetValue(id, out p))
        {
            seen[id] = p = new Plate { id = id, at = at };
            var t = p.model = Shapes.Group(null, "Cookies", at.x, at.y, at.z);
            Shapes.Cylinder(t, 0, .12f, 0, 2.4f, .16f, Palette.White);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.1f;
                float x = Mathf.Sin(a) * .5f - .25f, z = Mathf.Cos(a) * .5f;
                Shapes.Cylinder(t, x, .3f + i * .12f, z, .85f, .18f, new Color(.72f, .45f, .2f), 8);
                for (int k = 0; k < 3; k++)
                    Shapes.Box(t, x + Mathf.Sin(k * 2.1f) * .22f, .42f + i * .12f, z + Mathf.Cos(k * 2.1f) * .22f, .12f, .1f, .12f, new Color(.25f, .13f, .06f));
            }
            Shapes.Cylinder(t, .75f, .75f, .1f, .55f, 1.1f, Palette.White);
            Shapes.Cylinder(t, .75f, 1.25f, .1f, .6f, .1f, Palette.Ice);
            Fx.Beacon(t, 1.6f, 6, new Color(.4f, 1, .55f));
            Fx.Halo(t, Vector3.up * .9f, 4, new Color(.4f, 1, .5f, .16f));
        }
        p.heard = Time.time;
    }

    void Eaten(int id, string key)
    {
        Plate p;
        if (!seen.TryGetValue(id, out p)) return;
        if (p.model) Object.Destroy(p.model.gameObject);
        seen.Remove(id);
        Fx.Play("pop", p.at, .8f);
        Fx.Burst(p.at + Vector3.up, 14, 7, .25f, .7f, i => i % 2 == 0 ? new Color(.72f, .45f, .2f) : Palette.White);
        var s = Santa.FromKey(key);
        if (s && s.IsMine) Kit.Toast("Cookies and milk", "Much better", 1.5f);
    }

    public override void OnUpdate(float dt)
    {
        List<int> gone = null;
        foreach (var p in seen.Values)
        {
            if (p.model) p.model.Rotate(0, 40 * dt, 0);
            if (Time.time - p.heard < 5) continue;
            if (gone == null) gone = new List<int>();
            gone.Add(p.id);
            if (p.model) Object.Destroy(p.model.gameObject);
        }
        if (gone != null) foreach (var i in gone) seen.Remove(i);
    }

    public override Vector3? BotGoal(Santa bot)
    {
        if (bot.State.HitPoints > 55) return null;
        Vector3? best = null;
        float near = 45;
        foreach (var p in plates)
        {
            float d = (p.at - bot.transform.position).magnitude;
            if (d >= near) continue;
            near = d;
            best = p.at;
        }
        return best;
    }
}
