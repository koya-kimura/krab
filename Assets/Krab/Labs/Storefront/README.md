# Storefront

ECサイトの商品一覧のようなカードが、BPMに合わせて上へ流れ続けるレイヤーです。商品写真はImageLayerの画像ライブラリ（連番はBPMでループ）、数枚に1枚はp5.Uniteで描いたモーションが「商品」として並びます。パッドでセール・カート・品切れ・商品ページなどの演出を入れます。

## 試す

1. `Samples/Storefront.unity` を開いてPlayする。
2. MPD218のバンクAのパッド（または画面上のMPD218シミュレーター）で操作する。
3. `D` キーで設定UIを開き、`Labs` タブの `Storefront` で速さなどを変える。

| パッド | 動作 |
| --- | --- |
| 13〜16 | モーション1〜4（Orbit / Equalizer / Pulse Grid / Rings）を、見えているカード3枚の上で4拍鳴らす |
| 9 / 10 / 11 / 12 | セール表示の切り替え（割引価格・打ち消し線・%OFF）／カートに入れる（カードが跳ね、カートの数が増える）／押している間、商品ページに拡大／品切れスタンプ（8拍） |
| 5 / 6 / 7 / 8 | 列数（2・3・4・6）／見た目（Shop・Dark・Mono）／シャッフル／カテゴリ（ALL → セットごと） |
| 1 / 2 / 3 / 4 | スクロールの一時停止／押している間3倍速／押している間逆スクロール／1行送る |

パッドは、MPD218への割り当てがまだないときだけバンクAの1〜16に自動で割り当てます。設定UIのMIDIボタンでLearnすれば、そちらが優先されます。

| 設定 | 内容 |
| --- | --- |
| Library | 画像ライブラリ名（`StreamingAssets/Krab/ImageLayer/Libraries/<名前>/`）。変えたら再Play |
| Beats Per Row | 1行流れるのにかかる拍数 |
| Clip Frames Per Beat | 連番の1拍あたりのコマ数 |
| Motion Card Every | 何枚に1枚をモーション商品にするか（Rebuild Productsで反映） |

## 作り

- 3台のOverlay Cameraに、奥から順に描きます。`Cards`（p5.Uniteのカード背景）、`Photos`（ImageLayerの `ImageCanvas`）、`Text And Motion`（p5.Uniteの文字・モーション・ヘッダー）です。
- 商品名・価格・評価は、セット名と乱数から自動で作ります（`Scripts/StorefrontCatalog.cs`）。フォントはInter Display Bold（`TypeLayoutFont`）です。
- `Editor/StorefrontSceneBuilder.cs`：メニュー `Krab/Labs/Storefront/Create Sample Scene` で検証Sceneを作ります。

## 分かったこと・次に試すこと

- 商品ページに拡大している間は、グリッドを薄くして隠しています（写真のカメラがカード背景より手前にあるため）。
- モーションはカードの外へはみ出しても切っていません。
- （使ってみた感想をここに書く）
