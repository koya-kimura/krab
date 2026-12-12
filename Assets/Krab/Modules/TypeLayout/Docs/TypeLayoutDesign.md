# TypeLayout：設計

映像の上に重ねる文字（画面端に沿う文字列、列に揃えた文字グリッド、円周上の文字など）を、ずれなく配置するためのレイヤー。ShapeSynthと同様に、将来のパッケージ化を見越して層を分ける。写真の切り抜きは [ImageLayer](../../ImageLayer/README.md) が受け持つ。レイヤーの表示・重なり順は [LayerMixer](../../../Common/Docs/LayerMixer.md)。

## 構成

```text
Assets/Krab/Modules/TypeLayout/
  Runtime/Core/         Krab.TypeLayout.Core（noEngineReferences）配置計算のみ
  Runtime/Unity/        Krab.TypeLayout.Unity：Core + Unite.Runtime + Unite.Text
  Runtime/Performance/  Krab.TypeLayout.Performance：演奏用コンポーネントとパターン（Common のBPM・DI・UI・Prefsと接続）
  Samples/              検証Sceneとデモ（Krab.TypeLayout.Samples / .Samples.Editor）
  Tests/Editor/         CoreのEditModeテスト
Assets/StreamingAssets/Krab/TypeLayout/Fonts/  Jost / Inter Display Bold / Archivo Expanded（SIL OFL 1.1、ライセンス同梱）
```

CoreとUnityの層は `Krab.Common` やShapeSynthを参照しない。BPM・DI・設定UI（`ISettingsTarget`）・Prefsとの接続は `Runtime/Performance` とSamplesに置く。描画はp5.Unite 0.2.1とText 0.2.0を使う（`Packages/manifest.json`）。

## 座標と単位

- 出力ピクセル、左上原点、X右・Y下。p5.Unite TextのScreenモードと同じ向き。
- 角度は度。0が右向き、正の値は画面上で時計回り。90度の倍数ではcos/sinを厳密値にし、軸に沿った配置が整数座標から動かないようにする。
- 長さの指定は基準解像度（高さ1080）のピクセルで書き、`LayoutFrame.Unit`（出力の高さ÷基準高さ）を掛ける。アスペクト比が変わると横の余白だけが変わる。
- パスは弧長でパラメータ化する（`ILayoutPath.Sample(distance)`）。閉じたパスは距離を周回させ、開いたパスは端の方向へ直線で延長する。角はそこから始まる辺に属する。

## Core API

1. 配置先を作る：`LayoutFrame.SafeArea(margin)` → `Rect2`。`LinePath.AlongEdge(rect, edge)`、`ArcPath.Circle(center, radius)`、`RectPerimeterPath(rect, cornerGap)`、`PolylinePath`、`GridDistributor.Distribute(rect, columns, rows)`。`cornerGap` は各辺を角の手前で止め、2辺の文字帯が角で重ならないようにする。
2. 文字の位置を決める（どちらか）：
   - スロット方式：`SlotDistributor.Distribute(path, count, SlotSpacing)` で等間隔に1文字ずつ配置する。`Ends` は開いたパスの両端に最初と最後の文字を置く。`Cells` はパスを等分したセルの中央に置く。閉じたパスでは継ぎ目に文字が重ならない。
   - 流し込み方式：`FlowDistributor.Flow(path, advances, FlowOptions, results)` で、各文字の送り幅で並べる。`Justify` は開いたパスの両端に箱を接し、閉じたパスでは継ぎ目の間隔をほかの字間と同じにする。`FlowFill.WholeText` は文字列を丸ごと繰り返し、ループの継ぎ目でも単語が切れない。`InkFlush` は最初と最後の字形（送り幅の箱ではなく描かれた形）をパスの端に合わせる。開いたパスから字形がはみ出す文字は、既定で除く（`KeepOverflow`）。字間カーニングは適用しない。
3. 描画位置にする：`GlyphPlacer.Place(slot, cluster, metrics, PlacementOptions)` → `GlyphPlacement`（ペン原点・回転・サイズ）。描画側は原点へ移動・回転し、左・ベースライン揃えで1文字ずつ描くだけでよい。
   - 横の基準：`AdvanceCenter`（送り幅の中央）／`InkCenter`（字形の中央）。
   - 縦の基準：`Baseline`（下の辺に載せる）／`CapTop`（上の辺から大文字を吊るす）／`EmBottom`（ディセンダーを下の辺に載せる）／`EmCenter`／`CapCenter`（既定。行内でベースラインを共有したまま、大文字の中心を揃える）／`InkCenter`（字ごとに中心を揃える。ベースラインは揃わない）。
   - 回転：`FollowPath`（パスの向き）／`Upright`。`RotationOffsetDegrees` で各字を基準点まわりに回す。
   - `IGlyphMetrics` はサイズ1の値を返す。描画Adapterがフォントから実測し、テストでは固定値（`FakeMetrics`）を使う。

### ロゴ（文字の代わりに画像を並べる）

- `LogoWords.Apply(text, LogoMode)`：`Logo` は1語（空白で区切った並び）をロゴの1文字 `LogoWords.Token`（私用領域 U+E000、1クラスタ）に置き換え、`Mix` は語を全部残し、1語ずつ後ろにロゴを1つ足す（間に空白1つ）。空白は残す。パターンが文字を分ける前の文字列に掛けるので、空白を除いて1文字ずつ使うパターンでも1語が1ロゴになる。
- `LogoGlyphMetrics`：フォントの `IGlyphMetrics` を包み、Token だけを正方形として測る。辺は大文字の高さ×`Scale`、中心は大文字の高さの真ん中、左右に辺の `Gap`（0.3）ずつ空きを足す。文字どうしの間隔はフォントのまま、ロゴのところだけ間が広がる。ロゴは文字より背が高いので、行間の狭い配置では上下の行と重なりうる。

### 動き

- `TextPicker.Random(clusters, count, seed, step, results)`：(seed, スロット, ステップ) のハッシュ（SplitMix64）で各スロットの文字を選ぶ。同じ入力なら環境によらず同じ結果になり、スロットの結果は後続のスロット数に依存しない。ステップを変えると全スロットを選び直す。
- `BeatSteps.Step(beats, beatsPerStep)`：拍の境界ちょうどで切り替わるステップ番号。`BeatSteps.Scroll(beats, pixelsPerBeat)`：拍あたりの速さによるスクロール量。
- `FlowOptions.Offset`：閉じたパスでは周回する。開いたパスで繰り返し（`FlowFill.Glyphs` / `WholeText`）を使う場合は、1回分の周期で折り返す。前後に1回分ずつ足して両端に隙間が出ないようにし、パスからはみ出した文字はクリップで除く。
- 時計は `IBPMManager.Beat`（累積の拍数）。拍ごとのステップは見た目の切り替えだけに使い、Voiceの寿命のような予約タイミングは扱わない。

## Unity層

- `TypeLayoutCanvas`：1つのCameraへ描くUCanvas（ScreenOverlay、Y下）。Editorでは、Scene Viewにフォーカスすると描画先がScene View Cameraへ切り替わり出力が変わるため、シリアライズ専用の `_drawInSceneView` をfalseにする。UCanvasのライフサイクル（`LateUpdate` でText拡張のアトラス更新を発行する）は置き換えない。置き換えるとTextが動かない。
- `TypeLayoutFont`：ファイル名で指定したフォントを `StreamingAssets/Private/TypeLayout/Fonts`（有料フォントなど、Git対象外）→ `Krab/TypeLayout/Fonts` の順に探し、Awakeで同期読み込みし、OnDestroyでアトラスを解放する。見つからなければ同梱のJostを使う。`Select` で別のファイルへ切り替え（古いフォントは破棄）、`ListFonts` で両フォルダのフォント名を列挙する。`TypeLayoutPerformance` はDisplayタブのFontで選んだ名前をPrefsに保存し、次のUpdateで切り替えて `TypeLayoutDrawer` を作り直す。デスクトップ向け（Android/WebGLでは非同期読み込みが必要）。
- `UniteGlyphMetrics`：`IGlyphMetrics` の実装。1文字ごとに一度だけ実測してキャッシュする。単一文字の送り幅はフォントの値を直接読む（行幅の計測では末尾の空白が除かれるため）。字形の範囲は `TextBounds`、キャップハイトは "H" の字形の上端で測る。
- `UniteTextRenderer`：`GlyphPlacement` ごとに Push → Translate → Rotate → 左・ベースライン揃えで描画 → Pop。
- `TypeLayoutImageRenderer`：p5.Uniteは画像を描けないため、Cameraのニアクリップの少し奥に四角を置き、`Graphics.RenderMesh`（Canvasと同じレイヤー、`Resources/TypeLayoutImage.shader`）で描く。位置は出力のピクセル（Y下）、回転は字形と同じ向き。`TypeLayoutDrawer` は配置のうち Token をこれで `Logo` の画像として描き、残りを文字として描く。`DrawImage(texture, rect, color)` はパターンが自分で置く画像用。
- `UniteGuideRenderer`：矩形・パス・基準点のガイド線（検証用）。`TypeLayoutDrawer` はCoreの配置を実行して1つのフォントで描く（バッファと計測キャッシュを再利用）。
- 各レイヤーは自分のCamera（Overlay）に描く。同じCameraに複数のCanvasを載せると前後が決まらないため（[ImageLayerDesign.md](../../ImageLayer/Docs/ImageLayerDesign.md) の「レイヤーごとにCameraを分ける」）。

## 演奏用コンポーネント

`Samples/TypeLayoutPerformance.unity` を開いてPlayする。設定UIの「TypeLayout」タブ → Performance → Type Layout から操作し、Saveボタン（⌘S）でPrefsに保存する。

配置と動きはパターンごとにコードで書く（`Runtime/Performance/Patterns/`、17種類）。UIから変えられるのは各パターンのON/OFFとパラメータ（文字列・サイズ・速さなど）だけで、配置そのものは変えない。`TypeLayoutPerformance.Logo`（公演が渡す画像）があるとき、`LogoMode`（Prefs `TypeLayout Logo Mode`：文字・ロゴ・混ぜる）と `LogoSize`（`TypeLayout Logo Size`、1〜6、初期3.5）で、各パターンの `context.Text(...)` の語をロゴに置き換える（`context.TextByLetter(...)` は1文字ずつ。Dialが使う）。ロゴの大きさはパターンごとに `TypePattern.LogoScale(size)`（Big Letterは2倍、2以上）で決め、描く前に `FitLogo(context, size, room)` で行・列・隣との間隔の0.85に収める。Letter Gridはロゴの辺の1.6倍を升目の最小として行を減らし、Orbitは内の輪をロゴの辺の1.3倍内側に置く。流れるパターンは `Overhang(context, size)` でロゴの幅の分も画面の外へ伸ばす。`TypePattern.TakesLogo` をfalseにしたパターン（公演のCreditsなど）は置き換えない。新しいパターンは `TypePattern` を継承し、`CreateParameters()` と `DrawPattern()` を書いて `TypeLayoutPerformance` の一覧に加える。速さはすべて拍基準で、BPM（`Common/Runtime/Timing`）に同期する。

| パターン | 配置と動き | パラメータ |
|---|---|---|
| Frame Loop（既定でON） | セーフエリアの外周を繰り返し文字が内側に吊られて回る。角は空ける | Text, Size, Speed |
| Corners | セーフエリアの四隅に字形を揃えたラベル | 4か所の文字列, Size |
| Ticker | 横の帯が交互の向きに流れる | Text, Size, Rows, Speed |
| Columns | 縦の列が列ごとに異なる速さで落ちる | Text, Size, Columns, Speed |
| Cross | 中心を通る縦横に単語を均等配置。中心の文字を共有し、ステップごとに1文字ずれる | Text, Size, Beats Per Step |
| Wave | 中央を進む正弦波に沿った文字列（`PolylinePath`） | Text, Size, Amplitude, Wavelength, Cycles Per Beat |
| Orbit | 中心の二重リングが逆向きに回る。外は外向き、内は内向き | Outer/Inner Text, Size, Radius, Speed |
| Letter Grid | 出力の縦横比に合わせたグリッドに1文字ずつ。拍でランダムに入れ替わる | Letters, Size, Rows, Beats Per Change, Seed |
| Spiral | 中心から外へほどける渦巻き（`PolylinePath`）に沿って外向きに流れる | Text, Size, Turns, Speed |
| Diagonal | 画面全体を横切る平行な斜めの帯。交互の向きに流れる。帯は画面の矩形で切り取る | Text, Size, Lines, Angle, Speed |
| Zigzag | 中央を横切るジグザグに沿って流れる。歯の頂点で向きが急に変わる | Text, Size, Teeth, Height, Speed |
| Big Letter | 中央に1文字を大きく表示し、字形の中心を画面中心に合わせる。ステップごとに次の文字 | Text, Size, Beats Per Step |
| Radial | 中心から放射状に外向きに読むスポーク。ゆっくり回転する | Text, Size, Spokes, Inner Radius, Degrees Per Beat |
| Dial | 円周上に等間隔の正立した文字（時計の文字盤）。ステップごとに1つずつ回る | Text, Size, Radius, Beats Per Step |
| Scatter | 単語を4×8のセルへ重複なくランダムに置く（正立か逆さ）。拍で選び直す | Text (entries split by \|), Size, Count, Beats Per Change, Seed |
| Tunnel | セーフエリア内の入れ子の矩形。隣の輪と逆向きに回る | Text, Size, Rings, Gap, Speed |
| Flicker | 複数行（`\|` 区切り）のブロックを散らし、各ブロックが1文字ずつ現れ・保持し・先頭から消える。ブロックごとの開始のずれは `Rhythm.GetPhase`（`Common/Runtime/Utils`）にseed付きオフセットを足して作る。単語の背景色は `Rhythm.GetIndex` のステップごとにランダムに切り替わる。背景は5段階のグレー、文字色はグレースケール（明るい背景では黒、暗い背景では白）。周期が変わったブロックだけ位置を選び直し、他のブロックと重ならない場所をseed付きで探す（`FlickerPlacer`）。空きがなければその周期は表示しない | Text (lines split by \|), Size, Blocks, Beats Per Cycle, Hold, Flicker Beats, Highlight Chance, Seed |

### UI

「Patterns」「Words」「Display」の3タブ。

- Patterns：All Off、ON数の表示、パターンごとに1行（ON/OFFのトグルとEditボタン）。Editで、そのパターン専用の小ウインドウ（説明、Enabled、パラメータ、警告）が開く。値が範囲外で描画できないときはEditボタンが「Edit !」になる。範囲外の値でレイアウトが作れない場合は、そのパターンだけ描画を省き、ウインドウ内に警告を出す。
- Words：表示する言葉の一括編集（次節）。
- Display：Color、Safe Area Margin、Guides（水色＝セーフエリア、黄＝パス、マゼンタ＝文字の基準点）。

### Words（表示する文字列の一括編集）

各パターンの文字列はテンプレートで、`{main}` などの記号をWordsタブの値に置き換えて表示する。パターン側の文字列を直接書き換えれば、そのパターンだけ固定の文字にもできる。

| 記号 | 値 |
|---|---|
| `{main}` / `{sub}` | 単語リストからMain・Subに選んだ単語（既定：KIMURA / Middle Model） |
| `{word1}` `{word2}` … | リストの番号の単語 |
| `{words}` / `{list}` | 全単語を空白区切り / `\|` 区切り（Scatterは `\|` で項目に分ける） |
| `{event}` | イベント名 |
| `{time}` / `{date}` | 現在時刻と日付。書式は .NET の日時書式（既定 `HH:mm:ss` / `yyyy.MM.dd`）。不正な書式は既定の書式で表示し、警告を出す |
| `{bpm}` `{bar}` `{beat}` `{position}` | テンポ、4/4での小節・拍、`小節.拍` |

`:upper` / `:lower` を付けると大文字・小文字にする（例 `{main:upper}`）。知らない記号は書いたまま表示する。展開処理はCoreの `TextTemplate`、値の管理は `TypeWords`。値が変わったフレームだけ結果を作り直し、変わらない文字列は同じインスタンスを返して描画側の計測キャッシュを保つ。

| パターン | 既定のテンプレート |
|---|---|
| Frame Loop, Columns, Letter Grid, Tunnel | `{main}` |
| Cross, Diagonal, Big Letter, Radial | `{main:upper}` |
| Orbit | 外 `{sub} ` / 内 `{main} ` |
| Ticker | `{sub:upper} ` |
| Wave, Spiral, Zigzag | `{sub} ` |
| Corners | `{event}` / `{time}` / `{date}` / `{bpm} BPM  {position}` |
| Scatter | `{list:upper}` |
| Dial | `0123456789AB` |
| Flicker | `{main:upper} * {sub:upper}\|{bpm} BPM * {time}\|{date}` |

## 未対応・未確認

- UI操作のMIDI割り当て（ImageLayerのDeckのようなラジオ・ボタン）は未実装。
- Wordsタブの実操作、出力解像度・アスペクト比を変えたときの見た目、Syphonでの受信は未確認。
