# World（12/12公演の世界）

LabsのSkyline（街）・Sento（銭湯＋海）・Arbor（森）をこの公演用にコピーし、1つの地続きの世界にしたものです。このVJ専用なので、Modulesには昇格しません。元のLabsとは別物で、ここで直した内容はLabsに戻りません。

状態：**統合の第1段階**。3つの世界の配置、世界の切り替え（霧のホワイトアウトで移る）、森と街のカリングまで。カメラはArborのリグのままで、Cameraworkの結果は後で取り込む。切り抜きは森の動物と木だけが対象（街・銭湯・海は12/7の予定）。

## 試す

1. `Samples/World.unity` を開いてPlayする。最初は街から始まる。
2. 画面はConsole（`Modules/Console`）。右上（またはF1〜F3）で3つのレイアウトを切り替える。
   - Perform（F1）：本番。Program・Worlds・Camera・Live・MPD218。
   - Bind（F2）：MIDIの割り当て。MPD218のパッド・つまみを右クリック→Learn→Live・Worlds・Cameraの部品を押す。
   - Tune（F3）：保管庫。全コンポーネントの全設定。検索欄で名前やコンポーネント名から絞り込む。
   - Live に出す設定は `Performance/ShowConsole.Settings.cs` の `LiveSettings`（PrefsGUIのキーかボタンのMIDI ID）で決める。保存は右上の Save か Cmd/Ctrl+S。

## 地図

すべて原点を中心に重ねて置いています。

| 世界 | 場所 |
| --- | --- |
| Sento（銭湯） | 原点。街の真ん中の区画（Skylineの格子を半区画ずらし、区画(0,0)を原点に置いた）。中央24m四方（`SentoLayout.Reach`）は庭として空け、ビルも歩道も置かない。天井（5.4m）・湯気抜き（湯船の上、側面が高窓）・段々の寄棟屋根・煙突（24m）・玄関の庇がある |
| Sea（海） | 銭湯の下（湯船の下、深さ4m）。カメラは高さ -2.2m の四角いループを回る |
| Skyline（街） | 半径300m。中心から60m（`LowRadius`）までは家の大きさの区画に低い家（6〜12m）が並ぶ下町で、180mあたりから高層になる |
| Arbor（森） | 半径330〜480mの輪。森の道は輪の真ん中を一周し、木は道から60m以内に3000本 |

- 草はカメラのまわりに生える作りなので、森の輪の内側（街）には生やさない（`_ArborForestRing`）。
- 1つのレイヤー（`World`）が、空と全部の世界を描く。

## 世界の切り替え（World Zones）

- 切り替えると、`Fade Beats` 拍かけて空・霧・光が移る。真ん中で霧が濃くなり（`Whiteout` 倍）、その瞬間にカメラのループを次の世界へ切り替える。
- 世界ごとに見た目（空の3色、霧、環境光、光の向き、Grade・Dust・Focus・光の筋のオンオフ、カメラのループの拍数と周回）を持つ。その世界にいる間に変えた値は、離れるときと1秒ごとに保存される（`World Zone N Look`）。`Reset This World's Look` で初期値に戻す。
- MIDI：`World.Zones.Zone.0`〜`3`（City・Sento・Sea・Forest）、`World.Zones.Next`。

## カリング

`WorldCulling`：カメラが描く直前（`beginCameraRendering`）に、視錐台と距離で判定する。カット直後の1フレームが、前のショットで判定されることはない。

| 対象 | 単位 | 設定 |
| --- | --- | --- |
| 街のビル | 区画ごと | `Skyline City` の `Cull Distance`（初期値1500、0で視錐台だけ） |
| 森の木（幹と葉） | 木1本ごと | `Arbor Forest` の `Cull Distance`（初期値600） |
| 銭湯・海・車・草・動物 | Unity標準の描画範囲（Bounds）による判定のみ | なし |

- 木は見えている番号のリストを経由して描くので、切り抜きの木のIDは変わらない。
- 状態欄に、描いた数と全体の数が出る（`Skyline City`、`Arbor Forest`）。

## Labsからの変更

- namespaceは `Krab.Shows.ShirtMeetsLausbub.World.*`、シェーダーは `Hidden/Krab/Shows/ShirtMeetsLausbub/*`、設定UIはRosettaUIではなく公演のConsole（`Performance/`：`IShowSettings` と `SettingsUi`）、MIDIは `World.Arbor.*`、設定のキーは `World.` 付き。
- `SkylineLayout`：区画(0,0)を原点に置く。中央の空き地（`ClearHalf`）。区画ごとの範囲（カリング用）。中心の下町（`LowRadius`）。
- `SentoLayout`：天井・湯気抜き・屋根・煙突・玄関の庇（もとは天井のない部屋だけ）。`SentoBath` は描画範囲を煙突と庭まで広げた。
- `ArborLayout` / `ArborForest`：輪の森（`Inner Radius`）。道からの帯（`Path Band`）。長い道のための節の数とサンプル数。格子による近さの判定（木が数千本でも配置が速い）。
- `ArborCameraRig`：世界ごとのショットの高さの倍率（`HeightScale`）。
- `ArborPathway`：道の地図を2048pxにした（森が広くなったため）。

## Sceneを作り直す

`Samples/World.unity` を消してから、メニュー `Krab/Shows/2612/Create World Scene` を実行する。
