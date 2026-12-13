using System.IO;
using MarkSlash.Audio;
using MarkSlash.Effects;
using MarkSlash.Gameplay;
using MarkSlash.Input;
using MarkSlash.Stages;
using MarkSlash.Theming;
using MarkSlash.UI;
using MarkSlash.View;
using MarkSlash.Visuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace MarkSlash.Editor
{
    // The two scenes and their interface.
    public static partial class ProjectSetup
    {
        const int HeroHp = 3;

        static readonly Color Dim = new Color(0.016f, 0.012f, 0.06f, 0.8f);
        static readonly Color ButtonPressed = new Color(0.7f, 0.75f, 0.85f);
        static readonly Color ButtonDisabled = new Color(0.55f, 0.55f, 0.65f, 0.45f);

        // ------------------------------------------------------------ game scene

        static void BuildScene()
        {
            NeonAssets.EnsureFolder(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var enemyPrefab = AssetDatabase.LoadAssetAtPath<Enemy>(EnemyPrefabPath);
            var armoredPrefab = AssetDatabase.LoadAssetAtPath<Enemy>(ArmoredEnemyPrefabPath);
            var bossPrefab = AssetDatabase.LoadAssetAtPath<Boss>(BossPrefabPath);
            var theme = AssetDatabase.LoadAssetAtPath<Theme>(ThemePath);
            var sounds = AssetDatabase.LoadAssetAtPath<SoundSet>(SoundsPath);
            var effectSet = AssetDatabase.LoadAssetAtPath<EffectSet>(EffectsPath);
            if (enemyPrefab == null || armoredPrefab == null || bossPrefab == null || theme == null || sounds == null || effectSet == null)
                throw new System.InvalidOperationException("Generated assets are missing");

            var camera = CreateCameras();
            var background = CreateBackground(camera);

            var hero = CreateHero();
            var enemyRoot = new GameObject("Enemies").transform;

            var feedbackGo = new GameObject("Feedback");
            var sparks = CreateParticles(feedbackGo.transform, "Sparks", L.Dot, 420, OrderEffects + 3, true, 0.2f, 4f);
            var shards = CreateParticles(feedbackGo.transform, "Shards", L.Shard, 160, OrderEffects + 2, false, 0.3f, 3f);
            var rings = CreateParticles(feedbackGo.transform, "Rings", L.Ring, 40, OrderEffects, false, 1f, 0f);
            SetRingGrowth(rings);
            var segments = CreateParticles(feedbackGo.transform, "Plate Segments", L.Segment, 120, OrderEffects + 1, false, 0.7f, 2.5f);

            var strokeInput = CreateStrokeInput(camera, sparks);
            var missMarker = CreateMissMarker();

            var guide = CreateSymbolGraphic(null, TutorialGuideSize, 0.1f, Color.white, OrderGuide);
            guide.name = "Tutorial Guide";
            guide.transform.position = new Vector3(0f, 4f, 0f);
            guide.gameObject.SetActive(false);
            SetGlowTint(guide, NeonPalette.Hero);

            var hud = BuildUi(camera, guide.transform, out var overlay);
            var themeApplier = CreateThemeApplier(theme);
            var soundPlayer = CreateSoundPlayer(sounds, hud.gameObject);
            SetField(hud.GetComponentInChildren<ClearSequence>(true), "sound", soundPlayer);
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
            SetField(controller, "maxHp", HeroHp);

            // Short lines drawn across each enemy that falls, and the fading copy of each stroke.
            var cuts = new Object[8];
            for (int i = 0; i < cuts.Length; i++)
            {
                var cut = new GameObject($"Cut {i + 1}");
                cut.transform.SetParent(feedbackGo.transform, false);
                var line = CreateLine(cut, L.LineGlow, 0.5f, Color.white, OrderEffects + 4);
                line.numCapVertices = 2;
                line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.1f));
                line.enabled = false;
                cuts[i] = line;
            }
            var afterglowCore = CreateLine(NewChild(feedbackGo.transform, "Afterglow"), L.LineCore, 0.09f, Color.white, OrderAfterglow + 1);
            var afterglowGlow = CreateLine(NewChild(feedbackGo.transform, "Afterglow Glow"), L.LineGlow, 0.5f, NeonPalette.Hero, OrderAfterglow);

            var feedback = feedbackGo.AddComponent<FeedbackDirector>();
            SetField(feedback, "game", controller);
            SetField(feedback, "shakeCamera", camera);
            SetField(feedback, "background", background);
            SetField(feedback, "sparks", sparks);
            SetField(feedback, "shards", shards);
            SetField(feedback, "rings", rings);
            SetField(feedback, "segments", segments);
            SetField(feedback, "cuts", cuts);
            SetField(feedback, "afterglowCore", afterglowCore);
            SetField(feedback, "afterglowGlow", afterglowGlow);
            SetField(feedback, "flash", overlay.flash);
            SetField(feedback, "edge", overlay.edge);
            SetField(feedback, "popups", overlay.popups);
            SetField(feedback, "callout", overlay.callout);
            SetField(feedback, "banner", overlay.banner);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static GameObject NewChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        static void SetGlowTint(SymbolGraphic graphic, Color color)
        {
            var glow = graphic.transform.Find("Glow").GetComponent<LineRenderer>();
            glow.startColor = color;
            glow.endColor = color;
        }

        static void SetRingGrowth(ParticleSystem rings)
        {
            var size = rings.sizeOverLifetime;
            var grow = new AnimationCurve(new Keyframe(0f, 0.15f, 0f, 4f), new Keyframe(1f, 1f, 0f, 0f));
            size.size = new ParticleSystem.MinMaxCurve(1f, grow);
        }

        static Hero CreateHero()
        {
            var heroGo = new GameObject("Hero");
            var body = CreateBody(heroGo.transform, "hero", 1.15f, OrderHero + 2, L.Glow, OrderHero, out var glow);
            SetField(body.gameObject.AddComponent<ThemedSprite>(), "slot", (int)ThemeSlot.Hero);

            var inner = NewChild(heroGo.transform, "Inner");
            inner.transform.localScale = Vector3.one * 1.15f;
            var innerRenderer = inner.AddComponent<SpriteRenderer>();
            innerRenderer.sprite = NeonAssets.World("hero_inner");
            innerRenderer.sharedMaterial = L.Plate;
            innerRenderer.color = NeonPalette.Hero;
            innerRenderer.sortingOrder = OrderHero + 3;

            var orbit = NewChild(heroGo.transform, "Orbit");
            orbit.transform.localScale = Vector3.one * 1.9f;
            var orbitRenderer = orbit.AddComponent<SpriteRenderer>();
            orbitRenderer.sprite = NeonAssets.World("hero_orbit");
            orbitRenderer.sharedMaterial = L.Plate;
            orbitRenderer.color = NeonAssets.Tint(NeonPalette.Hero, 0.6f);
            orbitRenderer.sortingOrder = OrderHero + 1;

            // One light circling the hero per HP left.
            var orbs = new Object[HeroHp];
            for (int i = 0; i < orbs.Length; i++)
            {
                var orb = NewChild(heroGo.transform, $"Orb {i + 1}");
                orb.transform.localScale = Vector3.one * 0.45f;
                var r = orb.AddComponent<SpriteRenderer>();
                r.sprite = NeonAssets.Fx("orb");
                r.sharedMaterial = L.Glow;
                r.color = NeonPalette.Hero;
                r.sortingOrder = OrderHero + 4;
                orbs[i] = r;
            }

            var view = heroGo.AddComponent<HeroView>();
            SetField(view, "body", body);
            SetField(view, "glow", glow);
            SetField(view, "inner", inner.transform);
            SetField(view, "orbit", orbit.transform);
            SetField(view, "orbs", orbs);

            var hero = heroGo.AddComponent<Hero>();
            SetField(hero, "radius", 0.5f);
            SetField(hero, "blinkRenderers", new Renderer[] { body, glow, innerRenderer, orbitRenderer });
            SetField(hero, "view", view);
            return hero;
        }

        // The drawn line: the input's own line is the white core; the blade adds the glow,
        // a bright tip and sparks.
        static StrokeInput CreateStrokeInput(Camera camera, ParticleSystem sparks)
        {
            var inputGo = new GameObject("Stroke Input");
            var trail = CreateLine(inputGo, L.LineCore, 0.11f, Color.white, OrderStroke + 1);
            var strokeInput = inputGo.AddComponent<StrokeInput>();
            SetField(strokeInput, "targetCamera", camera);
            SetField(strokeInput, "trail", trail);

            var glowGo = NewChild(inputGo.transform, "Blade Glow");
            var glow = CreateLine(glowGo, L.LineGlow, 0.55f, NeonPalette.Hero, OrderStroke);
            var tipGo = NewChild(inputGo.transform, "Blade Tip");
            var tip = tipGo.AddComponent<SpriteRenderer>();
            tip.sprite = NeonAssets.Fx("orb");
            tip.sharedMaterial = L.Glow;
            tip.color = Color.Lerp(NeonPalette.Hero, Color.white, 0.5f);
            tip.sortingOrder = OrderStroke + 2;
            tip.enabled = false;
            var blade = inputGo.AddComponent<BladeView>();
            SetField(blade, "core", trail);
            SetField(blade, "glow", glow);
            SetField(blade, "tip", tip);
            SetField(blade, "sparks", sparks);
            return strokeInput;
        }

        static MissMarker CreateMissMarker()
        {
            var missGo = new GameObject("Miss Marker");
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f;
                foreach (var (suffix, material, width, color, order) in new[]
                {
                    (" Glow", L.LineGlow, 0.45f, NeonPalette.Danger, OrderAfterglow + 2),
                    ("", L.LineCore, 0.1f, new Color(1f, 0.75f, 0.78f), OrderAfterglow + 3),
                })
                {
                    var stroke = NewChild(missGo.transform, (i == 0 ? "A" : "B") + suffix);
                    var line = CreateLine(stroke, material, width, color, order);
                    line.useWorldSpace = false;
                    line.positionCount = 2;
                    line.SetPosition(0, new Vector3(-0.55f, 0.55f * s, 0f));
                    line.SetPosition(1, new Vector3(0.55f, -0.55f * s, 0f));
                }
            }
            var missMarker = missGo.AddComponent<MissMarker>();
            missGo.SetActive(false);
            return missMarker;
        }

        static Camera CreateCameras()
        {
            var letterbox = new GameObject("Letterbox Camera").AddComponent<Camera>();
            letterbox.clearFlags = CameraClearFlags.SolidColor;
            letterbox.backgroundColor = Color.black;
            letterbox.cullingMask = 0;
            letterbox.depth = -10;
            letterbox.orthographic = true;
            letterbox.GetUniversalAdditionalCameraData().renderPostProcessing = false;

            var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 8f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = NeonPalette.Background;
            camera.allowHDR = true;
            camera.allowMSAA = false;
            camera.depth = 0;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;
            data.dithering = false;
            cameraGo.AddComponent<AudioListener>();
            cameraGo.AddComponent<PortraitViewport>();

            var volumeGo = new GameObject("Glow");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = NeonAssets.PostProcess();
            return camera;
        }

        // The moving grid behind everything, faint drifting dots, and the theme's background
        // picture over them (hidden until the theme has one).
        static BackgroundView CreateBackground(Camera camera)
        {
            var quad = new GameObject("Neon Background");
            quad.transform.position = new Vector3(0f, 0f, 5f);
            quad.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var mr = quad.AddComponent<MeshRenderer>();
            mr.sharedMaterial = L.Background;
            mr.sortingOrder = OrderBackground;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var view = quad.AddComponent<BackgroundView>();
            SetField(view, "viewCamera", camera);

            var ambient = new GameObject("Ambient Dust");
            ambient.transform.position = new Vector3(0f, 0f, 4f);
            var ps = ambient.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 8f;
            main.maxParticles = 48;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(NeonAssets.Tint(NeonPalette.Hero, 0.35f), NeonAssets.Tint(NeonPalette.Boss, 0.35f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 5f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(14f, 20f, 0f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(fade);
            var r = ambient.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = L.Dot;
            r.sortingOrder = OrderAmbient;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var go = new GameObject("Background");
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = L.Unlit;
            renderer.sortingOrder = OrderThemeBackground;
            renderer.enabled = false;
            var themed = go.AddComponent<ThemedSprite>();
            SetField(themed, "slot", (int)ThemeSlot.Background);
            SetField(themed, "hideWhenEmpty", true);
            SetField(themed, "coverCamera", camera);
            return view;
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
            var loopSource = go.AddComponent<AudioSource>();
            loopSource.playOnAwake = false;
            loopSource.loop = true;
            var player = go.AddComponent<SoundPlayer>();
            SetField(player, "sounds", sounds);
            SetField(player, "effectSource", effectSource);
            SetField(player, "musicSource", musicSource);
            SetField(player, "loopSource", loopSource);
            SetField(player, "buttonRoots", new Object[] { buttonRoot });
            return player;
        }

        // ------------------------------------------------------------ interface

        struct Overlay
        {
            public Image flash;
            public Image edge;
            public ScorePopups popups;
            public Callout callout;
            public Banner banner;
        }

        static DefaultControls.Resources UiResources()
        {
            return new DefaultControls.Resources
            {
                standard = NeonAssets.Ui("button"),
                background = NeonAssets.Ui("panel"),
                inputField = NeonAssets.Ui("panel"),
                knob = NeonAssets.Ui("slider_handle"),
                checkmark = NeonAssets.Ui("check"),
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

        static GameHud BuildUi(Camera camera, Transform tutorialGuide, out Overlay overlay)
        {
            var resources = UiResources();
            var area = CreateCanvas(camera, out var canvasGo);
            var topLeft = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);
            var top = new Vector2(0.5f, 1f);
            var center = new Vector2(0.5f, 0.5f);

            // Score at the top left with the stage above it; HP at the top right under pause.
            var stageLabel = OnBackground(CreateText(area, "Stage Label", "Stage 1", 24, TextAnchor.UpperLeft,
                topLeft, new Vector2(28f, -26f), new Vector2(320f, 36f), NeonAssets.Heading));
            var scoreLabel = OnBackground(CreateText(area, "Score Label", "0", 44, TextAnchor.MiddleLeft,
                topLeft, new Vector2(26f, -64f), new Vector2(360f, 56f), NeonAssets.HeadingBlack));
            // Bounces around its middle, below the stage label.
            var scoreRect = (RectTransform)scoreLabel.transform;
            scoreRect.pivot = new Vector2(0f, 0.5f);
            scoreRect.anchoredPosition = new Vector2(26f, -92f);
            var scorePunch = scoreLabel.gameObject.AddComponent<Punch>();

            var pauseButton = CreateButton(area, "Pause Button", "", topRight, new Vector2(-22f, -22f), new Vector2(84f, 84f));
            var pauseIcon = CreateImage(pauseButton.transform, "Icon", NeonAssets.Ui("pause"), center, Vector2.zero, new Vector2(40f, 40f));
            pauseIcon.color = NeonPalette.Text;

            var hpLabel = OnBackground(CreateText(area, "HP Label", "HP", 22, TextAnchor.MiddleRight,
                topRight, new Vector2(-28f, -122f), new Vector2(80f, 30f), NeonAssets.Heading));
            var pipImages = new Object[HeroHp];
            for (int i = 0; i < HeroHp; i++)
            {
                var pip = CreateImage(area, $"HP Pip {i + 1}", NeonAssets.Ui("pip"), topRight,
                    new Vector2(-28f - (HeroHp - 1 - i) * 40f, -156f), new Vector2(34f, 34f));
                pipImages[i] = pip;
            }
            var hpPips = area.gameObject.AddComponent<HpPips>();
            SetField(hpPips, "pips", pipImages);
            SetField(hpPips, "full", NeonAssets.Ui("pip"));
            SetField(hpPips, "empty", NeonAssets.Ui("pip_empty"));

            // The combo: a big number with a caption, under the top bar.
            var comboLabel = OnBackground(CreateText(area, "Combo Label", "2", 88, TextAnchor.MiddleCenter,
                top, new Vector2(0f, -150f), new Vector2(300f, 110f), NeonAssets.HeadingBlack));
            var comboCaption = OnBackground(CreateText(comboLabel.transform, "Caption", "COMBO", 24, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0f, -22f), new Vector2(300f, 32f), NeonAssets.Heading));
            comboCaption.color = NeonPalette.Text;
            var comboPunch = comboLabel.gameObject.AddComponent<Punch>();
            comboLabel.gameObject.SetActive(false);

            var bossLabel = OnBackground(CreateText(area, "Boss Label", "Boss", 26, TextAnchor.UpperCenter,
                top, new Vector2(0f, -96f), new Vector2(360f, 40f), NeonAssets.Heading));
            var bossTrack = CreateImage(bossLabel.transform, "Bar", NeonAssets.Ui("slider_track"), new Vector2(0.5f, 0f), new Vector2(0f, -22f), new Vector2(340f, 18f));
            bossTrack.type = Image.Type.Sliced;
            bossTrack.pixelsPerUnitMultiplier = 2f;
            var bossFill = CreateImage(bossTrack.transform, "Fill", NeonAssets.Ui("rule"), center, Vector2.zero, new Vector2(330f, 10f));
            bossFill.type = Image.Type.Filled;
            bossFill.fillMethod = Image.FillMethod.Horizontal;
            bossFill.color = NeonPalette.Boss;
            bossLabel.gameObject.SetActive(false);

            var tutorial = new GameObject("Tutorial", typeof(RectTransform));
            tutorial.transform.SetParent(area, false);
            Stretch((RectTransform)tutorial.transform);
            // The text hangs just below the guide symbol, in world space, so it never runs into it.
            var tutorialText = new GameObject("Text", typeof(RectTransform));
            tutorialText.transform.SetParent(tutorial.transform, false);
            Place((RectTransform)tutorialText.transform, center, Vector2.zero, new Vector2(680f, 170f));
            ((RectTransform)tutorialText.transform).pivot = new Vector2(0.5f, 1f);
            var textAnchor = tutorialText.AddComponent<WorldPointAnchor>();
            SetField(textAnchor, "worldCamera", camera);
            SetField(textAnchor, "target", tutorialGuide);
            SetField(textAnchor, "offset", new Vector3(0f, -TutorialGuideSize * 0.5f - 0.2f, 0f));
            OnBackground(CreateText(tutorialText.transform, "Message", "Draw this symbol", 36, TextAnchor.UpperCenter,
                top, Vector2.zero, new Vector2(680f, 60f), NeonAssets.Heading));
            var rules = OnBackground(CreateText(tutorialText.transform, "Rules",
                "Draw an enemy's symbol anywhere to defeat it.\nEnemies slow down while you draw.", 32, TextAnchor.UpperCenter,
                top, new Vector2(0f, -62f), new Vector2(680f, 90f), NeonAssets.Body));
            rules.gameObject.SetActive(false);
            var armorText = OnBackground(CreateText(tutorialText.transform, "Armor",
                "Armored: each stroke breaks one plate.\nThe next symbol shows when a plate breaks.", 32, TextAnchor.UpperCenter,
                top, new Vector2(0f, -62f), new Vector2(680f, 90f), NeonAssets.Body));
            armorText.gameObject.SetActive(false);
            tutorial.SetActive(false);

            // In-play effects that sit on the interface.
            var popupsGo = new GameObject("Score Popups", typeof(RectTransform));
            popupsGo.transform.SetParent(area, false);
            Stretch((RectTransform)popupsGo.transform);
            var popupTemplate = CreateText(popupsGo.transform, "Template", "+100", 34, TextAnchor.MiddleCenter, center, Vector2.zero, new Vector2(240f, 50f), NeonAssets.HeadingBlack);
            AddOutline(popupTemplate, new Color(0f, 0f, 0f, 0.6f), 2f);
            var popups = popupsGo.AddComponent<ScorePopups>();
            SetField(popups, "template", popupTemplate);
            SetField(popups, "worldCamera", camera);

            var calloutText = CreateText(area, "Callout", "DOUBLE SLASH", 50, TextAnchor.MiddleCenter, center, new Vector2(0f, 210f), new Vector2(720f, 110f), NeonAssets.HeadingBlack);
            var calloutGlow = AddOutline(calloutText, NeonAssets.Tint(NeonPalette.AccentHot, 0.55f), 3f);
            calloutText.horizontalOverflow = HorizontalWrapMode.Overflow;
            // Callout turns its label off while idle, so it lives on a holder that stays on.
            var calloutHolder = new GameObject("Callout Holder", typeof(RectTransform));
            calloutHolder.transform.SetParent(area, false);
            Stretch((RectTransform)calloutHolder.transform);
            var callout = calloutHolder.AddComponent<Callout>();
            SetField(callout, "label", calloutText);
            SetField(callout, "glow", calloutGlow);

            var banner = CreateBanner(area);
            // Under the score popups and the multi-kill callout: a kill right at the start stays in sight.
            int under = popupsGo.transform.GetSiblingIndex();
            area.Find("Banner").SetSiblingIndex(under);
            banner.transform.SetSiblingIndex(under + 1);

            var buttonSize = new Vector2(340f, 84f);

            var gameOver = CreatePanel(area, "Game Over Panel", "GAME OVER", NeonPalette.Danger, 80f, -160f);
            var retryButton = CreateButton(gameOver.transform, "Retry Button", "RETRY", center, new Vector2(0f, -60f), buttonSize, true);
            var gameOverStagesButton = CreateButton(gameOver.transform, "Stages Button", "STAGE SELECT", center, new Vector2(0f, -160f), buttonSize);

            var clear = CreatePanel(area, "Clear Panel", "STAGE CLEAR", NeonPalette.Gold, 330f, -300f);
            var clearStars = CreateStars(clear.transform, "Stars", new Vector2(0f, 205f), 96f, 116f, true, out var starImages, out var bursts);
            var clearScore = CreateText(clear.transform, "Score", "Score 0", 40, TextAnchor.MiddleCenter, center, new Vector2(0f, 105f), new Vector2(600f, 56f), NeonAssets.HeadingBlack);
            var clearBest = CreateText(clear.transform, "Best", "Best 0", 30, TextAnchor.MiddleCenter, center, new Vector2(0f, 52f), new Vector2(600f, 44f), NeonAssets.BodyBold);
            clearBest.color = NeonPalette.TextDim;
            var clearCombo = CreateText(clear.transform, "Max Combo", "Max Combo 0", 30, TextAnchor.MiddleCenter, center, new Vector2(0f, 10f), new Vector2(600f, 44f), NeonAssets.BodyBold);
            clearCombo.color = NeonPalette.TextDim;
            var nextButton = CreateButton(clear.transform, "Next Button", "NEXT", center, new Vector2(0f, -90f), buttonSize, true);
            var clearRetryButton = CreateButton(clear.transform, "Retry Button", "RETRY", center, new Vector2(0f, -190f), buttonSize);
            var clearStagesButton = CreateButton(clear.transform, "Stages Button", "STAGE SELECT", center, new Vector2(0f, -290f), buttonSize);
            var sequence = clear.AddComponent<ClearSequence>();
            SetField(sequence, "stars", starImages);
            SetField(sequence, "bursts", bursts);

            var pause = CreatePanel(area, "Pause Panel", "PAUSED", NeonPalette.Hero, 80f, -260f);
            var resumeButton = CreateButton(pause.transform, "Resume Button", "RESUME", center, new Vector2(0f, -60f), buttonSize, true);
            var pauseRetryButton = CreateButton(pause.transform, "Retry Button", "RETRY", center, new Vector2(0f, -160f), buttonSize);
            var pauseStagesButton = CreateButton(pause.transform, "Stages Button", "STAGE SELECT", center, new Vector2(0f, -260f), buttonSize);

            // Light over the whole screen (outside the safe area too): hit flashes and the red edges of damage.
            var edge = CreateImage(canvasGo.transform, "Edge Light", NeonAssets.Fx("edge"), center, Vector2.zero, Vector2.zero);
            Stretch((RectTransform)edge.transform);
            edge.enabled = false;
            var flash = CreateImage(canvasGo.transform, "Flash", null, center, Vector2.zero, Vector2.zero);
            StretchBeyond((RectTransform)flash.transform);
            flash.enabled = false;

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
            SetField(hud, "clearSequence", sequence);
            SetField(hud, "scorePunch", scorePunch);
            SetField(hud, "comboPunch", comboPunch);
            SetField(hud, "hpPips", hpPips);
            SetField(hud, "bossBar", bossFill);

            overlay = new Overlay { flash = flash, edge = edge, popups = popups, callout = callout, banner = banner };
            return hud;
        }

        static Banner CreateBanner(Transform area)
        {
            var root = new GameObject("Banner", typeof(RectTransform), typeof(CanvasGroup));
            root.transform.SetParent(area, false);
            Stretch((RectTransform)root.transform);
            var group = root.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            var strip = new GameObject("Strip", typeof(RectTransform));
            strip.transform.SetParent(root.transform, false);
            Place((RectTransform)strip.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 140f), new Vector2(1000f, 170f));
            var band = CreateImage(strip.transform, "Band", null, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 170f));
            var stripes = new Object[2];
            var stripeTexture = NeonAssets.Ui("stripes").texture;
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject(i == 0 ? "Stripes Top" : "Stripes Bottom", typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(strip.transform, false);
                Place((RectTransform)go.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, i == 0 ? 76f : -76f), new Vector2(1000f, 18f));
                var raw = go.GetComponent<RawImage>();
                raw.texture = stripeTexture;
                raw.uvRect = new Rect(0f, 0f, 1000f / 18f / 3.5f, 1f);
                raw.raycastTarget = false;
                stripes[i] = raw;
            }
            var title = CreateText(strip.transform, "Title", "STAGE 1", 70, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(900f, 90f), NeonAssets.HeadingBlack);
            AddOutline(title, new Color(0f, 0f, 0f, 0.5f), 2f);
            var subtitle = CreateText(strip.transform, "Subtitle", "", 28, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, -46f), new Vector2(900f, 36f), NeonAssets.BodyBold);

            var holder = new GameObject("Banner Holder", typeof(RectTransform));
            holder.transform.SetParent(area, false);
            Stretch((RectTransform)holder.transform);
            var banner = holder.AddComponent<Banner>();
            SetField(banner, "group", group);
            SetField(banner, "strip", strip.transform);
            SetField(banner, "title", title);
            SetField(banner, "subtitle", subtitle);
            SetField(banner, "stripes", stripes);
            SetField(banner, "band", band);
            root.SetActive(false);
            return banner;
        }

        // ------------------------------------------------------------ title scene

        static void BuildTitleScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var theme = AssetDatabase.LoadAssetAtPath<Theme>(ThemePath);
            var sounds = AssetDatabase.LoadAssetAtPath<SoundSet>(SoundsPath);
            var database = AssetDatabase.LoadAssetAtPath<StageDatabase>(DatabasePath);
            if (theme == null || sounds == null || database == null)
                throw new System.InvalidOperationException("Generated assets are missing");

            var camera = CreateCameras();
            CreateBackground(camera);
            var ambience = CreateTitleAmbience();
            var area = CreateCanvas(camera, out var canvasGo);
            var center = new Vector2(0.5f, 0.5f);
            var buttonSize = new Vector2(400f, 96f);

            var main = CreateContainer(area, "Main Menu");
            var halo = CreateImage(main.transform, "Logo Halo", NeonAssets.Fx("dot"), center, new Vector2(0f, 330f), new Vector2(820f, 300f));
            halo.color = NeonAssets.Tint(NeonPalette.Boss, 0.35f);
            var logoImage = CreateImage(main.transform, "Logo", NeonAssets.Ui("logo"), center, new Vector2(0f, 330f), new Vector2(660f, 138f));
            logoImage.preserveAspect = true;
            SetField(logoImage.gameObject.AddComponent<ThemedImage>(), "slot", (int)ThemeSlot.Logo);
            var glow = main.AddComponent<LogoGlow>();
            SetField(glow, "logo", logoImage);
            SetField(glow, "halo", halo);
            SetField(ambience, "menu", (RectTransform)area);
            SetField(ambience, "passThrough", new Object[] { halo });
            OnBackground(CreateText(main.transform, "Tagline", "DRAW THE SIGN  ·  SLASH THEM ALL", 28, TextAnchor.MiddleCenter,
                center, new Vector2(0f, 222f), new Vector2(680f, 40f), NeonAssets.BodyBold));

            var play = CreateButton(main.transform, "Play Button", "PLAY", center, new Vector2(0f, 40f), buttonSize, true);
            play.GetComponentInChildren<Text>().fontSize = 40;
            var stageSelectButton = CreateButton(main.transform, "Stage Select Button", "STAGE SELECT", center, new Vector2(0f, -86f), buttonSize);
            var settingsButton = CreateButton(main.transform, "Settings Button", "SETTINGS", center, new Vector2(0f, -202f), buttonSize);
            var quit = CreateButton(main.transform, "Quit Button", "QUIT", center, new Vector2(0f, -318f), buttonSize);
            quit.gameObject.AddComponent<ButtonSound>();
            OnBackground(CreateText(main.transform, "Version", $"v{Version}", 22, TextAnchor.LowerCenter,
                new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(300f, 30f), NeonAssets.Body));

            var select = CreateContainer(area, "Stage Select");
            CreateHeader(select.transform, "Stage Select");
            const int columns = 4, rows = 5;
            var cells = new Object[columns * rows];
            var cellSize = new Vector2(148f, 148f);
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    var pos = new Vector2((c - (columns - 1) * 0.5f) * 164f, 330f - r * 164f);
                    cells[r * columns + c] = CreateStageCell(select.transform, r * columns + c + 1, pos, cellSize);
                }
            }
            float navY = -462f;
            var navSize = new Vector2(104f, 76f);
            var first = CreateButton(select.transform, "First Page Button", "<<", center, new Vector2(-276f, navY), navSize);
            var previous = CreateButton(select.transform, "Previous Page Button", "<", center, new Vector2(-160f, navY), navSize);
            var pageLabel = OnBackground(CreateText(select.transform, "Page Label", "1-20", 30, TextAnchor.MiddleCenter, center, new Vector2(0f, navY), new Vector2(190f, 76f), NeonAssets.Heading));
            var next = CreateButton(select.transform, "Next Page Button", ">", center, new Vector2(160f, navY), navSize);
            var last = CreateButton(select.transform, "Last Page Button", ">>", center, new Vector2(276f, navY), navSize);
            var selectBack = CreateBackButton(select.transform);
            var selectView = select.AddComponent<StageSelectView>();
            SetField(selectView, "cells", cells);
            SetField(selectView, "pageLabel", pageLabel);
            SetField(selectView, "firstButton", first);
            SetField(selectView, "previousButton", previous);
            SetField(selectView, "nextButton", next);
            SetField(selectView, "lastButton", last);
            select.SetActive(false);

            var settings = CreateContainer(area, "Settings");
            var settingsHeader = CreateHeader(settings.transform, "Settings");
            settingsHeader.raycastTarget = true;
            var secretTap = settingsHeader.gameObject.AddComponent<TapCounter>();
            var music = CreateVolumeRow(settings.transform, "Music", 250f, out var musicValue);
            var sound = CreateVolumeRow(settings.transform, "Sound", 90f, out var soundValue);
            var effects = CreateToggleRow(settings.transform, "Reduce Effects", "Reduce Effects", "No screen shake or flashes", -60f);
            var logRow = new GameObject("Recognition Log", typeof(RectTransform));
            logRow.transform.SetParent(settings.transform, false);
            Place((RectTransform)logRow.transform, center, new Vector2(0f, -230f), new Vector2(600f, 160f));
            var logToggle = CreateToggleRow(logRow.transform, "Recognition Log Toggle", "Recognition Log", null, 0f, new Vector2(0.5f, 1f));
            var logPath = OnBackground(CreateText(logRow.transform, "Path", "", 20, TextAnchor.UpperLeft,
                new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(600f, 80f), NeonAssets.Body));
            logPath.horizontalOverflow = HorizontalWrapMode.Wrap;
            logRow.SetActive(false);
            var settingsBack = CreateBackButton(settings.transform);
            var settingsView = settings.AddComponent<SettingsView>();
            SetField(settingsView, "musicSlider", music);
            SetField(settingsView, "soundSlider", sound);
            SetField(settingsView, "musicValue", musicValue);
            SetField(settingsView, "soundValue", soundValue);
            SetField(settingsView, "reduceEffectsToggle", effects);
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

        // One faint outline of each enemy kind drifting behind the menu.
        static TitleAmbience CreateTitleAmbience()
        {
            var root = new GameObject("Drifters");
            var arts = new[] { "normal", "multi", "rush", "swoop", "armored", "boss" };
            var spots = new[] { new Vector2(-3.4f, 5.6f), new Vector2(3.2f, 3.4f), new Vector2(-3.6f, -1.8f), new Vector2(3.5f, -4.2f), new Vector2(-2.2f, -6.6f), new Vector2(2.6f, 7.4f) };
            var drifters = new Object[arts.Length];
            for (int i = 0; i < arts.Length; i++)
            {
                var go = NewChild(root.transform, $"Drifter {arts[i]}");
                go.transform.position = spots[i];
                go.transform.localScale = Vector3.one * (arts[i] == "boss" ? 2.2f : 1.3f);
                var body = go.AddComponent<SpriteRenderer>();
                body.sprite = NeonAssets.World($"body_{arts[i]}");
                body.sharedMaterial = L.Unlit;
                body.sortingOrder = OrderAmbient + 2;
                var glowGo = NewChild(go.transform, "Glow");
                var glow = glowGo.AddComponent<SpriteRenderer>();
                glow.sprite = NeonAssets.World($"glow_{arts[i]}");
                glow.sharedMaterial = L.Glow;
                glow.sortingOrder = OrderAmbient + 1;
                drifters[i] = body;
            }
            var ambience = root.AddComponent<TitleAmbience>();
            SetField(ambience, "drifters", drifters);
            return ambience;
        }

        static Text CreateHeader(Transform parent, string title)
        {
            var header = OnBackground(CreateText(parent, "Header", title.ToUpperInvariant(), 50, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(640f, 80f), NeonAssets.HeadingBlack));
            var rule = CreateImage(parent, "Header Rule", NeonAssets.Ui("rule"), new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(420f, 16f));
            rule.color = NeonPalette.Hero;
            return header;
        }

        static Button CreateBackButton(Transform parent)
        {
            var back = CreateButton(parent, "Back Button", "BACK", new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(280f, 80f));
            back.gameObject.AddComponent<ButtonSound>();
            return back;
        }

        static GameObject CreateContainer(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            return go;
        }

        static StageButton CreateStageCell(Transform parent, int index, Vector2 position, Vector2 size)
        {
            var button = CreateButton(parent, $"Stage Cell {index}", index.ToString(), new Vector2(0.5f, 0.5f), position, size);
            var image = button.GetComponent<Image>();
            image.sprite = NeonAssets.Ui("cell");
            image.pixelsPerUnitMultiplier = 1.3f;
            image.color = Color.Lerp(Color.white, NeonPalette.Hero, 0.55f);
            var label = button.GetComponentInChildren<Text>();
            label.fontSize = 46;
            label.font = NeonAssets.HeadingBlack;
            var labelRect = (RectTransform)label.transform;
            labelRect.anchorMin = new Vector2(0f, 0.34f);
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            var stars = CreateStars(button.transform, "Stars", new Vector2(0f, -44f), 32f, 38f, false, out _, out _);
            var locked = CreateImage(button.transform, "Locked Mark", null, new Vector2(0.5f, 0.5f), new Vector2(0f, -44f), new Vector2(36f, 36f));
            locked.enabled = false;
            var cell = button.gameObject.AddComponent<StageButton>();
            SetField(cell, "lockedMark", locked);
            SetField(cell, "defaultLock", NeonAssets.Ui("lock"));
            SetField(cell, "button", button);
            SetField(cell, "label", label);
            SetField(cell, "stars", stars);
            return cell;
        }

        static StarsView CreateStars(Transform parent, string name, Vector2 position, float size, float spacing, bool bursts,
            out Object[] images, out Object[] burstImages)
        {
            var row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            Place((RectTransform)row.transform, new Vector2(0.5f, 0.5f), position, new Vector2(spacing * 3f, size));
            images = new Object[3];
            burstImages = bursts ? new Object[3] : null;
            for (int i = 0; i < 3; i++)
            {
                var at = new Vector2((i - 1) * spacing, i == 1 && bursts ? 14f : 0f);
                if (bursts)
                {
                    var burst = CreateImage(row.transform, $"Burst {i + 1}", NeonAssets.Fx("ring"), new Vector2(0.5f, 0.5f), at, new Vector2(size * 1.3f, size * 1.3f));
                    burst.color = NeonAssets.Tint(NeonPalette.Gold, 0f);
                    burst.enabled = false;
                    burstImages[i] = burst;
                }
                var star = CreateImage(row.transform, $"Star {i + 1}", NeonAssets.Ui("star_filled"), new Vector2(0.5f, 0.5f), at, new Vector2(size, size));
                images[i] = star;
            }
            var view = row.AddComponent<StarsView>();
            SetField(view, "stars", images);
            SetField(view, "filledSprite", NeonAssets.Ui("star_filled"));
            SetField(view, "emptySprite", NeonAssets.Ui("star_empty"));
            return view;
        }

        static Slider CreateVolumeRow(Transform parent, string label, float y, out Text value)
        {
            var center = new Vector2(0.5f, 0.5f);
            OnBackground(CreateText(parent, label + " Label", label.ToUpperInvariant(), 30, TextAnchor.MiddleLeft, center, new Vector2(-150f, y + 46f), new Vector2(300f, 50f), NeonAssets.Heading));
            value = OnBackground(CreateText(parent, label + " Value", "100%", 30, TextAnchor.MiddleRight, center, new Vector2(150f, y + 46f), new Vector2(300f, 50f), NeonAssets.Heading));
            var go = DefaultControls.CreateSlider(UiResources());
            go.name = label + " Slider";
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, center, new Vector2(0f, y - 12f), new Vector2(600f, 56f));
            var slider = go.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            var track = go.transform.Find("Background").GetComponent<Image>();
            track.sprite = NeonAssets.Ui("slider_track");
            track.type = Image.Type.Sliced;
            track.pixelsPerUnitMultiplier = 1.4f;
            var trackRect = (RectTransform)track.transform;
            trackRect.anchorMin = new Vector2(0f, 0.3f);
            trackRect.anchorMax = new Vector2(1f, 0.7f);
            var fill = go.transform.Find("Fill Area/Fill").GetComponent<Image>();
            fill.sprite = NeonAssets.Ui("slider_fill");
            fill.type = Image.Type.Sliced;
            fill.pixelsPerUnitMultiplier = 1.4f;
            fill.color = NeonPalette.Hero;
            var handle = go.transform.Find("Handle Slide Area/Handle").GetComponent<Image>();
            handle.sprite = NeonAssets.Ui("slider_handle");
            ((RectTransform)handle.transform).sizeDelta = new Vector2(52f, 0f);
            AddThemedImage(track.transform, ThemeSlot.SliderBackground);
            AddThemedImage(fill.transform, ThemeSlot.SliderFill);
            AddThemedImage(handle.transform, ThemeSlot.SliderHandle);
            return slider;
        }

        // A check box with its label, and an optional line under it saying what it does.
        static Toggle CreateToggleRow(Transform parent, string name, string label, string caption, float y, Vector2? anchor = null)
        {
            var at = anchor ?? new Vector2(0.5f, 0.5f);
            var go = DefaultControls.CreateToggle(UiResources());
            go.name = name;
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, at, new Vector2(0f, y), new Vector2(600f, 64f));
            var toggle = go.GetComponent<Toggle>();
            toggle.isOn = false;
            var background = (RectTransform)go.transform.Find("Background");
            background.anchorMin = new Vector2(0f, 0.5f);
            background.anchorMax = new Vector2(0f, 0.5f);
            background.pivot = new Vector2(0f, 0.5f);
            background.anchoredPosition = Vector2.zero;
            background.sizeDelta = new Vector2(56f, 56f);
            background.GetComponent<Image>().sprite = NeonAssets.Ui("toggle_box");
            background.GetComponent<Image>().type = Image.Type.Simple;
            var check = (RectTransform)background.Find("Checkmark");
            check.anchorMin = Vector2.zero;
            check.anchorMax = Vector2.one;
            check.offsetMin = new Vector2(8f, 8f);
            check.offsetMax = new Vector2(-8f, -8f);
            var checkImage = check.GetComponent<Image>();
            checkImage.sprite = NeonAssets.Ui("check");
            checkImage.color = NeonPalette.Hero;
            var text = go.GetComponentInChildren<Text>();
            text.text = label;
            text.font = NeonAssets.BodyBold;
            text.fontSize = 34;
            text.alignment = TextAnchor.MiddleLeft;
            var labelRect = (RectTransform)text.transform;
            labelRect.offsetMin = new Vector2(76f, 0f);
            labelRect.offsetMax = Vector2.zero;
            OnBackground(text);
            if (caption != null)
            {
                var c = OnBackground(CreateText(go.transform, "Caption", caption, 24, TextAnchor.UpperLeft,
                    new Vector2(0f, 0f), new Vector2(76f, -4f), new Vector2(520f, 32f), NeonAssets.Body));
                ((RectTransform)c.transform).pivot = new Vector2(0f, 1f);
            }
            go.AddComponent<ButtonFeel>();
            return toggle;
        }

        static void AddThemedImage(Transform target, ThemeSlot slot)
        {
            if (target == null)
                throw new System.InvalidOperationException($"Missing image for {slot}");
            SetField(target.gameObject.AddComponent<ThemedImage>(), "slot", (int)slot);
        }

        // A dimmed full-screen backdrop that hides the game, with a lit card behind the contents.
        // It fades and lifts in when it opens.
        static GameObject CreatePanel(Transform parent, string name, string title, Color accent, float titleY, float lastButtonY)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            panel.transform.SetParent(parent, false);
            var dimRect = (RectTransform)panel.transform;
            Stretch(dimRect);
            dimRect.anchorMin = new Vector2(-1f, -1f);
            dimRect.anchorMax = new Vector2(2f, 2f);
            var dim = panel.GetComponent<Image>();
            dim.color = Dim;

            var card = new GameObject("Card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(panel.transform, false);
            float top = titleY + 90f;
            float bottom = lastButtonY - 76f;
            Place((RectTransform)card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, (top + bottom) * 0.5f), new Vector2(520f, top - bottom));
            var cardImage = card.GetComponent<Image>();
            cardImage.sprite = NeonAssets.Ui("panel");
            cardImage.type = Image.Type.Sliced;
            cardImage.pixelsPerUnitMultiplier = 1.1f;
            cardImage.color = Color.Lerp(Color.white, accent, 0.35f);
            SetField(card.AddComponent<ThemedImage>(), "slot", (int)ThemeSlot.Panel);
            var titleText = CreateText(panel.transform, "Title", title, 54, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, titleY), new Vector2(620f, 90f), NeonAssets.HeadingBlack);
            titleText.color = Color.Lerp(accent, Color.white, 0.3f);
            AddOutline(titleText, NeonAssets.Tint(accent, 0.45f), 2.5f);
            var rule = CreateImage(panel.transform, "Rule", NeonAssets.Ui("rule"), new Vector2(0.5f, 0.5f), new Vector2(0f, titleY - 52f), new Vector2(380f, 14f));
            rule.color = accent;

            var intro = panel.AddComponent<PanelIntro>();
            SetField(intro, "card", dimRect);
            panel.SetActive(false);
            return panel;
        }

        static Image CreateImage(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, anchor, position, size);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        static Text CreateText(Transform parent, string name, string value, int fontSize,
            TextAnchor alignment, Vector2 anchor, Vector2 position, Vector2 size, Font font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.text = value;
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = NeonPalette.Text;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            Place((RectTransform)go.transform, anchor, position, size);
            return text;
        }

        static Outline AddOutline(Text text, Color color, float distance)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(distance, -distance);
            return outline;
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

        static Button CreateButton(Transform parent, string name, string label,
            Vector2 anchor, Vector2 position, Vector2 size, bool primary = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, anchor, position, size);
            var image = go.GetComponent<Image>();
            image.sprite = NeonAssets.Ui(primary ? "button_primary" : "button");
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1.5f;
            image.color = primary ? Color.Lerp(Color.white, NeonPalette.AccentHot, 0.8f) : Color.Lerp(Color.white, NeonPalette.Hero, 0.7f);
            var button = go.GetComponent<Button>();
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = ButtonPressed;
            colors.disabledColor = ButtonDisabled;
            colors.fadeDuration = 0.06f;
            button.colors = colors;
            button.targetGraphic = image;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;

            var text = CreateText(go.transform, "Text", label, primary ? 34 : 30, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, Vector2.zero, NeonAssets.Heading);
            Stretch((RectTransform)text.transform);
            text.color = primary ? Color.white : NeonPalette.Text;
            SetField(go.AddComponent<ThemedImage>(), "slot", (int)ThemeSlot.Button);
            go.AddComponent<ButtonFeel>();
            return button;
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

        static void StretchBeyond(RectTransform rect)
        {
            rect.anchorMin = new Vector2(-0.5f, -0.5f);
            rect.anchorMax = new Vector2(1.5f, 1.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
