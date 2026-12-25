using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using SantaKit;
using UnityEngine;

public class StudioExport : SantaMod
{
    readonly StringBuilder o = new StringBuilder();
    bool any;

    public override void OnEnable() { Kit.Me.StartCoroutine(Export()); }

    IEnumerator Export()
    {
        while (Santa.Living().Count == 0) yield return null;
        yield return new WaitForSeconds(1);
        var s = Santa.Living()[0];
        o.Append("[");
        foreach (var w in Weapons.All)
        {
            var ride = w as Ride;
            string type = ride != null ? "ride" : w is MeleeWeapon ? "melee" : w is ProjectileWeapon ? "projectile" : "gun";
            Begin("weapons", w.Mod.Info.Id, w.Name);
            o.Append("\"type\":\"" + type + "\",\"name\":" + Q(w.Name) + ",\"hint\":" + Q(w.Hint) + ",\"rarity\":\"" + w.Rarity.ToString().ToLower() + "\"");
            Num("delay", w.Delay);
            Num("moveSpeed", w.MoveSpeed);
            Num("ammo", w.Ammo);
            if (ride != null)
            {
                Num("seatHeight", ride.SeatHeight);
                Num("jumpSpeed", ride.JumpSpeed);
                Num("ramDamage", ride.RamDamage);
                Num("ramSpeed", ride.RamSpeed);
                Num("ramReach", ride.RamReach);
                if (ride.Rolls) o.Append(",\"rolls\":true");
                if (!ride.Tilts) o.Append(",\"tilts\":false");
                var f = new PoseFrame();
                f.Sit(ride.SeatHeight);
                ride.Pose(s, f);
                o.Append(",\"pose\":{\"seat\":" + Vec(f.Seat) + ",\"bodyTurn\":" + Vec(f.BodyTurn) + ",\"headTurn\":" + Vec(f.HeadTurn) + ",\"handLeft\":" + Vec(f.HandLeft)
                    + ",\"handRight\":" + Vec(f.HandRight) + ",\"footLeft\":" + Vec(f.FootLeft) + ",\"footRight\":" + Vec(f.FootRight)
                    + ",\"footLeftTurn\":" + Vec(f.FootLeftTurn) + ",\"footRightTurn\":" + Vec(f.FootRightTurn) + "}");
            }
            if (w is MeleeWeapon)
            {
                var m = (MeleeWeapon)w;
                Num("damage", m.Damage);
                Num("reach", m.Reach);
                Num("angle", m.Angle);
                Num("push", m.Push);
                Num("lift", m.Lift);
                Num("windUp", m.WindUp);
            }
            if (w is GunWeapon)
            {
                var g = (GunWeapon)w;
                Num("damage", g.Damage);
                Num("range", g.Range);
                Num("spread", g.Spread);
                Num("recoil", g.Recoil);
            }
            if (w is ProjectileWeapon)
            {
                var p = (ProjectileWeapon)w;
                Num("damage", p.Damage);
                Num("speed", p.Speed);
                Num("gravity", p.Gravity);
                Num("upward", p.Upward);
                Num("life", p.Life);
                Num("hitSize", p.HitSize);
                Num("blastRadius", p.BlastRadius);
                Num("blastDamage", p.BlastDamage);
                Num("blastPush", p.BlastPush);
                Num("kick", p.Kick);
                Num("recoil", p.Recoil);
                Parts("shot", p.BuildShot);
            }
            Parts("model", w.Build);
            o.Append("}}");
        }
        foreach (var c in Cosmetics.All)
        {
            if (c.Build == null) continue;
            var it = c;
            Begin("cosmetics", c.Mod.Info.Id, c.Name);
            o.Append("\"slot\":\"" + c.Slot.ToString().ToLower() + "\",\"name\":" + Q(c.Name));
            Parts("model", t => it.Build(t, s));
            o.Append("}}");
        }
        foreach (var e in Emotes.All)
        {
            // Eight beats, a pose every half beat.
            Begin("emotes", e.Mod.Info.Id, e.Name);
            o.Append("\"name\":" + Q(e.Name) + ",\"bpm\":" + N(e.Bpm) + ",\"beats\":8,\"tune\":" + e.TuneSeed + ",\"frames\":[");
            var rest = new EmotePose();
            for (int i = 0; i < 16; i++)
            {
                var p = e.Pose(i * .5f);
                o.Append((i > 0 ? "," : "") + "{\"beat\":" + N(i * .5f));
                Joint("root", p.Root, rest.Root);
                Joint("turn", p.Turn, rest.Turn);
                Joint("body", p.Body, rest.Body);
                Joint("bodyTurn", p.BodyTurn, rest.BodyTurn);
                Joint("headTurn", p.HeadTurn, rest.HeadTurn);
                Joint("handLeft", p.HandLeft, rest.HandLeft);
                Joint("handRight", p.HandRight, rest.HandRight);
                Joint("footLeft", p.FootLeft, rest.FootLeft);
                Joint("footRight", p.FootRight, rest.FootRight);
                o.Append("}");
            }
            o.Append("]}}");
        }
        o.Append("]");
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "santakit-models.json"), o.ToString());
        Debug.Log("[studio-export] done");
    }

    void Begin(string folder, string mod, string name)
    {
        o.Append((any ? "," : "") + "\n{\"folder\":\"" + folder + "\",\"mod\":\"" + mod + "\",\"name\":" + Q(name) + ",\"content\":{");
        any = true;
    }

    void Num(string key, float v) { o.Append(",\"" + key + "\":" + N(v)); }
    void Joint(string key, Vector3 v, Vector3 rest) { if ((v - rest).sqrMagnitude > .0004f) o.Append(",\"" + key + "\":" + Vec(v)); }
    static string N(float v) { return Math.Round(v, 3).ToString(CultureInfo.InvariantCulture); }
    static string Vec(Vector3 v) { return "[" + N(v.x) + "," + N(v.y) + "," + N(v.z) + "]"; }
    static Vector3 Small(Vector3 e) { return new Vector3(Mathf.DeltaAngle(0, e.x), Mathf.DeltaAngle(0, e.y), Mathf.DeltaAngle(0, e.z)); }
    static string Q(string s) { return "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; }

    void Parts(string key, Action<Transform> build)
    {
        var root = new GameObject("Export").transform;
        root.position = new Vector3(0, 500, 0);
        try { build(root); }
        catch (Exception e) { Debug.LogWarning("[studio-export] " + key + ": " + e.Message); }
        o.Append(",\"" + key + "\":{\"parts\":[");
        bool first = true;
        foreach (var f in root.GetComponentsInChildren<MeshFilter>())
        {
            string mesh = f.sharedMesh ? f.sharedMesh.name : "", shape = mesh.StartsWith("Cube") ? "box" : mesh.StartsWith("Sphere") ? "ball" : mesh.StartsWith("Cylinder") ? "cylinder"
                : mesh.StartsWith("Capsule") ? "capsule" : null;
            var r = f.GetComponent<Renderer>();
            if (shape == null || !r || !r.enabled || !r.sharedMaterial) continue;
            var m = r.sharedMaterial;
            bool glow = !m.HasProperty("_Color") && m.HasProperty("_TintColor");
            var c = glow ? m.GetColor("_TintColor") : m.color;
            var size = f.transform.lossyScale;
            if (shape == "cylinder") size.y *= 2;
            var turn = Small((Quaternion.Inverse(root.rotation) * f.transform.rotation).eulerAngles);
            o.Append((first ? "" : ",") + "{" + (shape == "box" ? "" : "\"shape\":\"" + shape + "\",") + "\"at\":" + Vec(root.InverseTransformPoint(f.transform.position)) + ",\"size\":" + Vec(size)
                + (turn.sqrMagnitude > .01f ? ",\"turn\":" + Vec(turn) : "") + ",\"color\":\"#" + ColorUtility.ToHtmlStringRGB(c).ToLower() + "\"" + (glow ? ",\"glow\":true" : "") + "}");
            first = false;
        }
        o.Append("]}");
        UnityEngine.Object.Destroy(root.gameObject);
    }
}
