#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using Leidian.Battle;
using UnityEditor;
using UnityEngine;

namespace Leidian.Editor
{
    internal static partial class RailSceneBuilder
    {
        const string Dir = M1SceneBuilder.Art + "Rail/";
        static Material[] palette;
        static readonly Dictionary<PrimitiveType, Mesh> shapes = new Dictionary<PrimitiveType, Mesh>();
        static readonly List<Transform> sections = new List<Transform>();
        static Material glow, smoke;

        static GameObject Child(string name, Transform parent)
        { var go = new GameObject(name); go.transform.SetParent(parent, false); return go; }

        static Mesh Shape(PrimitiveType type)
        {
            if (!shapes.TryGetValue(type, out var mesh))
            {
                var temp = GameObject.CreatePrimitive(type);
                mesh = temp.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(temp);
                shapes[type] = mesh;
            }
            return mesh;
        }

        static GameObject Draw(string name, Transform parent, Mesh mesh, params Material[] materials)
        {
            var go = Child(name, parent);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = materials;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        static Material Paint(string name, string shader, Color tint, Texture tex = null, float gloss = 0.35f, float emission = 0f)
        {
            string path = Dir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader);
            if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else if (sh && m.shader != sh) { m.shader = sh; }
            if (m.HasProperty("_Color")) m.color = tint;
            if (m.HasProperty("_Tint")) m.SetColor("_Tint", tint);
            if (tex) m.mainTexture = tex;
            if (m.HasProperty("_Gloss")) { m.SetFloat("_Gloss", gloss); m.SetFloat("_Emission", emission); }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Mesh Bake(string name, List<CombineInstance>[] groups)
        {
            var sub = new List<CombineInstance>();
            var temporary = new List<Mesh>();
            foreach (var g in groups)
            {
                var piece = new Mesh();
                if (g.Count > 0) piece.CombineMeshes(g.ToArray(), true, true);
                else { piece.vertices = new[] { Vector3.zero }; piece.SetIndices(new int[0], MeshTopology.Triangles, 0); }
                temporary.Add(piece);
                sub.Add(new CombineInstance { mesh = piece, transform = Matrix4x4.identity });
            }
            string path = Dir + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear();
            mesh.CombineMeshes(sub.ToArray(), false, true);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            foreach (var m in temporary) Object.DestroyImmediate(m);
            return mesh;
        }

        sealed class Kit
        {
            readonly List<CombineInstance>[] groups = new List<CombineInstance>[6];
            public Kit() { for (int i = 0; i < groups.Length; i++) groups[i] = new List<CombineInstance>(); }
            public void Add(PrimitiveType shape, int mat, float x, float y, float z, float width, float height, float length, float tilt = 0f)
            {
                groups[mat].Add(new CombineInstance { mesh = Shape(shape), transform = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0, 0, tilt), new Vector3(width, height, length)) });
            }
            public Mesh Save(string name) { return Bake(name, groups); }
        }

        static Mesh Bridge()
        {
            var k = new Kit();
            foreach (int sign in new[] { -1, 1 })
            {
                k.Add(PrimitiveType.Cube, 1, sign * 24, -12, 0, 5, 48, 9);
                k.Add(PrimitiveType.Cube, 0, sign * 23.5f, -11, 0, 4, 45, 10);
                k.Add(PrimitiveType.Cube, 5, sign * 17, 8, 0, 3, 18, 6, -sign * 45);
                k.Add(PrimitiveType.Cube, 4, sign * 21.5f, 1, -5.2f, 0.4f, 6, 0.4f);
                for (int i = 0; i < 6; i++) k.Add(PrimitiveType.Cube, 3, sign * 24, -26 + i * 6, -5.1f, 4.2f, 0.75f, 0.4f);
            }
            k.Add(PrimitiveType.Cube, 0, 0, 14, 0, 56, 3.5f, 9);
            k.Add(PrimitiveType.Cube, 1, 0, 12.4f, 0.5f, 48, 1.2f, 7);
            for (int i = -5; i <= 5; i++) { k.Add(PrimitiveType.Cube, 5, i * 4.6f, 15.9f, 0, 1.25f, 1.2f, 10); k.Add(PrimitiveType.Cube, 4, i * 4.6f, 13.4f, -4.6f, 1.05f, 0.33f, 0.16f); }
            return k.Save("Transit bridge");
        }

        static Mesh Tower()
        {
            var k = new Kit();
            k.Add(PrimitiveType.Cylinder, 0, 0, -22, 0, 12, 32, 12);
            k.Add(PrimitiveType.Cylinder, 5, 0, -48, 0, 19, 9, 19);
            k.Add(PrimitiveType.Sphere, 0, 0, 10, 0, 18, 15, 18);
            for (int i = 0; i < 5; i++) k.Add(PrimitiveType.Cylinder, 1, 0, -29 + i * 9, 0, 12.4f, 0.28f, 12.4f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                k.Add(PrimitiveType.Cube, 5, Mathf.Cos(a) * 5.9f, -15, Mathf.Sin(a) * 5.9f, 0.72f, 46, 0.72f);
            }
            k.Add(PrimitiveType.Cylinder, 5, 0, 18, 0, 2.2f, 5, 2.2f);
            k.Add(PrimitiveType.Sphere, 4, 0, 23, 0, 1.65f, 1.65f, 1.65f);
            return k.Save("Relay spire");
        }

        static Mesh Hull()
        {
            var k = new Kit();
            k.Add(PrimitiveType.Sphere, 0, 0, 0, 29, 92, 85, 80);
            foreach (int sign in new[] { -1, 1 })
            {
                k.Add(PrimitiveType.Sphere, 0, sign * 43, -6, 31, 49, 54, 51);
                k.Add(PrimitiveType.Cylinder, 1, sign * 41, -15, 30, 49, 1, 52);
                k.Add(PrimitiveType.Sphere, 5, sign * 23, 24, 35, 32, 27, 32);
                k.Add(PrimitiveType.Cylinder, 1, sign * 31, 29, 36, 5, 6, 5);
                k.Add(PrimitiveType.Sphere, 4, sign * 31, 35, 36, 2.5f, 3, 2.5f);
            }
            for (int i = -4; i <= 4; i++) k.Add(PrimitiveType.Cube, 1, i * 5.5f, -9, -7, 2, 3.4f, 5);
            return k.Save("Citadel");
        }

        static void Wall(Transform parent, Vector3 centre, Vector3 size)
        { var go = Child("Structural collision", parent); go.layer = 8; var c = go.AddComponent<BoxCollider>(); c.center = centre; c.size = size; }

        static Transform Site(string name, Transform parent, Mesh mesh, float seconds, float x, float y)
        {
            float s = seconds * RailCourse.Speed;
            var t = Draw(name, parent, mesh, palette).transform;
            t.SetPositionAndRotation(RailCourse.Point(s, x, y), RailCourse.Attitude(s));
            sections.Add(t);
            return t;
        }

        static AudioClip SynthSfx(string name, float seconds, System.Func<float, float, float> generator)
        {
            string path = Dir + name + ".wav";
            int rate = 22050;
            int n = (int)(rate * seconds);
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + 2 * n);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
                w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(2 * n);
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / rate;
                    float u = (float)i / n;
                    float sample = Mathf.Clamp(generator(t, u), -1f, 1f);
                    w.Write((short)(sample * 28000f));
                }
            }
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        // 132 BPM High-Energy Synthwave / Orchestral Air-Combat BGM Loop (8 bars = 14.545s)
        static AudioClip SynthCombatBgm(string name)
        {
            string path = Dir + name + ".wav";
            int rate = 22050;
            float bpm = 132f;
            float beatSec = 60f / bpm;
            float totalSec = beatSec * 32f; // 8 bars of 4/4 -> seamless loop
            int n = (int)(rate * totalSec);

            // Heroic D-minor Ace Combat / Raiden progression: Dm -> Bb -> C -> A7 -> Dm -> F -> Gm -> A
            float[] bassHz = { 73.42f, 73.42f, 58.27f, 65.41f, 73.42f, 87.31f, 98.00f, 110.00f };
            float[] leadMelody =
            {
                587.33f, 659.25f, 698.46f, 880.00f, 783.99f, 698.46f, 659.25f, 587.33f,
                466.16f, 587.33f, 698.46f, 783.99f, 659.25f, 587.33f, 523.25f, 659.25f,
                587.33f, 698.46f, 880.00f, 1046.5f, 880.00f, 783.99f, 698.46f, 659.25f,
                783.99f, 880.00f, 932.33f, 880.00f, 880.00f, 783.99f, 659.25f, 554.37f
            };

            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + 2 * n);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
                w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(2 * n);

                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / rate;
                    float beat = t / beatSec;
                    int bar = Mathf.Min(7, (int)(beat / 4f));
                    float beatFrac = beat - Mathf.Floor(beat);
                    float step16 = (beat * 4f) - Mathf.Floor(beat * 4f);
                    int stepIdx = (int)(beat * 4f);

                    // 1. Punchy 4-on-the-floor kick drum
                    float kickEnv = Mathf.Exp(-14f * beatFrac);
                    float kick = Mathf.Sin(2f * Mathf.PI * (48f + 95f * Mathf.Exp(-24f * beatFrac)) * beatFrac * beatSec) * kickEnv * 0.42f;

                    // 2. Crisp off-beat snare + 16th hi-hat energy
                    int beatInBar = ((int)beat) % 4;
                    float snare = (beatInBar == 1 || beatInBar == 3) ? WhiteNoise(i * 3) * Mathf.Exp(-18f * beatFrac) * 0.22f : 0f;
                    float hat = WhiteNoise(i * 7 + 13) * Mathf.Exp(-38f * step16) * ((stepIdx % 2 == 1) ? 0.11f : 0.05f);

                    // 3. Driving 16th-note octave synthwave saw-bass
                    float bHz = bassHz[bar] * ((stepIdx % 2 == 1) ? 2f : 1f);
                    float bPhase = (t * bHz) % 1f;
                    float bass = ((bPhase * 2f - 1f) * 0.65f + Mathf.Sin(2f * Mathf.PI * bHz * t) * 0.55f) * Mathf.Exp(-4.5f * step16) * 0.30f;

                    // 4. Heroic soaring synth-brass lead melody (eighth notes with slight vibrato)
                    int melIdx = Mathf.Min(leadMelody.Length - 1, (int)beat);
                    float mHz = leadMelody[melIdx] * (1f + 0.005f * Mathf.Sin(2f * Mathf.PI * 5.5f * t));
                    float mEnv = Mathf.Min(1f, beatFrac * 18f) * Mathf.Exp(-1.8f * beatFrac);
                    float mSaw = ((t * mHz) % 1f) * 2f - 1f;
                    float mSaw2 = ((t * mHz * 1.004f) % 1f) * 2f - 1f;
                    float lead = (mSaw * 0.5f + mSaw2 * 0.5f + Mathf.Sin(2f * Mathf.PI * mHz * 0.5f * t) * 0.35f) * mEnv * 0.20f;

                    // 5. Lush fifth power-chord pad
                    float padHz = bassHz[bar] * 4f;
                    float pad = (Mathf.Sin(2f * Mathf.PI * padHz * t) + Mathf.Sin(2f * Mathf.PI * padHz * 1.498f * t)) * 0.08f;

                    float mix = Mathf.Clamp((kick + snare + hat + bass + lead + pad) * 0.92f, -1f, 1f);
                    w.Write((short)(mix * 28000f));
                }
            }
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        static float WhiteNoise(int seed)
        {
            uint x = (uint)(seed * 747796405 + 2891336453);
            x = ((x >> (int)((x >> 28) + 4)) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x / 2147483648f) - 1f;
        }

        static GameObject Round(Transform parent, string name, Material material, Color color, float width, float length, bool trail, float trailTime = 0.42f, float trailWidth = 0.62f, Color? trailMidColor = null)
        {
            var root = Child(name, parent);
            var body = Draw("Luminous body", root.transform, Shape(PrimitiveType.Sphere), material);
            body.transform.localScale = new Vector3(width, width, length);
            if (trail)
            {
                var tr = root.AddComponent<TrailRenderer>();
                tr.sharedMaterial = smoke;
                tr.time = trailTime;
                tr.minVertexDistance = 0.25f;
                tr.startWidth = trailWidth;
                tr.endWidth = 0.06f;
                var grad = new Gradient();
                Color mid = trailMidColor ?? color;
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 0.22f), new GradientColorKey(mid, 0.72f), new GradientColorKey(mid, 1f) },
                    new[] { new GradientAlphaKey(0.96f, 0f), new GradientAlphaKey(0.85f, 0.35f), new GradientAlphaKey(0.35f, 0.78f), new GradientAlphaKey(0f, 1f) }
                );
                tr.colorGradient = grad;
                tr.numCornerVertices = 4;
                tr.numCapVertices = 2;
                tr.autodestruct = false;
            }
            root.SetActive(false);
            return root;
        }

        static void AddWingtipTrails(Transform airframe, float halfSpan, float zPos, Color color)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                var tip = Child("Wingtip contrail " + side, airframe).transform;
                tip.localPosition = new Vector3(side * halfSpan, -0.14f, zPos);
                var tr = tip.gameObject.AddComponent<TrailRenderer>();
                tr.sharedMaterial = smoke;
                tr.time = 0.28f;
                tr.minVertexDistance = 0.5f;
                tr.startWidth = 0.14f;
                tr.endWidth = 0.01f;
                tr.startColor = color;
                tr.endColor = new Color(color.r, color.g, color.b, 0f);
                tr.autodestruct = false;
            }
        }

        internal static RailMission Create(Camera cam, BattleController battle, FighterController pilot, CloudFortressView field, ChaseAircraftView brief)
        {
            Directory.CreateDirectory(Dir);
            AssetDatabase.Refresh();

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(M1SceneBuilder.Art + "FlightAlloy.png");
            var metal = "Leidian/Flight Metal";
            palette = new[]
            {
                Paint("Ceramic alloy", metal, Color.white, tex, 0.42f),
                Paint("Engine metal", metal, new Color(0.24f, 0.25f, 0.27f), tex, 0.55f),
                Paint("Polarised canopy", metal, new Color(0.10f, 0.24f, 0.34f), null, 0.96f),
                Paint("Cobalt flash", metal, new Color(0.15f, 0.48f, 0.82f), tex, 0.5f, 0.25f),
                Paint("Amber ion", metal, new Color(1f, 0.37f, 0.055f), null, 0.25f, 1.85f),
                Paint("Titanium trim", metal, new Color(0.64f, 0.66f, 0.68f), tex, 0.45f)
            };
            glow = palette[4];
            smoke = Paint("Vapour trail", "Sprites/Default", Color.white);
            palette[2].SetFloat("_Glass", 1f);
            palette[2].SetTexture("_SkyTex", AssetDatabase.LoadAssetAtPath<Texture2D>(M1SceneBuilder.Art + "HighClouds.png"));
            var reheat = Paint("Reheat disc", "Leidian/Reheat Disc", Color.white);
            var cyanGlow = Paint("Cyan ion", metal, new Color(0.15f, 0.92f, 1f), null, 0.3f, 1.95f);
            var crimsonGlow = Paint("Crimson plasma", metal, new Color(1f, 0.18f, 0.08f), null, 0.3f, 2.0f);
            var goldGlow = Paint("Overdrive gold", metal, new Color(1f, 0.86f, 0.28f), null, 0.3f, 2.0f);

            var m = battle.gameObject.AddComponent<RailMission>();
            battle.rail = m;
            m.Battle = battle;
            m.Pilot = pilot;
            m.flightCamera = cam;
            m.briefingRig = field.rig;
            m.briefingField = field;
            m.briefingAircraft = brief;
            m.world = Child("Rail airspace", null).transform;

            // Hero Interceptor + Plumes + Contrails + Blazing Energy Light Wings!
            var heroMesh = RailAircraftMesh.BuildDisplayFighter(Dir + "Interceptor hull.asset");
            m.airframe = Draw("Interceptor - flight model", m.world, heroMesh, palette).transform;
            var plumeList = new List<Transform>(2);
            for (int side = -1; side <= 1; side += 2)
            {
                var jet = Draw("Ion exhaust", m.airframe, Shape(PrimitiveType.Quad), AssetDatabase.LoadAssetAtPath<Material>(M1SceneBuilder.Art + "Afterburner.mat")).transform;
                jet.localPosition = new Vector3(side * 0.83f, -0.04f, -4.35f);
                jet.localEulerAngles = new Vector3(75f, 0, 0);
                jet.localScale = new Vector3(1.15f, 3.6f, 1f);
                plumeList.Add(jet);
                var lamp = Draw("Reheat", m.airframe, Shape(PrimitiveType.Quad), reheat).transform;
                lamp.localPosition = new Vector3(side * 0.83f, 0, -2.75f);
                lamp.localScale = new Vector3(0.75f, 0.74f, 1f);
            }
            m.jetPlumes = plumeList.ToArray();
            AddWingtipTrails(m.airframe, 4.78f, -1.2f, new Color(0.85f, 0.96f, 1f, 0.62f));

            var wingMat = Paint("Energy wings", "Leidian/Energy Wings", new Color(0.20f, 0.92f, 1f, 1f));
            m.energyWings = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var ew = Draw("Energy wing " + i, m.airframe, Shape(PrimitiveType.Quad), wingMat).transform;
                ew.localPosition = new Vector3(side * 5.6f, 0.05f, -2.5f);
                ew.localEulerAngles = new Vector3(84f, side * -18f, side * -12f);
                ew.localScale = new Vector3(side * 5.4f, 3.0f, 1f);
                ew.gameObject.SetActive(false);
                m.energyWings[i] = ew;
            }

            // 6 Wingman Floating Drones (0.52x sleek funnel scale!)
            var dronePalette = (Material[])palette.Clone();
            dronePalette[4] = cyanGlow;
            var droneMesh = RailAircraftMesh.BuildWingmanDrone(Dir + "WingmanDrone.asset");
            m.wingDrones = new Transform[6];
            for (int i = 0; i < 6; i++)
            {
                var d = Draw("Wingman Drone " + (i + 1), m.world, droneMesh, dronePalette).transform;
                d.localScale = Vector3.one * 0.52f;
                d.gameObject.SetActive(false);
                m.wingDrones[i] = d;
            }

            // Enemy Archetypes
            var ePalette = (Material[])palette.Clone();
            ePalette[0] = Paint("Sentinel ceramic", metal, new Color(0.56f, 0.45f, 0.40f), tex, 0.35f);
            ePalette[3] = Paint("Sentinel flash", metal, new Color(0.98f, 0.30f, 0.08f), tex, 0.4f, 0.5f);
            m.enemyTemplate = Draw("Swept interceptor", m.world, RailAircraftMesh.Build(Dir + "Sentinel hull.asset", true), ePalette);
            m.enemyTemplate.transform.localScale = Vector3.one * 1.28f;
            AddWingtipTrails(m.enemyTemplate.transform, 3.65f, -1.0f, new Color(1f, 0.42f, 0.16f, 0.55f));
            m.enemyTemplate.AddComponent<RailTarget>();
            m.enemyTemplate.SetActive(false);

            var sPalette = (Material[])ePalette.Clone();
            sPalette[0] = Paint("Swarm carapace", metal, new Color(0.28f, 0.30f, 0.36f), tex, 0.55f);
            sPalette[3] = crimsonGlow;
            sPalette[4] = crimsonGlow;
            m.swarmTemplate = Draw("Swarm drone", m.world, RailAircraftMesh.BuildSwarmDrone(Dir + "SwarmDrone.asset"), sPalette);
            m.swarmTemplate.transform.localScale = Vector3.one * 1.18f;
            m.swarmTemplate.AddComponent<RailTarget>();
            m.swarmTemplate.SetActive(false);

            var gPalette = (Material[])ePalette.Clone();
            gPalette[0] = Paint("Gunship armor", metal, new Color(0.42f, 0.38f, 0.36f), tex, 0.38f);
            gPalette[3] = Paint("Gunship warning", metal, new Color(1f, 0.48f, 0.06f), tex, 0.35f, 0.7f);
            gPalette[4] = crimsonGlow;
            m.gunshipTemplate = Draw("Heavy gunship", m.world, RailAircraftMesh.BuildGunship(Dir + "Gunship.asset"), gPalette);
            m.gunshipTemplate.transform.localScale = Vector3.one * 1.38f;
            AddWingtipTrails(m.gunshipTemplate.transform, 5.8f, -1.8f, new Color(1f, 0.34f, 0.12f, 0.62f));
            m.gunshipTemplate.AddComponent<RailTarget>();
            m.gunshipTemplate.SetActive(false);

            var acePalette = (Material[])palette.Clone();
            acePalette[0] = Paint("Ace obsidian", metal, new Color(0.16f, 0.17f, 0.22f), tex, 0.75f);
            acePalette[3] = goldGlow;
            acePalette[4] = crimsonGlow;
            m.aceTemplate = Draw("Ace captain", m.world, RailAircraftMesh.Build(Dir + "Ace hull.asset", false), acePalette);
            m.aceTemplate.transform.localScale = Vector3.one * 1.42f;
            AddWingtipTrails(m.aceTemplate.transform, 4.7f, -1.2f, new Color(1f, 0.78f, 0.20f, 0.72f));
            m.aceTemplate.AddComponent<RailTarget>();
            m.aceTemplate.SetActive(false);

            var tPalette = (Material[])gPalette.Clone();
            tPalette[4] = crimsonGlow;
            m.turretTemplate = Draw("AA turret", m.world, RailAircraftMesh.BuildTurret(Dir + "AATurret.asset"), tPalette);
            m.turretTemplate.AddComponent<RailTarget>();
            m.turretTemplate.SetActive(false);

            // Mid-Mission Flying Dreadnought Mini-Boss!
            var dnPalette = (Material[])gPalette.Clone();
            dnPalette[0] = Paint("Dreadnought hull", metal, new Color(0.30f, 0.32f, 0.38f), tex, 0.55f);
            dnPalette[3] = goldGlow;
            dnPalette[4] = crimsonGlow;
            m.dreadnoughtTemplate = Draw("Flying dreadnought", m.world, RailAircraftMesh.BuildDreadnought(Dir + "Dreadnought.asset"), dnPalette);
            m.dreadnoughtTemplate.transform.localScale = Vector3.one * 1.15f;
            AddWingtipTrails(m.dreadnoughtTemplate.transform, 15.5f, -5.5f, new Color(1f, 0.45f, 0.12f, 0.68f));
            m.dreadnoughtTemplate.AddComponent<RailTarget>();
            m.dreadnoughtTemplate.SetActive(false);

            // Boss Fortress Hull + Power Nodes + Core + Energy Shield Dome
            m.bossHull = Draw("Fortress command module", m.world, Hull(), palette).transform;
            m.bossHull.gameObject.SetActive(false);
            m.nodeTemplate = Draw("Power node", m.world, Shape(PrimitiveType.Sphere), glow);
            m.nodeTemplate.transform.localScale = new Vector3(8.8f, 8.8f, 5.8f);
            m.nodeTemplate.AddComponent<RailTarget>();
            m.nodeTemplate.SetActive(false);
            m.coreTemplate = Draw("Core", m.world, Shape(PrimitiveType.Sphere), Paint("Core plasma", metal, new Color(0.05f, 0.85f, 1f), null, 0.85f, 1.85f));
            m.coreTemplate.transform.localScale = new Vector3(15.5f, 14.5f, 9.5f);
            m.coreTemplate.AddComponent<RailTarget>();
            m.coreTemplate.SetActive(false);

            var shieldMat = Paint("Boss energy shield", "Leidian/Energy Shield", new Color(0.14f, 0.88f, 1f, 1f));
            m.bossShield = Draw("Core energy shield", m.world, Shape(PrimitiveType.Sphere), shieldMat).transform;
            m.bossShield.localScale = new Vector3(27f, 25f, 20f);
            m.bossShield.gameObject.SetActive(false);

            // Giant Megastructure Rotating Plasma Halo Rings orbiting the Citadel Boss!
            var haloRingMat = Paint("Citadel halo ring", "Leidian/Shockwave Ring", new Color(0.24f, 0.90f, 1f, 0.92f));
            haloRingMat.SetFloat("_Thickness", 0.06f);
            haloRingMat.SetFloat("_Alpha", 0.85f);
            m.bossHaloRings = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var hr = Draw("Citadel halo " + i, m.bossHull, Shape(PrimitiveType.Quad), haloRingMat).transform;
                hr.localPosition = new Vector3(0f, 0f, 26f);
                hr.localEulerAngles = i == 0 ? new Vector3(76f, 12f, 0f) : new Vector3(22f, 45f, 18f);
                hr.localScale = Vector3.one * (i == 0 ? 155f : 128f);
                m.bossHaloRings[i] = hr;
            }

            // Attach Real-Time Cinema Post-Processing (Bloom + Chromatic Aberration + Radial Speed Blur + ACES Filmic!)
            var postMat = Paint("Cinema post fx", "Leidian/Cinema PostFx", Color.white);
            var postFx = cam.gameObject.GetComponent<RailCinemaPostFx>();
            if (!postFx) postFx = cam.gameObject.AddComponent<RailCinemaPostFx>();
            postFx.postMaterial = postMat;
            postFx.mission = m;
            m.postFx = postFx;

            // World Scenery
            sections.Clear();
            var bridge = Bridge();
            var tower = Tower();
            foreach (int sec in new[] { 16, 32, 49 })
            {
                var gate = Site("Transfer bridge " + sec, m.world, bridge, sec, 0, 0);
                Wall(gate, new Vector3(0, 14, 0), new Vector3(56, 3.5f, 9));
                foreach (int side in new[] { -1, 1 })
                {
                    Wall(gate, new Vector3(side * 24, -12, 0), new Vector3(5, 48, 10));
                    var brace = Child("Brace collision", gate).transform;
                    brace.localPosition = new Vector3(side * 17, 8, 0);
                    brace.localRotation = Quaternion.Euler(0, 0, -side * 45);
                    Wall(brace, Vector3.zero, new Vector3(3, 18, 6));
                }
            }
            for (int i = 0; i < 36; i++)
            {
                int side = i % 2 == 0 ? -1 : 1;
                float station = i < 4 ? 8f + i * 3.5f : 24f + (i - 4) * 2.23f;
                var t = Site("Cloud relay", m.world, tower, station, side * (i % 5 == 0 ? 27f : 42f + i % 4 * 11), -15 - i % 3 * 5);
                t.localScale = Vector3.one * (0.65f + (i * 7 % 9) * 0.105f);
                Wall(t, new Vector3(0, -3, 0), new Vector3(12, 43, 12));
            }
            for (int i = 0; i < 7; i++)
            {
                var bastion = Site("Outer bastion", m.world, m.bossHull.GetComponent<MeshFilter>().sharedMesh, 12 + i * 12, (i % 2 == 0 ? -1 : 1) * (170 + i * 11), -46);
                bastion.localScale = Vector3.one * (1.7f + 0.22f * (i % 3));
            }
            var cloud = field.cloudBanks[0].sprite;
            for (int i = 0; i < 46; i++)
            {
                float s = (3 + i * 2.2f) * RailCourse.Speed;
                var r = Child("Drifting cloud bank", m.world).AddComponent<SpriteRenderer>();
                r.sprite = cloud;
                r.color = new Color(1, 0.96f, 0.93f, 0.78f);
                r.transform.position = RailCourse.Point(s, (i % 2 == 0 ? -1 : 1) * (46 + i % 4 * 11), -24 - i % 3 * 6);
                r.transform.localScale = Vector3.one * (8 + i % 3);
                sections.Add(r.transform);
            }
            m.courseSections = sections.ToArray();
            var sky = Paint("Cloud ocean", "Unlit/Texture", Color.white, AssetDatabase.LoadAssetAtPath<Texture2D>(M1SceneBuilder.Art + "HighClouds.png"));
            m.sky = Draw("Distant cloud ocean", m.world, Shape(PrimitiveType.Quad), sky).transform;
            m.sky.localScale = new Vector3(5300, 2650, 1);

            // AAA Weapons & 6-Layer Cinematic VFX Templates
            var w = m.world.gameObject.AddComponent<RailWeapons>();
            m.weapons = w;
            w.gunTemplate = Round(m.world, "Cannon tracer", Paint("Arc tracer", metal, new Color(0.24f, 0.94f, 1f), null, 0.1f, 2.0f), new Color(0.22f, 0.95f, 1f, 0.76f), 0.36f, 6.8f, false);
            w.overdriveGunTemplate = Round(m.world, "Overdrive tracer", goldGlow, new Color(1f, 0.88f, 0.34f, 0.88f), 0.42f, 8.0f, true, 0.14f, 0.34f, new Color(0.25f, 0.92f, 1f));
            w.droneBoltTemplate = Round(m.world, "Drone ion bolt", cyanGlow, new Color(0.20f, 0.88f, 1f, 0.78f), 0.28f, 5.6f, false);
            w.missileTemplate = Round(m.world, "Lock missile", glow, new Color(1f, 0.74f, 0.26f, 0.96f), 0.38f, 2.8f, true, 0.54f, 0.58f, new Color(1f, 0.32f, 0.08f));
            w.threatTemplate = Round(m.world, "Incoming", crimsonGlow, new Color(1f, 0.24f, 0.08f, 0.92f), 0.72f, 2.8f, true, 0.42f, 0.56f, new Color(0.95f, 0.10f, 0.04f));

            var ringMat = Paint("Shockwave ring", "Leidian/Shockwave Ring", new Color(1f, 0.68f, 0.22f, 1f));
            w.shockwaveTemplate = Draw("Shockwave fx", m.world, Shape(PrimitiveType.Quad), ringMat);
            w.shockwaveTemplate.SetActive(false);

            var fireballMat = Paint("Volumetric fireball", "Leidian/Volumetric Fireball", new Color(1f, 0.52f, 0.10f, 1f));
            w.fireballTemplate = Draw("Fireball fx", m.world, Shape(PrimitiveType.Sphere), fireballMat);
            w.fireballTemplate.SetActive(false);

            var flareMat = Paint("Anamorphic flare", "Leidian/Anamorphic Flare", new Color(1f, 0.75f, 0.28f, 1f));
            w.flareTemplate = Draw("Flare fx", m.world, Shape(PrimitiveType.Quad), flareMat);
            w.flareTemplate.SetActive(false);

            var beamMat = Paint("Laser beam", "Leidian/Laser Beam", new Color(0.22f, 0.92f, 1f, 1f));
            w.beamTemplate = Draw("Beam fx", m.world, Shape(PrimitiveType.Quad), beamMat);
            w.beamTemplate.SetActive(false);

            var arcMat = Paint("Lightning arc", "Leidian/Lightning Arc", new Color(0.25f, 0.86f, 1f, 1f));
            w.arcTemplate = Draw("Lightning arc fx", m.world, Shape(PrimitiveType.Quad), arcMat);
            w.arcTemplate.SetActive(false);

            w.debrisTemplate = Draw("Debris shard", m.world, Shape(PrimitiveType.Cube), glow);
            w.debrisTemplate.SetActive(false);

            var streakMat = Paint("Air streak", "Leidian/Flight Glow", new Color(0.88f, 0.96f, 1f, 0.36f));
            w.streakTemplate = Draw("Speed streak", m.world, Shape(PrimitiveType.Cube), streakMat);
            w.streakTemplate.SetActive(false);

            w.impact = Object.Instantiate(field.sparks, m.world);
            var imain = w.impact.main;
            imain.maxParticles = 1280;

            // Audio Arsenal: Dedicated 132 BPM Combat BGM + 12 Synthesized Multi-Layer SFX!
            m.radio = battle.gameObject.AddComponent<AudioSource>();
            m.radio.playOnAwake = false;
            m.radio.spatialBlend = 0f;

            m.bgmSource = battle.gameObject.AddComponent<AudioSource>();
            m.bgmSource.playOnAwake = false;
            m.bgmSource.loop = true;
            m.bgmSource.spatialBlend = 0f;
            m.bgmClip = SynthCombatBgm("SkyFortressBGM");

            m.lockTone = SynthSfx("Lock chirp", 0.10f, (t, u) =>
            {
                float env = Mathf.Min(1f, u * 25f) * Mathf.Pow(1f - u, 1.8f);
                return (Mathf.Sin(2f * Mathf.PI * 940f * t) * 0.65f + Mathf.Sin(2f * Mathf.PI * 1880f * t) * 0.35f) * env * 0.75f;
            });
            m.alertTone = SynthSfx("Threat chirp", 0.26f, (t, u) =>
            {
                float pulse = (u < 0.42f || u > 0.56f) ? 1f : 0f;
                float env = pulse * Mathf.Pow(1f - u, 0.8f);
                return Mathf.Sin(2f * Mathf.PI * (620f + 220f * u) * t) * env * 0.65f;
            });
            m.launchTone = SynthSfx("Launch", 0.28f, (t, u) =>
            {
                float env = Mathf.Min(1f, u * 18f) * Mathf.Pow(1f - u, 1.6f);
                float tone = Mathf.Sin(2f * Mathf.PI * (260f - 150f * u) * t);
                float noise = WhiteNoise((int)(t * 22050)) * (0.55f - 0.3f * u);
                return (tone * 0.55f + noise * 0.55f) * env * 0.85f;
            });
            m.impactTone = SynthSfx("Impact", 0.42f, (t, u) =>
            {
                float env = Mathf.Pow(1f - u, 1.55f);
                float sub = Mathf.Sin(2f * Mathf.PI * (128f * Mathf.Exp(-3.5f * u) + 36f) * t);
                float crunch = WhiteNoise((int)(t * 22050)) * Mathf.Exp(-4.8f * u);
                return (sub * 0.80f + crunch * 0.70f) * env * 0.98f;
            });
            m.bigBoomTone = SynthSfx("Big boom", 0.78f, (t, u) =>
            {
                float env = Mathf.Pow(1f - u, 1.25f);
                float sub = Mathf.Sin(2f * Mathf.PI * (96f * Mathf.Exp(-4.0f * u) + 26f) * t);
                float crack = WhiteNoise((int)(t * 22050)) * (0.80f * Mathf.Exp(-2.8f * u) + 0.25f);
                return Mathf.Clamp((sub * 0.90f + crack * 0.75f) * env * 1.2f, -1f, 1f);
            });
            m.gunTone = SynthSfx("Plasma gun", 0.075f, (t, u) =>
            {
                float env = Mathf.Pow(1f - u, 2.2f);
                float sweep = Mathf.Sin(2f * Mathf.PI * (780f * Mathf.Exp(-6f * u) + 190f) * t);
                return (sweep * 0.65f + WhiteNoise((int)(t * 22050)) * 0.28f) * env * 0.55f;
            });
            m.rollTone = SynthSfx("Barrel roll", 0.34f, (t, u) =>
            {
                float env = Mathf.Sin(u * Mathf.PI);
                float whoosh = WhiteNoise((int)(t * 22050)) * 0.45f;
                float turbine = Mathf.Sin(2f * Mathf.PI * (220f + 360f * Mathf.Sin(u * Mathf.PI)) * t) * 0.5f;
                return (whoosh + turbine) * env * 0.75f;
            });
            m.ultTone = SynthSfx("Overdrive surge", 0.78f, (t, u) =>
            {
                float env = Mathf.Min(1f, u * 12f) * Mathf.Pow(1f - u, 0.85f);
                float rise = Mathf.Sin(2f * Mathf.PI * (140f + 720f * u * u) * t) * 0.55f;
                float bass = Mathf.Sin(2f * Mathf.PI * (62f + 26f * u) * t) * 0.60f;
                float spark = WhiteNoise((int)(t * 22050)) * 0.38f * (1f - u);
                return (rise + bass + spark) * env * 0.98f;
            });
            m.shieldBreakTone = SynthSfx("Shield shatter", 0.58f, (t, u) =>
            {
                float env = Mathf.Pow(1f - u, 1.35f);
                float chime = (Mathf.Sin(2f * Mathf.PI * 1420f * t) + Mathf.Sin(2f * Mathf.PI * 2130f * t) * 0.6f) * Mathf.Exp(-5f * u);
                float shatter = WhiteNoise((int)(t * 22050)) * 0.68f * Mathf.Exp(-3f * u);
                float boom = Mathf.Sin(2f * Mathf.PI * (110f * Mathf.Exp(-4f * u) + 32f) * t) * 0.78f;
                return (chime * 0.45f + shatter + boom) * env * 0.98f;
            });
            m.railgunTone = SynthSfx("Hyper railgun", 0.36f, (t, u) =>
            {
                float env = Mathf.Min(1f, u * 35f) * Mathf.Pow(1f - u, 1.6f);
                float zap = Mathf.Sin(2f * Mathf.PI * (1480f * Mathf.Exp(-5.5f * u) + 180f) * t) * 0.65f;
                float crack = WhiteNoise((int)(t * 22050)) * Mathf.Exp(-4f * u) * 0.55f;
                float punch = Mathf.Sin(2f * Mathf.PI * (120f * Mathf.Exp(-4f * u) + 42f) * t) * 0.6f;
                return (zap + crack + punch) * env * 0.95f;
            });
            m.thunderTone = SynthSfx("Thunder crack", 0.58f, (t, u) =>
            {
                float snap = WhiteNoise((int)(t * 22050)) * Mathf.Exp(-14f * u) * 0.95f;
                float zap = Mathf.Sin(2f * Mathf.PI * (1850f * Mathf.Exp(-6f * u) + 180f) * t) * Mathf.Exp(-5f * u) * 0.55f;
                float rumble = Mathf.Sin(2f * Mathf.PI * (78f * Mathf.Exp(-2.2f * u) + 34f) * t) * Mathf.Pow(1f - u, 1.3f) * 0.85f;
                float crackle = WhiteNoise((int)(t * 22050) + 99) * (0.45f * Mathf.Exp(-3.0f * u));
                return Mathf.Clamp((snap + zap + rumble + crackle) * 1.15f, -1f, 1f);
            });
            m.arcChargeTone = SynthSfx("Arc lock", 0.14f, (t, u) =>
            {
                float env = Mathf.Min(1f, u * 28f) * Mathf.Pow(1f - u, 1.6f);
                float tone = Mathf.Sin(2f * Mathf.PI * (1120f + 540f * u) * t) * 0.65f + Mathf.Sin(2f * Mathf.PI * 2240f * t) * 0.30f;
                return (tone + WhiteNoise((int)(t * 22050)) * 0.12f) * env * 0.85f;
            });

            AddReferenceFlightArt(m);
            m.world.gameObject.SetActive(false);
            return m;
        }
    }
}
#endif
