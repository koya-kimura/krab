# Shape / Group / Transform / 色

図形の階層と評価の仕様。経路は `GroupDefinition / ShapeDefinition → HierarchyEvaluator → IReadOnlyList<DrawItem> → UniteShapeAdapter`（描画は [描画Adapter](RenderingAdapter.md)）。Coreはp5.Unite・UI・保存に依存せず、Parameter評価は既存の `ParameterEvaluator` を使う。

## Shape / Group

- `ShapeDefinition.Circle(diameter, ...)`：中心(0,0)。Width/HeightはDiameterを参照する。
- `ShapeDefinition.Rectangle(width, height, ...)`：中心(0,0)。
- `ShapeDefinition.Polygon(vertices, ...)`：3点以上の固定ローカル頂点（コピーして保持）。頂点は作者がローカル原点の周囲へ置き、自動で再中心化しない。穴・ベジェ・自己交差は未定。
- `GroupDefinition(transform?, params children)`：Shape/Groupが混在する順序付きの子リスト。Pivotはローカル(0,0)で固定。
- 両Definitionはsealedで不変。同じオブジェクトを複数の親から参照できる（DAG）。永続ID・Unity InstanceIDは使わない。`INodeDefinition` は評価器が扱うこの2つに限る。
- 循環は通常のコンストラクタでは作れない。評価器の構築時に探索パス上の循環を例外にし、別の枝で共有するDAGとは区別する。

## Transform

座標はCanvas中央が原点、X右、Y上。正のRotationは反時計回り。Positionは親Groupのローカル座標。角度はAPI上すべて度。

`TransformDefinition(positionX, positionY, rotationDegrees, scaleX, scaleY, directionDegrees, distance)`（各ParameterDefinition、省略時は 0, 0, 0, 1, 1, 0, 0）。

- `Local = Translation × Rotation × Scale`、`World = ParentWorld × Local`。`Affine2D` はdoubleの2×3行列。
- 非等方・負・ゼロのScaleを許容する。非等方Scaleと子Rotationで生じるshearは行列のまま保持し、分解しない。
- 入力や結果が非有限なら例外。サイズやOpacityへ一律のClampはしない。

### Direction / Distance（動く方向）

平行移動は `Position + Distance × (cos Direction, sin Direction)`。Directionは度で、+Xが0、反時計回りが正。

- Positionは置き場所、Direction / Distanceは動き。DistanceにADSRをBindすると、その方向へ動いて戻る。
- 移動はRotation・Scaleより外側（親側）で効くので、Shape自体は回らない。Distanceが負なら逆方向。Flipは符号を反転する（Distanceに付けると逆方向へ動く）。
- Layoutのコピーでは、Positionと同じくSlot（とFace Outwardの回転）の外側に置く。DirectionにLayoutの角度は足さない。

## アンカー

`ShapeDefinition.WithAnchor(x, y)`：図形の外接範囲のどの点をローカル原点に置くか。各軸 −0.5〜0.5（Y上向き）で、(0,0)が中央、(0,−0.5)が下辺の中点、(0.5,0.5)が右上の角。Positionはその点を置き、RotationとScaleはその点を中心にかかる。範囲はCircle・RectangleならWidth×Height、Polygonなら頂点の外接矩形。

- 描くときだけ `world × Translate(オフセット)` をかける。Shapeは子を持たないので子の座標には影響しない。
- プリセットでは `PresetNode.Anchor`（Center / Bottom / Top / Left / Right / 四隅）。Groupには使えない（Validateで拒否）。例：AnchorをBottomにしてScaleYを0→1に動かすと、下辺を固定して上へ伸びる。

## 色とStroke

FillとStrokeは同じ仕様で、それぞれ別の色を持つ。色は **HSBのParameterだけ** で表す。

| 項目 | 種類 | 評価後 |
| --- | --- | --- |
| Hue | Parameter（deg / turn） | [0, 360) へ折り返す |
| Saturation | Parameter（Ratio） | 0〜1にClamp |
| Brightness | Parameter（Ratio） | 0〜1にClamp |
| Alpha | 固定値 | 最終的な不透明度は Alpha × Opacity（描画時に0〜1へClamp） |

- 3つのParameterは通常のParameterと同じ式で、BindできてRandomとFlipも効く。変換はHSV（=HSB）の標準式（`ColorDefinition.ToHsb` / `FromHsb`）。
- Inspectorのカラーピッカーは3つのBaseを読み書きする入力補助。灰色を選んだときはHueのBaseを、黒を選んだときはSaturationのBaseを変えない。
- `ColorDefinition(hue, saturation, brightness, alpha)`：省略時は白。`ColorDefinition.Constant(RgbaColor)` は元のRGBAをそのまま返し、HSBの往復誤差を出さない。`ShapeDefinition.StrokeColor` を省略するとFillと同じ色を使う。
- Stroke Widthも `ShapeDefinition.StrokeWidth`（Parameter、省略時1）としてBindできる。値はShapeのローカル座標での太さ。Coreは値をClampせず、描画Adapterが0以下ならStrokeを描かない。
- `ShapeStyle` はFill / StrokeのON・OFFだけを持つ。`DrawItem.FillColor` / `StrokeColor` / `StrokeWidth` に評価済みの値が入る。
- 保存データ（`PresetNode`）：`FillHue` / `FillSaturation` / `FillBrightness` / `FillAlpha`、`StrokeWidth`、`StrokeHue` / `StrokeSaturation` / `StrokeBrightness` / `StrokeAlpha`。

## 評価とDrawItem

`HierarchyEvaluator(groupDefinition, modulators, seed)` は階層の**出現箇所ごと**にParameterEvaluatorを作る。同じDefinitionを複数箇所へ置いても親行列を取り違えるキャッシュは持たない。Modulatorは既存のスロットを解決するだけで、生成も所有もしない。

`Evaluate(nowSeconds, context)` は深さ優先の子順でShapeを並べた読み取り専用スナップショットを返す。`DrawItem` は種類、WorldTransform、評価済みのサイズ・Opacity・色・Stroke、固定の頂点を持つ。Geometryはローカルのままで、AdapterがWorldTransformを一度だけ適用する。返したDrawItemは後続の評価で変わらない。

別々の評価器に別のModulator一覧を渡せば、ADSRのRelease状態などは独立する。評価のたびにDrawItemを確保する（バッファの再利用は未対応）。

## 未決

- Definitionの永続的な識別・複製と参照のリマップ。現状は不変オブジェクトの参照と子順だけを使う。
- Definitionは不変なので、編集を既存Voiceへ反映する仕様はない（生成時のスナップショット）。
