# ビルド手順

Android・iOS・macOS・Windows の 4 機種を、同じプロジェクトから作る。成果物は `Builds/<機種>/` に出る（git の管理外）。

## 必要なもの

- Unity 6000.5.6f1 と、モジュール：Android Build Support（Android SDK & NDK Tools、OpenJDK）、iOS Build Support、Mac Build Support（Mono）、Windows Build Support（Mono）
- iOS：Xcode（Mac のみ）
- Android 実機：`adb`（Android SDK Platform-Tools。`brew install android-platform-tools` でも入る）

## 設定の値

`Tools > MarkSlash > Apply Player Settings` で設定し直せる。ビルド用スクリプトもビルドの前に毎回これを実行する。

| 項目 | 値 |
| --- | --- |
| アプリ名（Product Name） | MarkSlash |
| 会社名（Company Name） | HarryNox |
| バンドル ID（Android / iOS / macOS 共通） | com.harrynox.markslash |
| バージョン | 1.0.0 |
| ビルド番号 | ビルドのたびに指定（下の「ビルド番号」） |
| Android | IL2CPP、ARM64、最小 API 26（Android 8.0）、対象 API 36（Android 16） |
| iOS | 最小 iOS 15.0、Xcode プロジェクトを出力 |
| 加速度センサー | 使わない（Accelerometer Frequency 0） |
| macOS | ユニバーサル（Intel + Apple Silicon）、Mono |
| Windows | x86_64、Mono |

Google Play は 2026 年 8 月 31 日から、新しいアプリと更新に対象 API 36 以上を求めている。毎年上がるので、リリース前に [Google の要件](https://developer.android.com/google/play/requirements/target-sdk) を確かめ、`ProjectSetup.AndroidTargetSdk` を上げる。

## ビルドのしかた

Unity のエディタでこのプロジェクトを開いているときは、バッチモードのビルドは動かない（先にエディタを閉じる）。

### いちばん簡単な方法（スクリプト）

```sh
bash tools/build-all.sh                 # iOS（Xcode プロジェクト）・macOS・Windows・Android APK
bash tools/build-all.sh --verify-ios    # さらに Xcode プロジェクトを署名なしでコンパイルして確かめる
bash tools/build-android.sh             # Android APK だけ
bash tools/build-android.sh aab         # ストア用の App Bundle（リリース用の鍵が必要。下の「署名」）
```

- 後ろに Unity への引数を付けられる（例：`bash tools/build-android.sh -development`、`bash tools/build-all.sh -buildNumber 20`）。
- ログは `Logs/build-all.log`、`Logs/build-android.log`、`Logs/xcodebuild.log`。
- 成功すると `MarkSlash build succeeded: <機種> <パス> <バイト数> bytes, version 1.0.0 (<ビルド番号>)` が出る。失敗すると `MarkSlash build failed:` が出て、終了コードが 1 になる。
- `--verify-ios` のコンパイルは `/tmp` の一時フォルダで行い（数 GB）、終わったら消す。
- Unity の場所が違うときは環境変数 `UNITY` で渡す。

### エディタから

`Tools > MarkSlash > Build` の各項目（Android APK / Android App Bundle / iOS Xcode Project / macOS / Windows / iOS + macOS + Windows / All Platforms）。Android はプロジェクトのパスに日本語があると作れない（下の「Android」）ので、スクリプトを使う。

### Unity のメソッド（バッチモード）

スクリプトの中身はこれを呼んでいる。

```sh
UNITY=/Applications/Unity/Hub/Editor/6000.5.6f1/Unity.app/Contents/MacOS/Unity
"$UNITY" -batchmode -quit -projectPath . -logFile Logs/build.log \
  -executeMethod MarkSlash.Editor.BuildScript.BuildAppleAndWindows
```

| メソッド | 成果物 |
| --- | --- |
| `MarkSlash.Editor.BuildScript.BuildAndroid` | `Builds/Android/MarkSlash.apk` |
| `MarkSlash.Editor.BuildScript.BuildAndroidBundle` | `Builds/Android/MarkSlash.aab`（ストア用。リリース用の鍵が必要） |
| `MarkSlash.Editor.BuildScript.BuildIOS` | `Builds/iOS/`（Xcode プロジェクト `Unity-iPhone.xcodeproj`） |
| `MarkSlash.Editor.BuildScript.BuildMac` | `Builds/Mac/MarkSlash.app` |
| `MarkSlash.Editor.BuildScript.BuildWindows` | `Builds/Windows/MarkSlash.exe`（と `MarkSlash_Data/` などの一式。配るときはフォルダごと zip にする） |
| `MarkSlash.Editor.BuildScript.BuildAppleAndWindows` | iOS・Mac・Windows を順に |
| `MarkSlash.Editor.BuildScript.BuildAll` | Android（APK）・iOS・Mac・Windows を順に（パスが英数字だけのとき） |

- 毎回、その機種の出力フォルダを消してから作る。
- `-development` を付けると Development Build（プロファイラをつなげる。動作は少し重い）。

### ビルド番号

Android の `versionCode`、iOS と macOS の `CFBundleVersion` に入る。ストアは前より大きい番号しか受け付けない。次の順で決まる。

1. 引数 `-buildNumber <n>`
2. 環境変数 `MARKSLASH_BUILD_NUMBER`
3. どちらも無ければ、git のコミット数（`git rev-list --count HEAD`）。コミットするたびに 1 以上増える。

1〜2100000000 の整数でなければビルドを止める。ビルド番号はそのビルドの間だけ設定し、終わったら元に戻す（`ProjectSettings` は変わらない）。同じコミットから 2 回ストアへ出すときは `-buildNumber` で大きい番号を渡す。

## Android

### プロジェクトの場所（日本語を含むパス）

Unity の Android ツールは、プロジェクトのパスに ASCII 以外の文字（日本語など）があるとビルドを止める（`Project path ... contains non-ASCII characters`）。シンボリックリンクを通しても実際のパスに戻されるので効かない。Unity のメソッドを直接呼ぶと、ビルド用スクリプトが `The Android tools need a project path without non-ASCII characters` と出して止まる。

`tools/build-android.sh` はこれを自動で避ける。パスに日本語があるときは：

1. `/tmp/markslash-android.XXXXXX` に `Assets`・`Packages`・`ProjectSettings`・`Library` を APFS のクローン（`cp -c`）で写す。中身は元と共有されるので、ディスクはほとんど使わない（ビルド中に書き換わる分だけ増え、数 GB になることがある）。
2. そこで Android をビルドし、`Builds/Android/` に成果物を戻す。
3. クローンを消す。失敗したときや Ctrl+C で止めたときも消す（`trap`）。

クローンには `.git` が無いので、ビルド番号はスクリプトが git のコミット数から求めて `-buildNumber` で渡す。

### 署名

- 鍵の指定が無ければ、Unity の開発用の鍵（debug keystore）で署名する。実機での確認はこれでよい。
- リリース用の鍵は環境変数で渡す。鍵のファイルとパスワードはリポジトリに入れない（`*.keystore` / `*.jks` は `.gitignore` 済み）。ビルドが終わると、プロジェクトの設定から鍵の情報を消す。

| 環境変数 | 中身 |
| --- | --- |
| `MARKSLASH_KEYSTORE` | キーストアのファイルのパス |
| `MARKSLASH_KEYSTORE_PASS` | キーストアのパスワード |
| `MARKSLASH_KEY_ALIAS` | 鍵の別名（alias） |
| `MARKSLASH_KEY_PASS` | 鍵のパスワード（無ければキーストアと同じ） |

鍵を作る例（一度だけ。作ったファイルとパスワードは失くさないよう、リポジトリの外に保管する）：

```sh
keytool -genkeypair -v -keystore ~/keys/markslash-release.keystore -alias markslash \
  -keyalg RSA -keysize 2048 -validity 10000
```

ストア用の App Bundle：

```sh
export MARKSLASH_KEYSTORE=~/keys/markslash-release.keystore
export MARKSLASH_KEY_ALIAS=markslash
read -s MARKSLASH_KEYSTORE_PASS && export MARKSLASH_KEYSTORE_PASS
bash tools/build-android.sh aab
```

### 実機に入れる

1. 端末の **設定 > デバイス情報（端末情報）> ビルド番号** を 7 回タップして、開発者向けオプションを出す（機種によって場所が違う。「ソフトウェア情報」の中のこともある）。
2. **設定 > システム > 開発者向けオプション** で **USB デバッグ** を ON にする。
3. USB ケーブルで Mac とつなぎ、端末に出る「USB デバッグを許可しますか？」で **許可** を押す（「このパソコンから常に許可する」に印を付けておくと次から聞かれない）。
4. つながったか確かめる。`device` と出れば OK（`unauthorized` なら 3 の許可がまだ）。

   ```sh
   adb devices
   ```

5. 入れて起動する。

   ```sh
   adb install -r Builds/Android/MarkSlash.apk
   adb shell monkey -p com.harrynox.markslash -c android.intent.category.LAUNCHER 1
   ```

6. ログを見る（Unity のログとクラッシュだけを出す）。

   ```sh
   adb logcat -c
   adb logcat -s Unity:V AndroidRuntime:E CRASH:E DEBUG:E
   ```

   開発用の鍵で入れた後にリリース用の鍵の APK を入れると、署名が違うので失敗する。そのときは `adb uninstall com.harrynox.markslash` してから入れ直す（保存データは消える）。

## iOS

1. `tools/build-all.sh`（または `BuildIOS`）で `Builds/iOS/` に Xcode プロジェクトを出力する。
2. 署名なしでコンパイルが通るかだけを確かめるには `tools/build-all.sh --verify-ios`（実機・Apple の開発者登録が無くてもできる）。`xcodebuild: BUILD SUCCEEDED` が出れば OK。中で実行しているのは次のコマンド（`-derivedDataPath` は一時フォルダで、終わったら消す）：

   ```sh
   xcodebuild -project Builds/iOS/Unity-iPhone.xcodeproj -scheme Unity-iPhone \
     -configuration Release -sdk iphoneos -destination 'generic/platform=iOS' \
     -derivedDataPath <一時フォルダ> CODE_SIGNING_ALLOWED=NO build
   ```
3. 実機で動かすとき：`Unity-iPhone.xcodeproj` を Xcode で開き、`Unity-iPhone` ターゲットの **Signing & Capabilities** で Team を選び（Apple ID でよい）、iPhone をつないで Run。

## macOS

- `tools/build-all.sh`（または `BuildMac`）で `Builds/Mac/MarkSlash.app`（Intel と Apple Silicon の両方で動く）。
- 署名・公証（notarization）はしていない。他の Mac で開くと「開発元を確認できない」と出るので、右クリック > 開く で開く。配るときは Developer ID で署名して公証する。
- 起動して画面を保存し、自動で終わる確認用の引数がある（デスクトップ版のみ）：

  ```sh
  open -g -n Builds/Mac/MarkSlash.app --args -screen-width 360 -screen-height 640 \
    -captureScreenshot "$PWD/Logs/mac_title.png" -quitAfter 4
  ```

  `-quitAfter` 秒後に画面を `-captureScreenshot` のパスへ保存し、1 秒後に終了する。ログは `~/Library/Logs/HarryNox/MarkSlash/Player.log`（`Captured ...` の行に画面の大きさと `targetFrameRate` が出る）。
- プレイ中の画面を見るときは `-demoStage <面>` を足す。その面から始め、いちばん近い敵の記号を 1 秒ごとに自動で描く（手本と説明は見た扱い、前の面はクリア済みの扱いにした一時的な保存データを使うので、本物の保存データは変わらない）。

  ```sh
  open -g -n Builds/Mac/MarkSlash.app --args -screen-width 540 -screen-height 1200 \
    -demoStage 14 -captureScreenshot "$PWD/Logs/mac_play.png" -quitAfter 9
  ```

- 重さを測るときは `-benchmark <秒>`。いちばん重い場面（12 体の色々な敵を一筆でまとめて倒す、を繰り返す。光の破片・装甲の割れ・スコア・揺れ・発光をすべて出す）を、垂直同期と fps の上限を外して回し、1 フレームの時間を `FrameTimingManager`（CPU / GPU）と実時間で測る。結果は `-benchmarkLog <ファイル>` とログの `MarkSlash benchmark:` の行に出る。`-captureScreenshot` を付けると、2 回目の一斉撃破の瞬間を保存する。

  ```sh
  open -W -n Builds/Mac/MarkSlash.app --args -screen-width 1080 -screen-height 2400 \
    -benchmark 20 -benchmarkLog "$PWD/Logs/mac_benchmark.txt" -captureScreenshot "$PWD/Logs/mac_benchmark.png"
  ```

## デバッグ：ステージ選択

難易度の上限を探るための一時的な機能。未クリアでも、最終面（100 面）とその先（生成される 101〜500 面）を選んで遊べる。

- 切り替えは 1 か所：`Assets/MarkSlash/Scripts/Runtime/Flow/DebugStages.cs` の `public const bool On = true;`。`false` にしてビルドし直すと、ステージ選択の「デバッグ」ボタンも、鍵のかかった面に入る道も無くなる（`DebugStagesTests` で確かめている）。今のビルドは ON。
- 使い方：タイトル > STAGE SELECT > 右上の **デバッグ** > 面を選ぶ（−100〜+100 と 100〜500 の早送り）> **遊ぶ**。
- 本物の保存データは変わらない。遊ぶ間は使い捨ての保存データ（`Application.temporaryCachePath/debug-stages/progress.json`）を使い、タイトル画面へ戻ると本物に戻す。そのため、デバッグで遊んだ間に一時停止の画面などで変えた設定は残らない。
- 選べる上限は `DebugStages.MaxStage`（500）。
- Mac 版で実際の面の重さを測るには `-benchmark <秒> -benchmarkStage <面>`（その面を、自動のプレイヤーが 0.4 秒ごとに描いて遊ぶ間の 1 フレームの時間・粒の数・同時にいる敵の数を測る）：

  ```sh
  open -W -n Builds/Mac/MarkSlash.app --args -screen-width 1080 -screen-height 2400 \
    -benchmark 40 -benchmarkStage 100 -benchmarkLog "$PWD/Logs/mac_benchmark_stage100.txt"
  ```

## Windows

- `tools/build-all.sh`（または `BuildWindows`）で `Builds/Windows/MarkSlash.exe`。Mac からでも作れる（Mono）。
- 動かすときは `Builds/Windows/` のフォルダごと Windows に持っていく（`MarkSlash_Data`、`UnityPlayer.dll`、`MonoBleedingEdge` が要る）。`*_BurstDebugInformation_DoNotShip` があれば配らない。
- 署名していないので、初回は SmartScreen の「詳細情報 > 実行」で起動する。

## 保存先（`Application.persistentDataPath`）

| 機種 | 場所 |
| --- | --- |
| Android | `/storage/emulated/0/Android/data/com.harrynox.markslash/files/` |
| iOS | アプリの `Documents/`（Xcode の Devices and Simulators で、アプリの Container を Download） |
| macOS | `~/Library/Application Support/HarryNox/MarkSlash/` |
| Windows | `%USERPROFILE%\AppData\LocalLow\HarryNox\MarkSlash\` |

保存データ `progress.json` と、認識の記録 `RecognitionLog/` がここに入る。

## 認識の記録

実機で書いた線と認識の結果を端末内のファイルに残し、認識のしきい値（`UnistrokeRecognizer` の `MinScore` と `MinMargin`）を見直すのに使う。

### ON / OFF

- 既定は OFF。OFF の間は何も書かない（フォルダも作らない）。
- タイトル画面の **Settings** を開き、上の「Settings」の見出しを 1 秒以内の間隔で続けて **5 回タップ** すると「Recognition Log」のチェックが出る。ON にすると、その下に保存先のパスが出る。設定画面を閉じると保存され、次に起動しても ON のまま。ON の間は見出しをタップしなくてもチェックが出ている。
- 記録するのはプレイ中と手本の画面で書いた線。タップや短すぎる線（入力として扱わないもの）は記録しない。

### ファイル

- 場所：保存先の `RecognitionLog/recognition.jsonl`。
- 形式：JSON Lines（1 行に 1 本の線。UTF-8）。
- 大きさの上限：1 ファイル 1 MB。超えそうになると今のファイルを `recognition.1.jsonl` に、それまでの `.1` を `.2` に送り、`.2` は消す。全部で最大 3 ファイル（約 3 MB）。1 本の線は 1〜3 KB 程度なので、1000 本以上残る。
- 書き込みに失敗しても（容量不足など）ゲームは止まらず、警告をログに出すだけ。

1 行の中身（この順に並ぶ）：

<!-- recognition-log-fields -->
| 欄 | 型 | 中身 |
| --- | --- | --- |
| `v` | 整数 | 形式の版（今は 1） |
| `time` | 文字列 | 書き終えた時刻（UTC、`2026-12-13T01:02:03.456Z`） |
| `stage` | 整数 | ステージ番号 |
| `mode` | 文字列 | `play`（プレイ中）か `tutorial`（手本） |
| `expected` | 文字列 | 手本で求められた記号（手本のときだけ。プレイ中は空） |
| `success` | 真偽 | 記号と認識されたか |
| `symbol` | 文字列 | 認識された記号（失敗のときは空） |
| `candidate` | 文字列 | いちばん近かった記号（失敗のときも入る） |
| `score` | 小数 | `candidate` のスコア（0〜1、大きいほど近い） |
| `runnerUp` | 文字列 | 2 番目に近かった別の記号 |
| `runnerUpScore` | 小数 | `runnerUp` のスコア |
| `margin` | 小数 | 次点との差（`score − runnerUpScore`） |
| `minScore` | 小数 | そのときのしきい値 `MinScore` |
| `minMargin` | 小数 | そのときのしきい値 `MinMargin` |
| `duration` | 小数 | 書いていた時間（秒） |
| `width` | 小数 | ゲーム画面の幅（ピクセル） |
| `height` | 小数 | ゲーム画面の高さ（ピクセル） |
| `points` | 小数の配列 | 線の点。`[x0, y0, x1, y1, …]`、ゲーム画面の左下を原点にしたピクセル（0.1 単位） |
<!-- /recognition-log-fields -->

記号の名前は `Horizontal` `Vertical` `V` `Caret` `Circle` `Z` `Corner` `Triangle`。成功は `score ≥ minScore` かつ `margin ≥ minMargin` のとき。

### 取り出す

Android（USB デバッグで Mac につないだ状態）：

```sh
mkdir -p Logs/device
adb pull /storage/emulated/0/Android/data/com.harrynox.markslash/files/RecognitionLog Logs/device/
```

`Permission denied` などで取れない機種では、Development Build（`bash tools/build-android.sh -development`）を入れて次のようにする：

```sh
adb shell run-as com.harrynox.markslash ls files
adb exec-out run-as com.harrynox.markslash cat files/RecognitionLog/recognition.jsonl > Logs/device/recognition.jsonl
```

iOS は Xcode の Devices and Simulators > アプリ > Download Container の `AppData/Documents/RecognitionLog/`。PC 版は上の「保存先」の `RecognitionLog/`。

### しきい値を見直す

1. 記録を ON にして、実機で普通に遊ぶ（数ステージ〜数十ステージ）。新しい記号の手本は「どの記号を書こうとしたか」が分かる線なので、保存データを消して最初から遊ぶと手本の線も集まる。
2. 上の方法でフォルダごと取り出す（例：`Logs/device/RecognitionLog/`）。
3. エディタで `Tools > MarkSlash > Analyze Recognition Log...` を選び、取り出したフォルダを選ぶ。コマンドラインなら：

   ```sh
   "$UNITY" -batchmode -quit -projectPath . -logFile Logs/analyze.log \
     -executeMethod MarkSlash.Editor.RecognitionLogReport.Run -recognitionLog Logs/device/RecognitionLog
   ```

   今の認識のコードで全ての線を判定し直し、`Logs/RecognitionReport.txt` に次を書き出す。
   - 記号ごとの本数・今のしきい値で通る本数・スコアと次点との差の平均
   - しきい値の表：`MinScore` 0.70〜0.90、`MinMargin` 0〜0.05 の組み合わせごとに、通る本数と、手本の線の「正しく通る / 違う記号で通る / 弾かれる」本数
   - 惜しくも弾かれた線（スコアがしきい値の 0.1 以内）の一覧
4. 読み方：
   - 手本の「弾かれる」が多い、または惜しくも弾かれた線に、書いたつもりの記号が並んでいる → `MinScore` を下げる候補。表で「違う記号で通る」が増えない所まで。
   - 手本の「違う記号で通る」がある → その組み合わせ（例：V と ∧、○ と △）の `margin` を見て、`MinMargin` を上げる。
   - 特定の記号だけスコアが低い → しきい値ではなく、`SymbolShapes` の形（テンプレート）が実際の書き方とずれている。
5. 変えるときは `UnistrokeRecognizer` の `MinScore` / `MinMargin` の初期値を直し、`UnistrokeRecognizerTests`（EditMode）を通す。もう一度 3 を実行して、表の `<- current` の行が狙いどおりになったか確かめる。SPEC.md の「記号の認識」の数字も合わせて直す。
