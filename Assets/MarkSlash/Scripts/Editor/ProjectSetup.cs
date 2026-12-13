using System.Collections.Generic;
using System.IO;
using MarkSlash.Audio;
using MarkSlash.Effects;
using MarkSlash.Gameplay;
using MarkSlash.Input;
using MarkSlash.Stages;
using MarkSlash.Theming;
using MarkSlash.UI;
using MarkSlash.View;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MarkSlash.Editor
{
    public static class ProjectSetup
    {
        const string Root = "Assets/MarkSlash";
        const string ArtDir = Root + "/Art/Placeholder";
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
        const string CirclePath = ArtDir + "/Circle.png";
        const string UnlitMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        public const string ApplicationId = "com.harrynox.markslash";
        public const string ProductName = "MarkSlash";
        public const string CompanyName = "HarryNox";
        public const string Version = "1.0.0";
        public const AndroidSdkVersions AndroidMinSdk = AndroidSdkVersions.AndroidApiLevel26;
        public const AndroidSdkVersions AndroidTargetSdk = (AndroidSdkVersions)36;
        public const string IosMinVersion = "15.0";
        const float TutorialGuideSize = 2.5f;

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
            var circle = CreateCircleSprite();
            var unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);
            CreateSlotAssets();
            CreateEnemyPrefab(circle, unlit);
            CreateArmoredEnemyPrefab(circle, unlit);
            CreateBossPrefab(circle, unlit);
            AssetDatabase.SaveAssets();
            BuildScene(circle, unlit);
            BuildTitleScene();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(TitleScenePath, true),
                new EditorBuildSettingsScene(ScenePath, true),
            };
            AssetDatabase.SaveAssets();
        }

        // Creates the theme, sound and effect assets if missing. Assigned values are kept.
        static void CreateSlotAssets()
        {
            var art = LoadOrCreate<SymbolArt>(SymbolArtPath);
            var theme = LoadOrCreate<Theme>(ThemePath);
            if (theme.SymbolArt == null)
                theme.SymbolArt = art;
            EditorUtility.SetDirty(theme);
            var sounds = LoadOrCreate<SoundSet>(SoundsPath);
            sounds.FillSlots();
            EditorUtility.SetDirty(sounds);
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

        static Sprite CreateCircleSprite()
        {
            EnsureFolder(ArtDir);
            if (!File.Exists(CirclePath))
            {
                const int size = 128;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                float r = size * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                        float a = Mathf.Clamp01(r - d);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                File.WriteAllBytes(CirclePath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(CirclePath);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(CirclePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 128;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(CirclePath);
        }

        static void CreateEnemyPrefab(Sprite circle, Material unlit)
        {
            EnsureFolder(PrefabDir);
            var go = new GameObject("Enemy");
            var body = CreateBody(go.transform, circle, unlit, 0.9f, 10);
            var queue = CreateSymbolQueue(go.transform, unlit, 0.54f, 0.08f, 0.3f, 0.05f, 11,
                new Vector2(0f, -0.78f), 0.42f, 3);
            var enemy = go.AddComponent<Enemy>();
            SetField(enemy, "symbols", queue);
            SetField(enemy, "radius", 0.45f);
            SetField(enemy, "body", body);

            PrefabUtility.SaveAsPrefabAsset(go, EnemyPrefabPath);
            Object.DestroyImmediate(go);
        }

        // Bigger and dark, ringed by one octagon per plate. Only the outer plate's symbol shows.
        static void CreateArmoredEnemyPrefab(Sprite circle, Material unlit)
        {
            EnsureFolder(PrefabDir);
            var go = new GameObject("Armored Enemy");
            var body = CreateBody(go.transform, circle, unlit, 1.24f, 10);
            body.color = new Color(0.32f, 0.35f, 0.42f);

            var platesGo = new GameObject("Plates");
            platesGo.transform.SetParent(go.transform, false);
            var plates = new Renderer[StageGenerator.ArmorLayers];
            for (int i = 0; i < plates.Length; i++)
            {
                var ring = new GameObject($"Plate {i + 1}");
                ring.transform.SetParent(platesGo.transform, false);
                var line = CreateLine(ring, unlit, 0.11f, new Color(0.82f, 0.86f, 0.94f), 9);
                line.useWorldSpace = false;
                line.loop = true;
                line.numCapVertices = 0;
                line.numCornerVertices = 0;
                const int sides = 8;
                float r = 0.74f + 0.15f * i;
                line.positionCount = sides;
                for (int k = 0; k < sides; k++)
                {
                    float a = (k + 0.5f) * Mathf.PI * 2f / sides;
                    line.SetPosition(k, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r);
                }
                plates[i] = line;
            }
            var armor = platesGo.AddComponent<ArmorView>();
            SetField(armor, "plates", plates);

            var queue = CreateSymbolQueue(go.transform, unlit, 0.72f, 0.1f, 0.3f, 0.05f, 11,
                new Vector2(0f, -1.25f), 0.42f, 0);
            var next = queue.transform.Find("Next").GetComponent<LineRenderer>();
            next.startColor = Color.white;
            next.endColor = Color.white;

            var enemy = go.AddComponent<Enemy>();
            SetField(enemy, "symbols", queue);
            SetField(enemy, "radius", 0.62f);
            SetField(enemy, "body", body);
            SetField(enemy, "armor", armor);

            PrefabUtility.SaveAsPrefabAsset(go, ArmoredEnemyPrefabPath);
            Object.DestroyImmediate(go);
        }

        static void CreateBossPrefab(Sprite circle, Material unlit)
        {
            EnsureFolder(PrefabDir);
            var go = new GameObject("Boss");
            var body = CreateBody(go.transform, circle, unlit, 2.8f, 8);
            var queue = CreateSymbolQueue(go.transform, unlit, 1.4f, 0.16f, 0.5f, 0.07f, 9,
                new Vector2(0f, -1.85f), 0.7f, 5);
            var boss = go.AddComponent<Boss>();
            SetField(boss, "symbols", queue);
            SetField(boss, "radius", 1.4f);
            SetField(boss, "body", body);

            PrefabUtility.SaveAsPrefabAsset(go, BossPrefabPath);
            Object.DestroyImmediate(go);
        }

        static SpriteRenderer CreateBody(Transform parent, Sprite circle, Material unlit, float diameter, int order)
        {
            var go = new GameObject("Body");
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * diameter;
            var body = go.AddComponent<SpriteRenderer>();
            body.sprite = circle;
            body.sharedMaterial = unlit;
            body.sortingOrder = order;
            return body;
        }

        static SymbolQueueView CreateSymbolQueue(Transform parent, Material unlit, float nextSize, float nextWidth,
            float upcomingSize, float upcomingWidth, int order, Vector2 upcomingCenter, float spacing, int maxUpcoming)
        {
            var go = new GameObject("Symbols");
            go.transform.SetParent(parent, false);
            var next = CreateSymbolGraphic(go.transform, unlit, nextSize, nextWidth, Color.black, order);
            next.name = "Next";
            var upcoming = CreateSymbolGraphic(go.transform, unlit, upcomingSize, upcomingWidth, Color.white, order);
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

        static SymbolGraphic CreateSymbolGraphic(Transform parent, Material unlit, float size, float width, Color color, int order)
        {
            var go = new GameObject("Symbol");
            go.transform.SetParent(parent, false);
            var line = CreateLine(go, unlit, width, color, order);
            line.useWorldSpace = false;

            var spriteGo = new GameObject("Sprite");
            spriteGo.transform.SetParent(go.transform, false);
            var sprite = spriteGo.AddComponent<SpriteRenderer>();
            sprite.sharedMaterial = unlit;
            sprite.sortingOrder = order;
            sprite.enabled = false;

            var graphic = go.AddComponent<SymbolGraphic>();
            SetField(graphic, "line", line);
            SetField(graphic, "spriteRenderer", sprite);
            SetField(graphic, "size", size);
            return graphic;
        }

        static LineRenderer CreateLine(GameObject go, Material unlit, float width, Color color, int order)
        {
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = unlit;
            line.widthMultiplier = width;
            line.startColor = color;
            line.endColor = color;
            line.numCapVertices = 4;
            line.numCornerVertices = 4;
            line.positionCount = 0;
            line.sortingOrder = order;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        static void BuildScene(Sprite circle, Material unlit)
        {
            EnsureFolder(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var enemyPrefab = AssetDatabase.LoadAssetAtPath<Enemy>(EnemyPrefabPath);
            var armoredPrefab = AssetDatabase.LoadAssetAtPath<Enemy>(ArmoredEnemyPrefabPath);
            var bossPrefab = AssetDatabase.LoadAssetAtPath<Boss>(BossPrefabPath);
            var theme = AssetDatabase.LoadAssetAtPath<Theme>(ThemePath);
            var sounds = AssetDatabase.LoadAssetAtPath<SoundSet>(SoundsPath);
            var effectSet = AssetDatabase.LoadAssetAtPath<EffectSet>(EffectsPath);
            circle = AssetDatabase.LoadAssetAtPath<Sprite>(CirclePath);
            unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);
            if (enemyPrefab == null || armoredPrefab == null || bossPrefab == null || theme == null || sounds == null || effectSet == null || circle == null)
                throw new System.InvalidOperationException("Generated assets are missing");

            var camera = CreateCameras();
            CreateBackground(camera, unlit);

            var heroGo = new GameObject("Hero");
            var heroBody = heroGo.AddComponent<SpriteRenderer>();
            heroBody.sprite = circle;
            heroBody.sharedMaterial = unlit;
            heroBody.sortingOrder = 5;
            SetField(heroGo.AddComponent<ThemedSprite>(), "slot", (int)ThemeSlot.Hero);
            var hero = heroGo.AddComponent<Hero>();
            SetField(hero, "radius", 0.5f);
            SetField(hero, "blinkRenderers", new Renderer[] { heroBody });

            var enemyRoot = new GameObject("Enemies").transform;

            var inputGo = new GameObject("Stroke Input");
            var trail = CreateLine(inputGo, unlit, 0.12f, Color.white, 20);
            var strokeInput = inputGo.AddComponent<StrokeInput>();
            SetField(strokeInput, "targetCamera", camera);
            SetField(strokeInput, "trail", trail);

            var missGo = new GameObject("Miss Marker");
            for (int i = 0; i < 2; i++)
            {
                var stroke = new GameObject(i == 0 ? "A" : "B");
                stroke.transform.SetParent(missGo.transform, false);
                var line = CreateLine(stroke, unlit, 0.15f, Color.white, 21);
                line.useWorldSpace = false;
                line.positionCount = 2;
                float s = i == 0 ? 1f : -1f;
                line.SetPosition(0, new Vector3(-0.6f, 0.6f * s, 0f));
                line.SetPosition(1, new Vector3(0.6f, -0.6f * s, 0f));
            }
            var missMarker = missGo.AddComponent<MissMarker>();
            missGo.SetActive(false);

            var guide = CreateSymbolGraphic(null, unlit, TutorialGuideSize, 0.15f, Color.white, 15);
            guide.name = "Tutorial Guide";
            guide.transform.position = new Vector3(0f, 4f, 0f);
            guide.gameObject.SetActive(false);

            var hud = BuildUi(camera, guide.transform);
            var themeApplier = CreateThemeApplier(theme);
            var soundPlayer = CreateSoundPlayer(sounds, hud.gameObject);
            var effectsGo = new GameObject("Effects");
            var effectPlayer = effectsGo.AddComponent<EffectPlayer>();
            SetField(effectPlayer, "effects", effectSet);

            var controllerGo = new GameObject("Game");
            var controller = controllerGo.AddComponent<GameController>();
            SetField(controller, "stageDatabase", AssetDatabase.LoadAssetAtPath<StageDatabase>(DatabasePath));
            SetField(controller, "themeApplier", themeApplier);
            SetField(controller, "sound", soundPlayer);
            SetField(controller, "effects", effectPlayer);
            SetField(controller, "gameCamera", camera);
            SetField(controller, "hero", hero);
            SetField(controller, "enemyPrefab", enemyPrefab);
            SetField(controller, "armoredPrefab", armoredPrefab);
            SetField(controller, "bossPrefab", bossPrefab);
            SetField(controller, "enemyRoot", enemyRoot);
            SetField(controller, "strokeInput", strokeInput);
            SetField(controller, "missMarker", missMarker);
            SetField(controller, "tutorialGuide", guide);
            SetField(controller, "hud", hud);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static Camera CreateCameras()
        {
            var letterbox = new GameObject("Letterbox Camera").AddComponent<Camera>();
            letterbox.clearFlags = CameraClearFlags.SolidColor;
            letterbox.backgroundColor = Color.black;
            letterbox.cullingMask = 0;
            letterbox.depth = -10;
            letterbox.orthographic = true;

            var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 8f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.depth = 0;
            cameraGo.AddComponent<AudioListener>();
            cameraGo.AddComponent<PortraitViewport>();
            return camera;
        }

        // Hidden until the theme has a background sprite.
        static void CreateBackground(Camera camera, Material unlit)
        {
            var go = new GameObject("Background");
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = unlit;
            renderer.sortingOrder = -100;
            renderer.enabled = false;
            var themed = go.AddComponent<ThemedSprite>();
            SetField(themed, "slot", (int)ThemeSlot.Background);
            SetField(themed, "hideWhenEmpty", true);
            SetField(themed, "coverCamera", camera);
        }

        static ThemeApplier CreateThemeApplier(Theme theme)
        {
            var applier = new GameObject("Theme").AddComponent<ThemeApplier>();
            SetField(applier, "theme", theme);
            return applier;
        }

        static SoundPlayer CreateSoundPlayer(SoundSet sounds, GameObject buttonRoot)
        {
            var go = new GameObject("Audio");
            var effectSource = go.AddComponent<AudioSource>();
            effectSource.playOnAwake = false;
            var musicSource = go.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            var player = go.AddComponent<SoundPlayer>();
            SetField(player, "sounds", sounds);
            SetField(player, "effectSource", effectSource);
            SetField(player, "musicSource", musicSource);
            SetField(player, "buttonRoots", new Object[] { buttonRoot });
            return player;
        }

        static DefaultControls.Resources UiResources()
        {
            return new DefaultControls.Resources
            {
                standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
                inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd"),
                knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
                checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd"),
                dropdown = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd"),
                mask = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UIMask.psd"),
            };
        }

        static Transform CreateCanvas(Camera camera, out GameObject canvasGo)
        {
            canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.layer = LayerMask.NameToLayer("UI");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 5f;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720f, 1280f);
            scaler.matchWidthOrHeight = 0f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var safe = new GameObject("Safe Area", typeof(RectTransform));
            safe.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)safe.transform);
            var fitter = safe.AddComponent<SafeAreaFitter>();
            SetField(fitter, "viewCamera", camera);

            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();
            return safe.transform;
        }

        static GameHud BuildUi(Camera camera, Transform tutorialGuide)
        {
            var resources = UiResources();
            var area = CreateCanvas(camera, out var canvasGo);

            var stageLabel = OnBackground(CreateText(area, resources, "Stage Label", "Stage 1", 36, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(320f, 60f)));
            var hpLabel = OnBackground(CreateText(area, resources, "HP Label", "HP 3/3", 36, TextAnchor.UpperRight,
                new Vector2(1f, 1f), new Vector2(-130f, -24f), new Vector2(260f, 60f)));
            var scoreLabel = OnBackground(CreateText(area, resources, "Score Label", "Score 0", 32, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(24f, -80f), new Vector2(320f, 50f)));
            var comboLabel = OnBackground(CreateText(area, resources, "Combo Label", "2 Combo", 44, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(400f, 70f)));
            comboLabel.gameObject.SetActive(false);

            var bossLabel = OnBackground(CreateText(area, resources, "Boss Label", "Boss", 36, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(320f, 60f)));
            bossLabel.gameObject.SetActive(false);

            var pauseButton = CreateButton(area, resources, "Pause Button", "II", new Vector2(1f, 1f), new Vector2(-20f, -20f), new Vector2(90f, 70f));

            var tutorial = new GameObject("Tutorial", typeof(RectTransform));
            tutorial.transform.SetParent(area, false);
            Stretch((RectTransform)tutorial.transform);
            // The text hangs just below the guide symbol, in world space, so it never runs into it.
            var tutorialText = new GameObject("Text", typeof(RectTransform));
            tutorialText.transform.SetParent(tutorial.transform, false);
            Place((RectTransform)tutorialText.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 170f));
            ((RectTransform)tutorialText.transform).pivot = new Vector2(0.5f, 1f);
            var textAnchor = tutorialText.AddComponent<WorldPointAnchor>();
            SetField(textAnchor, "worldCamera", camera);
            SetField(textAnchor, "target", tutorialGuide);
            SetField(textAnchor, "offset", new Vector3(0f, -TutorialGuideSize * 0.5f - 0.2f, 0f));
            var top = new Vector2(0.5f, 1f);
            OnBackground(CreateText(tutorialText.transform, resources, "Message", "Draw this symbol", 40, TextAnchor.UpperCenter,
                top, Vector2.zero, new Vector2(680f, 60f)));
            var rules = OnBackground(CreateText(tutorialText.transform, resources, "Rules",
                "Draw an enemy's symbol anywhere to defeat it.\nEnemies slow down while you draw.", 28, TextAnchor.UpperCenter,
                top, new Vector2(0f, -70f), new Vector2(680f, 90f)));
            rules.gameObject.SetActive(false);
            var armorText = OnBackground(CreateText(tutorialText.transform, resources, "Armor",
                "Armored: each stroke breaks one plate.\nThe next symbol shows when a plate breaks.", 28, TextAnchor.UpperCenter,
                top, new Vector2(0f, -70f), new Vector2(680f, 90f)));
            armorText.gameObject.SetActive(false);
            tutorial.SetActive(false);

            var center = new Vector2(0.5f, 0.5f);
            var buttonSize = new Vector2(300f, 80f);

            var gameOver = CreatePanel(area, resources, "Game Over Panel", "GAME OVER", 80f, -160f);
            var retryButton = CreateButton(gameOver.transform, resources, "Retry Button", "Retry", center, new Vector2(0f, -60f), buttonSize);
            var gameOverStagesButton = CreateButton(gameOver.transform, resources, "Stages Button", "Stage Select", center, new Vector2(0f, -160f), buttonSize);

            var clear = CreatePanel(area, resources, "Clear Panel", "STAGE CLEAR", 320f, -300f);
            var clearStars = CreateStars(clear.transform, resources, "Stars", new Vector2(0f, 200f), 80f, 100f);
            var clearScore = CreateText(clear.transform, resources, "Score", "Score 0", 44, TextAnchor.MiddleCenter, center, new Vector2(0f, 100f), new Vector2(600f, 60f));
            var clearBest = CreateText(clear.transform, resources, "Best", "Best 0", 32, TextAnchor.MiddleCenter, center, new Vector2(0f, 45f), new Vector2(600f, 50f));
            var clearCombo = CreateText(clear.transform, resources, "Max Combo", "Max Combo 0", 32, TextAnchor.MiddleCenter, center, new Vector2(0f, -5f), new Vector2(600f, 50f));
            var nextButton = CreateButton(clear.transform, resources, "Next Button", "Next", center, new Vector2(0f, -100f), buttonSize);
            var clearRetryButton = CreateButton(clear.transform, resources, "Retry Button", "Retry", center, new Vector2(0f, -200f), buttonSize);
            var clearStagesButton = CreateButton(clear.transform, resources, "Stages Button", "Stage Select", center, new Vector2(0f, -300f), buttonSize);

            var pause = CreatePanel(area, resources, "Pause Panel", "PAUSED", 80f, -260f);
            var resumeButton = CreateButton(pause.transform, resources, "Resume Button", "Resume", center, new Vector2(0f, -60f), buttonSize);
            var pauseRetryButton = CreateButton(pause.transform, resources, "Retry Button", "Retry", center, new Vector2(0f, -160f), buttonSize);
            var pauseStagesButton = CreateButton(pause.transform, resources, "Stages Button", "Stage Select", center, new Vector2(0f, -260f), buttonSize);

            var hud = canvasGo.AddComponent<GameHud>();
            SetField(hud, "stageLabel", stageLabel);
            SetField(hud, "hpLabel", hpLabel);
            SetField(hud, "scoreLabel", scoreLabel);
            SetField(hud, "comboLabel", comboLabel);
            SetField(hud, "bossLabel", bossLabel);
            SetField(hud, "tutorialPanel", tutorial);
            SetField(hud, "tutorialRules", rules.gameObject);
            SetField(hud, "tutorialArmor", armorText.gameObject);
            SetField(hud, "gameOverPanel", gameOver);
            SetField(hud, "clearPanel", clear);
            SetField(hud, "pausePanel", pause);
            SetField(hud, "pauseButton", pauseButton);
            SetField(hud, "retryButton", retryButton);
            SetField(hud, "gameOverStagesButton", gameOverStagesButton);
            SetField(hud, "nextButton", nextButton);
            SetField(hud, "clearRetryButton", clearRetryButton);
            SetField(hud, "clearStagesButton", clearStagesButton);
            SetField(hud, "resumeButton", resumeButton);
            SetField(hud, "pauseRetryButton", pauseRetryButton);
            SetField(hud, "pauseStagesButton", pauseStagesButton);
            SetField(hud, "clearStars", clearStars);
            SetField(hud, "clearScoreLabel", clearScore);
            SetField(hud, "clearBestLabel", clearBest);
            SetField(hud, "clearComboLabel", clearCombo);
            return hud;
        }

        static void BuildTitleScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var theme = AssetDatabase.LoadAssetAtPath<Theme>(ThemePath);
            var sounds = AssetDatabase.LoadAssetAtPath<SoundSet>(SoundsPath);
            var database = AssetDatabase.LoadAssetAtPath<StageDatabase>(DatabasePath);
            var unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);
            if (theme == null || sounds == null || database == null)
                throw new System.InvalidOperationException("Generated assets are missing");

            var camera = CreateCameras();
            CreateBackground(camera, unlit);
            var resources = UiResources();
            var area = CreateCanvas(camera, out var canvasGo);
            var center = new Vector2(0.5f, 0.5f);
            var buttonSize = new Vector2(360f, 90f);

            var main = CreateContainer(area, "Main Menu");
            var logo = new GameObject("Logo", typeof(RectTransform), typeof(Image));
            logo.transform.SetParent(main.transform, false);
            Place((RectTransform)logo.transform, center, new Vector2(0f, 320f), new Vector2(560f, 280f));
            logo.GetComponent<Image>().preserveAspect = true;
            logo.GetComponent<Image>().enabled = false;
            var logoTheme = logo.AddComponent<ThemedImage>();
            SetField(logoTheme, "slot", (int)ThemeSlot.Logo);
            SetField(logoTheme, "hideWhenEmpty", true);
            var play = CreateButton(main.transform, resources, "Play Button", "Play", center, new Vector2(0f, 20f), buttonSize);
            var stageSelectButton = CreateButton(main.transform, resources, "Stage Select Button", "Stage Select", center, new Vector2(0f, -100f), buttonSize);
            var settingsButton = CreateButton(main.transform, resources, "Settings Button", "Settings", center, new Vector2(0f, -220f), buttonSize);
            var quit = CreateButton(main.transform, resources, "Quit Button", "Quit", center, new Vector2(0f, -340f), buttonSize);

            var select = CreateContainer(area, "Stage Select");
            OnBackground(CreateText(select.transform, resources, "Header", "Stage Select", 48, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(600f, 80f)));
            const int columns = 4, rows = 5;
            var cells = new Object[columns * rows];
            var cellSize = new Vector2(150f, 150f);
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    var pos = new Vector2((c - (columns - 1) * 0.5f) * 165f, 330f - r * 165f);
                    cells[r * columns + c] = CreateStageCell(select.transform, resources, r * columns + c + 1, pos, cellSize);
                }
            }
            float navY = -460f;
            var first = CreateButton(select.transform, resources, "First Page Button", "<<", center, new Vector2(-270f, navY), new Vector2(110f, 80f));
            var previous = CreateButton(select.transform, resources, "Previous Page Button", "<", center, new Vector2(-150f, navY), new Vector2(110f, 80f));
            var pageLabel = OnBackground(CreateText(select.transform, resources, "Page Label", "1-20", 32, TextAnchor.MiddleCenter, center, new Vector2(0f, navY), new Vector2(180f, 80f)));
            var next = CreateButton(select.transform, resources, "Next Page Button", ">", center, new Vector2(150f, navY), new Vector2(110f, 80f));
            var last = CreateButton(select.transform, resources, "Last Page Button", ">>", center, new Vector2(270f, navY), new Vector2(110f, 80f));
            var selectBack = CreateButton(select.transform, resources, "Back Button", "Back", new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(260f, 80f));
            var selectView = select.AddComponent<StageSelectView>();
            SetField(selectView, "cells", cells);
            SetField(selectView, "pageLabel", pageLabel);
            SetField(selectView, "firstButton", first);
            SetField(selectView, "previousButton", previous);
            SetField(selectView, "nextButton", next);
            SetField(selectView, "lastButton", last);
            select.SetActive(false);

            var settings = CreateContainer(area, "Settings");
            var settingsHeader = OnBackground(CreateText(settings.transform, resources, "Header", "Settings", 48, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(600f, 80f)));
            settingsHeader.raycastTarget = true;
            var secretTap = settingsHeader.gameObject.AddComponent<TapCounter>();
            var music = CreateVolumeRow(settings.transform, resources, "Music", 160f, out var musicValue);
            var sound = CreateVolumeRow(settings.transform, resources, "Sound", 0f, out var soundValue);
            var logRow = CreateRecognitionLogRow(settings.transform, resources, -180f, out var logToggle, out var logPath);
            var settingsBack = CreateButton(settings.transform, resources, "Back Button", "Back", new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(260f, 80f));
            var settingsView = settings.AddComponent<SettingsView>();
            SetField(settingsView, "musicSlider", music);
            SetField(settingsView, "soundSlider", sound);
            SetField(settingsView, "musicValue", musicValue);
            SetField(settingsView, "soundValue", soundValue);
            SetField(settingsView, "secretTap", secretTap);
            SetField(settingsView, "recognitionLogRow", logRow);
            SetField(settingsView, "recognitionLogToggle", logToggle);
            SetField(settingsView, "recognitionLogPath", logPath);
            settings.SetActive(false);

            var themeApplier = CreateThemeApplier(theme);
            var soundPlayer = CreateSoundPlayer(sounds, canvasGo);

            var title = new GameObject("Title").AddComponent<TitleScreen>();
            SetField(title, "stageDatabase", database);
            SetField(title, "themeApplier", themeApplier);
            SetField(title, "sound", soundPlayer);
            SetField(title, "mainPanel", main);
            SetField(title, "playButton", play);
            SetField(title, "stageSelectButton", stageSelectButton);
            SetField(title, "settingsButton", settingsButton);
            SetField(title, "quitButton", quit);
            SetField(title, "stageSelectPanel", select);
            SetField(title, "stageSelect", selectView);
            SetField(title, "stageSelectBackButton", selectBack);
            SetField(title, "settingsPanel", settings);
            SetField(title, "settings", settingsView);
            SetField(title, "settingsBackButton", settingsBack);

            EditorSceneManager.SaveScene(scene, TitleScenePath);
        }

        static GameObject CreateContainer(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            return go;
        }

        static StageButton CreateStageCell(Transform parent, DefaultControls.Resources resources, int index, Vector2 position, Vector2 size)
        {
            var button = CreateButton(parent, resources, $"Stage Cell {index}", index.ToString(), new Vector2(0.5f, 0.5f), position, size);
            var label = button.GetComponentInChildren<Text>();
            label.fontSize = 44;
            var labelRect = (RectTransform)label.transform;
            labelRect.anchorMin = new Vector2(0f, 0.35f);
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            var stars = CreateStars(button.transform, resources, "Stars", new Vector2(0f, -45f), 32f, 40f);
            var locked = new GameObject("Locked Mark", typeof(RectTransform), typeof(Image));
            locked.transform.SetParent(button.transform, false);
            Place((RectTransform)locked.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -45f), new Vector2(40f, 40f));
            var lockedImage = locked.GetComponent<Image>();
            lockedImage.raycastTarget = false;
            lockedImage.enabled = false;
            var cell = button.gameObject.AddComponent<StageButton>();
            SetField(cell, "lockedMark", lockedImage);
            SetField(cell, "button", button);
            SetField(cell, "label", label);
            SetField(cell, "stars", stars);
            return cell;
        }

        static StarsView CreateStars(Transform parent, DefaultControls.Resources resources, string name, Vector2 position, float size, float spacing)
        {
            var row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            Place((RectTransform)row.transform, new Vector2(0.5f, 0.5f), position, new Vector2(spacing * 3f, size));
            var images = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                var star = new GameObject($"Star {i + 1}", typeof(RectTransform), typeof(Image));
                star.transform.SetParent(row.transform, false);
                Place((RectTransform)star.transform, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * spacing, 0f), new Vector2(size, size));
                var image = star.GetComponent<Image>();
                image.sprite = resources.knob;
                image.raycastTarget = false;
                images[i] = image;
            }
            var view = row.AddComponent<StarsView>();
            SetField(view, "stars", images);
            return view;
        }

        static Slider CreateVolumeRow(Transform parent, DefaultControls.Resources resources, string label, float y, out Text value)
        {
            var center = new Vector2(0.5f, 0.5f);
            OnBackground(CreateText(parent, resources, label + " Label", label, 36, TextAnchor.MiddleLeft, center, new Vector2(-150f, y + 50f), new Vector2(300f, 60f)));
            value = OnBackground(CreateText(parent, resources, label + " Value", "100%", 36, TextAnchor.MiddleRight, center, new Vector2(150f, y + 50f), new Vector2(300f, 60f)));
            var go = DefaultControls.CreateSlider(resources);
            go.name = label + " Slider";
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, center, new Vector2(0f, y - 10f), new Vector2(600f, 50f));
            var slider = go.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            AddThemedImage(go.transform.Find("Background"), ThemeSlot.SliderBackground);
            AddThemedImage(go.transform.Find("Fill Area/Fill"), ThemeSlot.SliderFill);
            AddThemedImage(go.transform.Find("Handle Slide Area/Handle"), ThemeSlot.SliderHandle);
            return slider;
        }

        // Hidden until the settings header is tapped several times. Shows where the log is written.
        static GameObject CreateRecognitionLogRow(Transform parent, DefaultControls.Resources resources, float y, out Toggle toggle, out Text path)
        {
            var center = new Vector2(0.5f, 0.5f);
            var row = new GameObject("Recognition Log", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            Place((RectTransform)row.transform, center, new Vector2(0f, y), new Vector2(600f, 160f));

            var go = DefaultControls.CreateToggle(resources);
            go.name = "Recognition Log Toggle";
            go.transform.SetParent(row.transform, false);
            Place((RectTransform)go.transform, new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(600f, 60f));
            toggle = go.GetComponent<Toggle>();
            toggle.isOn = false;
            var background = (RectTransform)go.transform.Find("Background");
            background.anchorMin = new Vector2(0f, 0.5f);
            background.anchorMax = new Vector2(0f, 0.5f);
            background.pivot = new Vector2(0f, 0.5f);
            background.anchoredPosition = Vector2.zero;
            background.sizeDelta = new Vector2(50f, 50f);
            var check = (RectTransform)background.Find("Checkmark");
            check.anchorMin = Vector2.zero;
            check.anchorMax = Vector2.one;
            check.offsetMin = new Vector2(5f, 5f);
            check.offsetMax = new Vector2(-5f, -5f);
            var label = go.GetComponentInChildren<Text>();
            label.text = "Recognition Log";
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 36;
            label.alignment = TextAnchor.MiddleLeft;
            var labelRect = (RectTransform)label.transform;
            labelRect.offsetMin = new Vector2(70f, 0f);
            labelRect.offsetMax = Vector2.zero;
            OnBackground(label);

            path = OnBackground(CreateText(row.transform, resources, "Path", "", 20, TextAnchor.UpperLeft,
                new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(600f, 90f)));
            path.horizontalOverflow = HorizontalWrapMode.Wrap;
            row.SetActive(false);
            return row;
        }

        static void AddThemedImage(Transform target, ThemeSlot slot)
        {
            if (target == null)
                throw new System.InvalidOperationException($"Missing image for {slot}");
            SetField(target.gameObject.AddComponent<ThemedImage>(), "slot", (int)slot);
        }

        // A dimmed full-screen backdrop that hides the game, with an opaque card behind the contents.
        static GameObject CreatePanel(Transform parent, DefaultControls.Resources resources, string name, string title, float titleY, float lastButtonY)
        {
            var panel = DefaultControls.CreatePanel(resources);
            panel.name = name;
            panel.transform.SetParent(parent, false);
            var dimRect = (RectTransform)panel.transform;
            Stretch(dimRect);
            dimRect.anchorMin = new Vector2(-1f, -1f);
            dimRect.anchorMax = new Vector2(2f, 2f);
            var dim = panel.GetComponent<Image>();
            dim.sprite = null;
            dim.color = new Color(0f, 0f, 0f, 0.6f);

            var card = new GameObject("Card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(panel.transform, false);
            float top = titleY + 80f;
            float bottom = lastButtonY - 70f;
            Place((RectTransform)card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, (top + bottom) * 0.5f), new Vector2(460f, top - bottom));
            var cardImage = card.GetComponent<Image>();
            cardImage.sprite = resources.background;
            cardImage.type = Image.Type.Sliced;
            SetField(card.AddComponent<ThemedImage>(), "slot", (int)ThemeSlot.Panel);
            CreateText(panel.transform, resources, "Title", title, 56, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, titleY), new Vector2(600f, 100f));
            panel.SetActive(false);
            return panel;
        }

        static Text CreateText(Transform parent, DefaultControls.Resources resources, string name, string value, int fontSize,
            TextAnchor alignment, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = DefaultControls.CreateText(resources);
            go.name = name;
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.text = value;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.raycastTarget = false;
            Place((RectTransform)go.transform, anchor, position, size);
            return text;
        }

        // Text that sits straight on the background, not on a button or panel: the theme's text color
        // with a thin outline, so it stays readable over the game and over a background picture.
        static Text OnBackground(Text text)
        {
            var theme = AssetDatabase.LoadAssetAtPath<Theme>(ThemePath);
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            text.gameObject.AddComponent<ThemedText>().Apply(theme);
            return text;
        }

        static Button CreateButton(Transform parent, DefaultControls.Resources resources, string name, string label,
            Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = DefaultControls.CreateButton(resources);
            go.name = name;
            go.transform.SetParent(parent, false);
            var text = go.GetComponentInChildren<Text>();
            text.text = label;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 32;
            Place((RectTransform)go.transform, anchor, position, size);
            SetField(go.AddComponent<ThemedImage>(), "slot", (int)ThemeSlot.Button);
            return go.GetComponent<Button>();
        }

        static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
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
            EnsureFolder(Path.GetDirectoryName(path));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
