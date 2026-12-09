# SplitMatte

画面を単色の側と写真の側に分け、写真から切り抜いた被写体を単色の側にも同じ位置で描きます。被写体だけが境界線をまたいで、つながって見えます。

## 試す

1. `Samples/SplitMatte.unity` を開いてPlayする。
2. `D` キーで設定UIを開き、`Labs` タブの `Split Matte` を開く。

| 項目 | 内容 |
| --- | --- |
| Solid Color | 単色の側の色 |
| Split Position / Angle | 境界線の位置（画面の幅に対する0〜1）と角度。0°で縦の線になり、左右に分かれる |
| Feather (px) | 境界線のぼかし |
| Swap Sides | 単色と写真の左右を入れ替える |
| Sweep Amount / Beats | 境界線をBPMに合わせて往復させる。振れ幅（0で止まる）と、1往復にかかる拍数 |
| Photo Zoom / Pan X / Pan Y | 写真の拡大と位置。被写体が境界線をまたぐように合わせる |
| Subject On Solid Side | 単色の側に被写体を描く（この試作の本体） |
| Silhouette On Photo Side | 写真の側では、被写体を単色のシルエットにする |
| Windows | 窓（円・四角・ひし形）の中だけ、単色と写真を入れ替える。下の表を参照 |

`Windows` の項目：

| 項目 | 内容 |
| --- | --- |
| Count | 窓の数（0〜64、0で窓なし） |
| Shape / Layout | 形（Circle / Square / Diamond）と並べ方（Scatter：ランダム、Grid：格子） |
| Size (px) / Size Jitter | 大きさ（中心から端までのピクセル数）と、そのばらつき |
| Rotation Jitter | 四角・ひし形の傾きのばらつき |
| Spread | 境界線を中心に、窓を置く範囲の幅（画面の幅に対する割合） |
| Seed / Reseed Beats | 配置の乱数。Reseed Beatsを0より大きくすると、その拍数ごとに配置が変わる |
| Drift (px) / Drift Beats | 窓をそれぞれ小さな円を描くように動かす。動く幅と、1周にかかる拍数 |

設定はPrefsGUIに保存されます（`⌘S`）。

## 画像

`Assets/StreamingAssets/Private/Labs/SplitMatte/` に置きます（Git対象外）。なければ `Assets/StreamingAssets/Krab/Labs/SplitMatte/` を探します。ファイル名は `SplitMatteLayer` のInspectorで変えられます。

- `photo.jpg`：写真。画面いっぱいに表示し、はみ出す側を切る（cover）。
- `mask.png`：写真と同じ構図で、被写体以外を透明にした画像。使うのはアルファだけ。縦横比が同じなら、解像度は違ってもかまわない。macOSのプレビューや写真アプリの「背景を削除」で作れる。

## 作り

- `Scripts/SplitMatteLayer.cs`：起動時に画像を読み込み、Overlay Cameraに全画面の四角形を1枚描く。設定UIもここで持つ。
- `Scripts/SplitMatteWindows.cs`：窓の位置・大きさ・傾きを、Seedから毎フレーム計算する。
- `Shaders/SplitMatte.shader`：境界線のどちら側か、マスク、窓から色を決める。窓の中では結果を反転するので、被写体の上の窓は単色になる。
- `Editor/SplitMatteSceneBuilder.cs`：メニュー `Krab/Labs/Split Matte/Create Sample Scene` で検証Sceneを作る。LayerMixerは使わず、このレイヤー1枚だけを載せる。

## 分かったこと・次に試すこと

- （使ってみた感想をここに書く）
- 画面を分けて別々の処理をかける事例は [Docs/VJ/Ideas/Split.md](../../Docs/VJ/Ideas/Split.md) にまとめた。
- 動画や、その場での被写体の切り抜きには対応していない。
