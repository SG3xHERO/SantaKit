using System.Collections.Generic;
using UnityEngine;
using SantaKit;

public class KingOfTheChimney : SantaMod
{
    public override void OnEnable()
    {
        var mode = new KingMode();
        Add(mode);
        Listen("ring", v => mode.Show(Net.ToVector(v[0]), Net.ToWhole(v[1]), v[2]));
    }
}

public class KingMode : GameMode
{
    const float Radius = 6.5f, Stay = 40;

    public KingMode()
    {
        Name = "King of the Chimney";
        Description = "Hold the ring alone to score a point every second. The ring moves every 40 seconds.";
        Goal = "Hold the ring by yourself. First to 60 points";
        PointsToWin = 60;
        Minutes = 8;
    }

    // ---- host ----
    Vector3 ring;
    float moveIn, point, tell;
    int state;
    string holder = "";

    public override void OnStart()
    {
        moveIn = 0;
        point = 0;
    }

    public override void OnSpawn(Santa s) { s.State.EquippedWeapon = 1; }
    public override void OnDied(Santa victim, Santa killer, string how) { }
    public override Vector3? BotGoal(Santa bot) { return ring; }

    void Move()
    {
        var l = new List<Vector3>();
        foreach (var p in Object.FindObjectsOfType<WeaponDropPoint>())
        {
            float d;
            if ((p.transform.position - ring).magnitude > 12 && Santa.GroundBelow(p.transform.position, out d) && d < 6)
                l.Add(p.transform.position - Vector3.up * d);
        }
        if (l.Count > 0) ring = l[Random.Range(0, l.Count)];
        moveIn = Stay;
        tell = 0;
    }

    public override void OnTick(float dt)
    {
        if ((moveIn -= dt) < 0) Move();
        Santa one = null;
        int n = 0;
        foreach (var s in Santa.Living())
        {
            if (s.IsPractice) continue;
            var d = s.transform.position - ring;
            if (Mathf.Abs(d.y) > 5) continue;
            d.y = 0;
            if (d.magnitude > Radius) continue;
            n++;
            one = s;
        }
        int now = n == 0 ? 0 : n == 1 ? 1 : 2;
        string who = n == 1 ? one.DisplayName : "";
        if (n == 1 && (point += dt) >= 1)
        {
            point -= 1;
            Score.Add(one, 1);
        }
        if (now != state || who != holder || (tell -= dt) < 0)
        {
            state = now;
            holder = who;
            tell = 2;
            Mod.Send("ring", ring, state, who);
        }
    }

    // ---- everyone ----
    Transform model;
    Vector3 at;
    int seen;
    string king = "";
    float shownAt = -9;

    public void Show(Vector3 p, int s, string who)
    {
        if (!model || (p - at).sqrMagnitude > 1)
        {
            if (model) Object.Destroy(model.gameObject);
            model = Shapes.Group(null, "Ring", p.x, p.y, p.z);
            for (int i = 0; i < 24; i++)
            {
                float a = i * 15 * Mathf.Deg2Rad;
                var c = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * Radius;
                Shapes.Box(model, c.x, .25f, c.z, 1.55f, .5f, .6f, i % 2 == 0 ? new Color(.62f, .2f, .16f) : new Color(.72f, .3f, .22f), 0, i * 15);
                Shapes.Box(model, c.x, .55f, c.z, 1.6f, .14f, .7f, Palette.White, 0, i * 15);
            }
            Fx.Beacon(model, 5, 45, Palette.Gold);
            Fx.Ring(p + Vector3.up * .3f, 22, 1, new Color(1, .8f, .3f, .7f), Fx.Flat);
            Fx.Play("tick", p, .8f);
        }
        at = p;
        seen = s;
        king = who;
        shownAt = Time.time;
    }

    public override void OnUpdate(float dt)
    {
        if (model && Time.time - shownAt > 5) Object.Destroy(model.gameObject);
    }

    public override void OnGui()
    {
        var cam = Camera.main;
        if (!model || !cam) return;
        float u = Ui.U;
        var p = cam.WorldToScreenPoint(at + Vector3.up * 6);
        var c = seen == 2 ? new Color(1, .45f, .4f) : seen == 1 ? Ui.Gold : Color.white;
        string s = seen == 2 ? "Contested" : seen == 1 ? king : "Take the ring";
        float x = p.x, y = Screen.height - p.y;
        if (p.z < 0)
        {
            x = Screen.width - x;
            y = Screen.height;
        }
        float w = Ui.TextWidth(s, .9f) + u * 2;
        x = Mathf.Clamp(x, w / 2 + u, Screen.width - w / 2 - u);
        y = Mathf.Clamp(y, u * 6, Screen.height - u * 10);
        var r = new Rect(x - w / 2, y, w, u * 1.8f);
        Ui.Fill(r, Ui.Glass, 3);
        Ui.Text(r, s, .9f, c, TextAnchor.MiddleCenter);
        var me = Santa.Mine;
        if (me)
            Ui.Text(new Rect(r.x, r.yMax, w, u * 1.2f), Mathf.RoundToInt((me.transform.position - at).magnitude) + " m", .7f, new Color(1, 1, 1, .8f), TextAnchor.MiddleCenter);
    }
}
