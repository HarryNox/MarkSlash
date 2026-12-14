using System.Collections.Generic;
using System.IO;
using MarkSlash.Audio;
using MarkSlash.Effects;
using MarkSlash.Gameplay;
using MarkSlash.Stages;
using MarkSlash.Theming;
using MarkSlash.Visuals;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace MarkSlash.Editor
{
    // Builds the generated part of the project: player settings, stages, the prefabs, the two
    // scenes and the asset slots. The look comes from NeonAssets; the scenes from SceneBuilder.
    public static partial class ProjectSetup
    {
        const string Root = "Assets/MarkSlash";
        const string PrefabDir = Root + "/Prefabs";
        const string DataDir = Root + "/Data";
        const string StageDir = DataDir + "/Stages";
        const string ScenePath = Root + "/Scenes/Main.unity";
        const string TitleScenePath = Root + "/Scenes/Title.unity";
        const string ThemePath = DataDir + "/Theme.asset";
        const string SoundsPath = DataDir + "/Sounds.asset";
        const string EffectsPath = DataDir + "/Effects.asset";
        const string EnemyPrefabPath = PrefabDir + "/Enemy.prefab";
        const string ArmoredEnemyPrefabPath = PrefabDir + "/ArmoredEnemy.prefab";
        const string BossPrefabPath = PrefabDir + "/Boss.prefab";
        const string DifficultyPath = DataDir + "/Difficulty.asset";
        const string DatabasePath = DataDir + "/StageDatabase.asset";
        const string SymbolArtPath = DataDir + "/SymbolArt.asset";
        const string UnlitMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        public const string ApplicationId = "com.harrynox.markslash";
        public const string ProductName = "MarkSlash";
        public const string CompanyName = "HarryNox";
        public const string Version = "1.0.0";
        public const AndroidSdkVersions AndroidMinSdk = AndroidSdkVersions.AndroidApiLevel26;
        public const AndroidSdkVersions AndroidTargetSdk = (AndroidSdkVersions)36;
        public const string IosMinVersion = "15.0";
        const float TutorialGuideSize = 2.5f;
        const float LessonGuideSize = 1.7f;
        const float LessonGuideY = -4.4f;

        // Sorting orders, back to front.
        const int OrderBackground = -200;
        const int OrderAmbient = -150;
        const int OrderThemeBackground = -100;
        const int OrderBoss = 1;
        const int OrderHero = 4;
        const int OrderEnemy = 7;
        const int OrderGuide = 15;
        const int OrderEffects = 20;
        const int OrderAfterglow = 30;
        const int OrderStroke = 40;

        // The materials and pictures every builder uses, loaded once per rebuild.
        class Look
        {
            public Material Unlit;
            public Material LineCore;
            public Material LineGlow;
            public Material LineDash;
            public Material Glow;
            public Material Plate;
            public Material Dot;
            public Material Shard;
            public Material Ring;
            public Material Segment;
            public Material Background;
        }

        static Look _look;

        static Look L
        {
            get
            {
                if (_look == null)
                    _look = LoadLook();
                return _look;
            }
        }

        static Look LoadLook()
        {
            return new Look
            {
                Unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath),
                LineCore = NeonAssets.Additive("LineCore", NeonAssets.Fx("line_core").texture, 1.7f),
                LineGlow = NeonAssets.Additive("LineGlow", NeonAssets.Fx("line_glow").texture, 1.35f),
                LineDash = NeonAssets.Additive("LineDash", NeonAssets.Fx("line_dash").texture, 1.4f),
                Glow = NeonAssets.SpriteAdditive("SpriteGlow", 1.6f),
                Plate = NeonAssets.SpriteAdditive("PlateGlow", 1.1f),
                Dot = NeonAssets.Additive("ParticleDot", NeonAssets.Fx("dot").texture, 2.2f),
                Shard = NeonAssets.Additive("ParticleShard", NeonAssets.Fx("shard").texture, 1.8f),
                Ring = NeonAssets.Additive("ParticleRing", NeonAssets.Fx("ring").texture, 1.6f),
                Segment = NeonAssets.Additive("ParticleSegment", NeonAssets.Fx("segment").texture, 1.8f),
                Background = NeonAssets.Background(),
            };
        }

        [MenuItem("Tools/MarkSlash/Apply Player Settings")]
        public static void ApplyPlayerSettings()
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 720;
            PlayerSettings.defaultScreenHeight = 1280;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;
            // Frame times for the benchmark (FrameTimingManager).
            PlayerSettings.enableFrameTimingStats = true;

            foreach (var target in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS, NamedBuildTarget.Standalone })
                PlayerSettings.SetApplicationIdentifier(target, ApplicationId);

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidMinSdk;
            PlayerSettings.Android.targetSdkVersion = AndroidTargetSdk;
            PlayerSettings.iOS.targetOSVersionString = IosMinVersion;
            PlayerSettings.accelerometerFrequency = 0;
            UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.x64ARM64;

            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/MarkSlash/Generate Stages 1-100 (keeps hand-tuned)")]
        public static void GenerateStages()
        {
            var settings = LoadOrCreate<DifficultySettings>(DifficultyPath);
            var stages = new List<StageData>();
            var report = StageAssetGenerator.Generate(settings, StageDir, 1, DifficultyModel.FixedStageCount, stages);

            var database = LoadOrCreate<StageDatabase>(DatabasePath);
            database.SetStages(stages);
            database.SetEndless(settings);
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssets();
            Debug.Log($"Stages 1-{DifficultyModel.FixedStageCount}: {report}");
        }

        // Puts the difficulty settings back to the defaults in DifficultyModel, then writes the
        // stages again. Stages marked hand tuned are still kept.
        [MenuItem("Tools/MarkSlash/Reset Difficulty To Defaults (regenerates stages)")]
        public static void ResetDifficulty()
        {
            var settings = LoadOrCreate<DifficultySettings>(DifficultyPath);
            settings.ResetToDefaults();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            GenerateStages();
        }

        [MenuItem("Tools/MarkSlash/Rebuild Scenes (overwrites)")]
        public static void RebuildAll()
        {
            ApplyPlayerSettings();
            GenerateStages();
            NeonAssets.ImportArt();
            NeonAssets.ImportAudio();
            AssetDatabase.Refresh();
            _look = null;
            CreateSlotAssets();
            NeonAssets.PostProcess();
            CreateEnemyPrefab();
            CreateArmoredEnemyPrefab();
            CreateBossPrefab();
            AssetDatabase.SaveAssets();
            BuildScene();
            BuildTitleScene();
            NeonAssets.ApplyIcons();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(TitleScenePath, true),
                new EditorBuildSettingsScene(ScenePath, true),
            };
            AssetDatabase.SaveAssets();
        }

        // Creates the theme, sound and effect assets if missing. Theme and effect slots keep what
        // was put in them; the sound slots are filled from Audio/ each time.
        static void CreateSlotAssets()
        {
            var art = LoadOrCreate<SymbolArt>(SymbolArtPath);
            var theme = LoadOrCreate<Theme>(ThemePath);
            if (theme.SymbolArt == null)
                theme.SymbolArt = art;
            EditorUtility.SetDirty(theme);
            var sounds = LoadOrCreate<SoundSet>(SoundsPath);
            NeonAssets.FillSounds(sounds);
            var effects = LoadOrCreate<EffectSet>(EffectsPath);
            effects.FillSlots();
            EditorUtility.SetDirty(effects);
            AssetDatabase.SaveAssets();
        }

        // -resetDifficulty puts the difficulty settings back to the defaults first.
        public static void RebuildAllBatch()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-resetDifficulty") >= 0)
                ResetDifficulty();
            RebuildAll();
            EditorApplication.Exit(0);
        }

        // ------------------------------------------------------------ prefabs

        static void CreateEnemyPrefab()
        {
            NeonAssets.EnsureFolder(PrefabDir);
            var go = new GameObject("Enemy");
            var body = CreateBody(go.transform, "normal", 1.05f, OrderEnemy + 3, L.Glow, OrderEnemy + 2, out var glow);
            var queue = CreateSymbolQueue(go.transform, 0.5f, 0.07f, 0.3f, 0.045f, OrderEnemy + 5,
                new Vector2(0f, -0.8f), 0.42f, 3);
            var enemy = go.AddComponent<Enemy>();
            SetField(enemy, "symbols", queue);
            SetField(enemy, "radius", 0.45f);
            SetField(enemy, "body", body);
            AddEnemyView(go, enemy, body, glow, null);

            PrefabUtility.SaveAsPrefabAsset(go, EnemyPrefabPath);
            Object.DestroyImmediate(go);
        }

        // Bigger, an octagon ringed by one lit plate per layer. Only the outer plate's symbol shows.
        static void CreateArmoredEnemyPrefab()
        {
            NeonAssets.EnsureFolder(PrefabDir);
            var go = new GameObject("Armored Enemy");
            const float scale = 1.24f;
            var body = CreateBody(go.transform, "armored", scale, OrderEnemy + 3, L.Glow, OrderEnemy + 2, out var glow);

            var platesGo = new GameObject("Plates");
            platesGo.transform.SetParent(go.transform, false);
            platesGo.transform.localScale = Vector3.one * scale;
            var plates = new Renderer[StageGenerator.ArmorLayers];
            for (int i = 0; i < plates.Length; i++)
            {
                var plate = new GameObject($"Plate {i + 1}");
                plate.transform.SetParent(platesGo.transform, false);
                var r = plate.AddComponent<SpriteRenderer>();
                r.sprite = NeonAssets.World($"plate_{i + 1}");
                r.sharedMaterial = L.Plate;
                r.sortingOrder = OrderEnemy + 4;
                plates[i] = r;
            }
            var armor = platesGo.AddComponent<ArmorView>();
            SetField(armor, "plates", plates);

            var queue = CreateSymbolQueue(go.transform, 0.66f, 0.085f, 0.3f, 0.045f, OrderEnemy + 5,
                new Vector2(0f, -1.3f), 0.42f, 0);

            var enemy = go.AddComponent<Enemy>();
            SetField(enemy, "symbols", queue);
            SetField(enemy, "radius", 0.62f);
            SetField(enemy, "body", body);
            SetField(enemy, "armor", armor);
            AddEnemyView(go, enemy, body, glow, platesGo.transform);

            PrefabUtility.SaveAsPrefabAsset(go, ArmoredEnemyPrefabPath);
            Object.DestroyImmediate(go);
        }

        static void AddEnemyView(GameObject go, Enemy enemy, SpriteRenderer body, SpriteRenderer glow, Transform counterSpin)
        {
            // The dashed line a rusher aims at the hero while it winds up.
            var warningGo = new GameObject("Warning");
            warningGo.transform.SetParent(go.transform, false);
            var warning = CreateLine(warningGo, L.LineDash, 0.14f, NeonPalette.Rush, OrderEnemy);
            warning.textureMode = LineTextureMode.Tile;
            warning.numCapVertices = 0;
            warning.useWorldSpace = true;
            warning.enabled = false;

            var streakGo = new GameObject("Streak");
            streakGo.transform.SetParent(go.transform, false);
            var streak = streakGo.AddComponent<TrailRenderer>();
            streak.sharedMaterial = L.LineGlow;
            streak.time = 0.22f;
            streak.minVertexDistance = 0.08f;
            streak.widthMultiplier = 0.7f;
            streak.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            streak.numCapVertices = 2;
            streak.emitting = false;
            streak.sortingOrder = OrderEnemy - 1;
            streak.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            streak.receiveShadows = false;

            var view = go.AddComponent<EnemyView>();
            SetField(view, "body", body);
            SetField(view, "glow", glow);
            SetField(view, "warning", warning);
            SetField(view, "streak", streak);
            if (counterSpin != null)
                SetField(view, "counterSpin", counterSpin);
            SetLooks(view);
            SetField(enemy, "view", view);
        }

        // Body and halo per kind. Rush and Swoop turn toward the hero, the rest turn slowly.
        static void SetLooks(EnemyView view)
        {
            var looks = new (EnemyLook look, string art, float spin)[]
            {
                (EnemyLook.Normal, "normal", 0f),
                (EnemyLook.Multi, "multi", 24f),
                (EnemyLook.Rush, "rush", 0f),
                (EnemyLook.Swoop, "swoop", 0f),
                (EnemyLook.Armored, "armored", 10f),
                (EnemyLook.Boss, "boss", 12f),
            };
            var so = new SerializedObject(view);
            var prop = so.FindProperty("looks");
            prop.arraySize = looks.Length;
            for (int i = 0; i < looks.Length; i++)
            {
                var e = prop.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("look").enumValueIndex = (int)looks[i].look;
                e.FindPropertyRelative("body").objectReferenceValue = NeonAssets.World($"body_{looks[i].art}");
                e.FindPropertyRelative("glow").objectReferenceValue = NeonAssets.World($"glow_{looks[i].art}");
                e.FindPropertyRelative("spin").floatValue = looks[i].spin;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void CreateBossPrefab()
        {
            NeonAssets.EnsureFolder(PrefabDir);
            var go = new GameObject("Boss");
            var body = CreateBody(go.transform, "boss", 3.3f, OrderBoss + 2, L.Glow, OrderBoss, out var glow);

            var ringsGo = new GameObject("Rings");
            ringsGo.transform.SetParent(go.transform, false);
            var rings = new Transform[2];
            var ringArt = new[] { ("hero_orbit", 4.6f), ("plate_3", 2.35f) };
            for (int i = 0; i < rings.Length; i++)
            {
                var ring = new GameObject($"Ring {i + 1}");
                ring.transform.SetParent(ringsGo.transform, false);
                ring.transform.localScale = Vector3.one * ringArt[i].Item2;
                var r = ring.AddComponent<SpriteRenderer>();
                r.sprite = NeonAssets.World(ringArt[i].Item1);
                r.sharedMaterial = L.Plate;
                r.color = NeonAssets.Tint(NeonPalette.Boss, i == 0 ? 0.55f : 0.8f);
                r.sortingOrder = OrderBoss + 1;
                rings[i] = ring.transform;
            }

            var queue = CreateSymbolQueue(go.transform, 1.3f, 0.13f, 0.5f, 0.065f, OrderBoss + 4,
                new Vector2(0f, -1.95f), 0.7f, 5);
            var boss = go.AddComponent<Boss>();
            SetField(boss, "symbols", queue);
            SetField(boss, "radius", 1.4f);
            SetField(boss, "body", body);
            var view = go.AddComponent<BossView>();
            SetField(view, "body", body);
            SetField(view, "glow", glow);
            SetField(view, "rings", rings);
            SetField(boss, "view", view);

            PrefabUtility.SaveAsPrefabAsset(go, BossPrefabPath);
            Object.DestroyImmediate(go);
        }

        // The body outline (tinted by kind) with its halo as a child, so they move and squash together.
        static SpriteRenderer CreateBody(Transform parent, string art, float scale, int order, Material glowMaterial, int glowOrder, out SpriteRenderer glow)
        {
            var go = new GameObject("Body");
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            var body = go.AddComponent<SpriteRenderer>();
            body.sprite = NeonAssets.World($"body_{art}");
            body.sharedMaterial = L.Unlit;
            body.sortingOrder = order;

            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(go.transform, false);
            glow = glowGo.AddComponent<SpriteRenderer>();
            glow.sprite = NeonAssets.World($"glow_{art}");
            glow.sharedMaterial = glowMaterial;
            glow.sortingOrder = glowOrder;
            return body;
        }

        static SymbolQueueView CreateSymbolQueue(Transform parent, float nextSize, float nextWidth,
            float upcomingSize, float upcomingWidth, int order, Vector2 upcomingCenter, float spacing, int maxUpcoming)
        {
            var go = new GameObject("Symbols");
            go.transform.SetParent(parent, false);
            var next = CreateSymbolGraphic(go.transform, nextSize, nextWidth, Color.white, order);
            next.name = "Next";
            var upcoming = CreateSymbolGraphic(go.transform, upcomingSize, upcomingWidth, Color.white, order);
            upcoming.name = "Upcoming";
            upcoming.gameObject.SetActive(false);

            var queue = go.AddComponent<SymbolQueueView>();
            SetField(queue, "next", next);
            SetField(queue, "upcomingTemplate", upcoming);
            SetField(queue, "upcomingCenter", upcomingCenter);
            SetField(queue, "upcomingSpacing", spacing);
            SetField(queue, "maxUpcoming", maxUpcoming);
            return queue;
        }

        // A white core line over a wider colored glow line (tinted by the enemy's color).
        static SymbolGraphic CreateSymbolGraphic(Transform parent, float size, float width, Color color, int order)
        {
            var go = new GameObject("Symbol");
            go.transform.SetParent(parent, false);
            var line = CreateLine(go, L.LineCore, width * 1.6f, color, order + 1);
            line.useWorldSpace = false;

            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(go.transform, false);
            var glow = CreateLine(glowGo, L.LineGlow, width * 5f, color, order);
            glow.useWorldSpace = false;

            var spriteGo = new GameObject("Sprite");
            spriteGo.transform.SetParent(go.transform, false);
            var sprite = spriteGo.AddComponent<SpriteRenderer>();
            sprite.sharedMaterial = L.Unlit;
            sprite.sortingOrder = order + 1;
            sprite.enabled = false;

            var graphic = go.AddComponent<SymbolGraphic>();
            SetField(graphic, "line", line);
            SetField(graphic, "glow", glow);
            SetField(graphic, "spriteRenderer", sprite);
            SetField(graphic, "size", size);
            return graphic;
        }

        static LineRenderer CreateLine(GameObject go, Material material, float width, Color color, int order)
        {
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.widthMultiplier = width;
            line.startColor = color;
            line.endColor = color;
            line.numCapVertices = 4;
            line.numCornerVertices = 4;
            line.positionCount = 0;
            line.sortingOrder = order;
            line.textureMode = LineTextureMode.Stretch;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        // One shared particle system per kind of piece. It runs all the time without emitting by
        // itself; FeedbackDirector emits into it. maxParticles is the hard cap per system.
        static ParticleSystem CreateParticles(Transform parent, string name, Material material, int max, int order,
            bool stretched, float endSize, float drag)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 1f;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startLifetime = 0.5f;
            main.startSize = 0.2f;
            main.gravityModifier = 0f;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(fade);

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, endSize));

            if (drag > 0f)
            {
                var limit = ps.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.limit = 100f;
                limit.drag = drag;
                limit.multiplyDragByParticleSize = false;
                limit.multiplyDragByParticleVelocity = true;
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = stretched ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            r.velocityScale = stretched ? 0.05f : 0f;
            r.lengthScale = stretched ? 2.2f : 1f;
            r.sortingOrder = order;
            r.maxParticleSize = 3f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static void SetField(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null)
                throw new System.ArgumentException($"{target.GetType().Name}.{field} not found");

            switch (value)
            {
                case Object o:
                    prop.objectReferenceValue = o;
                    break;
                case float f:
                    prop.floatValue = f;
                    break;
                case int i:
                    if (prop.propertyType == SerializedPropertyType.Enum)
                        prop.enumValueIndex = i;
                    else
                        prop.intValue = i;
                    break;
                case bool b:
                    prop.boolValue = b;
                    break;
                case Vector2 v:
                    prop.vector2Value = v;
                    break;
                case Vector3 v3:
                    prop.vector3Value = v3;
                    break;
                case Color c:
                    prop.colorValue = c;
                    break;
                case Object[] objects:
                    prop.arraySize = objects.Length;
                    for (int k = 0; k < objects.Length; k++)
                        prop.GetArrayElementAtIndex(k).objectReferenceValue = objects[k];
                    break;
                default:
                    throw new System.ArgumentException($"Unsupported value for {field}");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;
            NeonAssets.EnsureFolder(Path.GetDirectoryName(path));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
