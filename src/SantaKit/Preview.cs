using System;
using System.Collections.Generic;
using UnityEngine;

namespace SantaKit
{
    /// <summary>The Santa on the "My Santa" page of the main menu, where there is no real one to look at. It stands far below the scene, with its own light and camera.</summary>
    static class Preview
    {
        const int Layer = 31;
        static GameObject stage;
        static Transform figure, tilt;
        static Camera camera;
        static RenderTexture picture;
        static readonly List<GameObject> worn = new List<GameObject>();
        static Material plain;
        static string shows;
        static float yaw = 200, still, height;
        static int seen;
        static bool dragging, failed;
        static readonly List<Renderer> hidden = new List<Renderer>();

        static void Build()
        {
            var prefab = Bolt.PrefabDatabase.Find(BoltPrefabs.SantaCharacter);
            stage = new GameObject("SantaKitPreview");
            stage.SetActive(false); // so that nothing on the copy wakes up
            stage.transform.position = new Vector3(0, -3000, 0);
            var copy = UnityEngine.Object.Instantiate(prefab, stage.transform);
            var body = copy.GetComponent<SantaCharacterController>();
            tilt = body.TiltRoot;
            height = tilt.localPosition.y;
            Strip(copy);
            figure = copy.transform;
            figure.localPosition = Vector3.zero;

            camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(stage.transform, false);
            camera.transform.localPosition = new Vector3(0, 2.8f, -9.8f);
            camera.transform.localRotation = Quaternion.Euler(4, 0, 0);
            camera.fieldOfView = 37;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 40;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.renderingPath = RenderingPath.Forward;
            camera.enabled = false;

            Lamp(new Vector3(35, 35, 0), new Color(1, .95f, .86f), .62f);
            Lamp(new Vector3(20, -120, 0), new Color(.55f, .7f, 1), .3f);
            // The menu's own Santa would only stand in the way.
            var other = GameObject.Find("SantaCharacter");
            if (other)
                foreach (var r in other.GetComponentsInChildren<Renderer>())
                    if (r.enabled)
                    {
                        r.enabled = false;
                        hidden.Add(r);
                    }
            stage.SetActive(true);
            shows = null;
        }

        static void Lamp(Vector3 turn, Color color, float strength)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(stage.transform, false);
            l.transform.localRotation = Quaternion.Euler(turn);
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = strength;
            l.cullingMask = 1 << Layer;
            l.renderMode = LightRenderMode.ForcePixel;
        }

        // Only Santa's own shapes stay: the game's model also carries its reindeer and every old weapon. Some parts need others, so it goes round until nothing is left.
        static void Strip(GameObject o)
        {
            for (int round = 0; round < 6; round++)
            {
                bool any = false;
                var all = o.GetComponentsInChildren<Component>(true);
                for (int i = all.Length - 1; i >= 0; i--) // what comes later needs what comes first
                {
                    var c = all[i];
                    if (!c || c is Transform || c is MeshFilter || IsSanta(c as MeshRenderer)) continue;
                    any = true;
                    UnityEngine.Object.DestroyImmediate(c);
                }
                if (!any) return;
            }
        }

        // The reindeer's parts have the same names, but not the same skin.
        static bool IsSanta(MeshRenderer r)
        {
            return r && Cosmetics.IsBody(r.name) && r.sharedMaterial && r.sharedMaterial.name.StartsWith("SantaModel");
        }

        static void Dress()
        {
            var o = Cosmetics.Mine;
            if (shows == o.ToString()) return;
            shows = o.ToString();
            Cosmetics.PutOn(figure, tilt, o, o[Slot.Suit], null, worn, ref plain);
            foreach (var t in stage.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
        }

        /// <summary>Draws it into a part of the menu. Drag to turn it.</summary>
        internal static void Draw(Rect r)
        {
            if (failed) return;
            var e = Event.current;
            if (e.type == EventType.MouseDown && r.Contains(e.mousePosition)) dragging = true;
            if (e.type == EventType.MouseUp) dragging = false;
            if (e.type != EventType.Repaint) return;
            try
            {
                if (!stage) Build();
                Dress();
                seen = Time.frameCount;
                int w = Mathf.Max(64, (int)r.width), h = Mathf.Max(64, (int)r.height);
                if (!picture || picture.width != w || picture.height != h)
                {
                    if (picture) picture.Release();
                    picture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                    camera.targetTexture = picture;
                }
                GUI.DrawTexture(r, picture, ScaleMode.StretchToFill, true);
            }
            catch (Exception x)
            {
                failed = true;
                Kit.Log.LogWarning("No preview of your Santa: " + x);
                Close();
            }
        }

        internal static void Tick()
        {
            if (!stage) return;
            if (Time.frameCount - seen > 30) { Close(); return; }
            float dt = Time.unscaledDeltaTime;
            if (dragging)
            {
                yaw -= Input.GetAxisRaw("Mouse X") * 6;
                still = 2.5f;
            }
            else if ((still -= dt) < 0) yaw += dt * 22;
            figure.localRotation = Quaternion.Euler(0, yaw, 0);
            tilt.localPosition = new Vector3(tilt.localPosition.x, height + Mathf.Sin(Time.unscaledTime * 2.4f) * .04f, tilt.localPosition.z);
            if (!camera.targetTexture) return;
            // The menu's fog and mood are not for this picture.
            bool fog = RenderSettings.fog;
            var ambient = RenderSettings.ambientLight;
            var mode = RenderSettings.ambientMode;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.3f, .32f, .39f);
            camera.cullingMask = 1 << Layer;
            camera.Render();
            RenderSettings.fog = fog;
            RenderSettings.ambientMode = mode;
            RenderSettings.ambientLight = ambient;
        }

        static void Close()
        {
            if (stage) UnityEngine.Object.Destroy(stage);
            stage = null;
            foreach (var r in hidden)
                if (r) r.enabled = true;
            hidden.Clear();
            worn.Clear();
            plain = null;
            if (picture) picture.Release();
            picture = null;
            dragging = false;
        }
    }
}
