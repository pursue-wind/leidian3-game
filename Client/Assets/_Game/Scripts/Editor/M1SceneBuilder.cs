#if UNITY_EDITOR
using System.Collections.Generic;
using Leidian.Battle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Leidian.Editor
{
    public static class M1SceneBuilder
    {
        internal const string Art = "Assets/_Game/Art/CloudFortress/";
        private const string ScenePath = "Assets/_Game/Scenes/Battle_M1.unity";

        [MenuItem("Leidian/Play M1 Prototype")]
        public static void PlayM1Scene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (System.IO.File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath);
            else BuildM1Scene();
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("Leidian/Build M1 Prototype Scene")]
        public static void BuildM1Scene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var interceptor = ImportSprite("Interceptor", 2048);
            var sentinel = ImportSprite("Sentinel", 512);
            var skySprite = ImportSprite("Fortress", 2048);
            var cloudSprite = ImportSprite("Cloudbank", 1024);
            var flame = MaterialAsset("Afterburner", "Leidian/Jet Plume", new Color(1f,.24f,.025f));
            var tracer = MaterialAsset("Friendly tracer", "Leidian/Flight Glow", new Color(.16f,.88f,1f));
            var hostile = MaterialAsset("Hostile tracer", "Leidian/Flight Glow", new Color(1f,.20f,.045f));
            var sparks = MaterialAsset("Impact sparks", "Leidian/Flight Glow", Color.white);
            var afterglow = MaterialAsset("Exhaust glow", "Leidian/Flight Glow", new Color(1f,.32f,.035f));

            var cam = new GameObject("Flight Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.21f,.27f,.35f);
            cam.orthographic = true;
            cam.orthographicSize = 9.6f;
            cam.transform.position = Vector3.back * 15f;
            var rig = cam.gameObject.AddComponent<BattleCameraRig>();
            var battle = new GameObject("Battle Director").AddComponent<BattleController>();
            var fighter = new GameObject("Player Interceptor").AddComponent<FighterController>();
            fighter.transform.position = new Vector3(0,-3.2f,0);
            var playerView = Aircraft(fighter.gameObject,interceptor,AircraftRole.Player,rig,battle);
            // Port positions are in texture-width units, relative to the centre of the painted hull.
            Plume(playerView.artwork,flame,afterglow,-.053f,-.105f,.12f,.12f,-4f);
            Plume(playerView.artwork,flame,afterglow, .067f,-.105f,.12f,.12f, 4f);
            Plume(playerView.artwork,flame,afterglow,-.418f,-.027f,.080f,.26f,-34f);
            Plume(playerView.artwork,flame,afterglow, .421f,-.027f,.080f,.26f, 34f);
            Plume(playerView.artwork,flame,afterglow,-.279f,-.082f,.090f,.24f,-25f);
            Plume(playerView.artwork,flame,afterglow, .274f,-.082f,.090f,.24f, 25f);

            var fs = new SerializedObject(fighter);
            var anchors = fs.FindProperty("droneAnchors");
            anchors.arraySize = 6;
            for (int i = 0; i < anchors.arraySize; i++)
            {
                var drone = new GameObject("Wingman " + (i + 1));
                drone.transform.SetParent(fighter.transform,false);
                Aircraft(drone,interceptor,AircraftRole.Wingman,rig,battle);
                drone.SetActive(false);
                anchors.GetArrayElementAtIndex(i).objectReferenceValue = drone.transform;
            }
            fs.ApplyModifiedPropertiesWithoutUndo();

            var enemy = new GameObject("Sentinel template");
            enemy.transform.SetParent(battle.transform,false);
            Aircraft(enemy,sentinel,AircraftRole.Enemy,rig,battle);
            enemy.SetActive(false);
            var bullets = new GameObject("Projectile Pool").AddComponent<BulletManager>();
            SetObject(bullets,"chaseCamera",rig);
            SetObject(bullets,"playerBulletPrefab",Tracer("Friendly bolt",bullets.transform,tracer));
            SetObject(bullets,"enemyBulletPrefab",Tracer("Hostile bolt",bullets.transform,hostile));
            SetObject(battle,"enemyPlaceholderPrefab",enemy);
            SetObject(battle,"cameraRig",rig);
            SetObject(battle,"bulletManager",bullets);
            SetObject(battle,"fighter",fighter);

            var field = new GameObject("Cloud Fortress Airspace").AddComponent<CloudFortressView>();
            field.battle = battle; field.fighter = fighter; field.rig = rig;
            field.sky = Layer("Cloud fortress",field.transform,skySprite,-100);
            field.sky.transform.localScale = Vector3.one * (36f / skySprite.bounds.size.x);
            field.sky.transform.localPosition = Vector3.forward * 9f;
            field.cloudBanks = new SpriteRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                var cloud = Layer("Near cloud " + (i+1),field.transform,cloudSprite,-50);
                cloud.color = new Color(1f,.96f,.94f,.67f);
                field.cloudBanks[i] = cloud;
            }
            field.sparks = CreateSparks(field.transform,sparks);
            RailSceneBuilder.Create(cam,battle,fighter,field,playerView);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            FlightDeckBuilder.Create(cam,battle,fighter);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene,ScenePath)) throw new System.IO.IOException(ScenePath);
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(entry => entry.path == ScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(ScenePath,true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
        }

        private static Sprite ImportSprite(string name, int maxSize)
        {
            string path = Art + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new System.IO.FileNotFoundException(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.maxTextureSize = maxSize;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.npotScale = TextureImporterNPOTScale.None;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Material MaterialAsset(string name, string shaderName, Color tint)
        {
            string path = Art + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(shaderName));
                AssetDatabase.CreateAsset(material,path);
            }
            material.SetColor("_Tint",tint);
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static void SetObject(Object target, string field, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SpriteRenderer Layer(string name, Transform parent, Sprite sprite, int order)
        {
            var layer = new GameObject(name).AddComponent<SpriteRenderer>();
            layer.transform.SetParent(parent,false);
            layer.sprite = sprite;
            layer.sortingOrder = order;
            return layer;
        }

        private static ChaseAircraftView Aircraft(GameObject root, Sprite sprite, AircraftRole role,
            BattleCameraRig rig, BattleController battle)
        {
            var actor = root.AddComponent<ChaseAircraftView>();
            actor.role = role; actor.rig = rig; actor.battle = battle;
            actor.artwork = new GameObject("Flight attitude").transform;
            actor.artwork.SetParent(root.transform,false);
            actor.hull = Layer("Airframe",actor.artwork,sprite,role == AircraftRole.Player ? 20 : role == AircraftRole.Wingman ? 16 : 8);
            actor.hull.transform.localScale = Vector3.one / sprite.bounds.size.x;
            actor.artwork.localScale = Vector3.one * (role == AircraftRole.Player ? 27f : 1f);
            return actor;
        }

        private static GameObject Quad(string name, Transform parent, Material material, int order)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent,false);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return quad;
        }

        private static void Plume(Transform parent, Material material, Material glow, float x, float y, float width, float length, float angle)
        {
            var quad = Quad("Exhaust",parent,material,19).transform;
            quad.localRotation = Quaternion.Euler(0,0,angle);
            quad.localPosition = new Vector3(x,y,.01f) + quad.localRotation * Vector3.down * length * .5f;
            quad.localScale = new Vector3(width,length,1);
            var nozzle = Quad("Nozzle radiance",parent,glow,21).transform;
            nozzle.localPosition = new Vector3(x,y,-.01f);
            nozzle.localScale = new Vector3(width * 1.45f,width * 1.24f,1f);
        }

        private static GameObject Tracer(string name, Transform parent, Material material)
        {
            var quad = Quad(name,parent,material,15);
            quad.SetActive(false);
            return quad;
        }

        private static ParticleSystem CreateSparks(Transform parent, Material material)
        {
            var go = new GameObject("Impact flashes");
            go.transform.SetParent(parent,false);
            var system = go.AddComponent<ParticleSystem>();
            var main = system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 256;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f,AnimationCurve.EaseInOut(0,1,1,0));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = 18;
            return system;
        }
    }
}
#endif
