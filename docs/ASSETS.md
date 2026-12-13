# 素材の差し替え手順

絵・音・演出は、次の 3 つのアセットに入れるだけで差し替わる。シーンやプレハブ、コードを触る必要はない。空の欄は今の仮の見た目（白い丸・線の記号・Unity 標準 UI）のまま、音と演出は何も出ない。

| アセット | 中身 |
| --- | --- |
| `Assets/MarkSlash/Data/Theme.asset` | 絵（主人公、敵、ボス、背景、記号、UI） |
| `Assets/MarkSlash/Data/Sounds.asset` | 効果音と BGM |
| `Assets/MarkSlash/Data/Effects.asset` | 演出のプレハブ |

`Tools > MarkSlash > Rebuild Scenes` を実行しても、これらに入れた素材は消えない。

## 絵（Theme）

1. 画像を `Assets/MarkSlash/Art/` の下（例：`Art/Theme/`）に置く。
2. 画像の Inspector で **Texture Type** を `Sprite (2D and UI)` にして Apply。
3. `Data/Theme.asset` を選び、欄に Sprite をドラッグする。

| 欄 | 使われる所 | 大きさの目安 |
| --- | --- | --- |
| Hero | 主人公の体 | 中心に置いた 1 × 1 ユニットの円に収まる絵。Pixels Per Unit = 画像の幅 にすると直径 1 になる |
| Enemy | 敵の体（全ての敵） | 同上。プレハブ側で直径 0.9 に縮める |
| Boss | ボスの体 | 同上。プレハブ側で直径 2.8 に広げる |
| Background | 背景（未設定なら出さない） | 縦長（9:16 以上）。画面を覆うように拡大し、はみ出た分は切れる |
| Symbol Art | 記号の絵（`SymbolArt` アセット） | 下の「記号」を参照 |
| Logo | タイトル画面のロゴ（未設定なら出さない） | 枠は 560 × 280（基準 720 × 1280）。縦横比は保つ |
| Button | 全てのボタンの背景 | 9 スライス（Sprite Editor で Border を設定）にすると伸びても角が崩れない |
| Panel | 一時停止・クリア・ゲームオーバーで文字とボタンの後ろに敷く板 | 9 スライス推奨。不透明にする（ゲーム画面は板の外側で黒く暗くなる） |
| Star Filled / Star Empty | クリア画面とステージ選択の星 | 正方形。Empty が未設定なら Filled を薄くして使う。どちらも未設定なら、取った星は黒い丸、取っていない星は薄い黒の丸 |
| Stage Locked | ステージ選択でまだ選べない面のボタンに重ねる印（未設定なら出さない） | 正方形。40 × 40 で表示 |
| Slider Background / Fill / Handle | 設定画面の音量スライダー | 9 スライス推奨 |

### 文字の色

板やボタンに載らず、背景の上に直接出る文字（HUD の Stage / HP / Score / コンボ / ボス、手本の「Draw this symbol」と 1 面目の説明、ステージ選択の見出しとページ番号、設定画面の見出し・項目名・値）の色は `Theme` で変える。ボタンや白い板の上の文字は対象外（Unity 標準の濃い灰色のまま）。

| 欄 | 既定 | 中身 |
| --- | --- | --- |
| Text On Background | 白（255, 255, 255） | 文字の色 |
| Text Outline | 黒、不透明度 50%（A = 128） | 文字の周りの細い縁取り。A を 0 にすると縁取りを消す |

1. `Data/Theme.asset` を選び、Inspector の **Text** の欄の色をクリックして選ぶ。
2. 再生すると、背景に直接出る全ての文字に反映される（`Theme Applier` が起動時とテーマの差し替え時に塗る）。
3. 背景の絵を入れたら、文字と背景の明るさの差が十分か確かめる。目安は WCAG のコントラスト比 4.5:1 以上（例：明るい背景なら文字を黒〜濃い色に、縁取りを白に）。絵の明るさがまちまちなら縁取りの A を上げる。

今の既定（白）は、カメラの既定の背景色（約 RGB 49, 77, 121）に対して約 8.6:1。

当たり判定の大きさは絵ではなくプレハブの `Radius` で決まる（主人公 0.5、敵 0.45、ボス 1.4）。絵の大きさを大きく変えるときは、`Prefabs/Enemy.prefab` の `Body` の Scale と `Enemy` の `Radius`、シーンの `Hero` の `Radius` を合わせて変える。

### 記号

1. 記号ごとの画像を Sprite にする（白か明るい色で、背景は透明）。
2. `Data/SymbolArt.asset`（`Theme` の `Symbol Art` 欄が指しているもの）の `Entries` に、記号（Horizontal / Vertical / V / Caret / Circle / Z / Corner / Triangle）と Sprite の組を足す。
3. 登録しなかった記号は、今までどおり線で描かれる。

別の組み合わせを試したいときは、`Assets > Create > MarkSlash > Symbol Art` で新しく作り、`Theme` の `Symbol Art` を差し替える。

### テーマごと切り替える

`Assets > Create > MarkSlash > Theme` で新しいテーマを作り、各シーン（`Title` と `Main`）の `Theme` オブジェクトの `Theme Applier` の欄に入れる。

## 音（Sounds）

1. 音声ファイル（wav / ogg / mp3）を `Assets/MarkSlash/Audio/` などに置く。BGM は Inspector で **Load Type** を `Streaming` にするとメモリを食わない。
2. `Data/Sounds.asset` の `Sounds`（効果音）と `Music`（BGM）の欄に AudioClip を入れる。`Volume` は欄ごとの音量（0〜1）。最初は 1 になっている。
3. 各欄がいつ鳴るかは [SPEC.md の「効果音・BGM と演出」](SPEC.md#効果音bgm-と演出) を参照。BGM はループする。
4. 実際の音量は「欄の Volume × 設定画面の Music / Sound」。

## 演出（Effects）

1. 演出用のプレハブを作る（パーティクルなど）。位置は出す場所が原点になる。
2. `Data/Effects.asset` の欄の `Prefab` に入れ、`Lifetime`（何秒後に消すか）を設定する。
3. 演出は `Main` シーンの `Effects` オブジェクトの子として出し、ステージをやり直すと全て消える。

## アイコンとスプラッシュ

アイコンと起動時のスプラッシュは `Project Settings > Player` で設定する（`Theme` ではない）。今はどちらも空（Unity の既定のアイコンと、Unity ロゴのスプラッシュ）。

### 置き場所

`Assets/MarkSlash/Art/Icons/` に置く（無ければ作る）。どれも PNG、透明部分は機種によって黒や白で埋まるので、四角いアイコンは背景まで塗ったものにする。

| ファイル（例） | 大きさ | 使い道 |
| --- | --- | --- |
| `Icon.png` | 1024 × 1024 | 全機種の共通アイコン。iOS の App Store 用（1024）にもなるので、透明部分と角丸は入れない（角は OS が丸める） |
| `IconForeground.png` | 432 × 432 | Android のアダプティブアイコンの前景。大事な絵は中央の直径 264 の円の中に収める（外側は機種によって切れる） |
| `IconBackground.png` | 432 × 432 | Android のアダプティブアイコンの背景（不透明） |
| `Splash.png` | 横長なら 1200 × 600 程度 | スプラッシュのロゴ（背景は透明でよい） |

画像の Inspector では **Texture Type** を `Default`（アイコン）または `Sprite (2D and UI)`（スプラッシュのロゴ）にし、**Compression** を `None` にして Apply する。

### アイコン

1. `Project Settings > Player` を開き、上の **Default Icon** に `Icon.png` を入れる。iOS・macOS・Windows はこれから全ての大きさが作られる。
2. Android のタブ（ロボットの印）> **Icon** の **Adaptive** を開き、各大きさの欄の **Background** に `IconBackground.png`、**Foreground** に `IconForeground.png` を入れる（いちばん上の欄だけ入れれば、空の欄には縮小したものが使われる）。**Round** と **Legacy** は `Icon.png` でよい。
3. iOS のタブ > **Icon** の **App Store**（1024）に `Icon.png` が入っているか確かめる（Default Icon から入らないときは手で入れる）。

### スプラッシュ

1. `Project Settings > Player > Splash Image`。
2. **Show Unity Logo** を OFF にすると Unity のロゴを出さない（Unity 6 では Personal でも OFF にできる）。スプラッシュ自体を出さないなら **Show Splash Screen** を OFF。
3. 自分のロゴを出すときは **Logos** の `+` で `Splash.png` を足し、**Background Color**（または **Background Image**）を決める。

設定を変えたら `ProjectSettings/ProjectSettings.asset` が変わるので、画像と一緒にコミットする。`Tools > MarkSlash > Apply Player Settings` とビルド用スクリプトはアイコンとスプラッシュを触らないので、入れたものは消えない。

## 確かめ方

- エディタで `Title` シーンを開いて再生する。
- 保存データを消して初回起動に戻すには、`Application.persistentDataPath`（macOS のエディタでは `~/Library/Application Support/HarryNox/MarkSlash/` など。機種ごとの場所は [BUILD.md の「保存先」](BUILD.md#保存先applicationpersistentdatapath)。`Debug.Log(Application.persistentDataPath)` で確認できる）の `progress.json` と `progress.json.bak` を消す。
