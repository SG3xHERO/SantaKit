using UnityEngine;
using SantaKit;

public class Blizzard : SantaMod
{
    const int Sides = 60;
    Setting wait, closing, hurts;

    public override void OnEnable()
    {
        wait = Settings.Slider("wait", "Seconds until it comes", 50, 10, 300, 10);
        closing = Settings.Slider("closing", "Seconds until it is all around you", 80, 20, 300, 10);
        hurts = Settings.Slider("hurts", "Damage each second", 6, 1, 50);
        Listen("storm", v =>
        {
            centre = Net.ToVector(v[0]);
            radius = Net.ToNumber(v[1]);
            speed = Net.ToNumber(v[2]);
            heard = Time.time;
        });
    }

    public override void OnDisable() { if (wall) Object.Destroy(wall); }

    public override void OnMatchStart()
    {
        on = false;
        heard = -9;
    }

    // ---- host ----
    bool on;
    float started, far, bite, tell;

    static bool OneLife { get { return Modes.Current == null || !Modes.Current.Respawns; } }

    public override void OnRoundStart()
    {
        started = Time.time;
        on = false;
    }

    public override void OnRoundEnd()
    {
        if (on) Send("storm", Vector3.zero, 0, 0);
        on = false;
    }

    void Begin()
    {
        on = true;
        // It ends around one of the places where presents land, so there is always ground.
        var all = Object.FindObjectsOfType<WeaponDropPoint>();
        centre = all.Length == 0 ? Vector3.zero : all[Random.Range(0, all.Length)].transform.position;
        far = 20;
        foreach (var p in Object.FindObjectsOfType<SpawnPoint>()) far = Mathf.Max(far, (p.transform.position - centre).magnitude + 12);
        Chat.Say("A blizzard is coming. Get to the middle!");
        tell = 0;
    }

    public override void OnHostTick(float dt)
    {
        if (!GameModeManager.Instance.IsRoundActive() || !OneLife) return;
        if (!on)
        {
            if (Time.time - started > wait.Value && Santa.Living().Count > 1) Begin();
            return;
        }
        float k = Mathf.Clamp01((Time.time - started - wait.Value) / closing.Value), now = Mathf.Lerp(far, 5, k);
        if ((tell -= dt) < 0)
        {
            tell = 2;
            Send("storm", centre, now, k < 1 ? (far - 5) / closing.Value : 0);
        }
        if ((bite -= dt) > 0) return;
        bite = 1;
        foreach (var s in Santa.Living())
            if (Outside(s.transform.position, now)) Combat.Hurt(s, s, hurts.Index, s.transform.forward, null, "froze");
    }

    // ---- everyone ----
    Vector3 centre;
    float radius, speed, heard = -9;
    GameObject wall;
    Material paint;

    bool Outside(Vector3 p, float r)
    {
        p -= centre;
        p.y = 0;
        return p.magnitude > r;
    }

    bool Showing { get { return Time.time - heard < 5 && radius > 0; } }

    public override void OnUpdate(float dt)
    {
        if (!Showing)
        {
            if (wall) Object.Destroy(wall);
            return;
        }
        radius = Mathf.Max(5, radius - speed * dt);
        if (!wall) BuildWall();
        wall.transform.position = centre - Vector3.up * 25;
        wall.transform.localScale = new Vector3(radius, 70, radius);
        paint.mainTextureOffset = new Vector2(Time.time * .05f, -Time.time * .1f);
        if (Fx.Level == 0) return;
        for (int i = 0; i < 2; i++)
        {
            float a = Random.value * Mathf.PI * 2;
            var p = centre + new Vector3(Mathf.Sin(a) * radius, Random.Range(0f, 9f), Mathf.Cos(a) * radius);
            Fx.Glow(p, new Vector3(Mathf.Cos(a), .1f, -Mathf.Sin(a)) * 12, 1.6f, .9f, new Color(.8f, .9f, 1, .5f));
        }
    }

    static float Cloud(float x, float y)
    {
        return Mathf.PerlinNoise(x * .07f + 50, y * .07f + 50) * .65f + Mathf.PerlinNoise(x * .19f + 90, y * .19f + 90) * .35f;
    }

    void BuildWall()
    {
        wall = new GameObject("Blizzard");
        var v = new Vector3[(Sides + 1) * 2];
        var uv = new Vector2[v.Length];
        var c = new Color[v.Length];
        var t = new int[Sides * 12];
        for (int i = 0; i <= Sides; i++)
        {
            float a = i * Mathf.PI * 2 / Sides;
            v[i * 2] = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
            v[i * 2 + 1] = v[i * 2] + Vector3.up;
            uv[i * 2] = new Vector2(i * 6f / Sides, 0);
            uv[i * 2 + 1] = new Vector2(i * 6f / Sides, 1.5f);
            c[i * 2] = Color.white;
            c[i * 2 + 1] = new Color(1, 1, 1, .15f); // thinner towards the sky
            if (i == Sides) break;
            int n = i * 12, q = i * 2;
            int[] f = { q, q + 1, q + 2, q + 1, q + 3, q + 2, q, q + 2, q + 1, q + 1, q + 2, q + 3 };
            f.CopyTo(t, n);
        }
        var m = new Mesh { vertices = v, uv = uv, colors = c, triangles = t };
        m.RecalculateBounds();
        wall.AddComponent<MeshFilter>().sharedMesh = m;
        var tex = new Texture2D(64, 64, TextureFormat.ARGB32, true) { wrapMode = TextureWrapMode.Repeat };
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                // Soft clouds. Mixing it with itself, shifted by its own size, hides the edges.
                float n = Cloud(x, y) * (64 - x) * (64 - y) + Cloud(x - 64, y) * x * (64 - y) + Cloud(x, y - 64) * (64 - x) * y + Cloud(x - 64, y - 64) * x * y;
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(.3f + (n / 4096 - .5f) * 1.1f)));
            }
        tex.Apply();
        paint = Shapes.Glow(new Color(.36f, .47f, .62f, .4f));
        paint.mainTexture = tex;
        var r = wall.AddComponent<MeshRenderer>();
        r.sharedMaterial = paint;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    public override void OnGui()
    {
        var me = Santa.Mine;
        if (!Showing || !me || !me.Alive || !Outside(me.transform.position, radius)) return;
        float u = Ui.U;
        Ui.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.75f, .87f, 1, .2f + .08f * Mathf.Sin(Time.time * 5)));
        Ui.Big(new Rect(0, Screen.height * .3f, Screen.width, u * 2.4f), "You are freezing!", 1.8f, Color.white, TextAnchor.MiddleCenter);
        var to = Quaternion.Inverse(me.transform.rotation) * (centre - me.transform.position);
        string way = Mathf.Abs(to.x) > Mathf.Abs(to.z) ? to.x > 0 ? "right" : "left" : to.z > 0 ? "ahead" : "behind you";
        Ui.Text(new Rect(0, Screen.height * .3f + u * 2.6f, Screen.width, u * 1.6f), "Shelter is " + way, 1.1f, Color.white, TextAnchor.MiddleCenter);
    }

    public override Vector3? BotGoal(Santa bot)
    {
        return on && Outside(bot.transform.position, Mathf.Max(4, radius - 4)) ? centre : (Vector3?)null;
    }
}
