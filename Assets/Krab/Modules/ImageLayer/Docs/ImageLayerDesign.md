# ImageLayer：設計

切り抜き画像（透過PNG）とPNG連番を、背景の図形や文字と重ねて演奏するためのレイヤー。演奏の操作（Deck・Layoutプリセット）は [LayoutPresets.md](LayoutPresets.md)。レイヤーの重なり順と表示は [LayerMixer](../../../Common/Docs/LayerMixer.md)。

## 前提

- p5.Unite 0.2.1は画像描画を持たない。内部のテクスチャ描画はText拡張のグリフ用で公開APIではないため、描画はKrab側で行う。p5.Uniteに `image()` が入ったら、`ImageCanvas` の中身を差し替える。
- 素材は事前に切り抜いた透過PNG。実行時の背景除去はしない。グリーンバック素材は変換時にキーを抜く（後述）。
- GIF・動画はPNG連番に変換して使う。VideoPlayerは必要になってから検討する。
- 素材はStreamingAssetsから実行時に読み込む。公演ごとにUnityのインポートなしで入れ替えられる。
- 座標はTypeLayoutと同じく出力ピクセル、左上原点、X右・Y下。角度は度で時計回り。

## 素材

```text
Assets/StreamingAssets/Krab/ImageLayer/Libraries/
  <ライブラリ>/        読み込みの単位（現在は Sequences）
    animal/            PNGが直接並ぶ：静止画のセット（1枚＝1クリップ）
      01.png 02.png …
    walk/              サブフォルダが並ぶ：連番のセット（サブフォルダ1つ＝1クリップ）
      01/ 001.png … 040.png
```

- フォルダ構成が定義で、枚数やコマ数をコードに書かない。読み込み時に走査し、欠番・サイズ不一致・読み込み失敗は一覧で報告する（以前のVJは件数を直書きしており、ずれるとコマが黙って欠けた）。
- ファイル名・フォルダ名はゼロ詰めにする。読み込み側は自然順（1, 2, 10）でも並べる。セットの種類（静止画か連番）はフォルダの深さだけで決める。
- 静止画は1フレームのクリップとして扱い、描く側は静止画も連番も同じAPIで扱う。
- 名前は準備時に引き、無い名前はそこで例外にする（本番中に綴り違いで落ちないように）。UIはセットを一覧から選び、Prefs・プリセットには名前で保存する。
- PNGはGit LFS（`.gitattributes`）、`.meta` は通常のGit。縮小はしない（最大1920×1088で、1080p出力で画面いっぱいに使える）。
- プリセットは `StreamingAssets/Krab/ImageLayer/Presets/` に置く。ライブラリの外なので、フォルダ＝ライブラリの走査に混ざらない。

### Sequences

| セット | 種類 | クリップ数 × コマ数 | 解像度 |
|---|---|---|---|
| animal / building / human / life / noface | 静止画 | 3 / 2 / 5 / 8 / 4 | 1920×1080 |
| car | 連番 | 1 × 100 | 1280×720 |
| dance | 連番 | 4 × 40 | 1280×720 |
| dothand | 連番 | 3 × 24 | 960×960（アルファは2値） |
| hand | 連番 | 5 × 40 | 01〜02：1280×720、03〜05：1920×1088 |
| step | 連番 | 1 × 40 | 1280×720 |
| walk | 連番 | 4 × 40 | 1280×720 |
| shirt | 連番 | 9 × 60 | 1280×720 |

shirtだけグリーンバック動画からの変換（12fps）。ほかは旧VJ（#マルチネ20）の素材を無変更で並べ替えたもの。

### グリーンバック素材の変換

`Tools~/convert_greenscreen.sh`（`~` 付きのフォルダなのでUnityは取り込まない。ffmpegが必要。元の動画はリポジトリに入れない）で、動画を12fpsの透過PNG連番にする。

```bash
Assets/Krab/Modules/ImageLayer/Tools~/convert_greenscreen.sh <動画のフォルダ> Reports/GreenScreen --preview   # マゼンタ地に合成した確認画像
Assets/Krab/Modules/ImageLayer/Tools~/convert_greenscreen.sh <動画のフォルダ> Assets/StreamingAssets/Krab/ImageLayer/Libraries/Sequences/shirt
```

- 素材ごとの設定（キー色、similarity、blend、despill、追加のフィルター）はスクリプト冒頭の表に書く。キー色は背景の実測値。
- 背景が暗い素材はキー色を暗い緑にする。緑寄りの色の素材はdespillを使わない（青に寄るため）。
- shirtはループ用の素材ではない。継ぎ目の見え方はLoop／PingPongで要確認。

## 設計の判断

### 不透明範囲だけを切り出して持つ

旧VJの素材は全フレームが全画面サイズで、展開すると約3.2GB（RGBA8）になる。実際の絵は全画面の2〜6割程度。クリップごとの外接矩形では1.64GBで、大きく動くクリップ（car）はまったく縮まない。そのため、読み込み時にフレームごとの不透明範囲だけを切り出し（約0.97GB）、DXT5圧縮でさらに約1/4にする。

全画面PNGには「キャンバス上の位置や足元の基準が焼き込まれ、コマ間でぶれない」という利点がある。切り出し後も元のキャンバスサイズと切り出し矩形を持ち、描画時に元の座標へ戻すので、元のPNGをそのまま置いた場合と同じ見た目になる。連番ではクリップの外接矩形も持ち、「絵の範囲に合わせる」配置でコマごとに大きさが揺れないようにする。

### レイヤーごとにCameraを分ける

p5.UniteはCanvasごとに描画のsort distanceを `1000 - 0.01 × 描画順` で振り直す。同じCameraに複数のCanvasや別の描画を載せると距離が重なって前後が決まらず、Render QueueもUCanvasのMaterialが非公開で変えられない。背景（p5.Unite）→画像→前景（p5.Unite）を、1つのCameraに載せると画像が前景を覆い（0/30フレームで正順）、Camera Stackでレイヤーごとにまとめると30/30フレームで正順になった（`Samples/ImageLayerLayerOrder.unity` の `LayerOrderProbe` で出力RTを読み戻して判定）。

そのため、出力Camera（`OutputTextureProvider`）をBaseとし、各レイヤーをOverlay CameraとしてStackに積む。UCanvasは `CreateCanvas(targetCamera)` で各レイヤーのCameraへ描く。Overlay Cameraは出力先RTをBaseから引き継ぐので、Preview・Syphon/Spoutの経路は変わらない。Stackへの挿入・サイズ同期は `OverlayLayerCamera`（`Common/Runtime/Output/Layers/`）が行う。Overlay Cameraは自分のRTを持たず `pixelWidth/Height` がGame Viewのサイズを返すため、出力のRTサイズに揃えている。

### 向き

p5.Uniteのスクリーン描画は出力テクスチャ上で「y=0が上」になる。画像のシェーダーもこれに合わせ、ピクセル座標（Y下）をそのままクリップ座標へ写す（反転しない）。SmokeTestの `Orientation Check` で、背景・画像・前景の目印が同じ左上に重なることを確認できる。

### 色空間

プロジェクトはLinear色空間で、出力RTはsRGB。p5.Uniteは `Fill` / `Stroke` の色をリニアへ変換せずに書き込むため、指定よりも明るく出る（`color.linear` を渡せば指定どおり）。画像のシェーダーは `MaterialPropertyBlock.SetColor` 経由でUnityが変換するので影響しない。TypeLayout・ShapeSynthは見た目を確認のうえ現状のまま。

## 構成

| 層 | 場所 | 内容 |
|---|---|---|
| Core | `Runtime/Core/`（`Krab.ImageLayer.Core`、`noEngineReferences`） | 自然順、セット/クリップ、切り出し→元座標、フィット、コマ選択、プリセット |
| Unity | `Runtime/Unity/`（`Krab.ImageLayer.Unity`） | 走査・非同期読み込み、トリミング、`ImageCanvas`、シェーダー |
| Performance | `Runtime/Performance/`（Assembly-CSharp、namespace `Krab.ImageLayer.Performance`） | 演奏用パターン、Deck、UI、Prefs、BPM |

CoreとUnity層は `Krab.Common`・TypeLayout・ShapeSynthを参照しない。Performance層は、拍のステップ（`BeatSteps`）、乱数（`TextPicker.Hash`）、UIの折り返し（`UiText`）をTypeLayoutから再利用している。

### Core

座標は、元画像では左上原点のピクセル（`PixelRect`、int）、出力では左上原点のピクセル（`DrawRect`、double）。

| 型 | 役割 |
|---|---|
| `NaturalOrder` | 数字の並びを値で比べる（2 < 10）。値が同じならゼロ詰めの多い方を後にして全順序にする |
| `ManifestBuilder.Build(name, relativePaths)` | ライブラリ直下からの相対パス一覧から `LibraryManifest` を作る。走査はUnity層が行い、Coreはパスだけを扱う |
| `LibraryManifest` / `SetManifest` / `ClipManifest` | セット（`SetKind.Stills`／`Sequences`）とクリップ、フレームのパス。`TryGetSet(name)` は大文字小文字を区別する |
| `ManifestIssue` | `Warning`：読み込むが意図と違いそう（PNG以外、置き場所の誤り、番号の欠け・重複）。`Error`：その部分を読み込まない（1つのセットに静止画とクリップが混在） |
| `AlphaBounds.TryFind(rgba32, w, h, rowsBottomUp, out rect, threshold)` | 不透明範囲を探す。Unityの下から上の行順を左上原点へ直す |
| `TrimmedFrame` | 元のキャンバスサイズと切り出し範囲。空なら描画しない |
| `ImagePlacement.Resolve(mode, a, b, c, d)` | p5の `imageMode`（Corner／Center／Corners）で、元キャンバス全体の描画矩形を求める |
| `ImagePlacement.MapContent(canvasRect, frame)` | 元キャンバスを canvasRect に描いたときの、切り出し部分の矩形 |
| `ImagePlacement.Fit(box, srcW, srcH, reference, Contain/Cover, alignX, alignY)` | reference（元キャンバス全体かクリップの外接矩形）を box に収める元キャンバスの矩形。外接矩形を渡すとコマごとに大きさが揺れない |
| `FrameSelector.FromPosition(position, count, wrap)` / `FromProgress(progress, count, wrap)` | コマ番号。`Clamp`／`Loop`／`PingPong`（両端を繰り返さない）。progressは1で1往路。拍に合わせるときは beat × framesPerBeat を位置として渡す |
| `LayoutPreset` / `ImageEntry` / `PatternParameter` / `ParameterValues` / `PresetNaming` | プリセットの定義（[LayoutPresets.md](LayoutPresets.md)） |

### Unity層：読み込み

`ImageLibraryLoader.LoadAsync(libraryName, options, onProgress, cancellationToken)`（`Awaitable`）が `StreamingAssets/Krab/ImageLayer/Libraries/<libraryName>`（非公開のライブラリは `StreamingAssets/Private/ImageLayer/Libraries/<libraryName>`。[PrivateAssets.md](../../../Docs/PrivateAssets.md)）を走査し、`ManifestBuilder` で構成を作り、1フレームずつデコードする。デコードはメインスレッドなので、`FrameBudgetMilliseconds`（既定12ms）を使い切るたびに次のUnityフレームへ譲り、読み込み中も出力は止まらない。

1フレームの処理（`FrameDecoder`）：PNGを読む → 不透明範囲を探す → その範囲だけを4の倍数に揃えたテクスチャへ写す（色はアルファで乗算済みにして、拡大縮小時に透明部分の黒がにじまないようにする）→ 既定でミップマップを作りDXT5に圧縮する。完全に透明なフレームはテクスチャを持たず、描画もしない。圧縮はUIの Compress でON/OFFできる（ライブラリ単位）。

読めないPNGはError、クリップ内でサイズが異なるフレームはWarningとして `ImageLibrary.Issues` に加え、読み込みは続ける。キャンセル時は読み込み済みのテクスチャを破棄する。

| 型 | 役割 |
|---|---|
| `ImageLibrary` | セットの一覧と問題、メモリ量（`TextureBytes`）、読み込み時間。`Get(name)` は無い名前で例外、`TryGet` もある。`Dispose` で全テクスチャを破棄 |
| `ImageSet` | `ClipCount`、添字、`Wrap(index)`（範囲外も折り返すので、カウンターや乱数でそのまま選べる） |
| `ImageClip` | `Frames`、`ContentBounds`（全フレームの外接矩形）、`AtProgress(progress, wrap)`、`AtPosition(position, wrap)` |
| `ImageFrame` | テクスチャ、`TrimmedFrame`、UVの範囲 |

測定値（Editor、Metal、Apple Silicon）：1フレームあたりデコード5〜16ms＋切り出し1〜3ms＋圧縮1〜4ms。Sequencesは12セット、問題0件、テクスチャ約596MB（DXT5＋ミップマップ）、読み込み約21秒。

### Unity層：描画

`ImageCanvas`（p5風）を毎フレームUpdateから呼ぶ。

- 状態：`Push` / `Pop` / `Reset`、`Translate` / `Rotate` / `Scale`、`Mode`（`ImageMode`）、`Tint`、`Duotone(dark, light, amount)`（白黒化して2色を割り当てる）、`Threshold(level, softness)`（Duotoneの2色を明度で切り分ける）。
- 描画：`Image(frame, x, y)`（元のサイズ）、`Image(frame, a, b, c, d)`（Modeに従う矩形に元キャンバス全体を描く）、`ImageFit(clip, frame, a, b, c, d, fit, alignX, alignY)`（クリップの外接矩形を箱に収める）。
- 呼んだ順に重なる。Transparentのソートは描画の境界で決まるため、p5.Uniteと同じく呼び出しごとに少しずつCameraへ近づける。

```csharp
canvas.Mode = ImageMode.Center;
canvas.Push();
canvas.Translate(x, y);
canvas.Scale(1.3f);
canvas.Duotone(dark, light);
canvas.Image(clip.AtProgress(progress), 0, 0);
canvas.Pop();
```

`ImageLayerCanvas`（Cameraに付けるComponent）が `ImageCanvas` を持つ。シェーダー（`Hidden/Krab/ImageLayer/Image`）をシリアライズしてビルドに含める。

## 未対応・未確認

- 起動時に全セットを読む（約21秒）。セット単位の遅延読み込みや、切り出し・圧縮結果のキャッシュは未実装。
- 実行時のクロマキーは未実装（Duotoneと同じシェーダーに後から足せる）。
- DXT5圧縮による画質の劣化は目視未確認。
