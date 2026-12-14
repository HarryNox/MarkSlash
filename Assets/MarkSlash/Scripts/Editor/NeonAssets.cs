using System.Collections.Generic;
using System.IO;
using MarkSlash.Audio;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MarkSlash.Editor
{
    // The built-in look's files: import settings for the art, fonts and sounds, the materials,
    // the glow (Bloom) settings, the sound slots, and the app icon and splash.
    // The pictures come from tools/art/make_art.py, the sounds from tools/sound/make_sounds.py.
    public static class NeonAssets
    {
        public const string Root = "Assets/MarkSlash";
        public const string WorldDir = Root + "/Art/Neon/World";
        public const string FxDir = Root + "/Art/Neon/Fx";
        public const string UiDir = Root + "/Art/Neon/UI";
        public const string IconDir = Root + "/Art/Icons";
        public const string FontDir = Root + "/Fonts";
        public const string ShaderDir = Root + "/Shaders";
        public const string MaterialDir = Root + "/Materials";
        public const string SfxDir = Root + "/Audio/Sfx";
        public const string MusicDir = Root + "/Audio/Music";
        public const string PostProcessPath = Root + "/Data/PostProcess.asset";

        // World sprites: one unit is 256 pixels (bodies are 1 unit, halos and plates 2).
        public const float WorldPixelsPerUnit = 256f;

        // Bloom: only what is brighter than white glows (the additive lights are drawn above 1,
        // the interface and text stay below), at a quarter of the screen size for phones.
        public const float BloomThreshold = 1.0f;
        public const float BloomIntensity = 0.9f;
        public const float BloomScatter = 0.62f;
        public const int BloomIterations = 5;

        // Sound files this long or longer stay compressed in memory.
        public const float LongSoundSeconds = 3.5f;

        // Words: M PLUS 1p (Japanese). Numbers alone (score, combo, stage cells): Orbitron.
        public static Font Japanese => LoadFont("MPLUS1p-Bold.ttf");
        public static Font JapaneseHeavy => LoadFont("MPLUS1p-Black.ttf");
        public static Font Digits => LoadFont("Orbitron-Bold.ttf");
        public static Font DigitsBlack => LoadFont("Orbitron-Black.ttf");

        public static Sprite World(string name) => LoadSprite($"{WorldDir}/{name}.png");
        public static Sprite Fx(string name) => LoadSprite($"{FxDir}/{name}.png");
        public static Sprite Ui(string name) => LoadSprite($"{UiDir}/{name}.png");

        public static Color Tint(Color c, float alpha)
        {
            c.a = alpha;
            return c;
        }

        static Font LoadFont(string file)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>($"{FontDir}/{file}");
            if (font == null)
                throw new System.InvalidOperationException($"Font missing: {file}");
            return font;
        }

        static Sprite LoadSprite(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
                throw new System.InvalidOperationException($"Sprite missing: {path}");
            return sprite;
        }

        // ------------------------------------------------------------ import settings

        public static void ImportArt()
        {
            foreach (var path in Pngs(WorldDir))
                ImportSprite(path, WorldPixelsPerUnit, Vector4.zero, TextureWrapMode.Clamp);
            foreach (var path in Pngs(FxDir))
            {
                // The dashes repeat along the line; the rest are single shapes.
                var wrap = Path.GetFileNameWithoutExtension(path) == "line_dash" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                ImportSprite(path, 100f, Vector4.zero, wrap, Path.GetFileNameWithoutExtension(path) == "ring" ? 512 : 256);
            }
            var borders = ReadBorders();
            foreach (var path in Pngs(UiDir))
            {
                var name = Path.GetFileNameWithoutExtension(path);
                var wrap = name == "stripes" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                borders.TryGetValue(name, out int b);
                ImportSprite(path, 100f, new Vector4(b, b, b, b), wrap, name == "logo" ? 2048 : 512);
            }
            foreach (var path in Pngs(IconDir))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                bool splash = Path.GetFileNameWithoutExtension(path) == "Splash";
                importer.textureType = splash ? TextureImporterType.Sprite : TextureImporterType.Default;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.maxTextureSize = 2048;
                importer.isReadable = false;
                importer.SaveAndReimport();
            }
        }

        static Dictionary<string, int> ReadBorders()
        {
            var result = new Dictionary<string, int>();
            var file = $"{UiDir}/borders.txt";
            if (!File.Exists(file))
                return result;
            foreach (var line in File.ReadAllLines(file))
            {
                var parts = line.Split(' ');
                if (parts.Length == 2 && int.TryParse(parts[1], out int b))
                    result[parts[0]] = b;
            }
            return result;
        }

        static IEnumerable<string> Pngs(string dir)
        {
            if (!Directory.Exists(dir))
                throw new System.InvalidOperationException($"Art missing: {dir} (run tools/art/make_art.py)");
            foreach (var f in Directory.GetFiles(dir, "*.png"))
                yield return f.Replace('\\', '/');
        }

        static void ImportSprite(string path, float ppu, Vector4 border, TextureWrapMode wrap, int maxSize = 512)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.spriteBorder = border;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = wrap;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = maxSize;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        public static void ImportAudio()
        {
            foreach (var path in Directory.GetFiles(MusicDir, "*.ogg"))
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
                var s = importer.defaultSampleSettings;
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.7f;
                importer.defaultSampleSettings = s;
                importer.loadInBackground = true;
                importer.SaveAndReimport();
            }
            foreach (var path in Directory.GetFiles(SfxDir, "*.wav"))
            {
                var p = path.Replace('\\', '/');
                var importer = (AudioImporter)AssetImporter.GetAtPath(p);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                bool longSound = clip != null && clip.length >= LongSoundSeconds;
                var s = importer.defaultSampleSettings;
                s.loadType = longSound ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = longSound ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
                s.quality = 0.7f;
                importer.defaultSampleSettings = s;
                importer.forceToMono = true;
                importer.loadInBackground = false;
                importer.SaveAndReimport();
            }
        }

        static AudioClip Sfx(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxDir}/{name}.wav");
            if (clip == null)
                throw new System.InvalidOperationException($"Sound missing: {name}");
            return clip;
        }

        static AudioClip Music(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{MusicDir}/{name}.ogg");
            if (clip == null)
                throw new System.InvalidOperationException($"Music missing: {name}");
            return clip;
        }

        // Every slot gets its sound from Audio/. Run by Rebuild Scenes; it overwrites the slots.
        public static void FillSounds(SoundSet set)
        {
            set.Set(SoundCue.StrokeStart, Sfx("stroke_start"));
            set.Set(SoundCue.StrokeLoop, Sfx("stroke_loop"));
            set.Set(SoundCue.RecognizeSuccess, Sfx("recognize_success"));
            set.Set(SoundCue.RecognizeFail, Sfx("recognize_fail"));
            set.Set(SoundCue.EnemyDefeat, Sfx("defeat_single"));
            set.Set(SoundCue.DefeatMulti, Sfx("defeat_multi"));
            var combo = new AudioClip[8];
            for (int i = 0; i < combo.Length; i++)
                combo[i] = Sfx($"combo_{i + 1:00}");
            set.SetSteps(SoundCue.Combo, combo);
            set.SetSteps(SoundCue.ArmorBreak, new[] { Sfx("armor_break_1"), Sfx("armor_break_2"), Sfx("armor_break_3") });
            set.Set(SoundCue.Damage, Sfx("damage"));
            set.Set(SoundCue.BossAppear, Sfx("boss_appear"));
            set.Set(SoundCue.BossHit, Sfx("boss_hit"));
            set.Set(SoundCue.BossDefeat, Sfx("boss_defeat"));
            set.Set(SoundCue.StageStart, Sfx("stage_start"));
            set.Set(SoundCue.StageClear, Sfx("stage_clear"));
            set.SetSteps(SoundCue.Star, new[] { Sfx("star_1"), Sfx("star_2"), Sfx("star_3") });
            set.Set(SoundCue.GameOver, Sfx("game_over"));
            set.Set(SoundCue.Button, Sfx("ui_button"));
            set.Set(SoundCue.UiBack, Sfx("ui_back"));
            set.Set(SoundCue.Transition, Sfx("transition"));
            set.Set(MusicCue.Title, Music("title_bgm"));
            set.Set(MusicCue.Stage, Music("stage_bgm"));
            set.Set(MusicCue.Boss, Music("boss_bgm"));
            set.FillSlots();
            EditorUtility.SetDirty(set);
        }

        // ------------------------------------------------------------ materials

        public static Material Additive(string name, Texture texture, float intensity)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>($"{ShaderDir}/NeonAdditive.shader");
            var m = MaterialAt($"{MaterialDir}/{name}.mat", shader);
            m.mainTexture = texture;
            m.SetFloat("_Intensity", intensity);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material SpriteAdditive(string name, float intensity)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>($"{ShaderDir}/NeonSpriteAdditive.shader");
            var m = MaterialAt($"{MaterialDir}/{name}.mat", shader);
            m.SetFloat("_Intensity", intensity);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Background()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>($"{ShaderDir}/NeonBackground.shader");
            var m = MaterialAt($"{MaterialDir}/Background.mat", shader);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material MaterialAt(string path, Shader shader)
        {
            if (shader == null)
                throw new System.InvalidOperationException($"Shader missing for {path}");
            EnsureFolder(Path.GetDirectoryName(path));
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader)
            {
                m.shader = shader;
            }
            return m;
        }

        // ------------------------------------------------------------ glow

        public static VolumeProfile PostProcess()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProcessPath);
            if (profile == null)
            {
                EnsureFolder(Path.GetDirectoryName(PostProcessPath));
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, PostProcessPath);
            }
            if (!profile.TryGet(out Bloom bloom))
            {
                bloom = profile.Add<Bloom>(true);
                bloom.name = "Bloom";
                AssetDatabase.AddObjectToAsset(bloom, profile);
            }
            bloom.active = true;
            bloom.threshold.Override(BloomThreshold);
            bloom.intensity.Override(BloomIntensity);
            bloom.scatter.Override(BloomScatter);
            bloom.clamp.Override(8f);
            bloom.highQualityFiltering.Override(false);
            bloom.filter.Override(BloomFilterMode.Dual);
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            bloom.maxIterations.Override(BloomIterations);
            EditorUtility.SetDirty(bloom);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        // ------------------------------------------------------------ icons and splash

        [MenuItem("Tools/MarkSlash/Apply Icons And Splash")]
        public static void ApplyIcons()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>($"{IconDir}/Icon.png");
            var foreground = AssetDatabase.LoadAssetAtPath<Texture2D>($"{IconDir}/IconForeground.png");
            var background = AssetDatabase.LoadAssetAtPath<Texture2D>($"{IconDir}/IconBackground.png");
            var splash = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconDir}/Splash.png");
            if (icon == null || foreground == null || background == null || splash == null)
                throw new System.InvalidOperationException("Icons missing (run tools/art/make_art.py icon)");

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                bool adaptive = kind.ToString().Contains("Adaptive");
                foreach (var i in icons)
                {
                    if (adaptive)
                    {
                        // Layer 0 is the background, layer 1 the foreground.
                        i.SetTexture(background, 0);
                        i.SetTexture(foreground, 1);
                    }
                    else
                    {
                        i.SetTexture(icon);
                    }
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.iOS))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.iOS, kind);
                foreach (var i in icons)
                    i.SetTexture(icon);
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.iOS, kind, icons);
            }

            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.027f, 0.024f, 0.102f);
            PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;
            PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Dolly;
            PlayerSettings.SplashScreen.overlayOpacity = 0f;
            PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(1.6f, splash) };
            AssetDatabase.SaveAssets();
        }

        public static void EnsureFolder(string path)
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
