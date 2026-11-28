# p5.Unite描画Adapter

## データと責務

`HierarchyEvaluator.Evaluate(now, context)` → `IReadOnlyList<DrawItem>` → `UniteShapeAdapter.Draw` → `TargetCameraCanvas` → 指定CameraのRenderTexture。

Coreは階層・Parameter・行列合成を評価する。`DrawItem` は種類、ローカルGeometry、色、Opacity、Stroke、WorldTransformの不変スナップショットで、`ShapeDefinition` を公開しない。AdapterはDefinitionを参照せず、Coreへ描画都合のClampを戻さない。

`Krab.ShapeSynth.Unity` asmdefはCoreとUnite.Runtimeだけを参照する（`Runtime/Unity/Rendering/`）。

## APIと座標

- `UniteShapeAdapter.Draw(UCanvas canvas, IReadOnlyList<DrawItem> items, float width, float height, bool invertTargetY = false)`：リスト順に描画命令を発行する。毎フレーム呼ぶ。
- `CreateTargetMatrix(Affine2D transform, float width, float height, bool invertTargetY = false)`：中心への平行移動と出力Y反転を含む行列。親子合成済み行列を再分解せずそのまま適用する（`ApplyMatrix(a,b,c,d,e,f)`）。
- `TargetCameraCanvas.Initialize(Camera camera)` / `EnsureInitialized()`：`CreateCanvas(ScreenOverlay, targetCamera: camera)` でコンテキストを作る。

Coreの原点はCanvas中央、X右 / Y上、角度は度。Adapterはラジアン変換やTRS再分解をしない。非等方Scale・反転・親子合成で生じるshearも行列のまま維持する。Circle / Rectangleは中心基準で、Polygonの頂点は呼出側が指定したローカル原点からの座標（自動でbounds中央へ寄せない）。RectMode / EllipseModeはCenter、PolygonはBeginShape / Vertex / EndShape(Close)。

幅・高さは毎フレーム対象Cameraの `pixelWidth` / `pixelHeight` から取り、同じ値を `ReferenceContext` とAdapterへ渡す。`UCanvas.Width/Height` は最後に描画したCameraを参照するので使わない。Camera → RT → Previewの経路では正の画面Yが下に見えるため、`ShapeSynthController` の `Invert Target Y`（既定true）で合わせる。別の出力ではこの設定を調整する。反転はCoreの行列へ書き戻さない。

## 描画の制約

- 非正のCircle Diameter、Rectangle Width / Heightは描画を省略する。Stroke Widthが0以下ならStrokeを描かない。Opacity × Color Alphaは描画時に0〜1へClampする（Coreの値は変えない）。
- 有限floatへ変換できない行列・色・頂点は例外にし、黙って0へ置き換えない。Polygonは頂点を検証してからBeginShapeする。最低3頂点。自己交差・退化Polygonの補修、穴、複数輪郭は未対応（単純Polygonを使う）。
- Fill / Stroke（HSB色とWidth）をp5.Uniteの公開APIで描く。Circle / Rectangleはローカル線幅を行列で変形する。Polygonは画面上の線分へ展開されるので、面積Scaleの平方根で幅を換算する（等方Scaleでは一致、非等方・shearでは近似）。
- Push / Popをtry/finallyで対にし、外部の描画スタイルと行列を復元する。Groupの子を深さ優先で列挙した順に描く。p5.Uniteはpremultiplied alphaとsubmission順のsort distanceを使い、Overlayでは深度テスト・書込をしない。同一Canvas内の順序を契約とし、複数Canvas間の重なり順は契約しない。独立したZ-indexは持たない。

## 1つのCameraだけに描く

p5.Unite 0.2系の `UCanvas` は `SetCamera` / `CreateCanvas(targetCamera)` で1つのCameraだけに描く。`TargetCameraCanvas` はこの公開APIを使う薄い派生クラスで、UCanvasのライフサイクルをそのまま使う。0.2系のUCanvasはEditorでScene Viewにフォーカスすると描画先をScene View Cameraへ切り替えるので、シリアライズ専用の `_drawInSceneView` を `JsonUtility.FromJsonOverwrite` でfalseにして出力RTが変わらないようにしている。パッケージを更新するときはこのフィールド名と複数Cameraでの描画を再確認する（reflectionやPackageCacheの編集はしない）。

`OutputTextureProvider`（Common）がRTの生成・再生成・解放を所有し、PreviewとSyphonはTextureChanged経由で同じTextureを参照する。ShapeSynth専用の出力Managerは作らない。

## Play中のスクリプト再読み込み

UCanvasは、スクリプトの再読み込み直前（Play中も含む）に描画コンテキストを破棄し、再読み込み後にAwakeは再実行されない。そのため `TargetCameraCanvas` は初期化済みフラグを `[NonSerialized]` で持ち、再読み込みでコンテキストと一緒にリセットする。描く側（`ShapeSynthController` と各Sampleの `Update`）は描画前に `EnsureInitialized()` を呼び、同じCameraでCanvasを作り直す。

## 未確認

Syphon / Spoutの受信側で映像が届くこと、最終的な映像の見た目はユーザーが確認する。数値テストとCamera送信の確認はこれを代替しない。
