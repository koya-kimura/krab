# Labs

使い心地を試すための試作モジュールの置き場所です。触って良ければ `Modules/` へ移して本番用に整え、合わなければ削除します。

## Modulesとの違い

| | `Labs/<名前>/` | `Modules/<名前>/` |
| --- | --- | --- |
| 目的 | 見た目・操作感を早く試す | 公演で使う |
| 構成 | `Scripts/`・`Shaders/`・`Editor/`・`Samples/`・`README.md` など必要なものだけ | `Runtime/Core`・`Unity`・`Performance`、`Tests/`、`Docs/` |
| asmdef・テスト | なくて良い（Assembly-CSharp） | Coreは `noEngineReferences`、Coreの単体テストを必須にする |
| namespace | `Krab.Labs.<名前>` | `Krab.<名前>.*` |
| 参照 | Common・Modulesを使って良い | Labsを参照しない |

- `Shows/` の本番Sceneは、Labsのものを使わない。使いたくなったら `Modules/` へ移す。
- 各試作の `README.md` には、何を試すのか、検証Sceneと操作方法、分かったことを書く。
- 素材は `Assets/StreamingAssets/Krab/Labs/<名前>/`（公開）か `Assets/StreamingAssets/Private/Labs/<名前>/`（非公開）に置く（[PrivateAssets.md](../Docs/PrivateAssets.md)）。

## Modulesへ移すとき

1. 目的と仕様を `Docs/` にまとめ、`Runtime/Core`・`Unity`・`Performance` に分ける。.metaごと移動して、GUIDの参照を保つ。
2. Coreを作り、テストを書く。namespaceを `Krab.<名前>.*` に変える。
3. 素材の置き場所を `StreamingAssets/Krab/<名前>/` に移す。
4. 必要なら、LayerMixerにレイヤーとして登録する。

## 今の試作

| 名前 | 内容 | 状態 |
| --- | --- | --- |
| [SplitMatte](SplitMatte/README.md) | 画面を単色と写真に分け、切り抜いた被写体に境界線をまたがせる | 試作中 |
| [VideoPlayback](VideoPlayback/README.md) | HAP動画をKlakHapで再生する。BPM同期、速度、逆再生、頭出し、透過 | 試作中 |
| [Storefront](Storefront/README.md) | ECサイトの商品一覧のようなカードがBPMで上へ流れる。セール・カート・品切れなどをパッドで入れる | 試作中 |
| [TimeSlice](TimeSlice/README.md) | 同じ場所の時刻違いの画像を帯ごとにずらして再生する。オフセットのパターン（グラデーション・奇数偶数・左右対称・ランダム）を叩いて変える | 試作中 |
| [Arbor](Arbor/README.md) | L-systemの木（枝のメッシュと葉の板）を森に並べ、道・動物・風・草・霧・光の筋・光るチリ・被写界深度・カラーグレーディング・ポストエフェクトの中をCinemachineのカメラで抜ける。右上にカメラ表示とミニマップ | 試作中 |
| [Cutout](Cutout/README.md) | シーンに置いたメッシュをライト・フォグ付きで透明な背景に描き、切り抜き素材をリアルタイムに作る。回転・反転させてコラージュに貼る | 試作中 |
| [Skyline](Skyline/README.md) | 箱だけのビル群の街（区画・ダウンタウンの高さ・セットバック・リブ・アンテナ）を、Arborのカメラ・霧・空で白い模型のように撮る。信号・標識と、交差点を曲がる車とバスが走る | 試作中 |
| [Sento](Sento/README.md) | 真ん中に湯船、四方の壁沿いに洗い場の銭湯を、天井のない箱の部屋で作り、Arborのカメラ・霧・空で撮る。湯船の中は魚・さんご・泡の動く海で、湯面に波の映り込みとコースティクス | 試作中 |
| [Camerawork](Camerawork/README.md) | サイズ・アングル・動き（パン〜ドリーズーム、手持ち）・カットのつなぎ方を、プリミティブの世界で設定UIから切り替えて体感する | 試作中 |
