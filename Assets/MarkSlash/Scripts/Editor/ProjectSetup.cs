using System.Collections.Generic;
using System.IO;
using MarkSlash.Gameplay;
using MarkSlash.Input;
using MarkSlash.Stages;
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
        const string EnemyPrefabPath = PrefabDir + "/Enemy.prefab";
        const string BossPrefabPath = PrefabDir + "/Boss.prefab";
        const string DifficultyPath = DataDir + "/Difficulty.asset";
        const string DatabasePath = DataDir + "/StageDatabase.asset";
        const string SymbolArtPath = DataDir + "/SymbolArt.asset";
        const string CirclePath = ArtDir + "/Circle.png";
        const string UnlitMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        public const string ApplicationId = "com.markslash.game";

        [MenuItem("Tools/MarkSlash/Apply Player Settings")]
        public static void ApplyPlayerSettings()
        {
            PlayerSettings.productName = "MarkSlash";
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
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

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

        [MenuItem("Tools/MarkSlash/Rebuild Main Scene (overwrites)")]
        public static void RebuildAll()
        {
            ApplyPlayerSettings();
            GenerateStages();
            var circle = CreateCircleSprite();
            var unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);
            LoadOrCreate<SymbolArt>(SymbolArtPath);
            CreateEnemyPrefab(circle, unlit);
            CreateBossPrefab(circle, unlit);
            AssetDatabase.SaveAssets();
            BuildScene(circle, unlit);
        }

        public static void RebuildAllBatch()
        {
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
            CreateBody(go.transform, circle, unlit, 0.9f, 10);
            var queue = CreateSymbolQueue(go.transform, unlit, 0.54f, 0.08f, 0.3f, 0.05f, 11,
                new Vector2(0f, -0.78f), 0.42f, 3);
            var enemy = go.AddComponent<Enemy>();
            SetField(enemy, "symbols", queue);
            SetField(enemy, "radius", 0.45f);

            PrefabUtility.SaveAsPrefabAsset(go, EnemyPrefabPath);
            Object.DestroyImmediate(go);
        }

        static void CreateBossPrefab(Sprite circle, Material unlit)
        {
            EnsureFolder(PrefabDir);
            var go = new GameObject("Boss");
            CreateBody(go.transform, circle, unlit, 2.8f, 8);
            var queue = CreateSymbolQueue(go.transform, unlit, 1.4f, 0.16f, 0.5f, 0.07f, 9,
                new Vector2(0f, -1.85f), 0.7f, 5);
            var boss = go.AddComponent<Boss>();
            SetField(boss, "symbols", queue);
            SetField(boss, "radius", 1.4f);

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
            var bossPrefab = AssetDatabase.LoadAssetAtPath<Boss>(BossPrefabPath);
            var art = AssetDatabase.LoadAssetAtPath<SymbolArt>(SymbolArtPath);
            circle = AssetDatabase.LoadAssetAtPath<Sprite>(CirclePath);
            unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);
            if (enemyPrefab == null || bossPrefab == null || art == null || circle == null)
                throw new System.InvalidOperationException("Generated assets are missing");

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

            var heroGo = new GameObject("Hero");
            var heroBody = heroGo.AddComponent<SpriteRenderer>();
            heroBody.sprite = circle;
            heroBody.sharedMaterial = unlit;
            heroBody.sortingOrder = 5;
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

            var guide = CreateSymbolGraphic(null, unlit, 2.5f, 0.15f, Color.white, 15);
            guide.name = "Tutorial Guide";
            guide.transform.position = new Vector3(0f, 3.5f, 0f);
            guide.gameObject.SetActive(false);

            var hud = BuildUi(camera);

            var controllerGo = new GameObject("Game");
            var controller = controllerGo.AddComponent<GameController>();
            SetField(controller, "stageDatabase", AssetDatabase.LoadAssetAtPath<StageDatabase>(DatabasePath));
            SetField(controller, "symbolArt", art);
            SetField(controller, "gameCamera", camera);
            SetField(controller, "hero", hero);
            SetField(controller, "enemyPrefab", enemyPrefab);
            SetField(controller, "bossPrefab", bossPrefab);
            SetField(controller, "enemyRoot", enemyRoot);
            SetField(controller, "strokeInput", strokeInput);
            SetField(controller, "missMarker", missMarker);
            SetField(controller, "tutorialGuide", guide);
            SetField(controller, "hud", hud);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        static GameHud BuildUi(Camera camera)
        {
            var resources = new DefaultControls.Resources
            {
                standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
                inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd"),
                knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
                checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd"),
                dropdown = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd"),
                mask = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UIMask.psd"),
            };

            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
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
            var area = safe.transform;

            var stageLabel = CreateText(area, resources, "Stage Label", "Stage 1", 36, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(320f, 60f));
            var hpLabel = CreateText(area, resources, "HP Label", "HP 3/3", 36, TextAnchor.UpperRight,
                new Vector2(1f, 1f), new Vector2(-130f, -24f), new Vector2(260f, 60f));

            var bossLabel = CreateText(area, resources, "Boss Label", "Boss", 36, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(320f, 60f));
            bossLabel.gameObject.SetActive(false);

            var pauseButton = CreateButton(area, resources, "Pause Button", "II", new Vector2(1f, 1f), new Vector2(-20f, -20f), new Vector2(90f, 70f));

            var tutorial = new GameObject("Tutorial", typeof(RectTransform));
            tutorial.transform.SetParent(area, false);
            Stretch((RectTransform)tutorial.transform);
            CreateText(tutorial.transform, resources, "Message", "Draw this symbol", 40, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(600f, 80f));
            tutorial.SetActive(false);

            var gameOver = CreatePanel(area, resources, "Game Over Panel", "GAME OVER");
            var retryButton = CreateButton(gameOver.transform, resources, "Retry Button", "Retry", new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(260f, 80f));

            var clear = CreatePanel(area, resources, "Clear Panel", "STAGE CLEAR");
            var nextButton = CreateButton(clear.transform, resources, "Next Button", "Next", new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(260f, 80f));
            var clearRetryButton = CreateButton(clear.transform, resources, "Retry Button", "Retry", new Vector2(0.5f, 0.5f), new Vector2(0f, -160f), new Vector2(260f, 80f));

            var pause = CreatePanel(area, resources, "Pause Panel", "PAUSED");
            var resumeButton = CreateButton(pause.transform, resources, "Resume Button", "Resume", new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(260f, 80f));
            var quitButton = CreateButton(pause.transform, resources, "Quit Button", "Quit", new Vector2(0.5f, 0.5f), new Vector2(0f, -160f), new Vector2(260f, 80f));

            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();

            var hud = canvasGo.AddComponent<GameHud>();
            SetField(hud, "stageLabel", stageLabel);
            SetField(hud, "hpLabel", hpLabel);
            SetField(hud, "bossLabel", bossLabel);
            SetField(hud, "tutorialPanel", tutorial);
            SetField(hud, "gameOverPanel", gameOver);
            SetField(hud, "clearPanel", clear);
            SetField(hud, "pausePanel", pause);
            SetField(hud, "pauseButton", pauseButton);
            SetField(hud, "retryButton", retryButton);
            SetField(hud, "nextButton", nextButton);
            SetField(hud, "clearRetryButton", clearRetryButton);
            SetField(hud, "resumeButton", resumeButton);
            SetField(hud, "quitButton", quitButton);
            return hud;
        }

        static GameObject CreatePanel(Transform parent, DefaultControls.Resources resources, string name, string title)
        {
            var panel = DefaultControls.CreatePanel(resources);
            panel.name = name;
            panel.transform.SetParent(parent, false);
            Stretch((RectTransform)panel.transform);
            CreateText(panel.transform, resources, "Title", title, 56, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(600f, 100f));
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
                    prop.intValue = i;
                    break;
                case Vector2 v:
                    prop.vector2Value = v;
                    break;
                case Renderer[] renderers:
                    prop.arraySize = renderers.Length;
                    for (int k = 0; k < renderers.Length; k++)
                        prop.GetArrayElementAtIndex(k).objectReferenceValue = renderers[k];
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
