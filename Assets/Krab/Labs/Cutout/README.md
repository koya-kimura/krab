# Cutout

シーンに置いたメッシュをライトとフォグ付きで描き、背景を透明にしたテクスチャ（切り抜き素材）をリアルタイムに作る試作です。できた素材を、明るいグレーの地にコラージュのように散らして見せます。人や果物の切り抜き写真が回転・反転して浮かぶような絵を、写真なしでその場で作るのが目的です。

状態：**試作中**。切り抜きの縁は、MSAAで少しにじむ程度でよいとしています（きっちりしたマスクではありません）。

## 試す

1. `Samples/Cutout.unity` を開いてPlayする。7つの被写体（人形4体・リンゴ・ドーナツ・ヒツジ）が、ゆっくり回りながらコラージュに貼られる。
2. `D` キーで設定UIを開き、`Labs` タブの `Cutout Studio` と `Cutout Collage` を開く。

### Cutout Studio（素材を作る側）

| 項目 | 内容 |
| --- | --- |
| Resolution (px) | 1つの切り抜きの解像度（正方形）。変えるとテクスチャを作り直す |
| Spin (deg / beat) | 被写体が回る速さ。BPMに同期する。被写体ごとの倍率は `CutoutSubject` の `Spin` |
| Camera Pitch | 被写体を見下ろす角度（全員共通） |
| Light | キーライトの向き・強さ・色、影の濃さ、環境光の色 |
| Fog | オンオフ、色、Near / Far。距離は被写体の半径を単位にした、被写体の手前からの距離（2で被写体の奥） |

### Cutout Collage（並べる側）

| 項目 | 内容 |
| --- | --- |
| Background / Background Color | 地の色。切ると後ろのレイヤーが見える |
| Layout | 枚数、大きさ（画面の高さに対する割合）とばらつき、回し方（0：まっすぐ、1：90°単位、2：自由）と回す割合、ゆらぎ、左右反転の割合、Seed・Shuffle、Reseed Beats（N拍ごとに並べ直す）、Drift（ゆっくり漂う） |
| Edge | 縁取り（紙の白い縁）の太さと色、ドロップシャドウのずれ・向き・ぼかし・濃さ。初期値はどちらもオフ |

設定はPrefsGUIに保存されます（`⌘S`）。

## 被写体を足す

- `Cutout Studio` の子にGameObjectを作り、`CutoutSubject` を付ける。その下のメッシュ（MeshRenderer）がまとめて1枚の切り抜きになる。
- Playの開始時に、メッシュ全体を囲む球を測り、その球が画面に収まるようにカメラを置く。被写体はこの球の中心で回る。
- 被写体どうしは100以上離して置く。カメラのNear / Farを被写体の球にぴったり合わせているので、隣の被写体は写らない。
- `Cutout Studio` は出力カメラの視界の外（y = -1000）に置いてある。マテリアルはURPのLitなど普通のものでよい。

## 作り

- `Scripts/CutoutSubject.cs`：被写体の印。囲む球を測り、その中心で回る。
- `Scripts/CutoutStudio.cs`：被写体ごとにカメラとRenderTexture（sRGB・MSAA 4・透明でクリア）を作り、毎フレーム描く。Post-processingを切ってアルファを残す。ライト・環境光・フォグを設定から反映する。`Textures` で他の仕組みからも素材を使える。
  - フォグはURPの標準（Linear）で、全体で1つの設定なので、カメラごとに `beginCameraRendering` で被写体の距離に合わせて入れ、`endCameraRendering` で元に戻す。
- `Scripts/CutoutCollageLayout.cs`：Seedから、なるべく重ならない位置（best-candidate sampling）・大きさ・回転・反転を決める。大きいものほど奥に貼る。
- `Scripts/CutoutCollage.cs` / `Shaders/CutoutCollage.shader`：Overlay Cameraに、地の四角形と切り抜きの四角形を貼る順に描く。縁取りと影は切り抜きのアルファから作る。
- `Editor/CutoutSceneSetup.cs`：メニュー `Krab/Labs/Cutout/Create Sample Scene` で検証Sceneを作る。被写体はUnityのプリミティブで組む（`Editor/CutoutSampleSubjects.cs`）。マテリアルとトーラスのメッシュは `Materials/` に保存する。

## 分かったこと・次に試すこと

- （使ってみた感想をここに書く）
- 被写体の数だけカメラが描くので、増やすと重くなる。多くするなら、1枚のアトラスにまとめて描くなどが要る。
- 被写体の正方形の枠に合わせるので、細長いものは小さめに写る。
