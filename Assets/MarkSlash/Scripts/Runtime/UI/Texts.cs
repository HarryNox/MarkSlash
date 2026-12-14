using System.Collections.Generic;

namespace MarkSlash.UI
{
    // Every word the game shows. The scenes are built from these and the screens fill in the
    // numbers; a test checks that the Japanese font has each character used here.
    public static class Texts
    {
        // Title
        public const string Tagline = "記号を描け。すべて斬れ。";
        public const string Play = "プレイ";
        public const string StageSelect = "ステージ選択";
        public const string Settings = "設定";
        public const string Quit = "終了";
        public const string Back = "戻る";
        public static string Version(string version) => $"バージョン {version}";

        // Asked each time Play is pressed
        public const string TutorialPrompt = "チュートリアルを\nプレイしますか？";
        public const string Yes = "はい";
        public const string No = "いいえ";

        // Settings
        public const string Music = "音楽";
        public const string Sound = "効果音";
        public const string ReduceEffects = "演出をひかえめにする";
        public const string ReduceEffectsCaption = "画面の揺れと光を止める";
        public const string RecognitionLog = "認識の記録";
        public const string PlayTutorial = "チュートリアル";

        // In play
        public static string Stage(int stage) => $"ステージ {stage}";
        public const string Hp = "HP";
        public const string Combo = "コンボ";
        public static string Boss(int hp, int max) => $"ボス {hp}/{max}";
        public const string DrawThis = "この記号を描こう";
        public const string Rules = "敵の記号を画面のどこかに描くと倒せる\n描いている間は敵がゆっくりになる";
        public const string ArmorRules = "装甲の敵：一筆ごとに装甲が 1 枚はがれる\nはがれると次の記号が見える";

        // Effects
        public static string StageBanner(int stage) => $"ステージ {stage}";
        public const string StageBannerSub = "記号を描いて斬れ！";
        public const string Warning = "警告";
        public const string WarningSub = "ボス接近中";
        public const string BossDown = "ボス撃破！";
        public static string MultiSlash(int count) => $"{count}体斬り！";
        public const string Nice = "いいね！";

        // Panels
        public const string Paused = "一時停止";
        public const string Resume = "再開";
        public const string Retry = "リトライ";
        public const string GameOver = "ゲームオーバー";
        public const string StageClear = "ステージクリア";
        public const string Next = "次のステージ";
        public static string Score(int score) => $"スコア {score}";
        public static string Best(int score) => $"ベスト {score}";
        public const string NewBest = "ベスト更新！";
        public static string MaxCombo(int combo) => $"最大コンボ {combo}";

        // Tutorial
        public const string Tutorial = "チュートリアル";
        public const string Skip = "スキップ";
        public const string QuitTutorial = "チュートリアル終了";
        public const string RestartTutorial = "最初から";
        public const string TutorialDone = "チュートリアル完了";
        public const string TutorialDoneBody = "これで準備はばっちり！";
        public const string StartGame = "ゲームをはじめる";
        public const string BackToSettings = "設定に戻る";
        public static string LessonStep(int step, int count, string title) => $"{step} / {count}  {title}";
        public const string LessonDrawTitle = "記号を描いて倒す";
        public const string LessonDrawBody = "敵の記号を、画面のどこかに一筆で描こう\n描いている間は敵がゆっくりになる";
        public const string LessonMultiTitle = "まとめて倒す";
        public const string LessonMultiBody = "同じ記号の敵は、一筆でまとめて倒せる\n残った敵も倒そう";
        public const string LessonDamageTitle = "敵に当たると";
        public const string LessonDamageBody = "敵が主人公に届くと HP が 1 減る\nHP が 0 になるとゲームオーバー\n描かずに待って、当たってみよう";
        public const string LessonArmorTitle = "装甲の敵";
        public const string LessonArmorBody = "装甲の敵は 3 回描くと倒れる\n1 枚はがすたびに次の記号が出る";
        public const string LessonGuide = "お手本";

        // Debug stage picker (temporary, while DebugStages.On)
        public const string Debug = "デバッグ";
        public const string DebugTitle = "デバッグ：ステージ選択";
        public const string DebugNote = "未クリアのステージも遊べる（記録は残らない）";
        public const string DebugClose = "閉じる";
        public static string DebugStep(int step) => step.ToString("+0;-0");

        // Every fixed text and an example of each filled-in one, for the font check.
        public static IEnumerable<string> All()
        {
            foreach (var field in typeof(Texts).GetFields())
            {
                if (field.IsLiteral && field.FieldType == typeof(string))
                    yield return (string)field.GetRawConstantValue();
            }
            yield return Version("1.0.0");
            yield return Stage(1234567890);
            yield return Boss(12, 30);
            yield return StageBanner(1234567890);
            yield return MultiSlash(1234567890);
            yield return Score(1234567890);
            yield return Best(1234567890);
            yield return MaxCombo(1234567890);
            yield return LessonStep(1, 4, LessonDrawTitle);
            yield return DebugStep(-100) + DebugStep(100);
        }
    }
}
