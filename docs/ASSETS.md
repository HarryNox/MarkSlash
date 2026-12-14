# 素材の差し替え手順

絵・音・演出は、次の 3 つのアセットに入れるだけで差し替わる。シーンやプレハブ、コードを触る必要はない。`Theme` の空の欄は組み込みのネオンの見た目（下の「組み込みの見た目」）のまま。`Sounds` には `Audio/` の音が入っている。`Effects` の空の欄は何も足さない（組み込みの演出は `FeedbackDirector` が出す）。

| アセット | 中身 |
| --- | --- |
| `Assets/MarkSlash/Data/Theme.asset` | 絵（主人公、敵、ボス、背景、記号、UI） |
| `Assets/MarkSlash/Data/Sounds.asset` | 効果音と BGM |
| `Assets/MarkSlash/Data/Effects.asset` | 演出のプレハブ |

`Tools > MarkSlash > Rebuild Scenes` を実行しても、`Theme` と `Effects` に入れた素材は消えない（`Sounds` の欄は `Audio/` の音で入れ直すので、別の音を使うときは `Audio/` のファイルを置き換える）。

## 組み込みの見た目

全て自分のコード（`tools/art/make_art.py`：距離場から形を作り、光の広がりを付けて PNG に書き出す）と、シェーダー（`Assets/MarkSlash/Shaders/`）で作った。外部の絵は使っていない。

| 置き場所 | 中身 |
| --- | --- |
| `Art/Neon/World/` | 主人公と各種類の敵の体（`body_*`：白い縁と暗い中身。色はコードで付ける）、その光（`glow_*`）、装甲の板（`plate_1`〜`3`）、主人公の内側と輪 |
| `Art/Neon/Fx/` | 火花・破片・輪・装甲の辺・線の光・破線・画面の縁の光 |
| `Art/Neon/UI/` | ボタン、板、ステージのマス（9 スライス。縁の幅は `borders.txt`）、スライダー、チェック、星、鍵、HP の菱形、ロゴなど |
| `Art/Icons/` | アプリのアイコンとスプラッシュのロゴ（下の「アイコンとスプラッシュ」） |

作り直すとき（Python 3、numpy、scipy、Pillow、字体のロゴには `Assets/MarkSlash/Fonts/Orbitron-Black.ttf` を使う）：

```sh
python3 tools/art/make_art.py                         # 全部
python3 tools/art/make_art.py logo icon               # 名前を指定すると、それだけ（--list で一覧）
python3 tools/art/make_art.py --sheet /tmp/sheet.png  # 一覧の画像も書き出す
```

色は `make_art.py` の先頭の定数と、`Scripts/Runtime/Visuals/NeonPalette.cs` の両方にある（体の絵は白なので、ゲーム中の色は `NeonPalette` で決まる）。書き出したら `Rebuild Scenes` で取り込み設定とシーンを作り直す。

### 字体

| ファイル | 字体 | 使う所 | ライセンス | 入手元 |
| --- | --- | --- | --- | --- |
| `Fonts/MPLUS1p-Bold.ttf`、`MPLUS1p-Black.ttf` | M PLUS 1p（The M+ Project Authors。Copyright 2016） | 画面の全ての文字（Black は見出し・ボタン、Bold は説明の文） | SIL Open Font License 1.1（`Fonts/MPLUS1p-OFL.txt`） | https://github.com/google/fonts/tree/main/ofl/mplus1p （Google Fonts の配布物の静的な TTF をそのまま使う。手を加えていない） |
| `Fonts/Orbitron-Bold.ttf`、`Orbitron-Black.ttf`、`Orbitron-Medium.ttf` | Orbitron（Matt McInerney） | 数字だけの所（スコア・コンボの数・点数・ステージの番号・%・HP）・ロゴの絵 | SIL Open Font License 1.1（`Fonts/Orbitron-OFL.txt`） | https://github.com/theleagueof/orbitron （配布物の静的な TTF をそのまま使う。手を加えていない） |

- OFL は、ライセンスの文を一緒に配れば、アプリに入れて配ってよい（字体だけを売るのは不可）。ライセンスの文は字体の隣に置いてある。
- 字体を改変したもの（一部の字だけ抜き出したものも含む）を配るときは、予約された名前（Orbitron など）を使えない。今は改変していない（M PLUS 1p も字を抜き出さず、ファイルのまま入れている。Unity の動的な字体として使う）。
- 文言を足したら、テスト（`JapaneseTextTests`）が字体に無い字を見つける。M PLUS 1p は JIS 第 1・第 2 水準の漢字を含む。

## 絵（Theme）

1. 画像を `Assets/MarkSlash/Art/` の下（例：`Art/Theme/`）に置く。
2. 画像の Inspector で **Texture Type** を `Sprite (2D and UI)` にして Apply。
3. `Data/Theme.asset` を選び、欄に Sprite をドラッグする。

| 欄 | 使われる所 | 大きさの目安 |
| --- | --- | --- |
| Hero | 主人公の体（入れた絵は色を付けずにそのまま出す。被弾の点滅だけ赤くなる） | 中心に置いた 1 × 1 ユニットの円に収まる絵。Pixels Per Unit = 画像の幅 にすると直径 1 になる。プレハブ側で 1.15 倍 |
| Enemy | 敵の体（装甲の敵は Armored Enemy が空のときだけ）。入れると種類ごとの形は使わず、この絵になる（光と色の縁取りは残る） | 同上。プレハブ側で 1.05 倍 |
| Armored Enemy | 装甲の敵の体（未設定なら Enemy の絵、それも無ければ組み込みの八角形） | 同上。プレハブ側で 1.24 倍。装甲の板は `Prefabs/ArmoredEnemy.prefab` の `Plates` |
| Boss | ボスの体 | 同上。プレハブ側で 3.3 倍 |
| Background | 背景（未設定ならネオンの床だけ） | 縦長（9:16 以上）。床の上に、画面を覆うように拡大して出す。はみ出た分は切れる |
| Symbol Art | 記号の絵（`SymbolArt` アセット） | 下の「記号」を参照 |
| Logo | タイトル画面のロゴ（未設定なら組み込みの MarkSlash のロゴ） | 枠は 660 × 138（基準 720 × 1280）。縦横比は保つ |
| Button | 全てのボタンの背景 | 9 スライス（Sprite Editor で Border を設定）にすると伸びても角が崩れない |
| Panel | 一時停止・クリア・ゲームオーバーで文字とボタンの後ろに敷く板 | 9 スライス推奨。不透明にする（ゲーム画面は板の外側で黒く暗くなる） |
| Star Filled / Star Empty | クリア画面とステージ選択の星 | 正方形。Empty が未設定なら Filled を薄くして使う。どちらも未設定なら、組み込みの金色の星と輪郭の星 |
| Stage Locked | ステージ選択でまだ選べない面のボタンに重ねる印（未設定なら組み込みの鍵） | 正方形。36 × 36 で表示 |
| Slider Background / Fill / Handle | 設定画面の音量スライダー | 9 スライス推奨 |

### 文字の色

板やボタンに載らず、背景の上に直接出る文字（HUD のステージ / HP / スコア / コンボ / ボス、手本の「この記号を描こう」と 1 面目の説明・装甲の敵の説明、タイトルの一言と版、ステージ選択の見出しとページ番号、設定画面の見出し・項目名・値・説明）の色は `Theme` で変える。ボタンや板の上の文字は対象外（それぞれの明るい色のまま）。

| 欄 | 既定 | 中身 |
| --- | --- | --- |
| Text On Background | 白（255, 255, 255） | 文字の色 |
| Text Outline | 黒、不透明度 50%（A = 128） | 文字の周りの細い縁取り。A を 0 にすると縁取りを消す |

1. `Data/Theme.asset` を選び、Inspector の **Text** の欄の色をクリックして選ぶ。
2. 再生すると、背景に直接出る全ての文字に反映される（`Theme Applier` が起動時とテーマの差し替え時に塗る）。
3. 背景の絵を入れたら、文字と背景の明るさの差が十分か確かめる。目安は WCAG のコントラスト比 4.5:1 以上（例：明るい背景なら文字を黒〜濃い色に、縁取りを白に）。絵の明るさがまちまちなら縁取りの A を上げる。

今の既定（白）は、ネオンの背景色（RGB 7, 6, 26）に対して約 19:1。床の格子や光の上でも 4.5:1 以上あることを、テストが実際の画面で測って確かめている。

当たり判定の大きさは絵ではなくプレハブの `Radius` で決まる（主人公 0.5、敵 0.45、装甲の敵 0.62、ボス 1.4）。絵の大きさを大きく変えるときは、`Prefabs/Enemy.prefab`（装甲の敵は `ArmoredEnemy.prefab`）の `Body` の Scale と `Enemy` の `Radius`、シーンの `Hero` の `Radius` を合わせて変える。装甲の敵の半径を変えたときは、模擬プレイが同じ値を使うよう `Arena.Reference` の `armoredRadius` も直す（テストで一致を確かめている）。

### 装甲の敵と突撃の見た目を差し替える

装甲の敵と突撃する敵の今の見た目は `EnemyView`（青い八角形と 3 枚の光る板、赤い三角形が溜めの間に震えて熱を帯び、破線の予告線を引く）。作り替えるときは、次の状態とイベントを使う。

| 取れるもの | 中身 |
| --- | --- |
| `Enemy.Kind` / `IsArmored` | 普通の敵か装甲の敵か |
| `Enemy.ArmorMax` / `ArmorLeft` | 装甲の枚数と、残りの枚数（普通の敵は 0） |
| `Enemy.Symbol` | 次に描く記号（装甲の敵は、いちばん外の装甲の記号） |
| `Enemy.IsStaggered` | 装甲が剥がれてひるんでいる間（0.35 秒） |
| `Enemy.Motion` | 動き方（Steady / Rush / Swoop） |
| `Enemy.IsWindingUp` / `IsCharging` | 突撃する敵が止まって溜めている間 / 突っ込んでいる間 |
| `Enemy.Speed` | 今の速さ（溜め・ひるみの間は 0） |
| `Enemy.ArmorBroken` イベント | その敵の装甲が 1 枚剥がれた（まだ倒れていない） |
| `GameController.ArmorBroken` イベント | どれかの敵の装甲が剥がれた（手本の敵も含む） |
| `GameController.EnemyDefeated` イベント | 敵が一筆で倒れた（消える直前） |

- 装甲の板は `ArmorView`（`Plates` に、内側から順に Renderer を並べる。残りの枚数だけ表示する）。板の絵を変えるだけなら、ここの SpriteRenderer の絵を差し替える。
- 種類ごとの体と光の絵、回る速さは、プレハブの `EnemyView` の `Looks`。揺れ・ひるみのつぶれ具合は `EnemyView` の `Windup Shake` / `Stagger Squash`（0 にすると出さない）。色は `NeonPalette`。
- `GameController` には演出用に `StrokeStruck`（一筆で当たったもの全部と位置・点数）、`StrokeJudged`、`Missed`、`Damaged`、`BossAppeared`、`StageStarted`、`StageCleared`、`StageFailed` のイベントもある。
- 効果音 `Armor Break`、演出 `Armor Break` の欄に入れると、装甲が剥がれたときに鳴る・出る。

### 記号

1. 記号ごとの画像を Sprite にする（白か明るい色で、背景は透明）。
2. `Data/SymbolArt.asset`（`Theme` の `Symbol Art` 欄が指しているもの）の `Entries` に、記号（Horizontal / Vertical / V / Caret / Circle / Z / Corner / Triangle）と Sprite の組を足す。
3. 登録しなかった記号は、今までどおり線で描かれる。

別の組み合わせを試したいときは、`Assets > Create > MarkSlash > Symbol Art` で新しく作り、`Theme` の `Symbol Art` を差し替える。

### テーマごと切り替える

`Assets > Create > MarkSlash > Theme` で新しいテーマを作り、各シーン（`Title` と `Main`）の `Theme` オブジェクトの `Theme Applier` の欄に入れる。

## 音（Sounds）

1. 音声ファイル（wav / ogg / mp3）を `Assets/MarkSlash/Audio/` などに置く。BGM は Inspector で **Load Type** を `Streaming` にするとメモリを食わない（`Audio/Music` と `Audio/Sfx` の中は `Rebuild Scenes` が設定する）。
2. `Data/Sounds.asset` の `Sounds`（効果音）と `Music`（BGM）の欄に AudioClip を入れる。`Volume` は欄ごとの音量（0〜1）。最初は 1 になっている。
3. 各欄がいつ鳴るかは [SPEC.md の「効果音・BGM と演出」](SPEC.md#効果音bgm-と演出) を参照。BGM はループする。
4. 実際の音量は「欄の Volume × 設定画面の Music / Sound」。

### 用意してある音

`Assets/MarkSlash/Audio/` の音は、すべて `tools/sound/make_sounds.py` で合成したもの（シンセ・ノイズ・エンベロープ・フィルター・ディレイ・リバーブを自前のコードで作っている）。外部の素材は使っていないので、権利の表記は要らない。傾向はネオン調のシンセにそろえてある。

- 効果音：`Audio/Sfx/*.wav`（モノラル、44.1 kHz、16 bit）
- BGM：`Audio/Music/*.ogg`（ステレオ、44.1 kHz、Ogg Vorbis 品質 7）。小節の切れ目でループし、最後のサンプルから最初のサンプルへそのままつながる。
- 合計 約 10.4 MB

| ファイル | 入れる欄 | 中身 |
| --- | --- | --- |
| `stroke_start.wav` | Stroke Start | 書き始めの小さな「チッ」 |
| `stroke_loop.wav` | Stroke Loop | 描いている間のかすかなシャー音。2 秒でループする（`AudioSource.loop` を ON にして、指を離したら止める） |
| `recognize_success.wav` | Recognize Success | 上がる 2 音のきらめき |
| `recognize_fail.wav` | Recognize Fail | 下がる 2 回のブザー |
| `defeat_single.wav` | Enemy Defeat | 撃破。鋭いクリック → 落ちるザップ → 低いパンチ → 光の破片のような高い粒 |
| `defeat_multi.wav` | Defeat Multi | 一筆で 2 体以上倒したときの、厚く長い版（Enemy Defeat の代わりに鳴らす） |
| `combo_01.wav` 〜 `combo_08.wav` | Combo（Steps） | コンボの段。C5 D5 E5 G5 A5 C6 D6 E6 と上がる鐘の音（撃破の音に重ねて鳴らす前提で、破裂音は入れていない）。コンボ 2 → `combo_01`、3 → `combo_02`…、9 以上は `combo_08` |
| `armor_break_1.wav` 〜 `_3.wav` | Armor Break（Steps） | 装甲が剥がれる金属音。1 枚目・2 枚目・3 枚目（最後の 1 枚）の順に高く、派手になる。3 枚目は砕け散る音 |
| `damage.wav` | Damage | 被弾。低い衝撃と、歪んで下がるブザー、最初の 0.2 秒はデジタルのノイズ |
| `boss_appear.wav` | Boss Appear | ボスの登場。警報 → うなりが高まる → 2.3 秒で衝撃（約 6 秒） |
| `boss_hit.wav` | Boss Hit | ボスにダメージ。重い金属の打撃 |
| `boss_defeat.wav` | Boss Defeat | ボスの撃破。大爆発と連鎖する小爆発、そのあとに明るい和音が立ち上がる |
| `stage_start.wav` | Stage Start | ステージ開始の合図。上がっていくノイズと、0.9 秒で一撃 |
| `stage_clear.wav` | Stage Clear | クリアのジングル（上がるアルペジオ → 和音） |
| `star_1.wav` 〜 `star_3.wav` | Star（Steps） | 星を 1 つずつ取ったときの音。1 → 3 の順に高く、音が増える |
| `game_over.wav` | Game Over | 下がる短調の音と、止まりかけのテープのように落ちる最後の音 |
| `ui_button.wav` | Button | ボタン（上がるブリップ） |
| `ui_back.wav` | Ui Back | 戻る・閉じるボタン用（下がるブリップ） |
| `transition.wav` | Transition | 画面の切り替え（シュッと上がって消える） |
| `Music/title_bgm.ogg` | Music の Title | 100 BPM、32 小節、76.8 秒。イ短調のゆったりしたシンセウェーブ |
| `Music/stage_bgm.ogg` | Music の Stage | 126 BPM、40 小節、76.2 秒。4 つ打ちのドライブ感。最後の 4 小節は盛り上げて頭に戻る |
| `Music/boss_bgm.ogg` | Music の Boss | 150 BPM、48 小節、76.8 秒。ニ短調（和声的短音階）の速いベースと警報 |

全ての音は `Sounds.asset` の欄に入っていて、[SPEC.md の「効果音・BGM と演出」](SPEC.md#効果音bgm-と演出) の時に鳴る（`Rebuild Scenes` がこの表のとおりに入れる）。段のある欄（Combo・Armor Break・Star）は `Steps` に段ごとの音が並ぶ。

### 音量

| 種類 | 基準 | 測り方 |
| --- | --- | --- |
| 効果音（下以外） | -16 LUFS | 400 ms 窓のラウドネスの最大値（ITU-R BS.1770 の K 特性） |
| 小さくて頻繁な音（`stroke_start`・`ui_button`・`ui_back`・`transition`） | -22 LUFS | 同上 |
| `stroke_loop` | -32 LUFS | 同上（かすかに聞こえる程度） |
| BGM | -20 LUFS | 曲全体の積分ラウドネス |

どのファイルも、サンプルのピークと 4 倍オーバーサンプリングした真のピークが -1 dBFS 以下（クリップしない）。BGM は効果音より小さめにしてあるので、欄の `Volume` は 1 のままでよい。

| ファイル | 長さ (秒) | ピーク (dBFS) | 真のピーク (dBTP) | ラウドネス (LUFS) |
| --- | --- | --- | --- | --- |
| stroke_start | 0.18 | -2.3 | -2.2 | -22.0 |
| stroke_loop | 2.00 | -21.5 | -21.5 | -32.5（積分） |
| recognize_success | 0.80 | -6.9 | -6.8 | -16.0 |
| recognize_fail | 0.29 | -9.2 | -9.2 | -16.0 |
| defeat_single | 0.54 | -3.4 | -2.9 | -16.0 |
| defeat_multi | 0.88 | -2.9 | -2.8 | -16.0 |
| combo_01 〜 08 | 1.04 〜 1.61 | -4.6 〜 -8.8 | -4.6 〜 -8.8 | -16.0 |
| armor_break_1 / 2 / 3 | 1.05 / 1.27 / 1.48 | -5.7 / -7.4 / -8.5 | -5.2 / -6.9 / -8.2 | -16.0 |
| damage | 0.98 | -2.7 | -1.8 | -16.0 |
| boss_appear | 5.96 | -2.2 | -2.1 | -16.0 |
| boss_hit | 1.45 | -5.0 | -5.0 | -16.0 |
| boss_defeat | 4.76 | -4.3 | -4.3 | -16.0 |
| stage_start | 2.79 | -2.5 | -2.4 | -16.0 |
| stage_clear | 4.02 | -6.3 | -6.2 | -16.0 |
| star_1 / 2 / 3 | 1.98 / 2.13 / 2.11 | -7.8 / -6.8 / -7.0 | -7.7 / -5.9 / -6.9 | -16.0 |
| game_over | 4.35 | -4.0 | -4.0 | -16.0 |
| ui_button / ui_back | 0.12 / 0.14 | -4.5 / -4.6 | -4.4 / -4.5 | -22.0 |
| transition | 0.83 | -11.8 | -11.6 | -22.0 |
| title_bgm | 76.80 | -4.8 | -4.8 | -20.0（積分） |
| stage_bgm | 76.19 | -6.5 | -6.5 | -20.0（積分） |
| boss_bgm | 76.80 | -5.8 | -5.2 | -20.0（積分） |

### 取り込みの設定（Unity）

`Rebuild Scenes` が次のとおりに設定する（`NeonAssets.ImportAudio`。テストで確かめている）。

- BGM（`Audio/Music`）：**Load Type** を `Streaming`、**Compression Format** は `Vorbis`（品質 70）。ループは `SoundPlayer` が `loop = true` にする。
- 効果音（`Audio/Sfx`）：**Load Type** は `Decompress On Load`、形式は `ADPCM`（短くてよく鳴るので、鳴らすたびに展開しない）。3.5 秒以上のもの（`boss_appear`・`boss_defeat`・`game_over`・`stage_clear`）は `Compressed In Memory`・`Vorbis`。どれもモノラル。
- 設定を変えると `.meta` が変わるので、音と一緒にコミットする。

### 作り直し方

必要なもの：Python 3、numpy、scipy、ffmpeg（libvorbis 入り）。確かめるスクリプトの画像には matplotlib も使う。

```sh
python3 tools/sound/make_sounds.py                    # 全部を Assets/MarkSlash/Audio に書き出す
python3 tools/sound/make_sounds.py defeat_single      # 名前を指定すると、その音だけ
python3 tools/sound/make_sounds.py --list             # 名前の一覧
python3 tools/sound/check_sounds.py --plots /tmp/sound-plots
```

- 乱数の種は音の名前から決めているので、同じ版の numpy・scipy・ffmpeg なら何度作っても同じファイルになる（ハッシュが一致する）。
- 音を変えるときは `make_sounds.py` の `sfx_…`（効果音）か `song_…`（BGM）の関数を直す。音量の基準はファイル先頭の `SFX_LUFS` などの定数。BGM のテンポと小節数は `MUSIC_TEMPO`（1 拍がちょうど整数サンプルになるテンポにする）。
- `check_sounds.py` は、上の表の数字を出し、次を確かめて、1 つでも外れたら終了コード 1 を返す：クリップしていない／撃破などの音が 10 ms 以内に最大音量の 6 dB 以内に達する（今はどれも 1 ms 未満）／コンボの段の音程が予定どおり上がっていく（±30 セント以内）／BGM の長さが小節の整数倍で、テンポが書いたとおり／ループのつなぎ目の段差が、前後 20 ms のどの段差より小さい／つなぎ目の符号化の誤差が、曲の途中に置いて符号化したときと変わらない。`--plots` を付けると、各音のスペクトログラム、BGM の拍の線を重ねた図、つなぎ目の波形、コンボの音程の図を書き出す。

### 別の音に差し替える

1. 新しいファイルを `Audio/Sfx` か `Audio/Music` に置く（同じ名前で上書きすれば、欄の設定はそのまま使われる）。
2. 違う名前にしたときは、`Data/Sounds.asset` の欄に入れ直す。
3. 音量は、上の表の基準に合わせて書き出すと、ほかの音とそろう。合わせられないときは欄の `Volume` で下げる。

## 演出（Effects）

組み込みの演出（火花、破片、揺れ、ヒットストップなど。[SPEC.md の「見た目」](SPEC.md#見た目)）は `Main` シーンの `Feedback`（`FeedbackDirector`）が出す。`Effects` に入れたプレハブはそれに足して出る。

1. 演出用のプレハブを作る（パーティクルなど）。位置は出す場所が原点になる。
2. `Data/Effects.asset` の欄の `Prefab` に入れ、`Lifetime`（何秒後に消すか）を設定する。
3. 演出は `Main` シーンの `Effects` オブジェクトの子として出し、ステージをやり直すと全て消える。

## アイコンとスプラッシュ

アイコンと起動時のスプラッシュは `Project Settings > Player` で設定する（`Theme` ではない）。今は `Art/Icons/` のネオンのアイコン（暗い藍に、シアンとマゼンタの「M」を一閃が切る）と、MarkSlash のロゴのスプラッシュ（Unity のロゴは出さない。背景は RGB 7, 6, 26）が入っている。`Tools > MarkSlash > Rebuild Scenes`（または `Apply Icons And Splash`）が `Art/Icons/` のファイルから入れ直すので、差し替えるときは同じ名前でファイルを置き換えてから実行する。

### 置き場所

`Assets/MarkSlash/Art/Icons/` にある（`make_art.py icon` で作り直せる）。どれも PNG、透明部分は機種によって黒や白で埋まるので、四角いアイコンは背景まで塗ったものにする。

| ファイル | 大きさ | 使い道 |
| --- | --- | --- |
| `Icon.png` | 1024 × 1024 | 全機種の共通アイコン。iOS の App Store 用（1024）にもなるので、透明部分と角丸は入れない（角は OS が丸める） |
| `IconForeground.png` | 432 × 432 | Android のアダプティブアイコンの前景。大事な絵は中央の直径 264 の円の中に収める（外側は機種によって切れる） |
| `IconBackground.png` | 432 × 432 | Android のアダプティブアイコンの背景（不透明） |
| `Splash.png` | 1486 × 310 | スプラッシュのロゴ（背景は透明） |

画像の Inspector では **Texture Type** を `Default`（アイコン）または `Sprite (2D and UI)`（スプラッシュのロゴ）にし、**Compression** を `None` にして Apply する。

### 手で入れるとき

`Apply Icons And Splash` が次のとおりに入れる。手で入れる手順は以下。

#### アイコン

1. `Project Settings > Player` を開き、上の **Default Icon** に `Icon.png` を入れる。iOS・macOS・Windows はこれから全ての大きさが作られる。
2. Android のタブ（ロボットの印）> **Icon** の **Adaptive** を開き、各大きさの欄の **Background** に `IconBackground.png`、**Foreground** に `IconForeground.png` を入れる（いちばん上の欄だけ入れれば、空の欄には縮小したものが使われる）。**Round** と **Legacy** は `Icon.png` でよい。
3. iOS のタブ > **Icon** の **App Store**（1024）に `Icon.png` が入っているか確かめる（Default Icon から入らないときは手で入れる）。

#### スプラッシュ

1. `Project Settings > Player > Splash Image`。
2. **Show Unity Logo** を OFF にすると Unity のロゴを出さない（Unity 6 では Personal でも OFF にできる）。スプラッシュ自体を出さないなら **Show Splash Screen** を OFF。
3. 自分のロゴを出すときは **Logos** の `+` で `Splash.png` を足し、**Background Color**（または **Background Image**）を決める。

設定を変えたら `ProjectSettings/ProjectSettings.asset` が変わるので、画像と一緒にコミットする。`Apply Player Settings` とビルド用スクリプトはアイコンとスプラッシュを触らない。手で別の画像を入れたときは、`Rebuild Scenes` を実行すると `Art/Icons/` のものに戻るので注意する。

## 確かめ方

- エディタで `Title` シーンを開いて再生する。
- 保存データを消して初回起動に戻すには、`Application.persistentDataPath`（macOS のエディタでは `~/Library/Application Support/HarryNox/MarkSlash/` など。機種ごとの場所は [BUILD.md の「保存先」](BUILD.md#保存先applicationpersistentdatapath)。`Debug.Log(Application.persistentDataPath)` で確認できる）の `progress.json` と `progress.json.bak` を消す。
