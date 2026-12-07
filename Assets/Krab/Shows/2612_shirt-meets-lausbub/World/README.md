# World（12/12公演の世界）

LabsのSkyline（街）・Sento（銭湯＋海）・Arbor（森）をこの公演用にコピーし、1つの地続きの世界にしたものです。このVJ専用なので、Modulesには昇格しません。元のLabsとは別物で、ここで直した内容はLabsに戻りません。

状態：**統合の第1段階**。3つの世界の配置、世界の切り替え（霧のホワイトアウトで移る）、森と街のカリングまで。カメラはArborのリグのままで、Cameraworkの結果は後で取り込む。切り抜きは4つの世界すべてが対象（下の「切り抜き」）。

## 試す

1. 本番は `2612_shirt-meets-lausbub.unity`（TypeLayout・ShapeSynth・ImageLayerのレイヤーの奥に世界）、世界だけを試すときは `Samples/World.unity` を開いてPlayする。最初は街から始まる。Stats パネルがフレームレート・CPU / GPU時間・描画数・メモリを出す（Graphyの代わり）。本番SceneにRosettaUIはない：モジュールのレイヤー（Performance・Image Layer・Type Layout）の設定も保管庫に出る。
2. 画面はConsole（`Modules/Console`）。右上（またはF1〜F3）で3つのレイアウトを切り替える。
   - Perform（F1）：本番。Program・Worlds・Camera・Live・MPD218。
   - Bind（F2）：MIDIの割り当て。MPD218のパッド・つまみを右クリック→Learn→Live・Worlds・Cameraの部品を押す。
   - Tune（F3）：保管庫。全コンポーネントの全設定。検索欄で名前やコンポーネント名から絞り込む。
   - フレームレートは初期値で30fpsに固定（Console の `ShowFrameRate`：保管庫の Frame Rate か Live で 24 / 30 / 60 と固定のオンオフ。固定中はVSyncオフ）。Commonの `ApplicationFrameSetting` は設定のキーが他のSceneと共通なので、このSceneには置かない。バーには「今のfps / 目標」が出る。
   - Live に出す設定は `Performance/ShowConsole.Settings.cs` の `LiveSettings`（PrefsGUIのキーかボタンのMIDI ID）で決める。保存は右上の Save か Cmd/Ctrl+S。

## 地図

すべて原点を中心に重ねて置いています。

| 世界 | 場所 |
| --- | --- |
| Sento（銭湯） | 原点。街の真ん中の区画（Skylineの格子を半区画ずらし、区画(0,0)を原点に置いた）。中央24m四方（`SentoLayout.Reach`）は庭として空け、ビルも歩道も置かない。天井（5.4m）・湯気抜き（湯船の上、側面が高窓）・段々の寄棟屋根・煙突（24m）・玄関の庇がある |
| Sea（海） | 銭湯の下（湯船の下、深さ4m）。カメラは高さ -2.2m の四角いループを回る |
| Skyline（街） | 半径300m。中心から60m（`LowRadius`）までは家の大きさの区画に低い家（6〜12m）が並ぶ下町で、180mあたりから高層になる |
| Arbor（森） | 半径330〜480mの輪。森の道は輪の真ん中を一周し、木は道から60m以内に3000本 |

- 草はカメラのまわりに生える作りなので、森の輪の内側（街）には生やさない（`_ArborForestRing`）。カメラのまわりの草の範囲がまるごと輪の内側にあるとき（街・銭湯・海）は、草を描かない。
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
| 街のビル・森の木（霧） | 上と同じ単位 | `Arbor Atmosphere` の `Fog` → `Cull`（初期値オン） |

- 霧のカリング：霧で完全に隠れる（霧の量99.9%以上）区画・木を描かない。高さで薄くなる霧も考えて、箱の中でいちばん霧の少ない点で判定する。霧が切り替えの途中のときと、空がオフ（後ろのレイヤーが見える）のときは働かない。4つの世界で、オンとオフの画像の差が0なのを確かめた（12/7）。海の中では、霧で見えない街と森の分の描画がなくなる（三角形 約170万→15万）。

- 木は見えている番号のリストを経由して描くので、切り抜きの木のIDは変わらない。
- 状態欄に、描いた数と全体の数が出る（`Skyline City`、`Arbor Forest`）。

## 切り抜き（Cutout）

`ArborCutoutShutter`（コラージュ）と `ArborCutoutFill`（塗りつぶし）は、Worldカメラの `IWorldCutoutSubjects` が描くIDから切り抜く。IDの範囲は `WorldCutoutIds`。

| 対象 | ID | 描くもの |
| --- | --- | --- |
| 動物 | 1〜 | `ArborFauna` |
| 海の魚・岩・珊瑚・海藻（海底と泡は除く） | 10000〜 | `SentoSea`（`SentoSeaLifeId` パス） |
| 車・バス | 14000〜 | `SkylineTraffic`（`SkylinePieceId` パス） |
| 銭湯の桶・椅子 | 16000〜 | `SentoBath`（`SkylinePieceId` パス） |
| 街のビル（歩道・銭湯の壁は除く） | 20000〜 | `SkylineCity`（`SkylineBuildingId` パス） |
| 森の木 | 40000〜 | `ArborForest` |

- 切り抜く種類は `Animals`・`Sea Life`・`Cars`・`Buckets`・`Buildings`・`Trees` でオンオフする（Liveの「切り抜き」にもある）。景色（20000以上）は画面の端で切れてもよい。小さいもの（20000未満）も `Allow Edge`（初期値オン）なら端で切れてよく、オフなら画面に収まっているときだけ。1回に切り抜く数は `Small per Shot` と `Scenery per Shot`、Fillの対象は `Small` と `Scenery`（設定のキーはもとの `Arbor Cutout Per Shot` などのまま）。
- 世界のコンポーネントが無効のときは描かない。
- 見せ方（`ArborCutoutCollage`、`Arbor Collage` がオンのとき）：
  - **紙**：`Backdrop`（紙 / 世界）で単色の紙を敷く。色は初期値でFillと同じ（`Same Color as Fill`）で、Fillの `Next Color` パッドで両方が変わる。`Area` で紙を全面・左・右・上・下の半分にでき、残りには世界（とFillの穴）が見える。全面の紙が画面を覆っている間、世界はシャッターの瞬間だけ描かれる（`Studio`）。
  - **Feature**：オンにすると、1回のシャッターでいちばん大きな切り抜き1枚を、紙の下端に立てて大きく出す（前の1枚は消える）。位置は `Place`（中央・左・右）、大きさは `Size`。影・縁・傾き・反転はなく、写真の人物のように見せる。スロット1〜8はFeature中はその1枚を出し直す。
  - **コラージュ**：Featureがオフのときは、これまでどおり縁と影つきで散らして貼る。
  - **加工（Look）**：切り抜きの色だけに `Mono`・`Posterize`（段数 `Posterize Levels`）・`Contrast`・`Tint` をかける。紙・縁・影はそのまま。
  - Liveでは「見せ方」（紙・Area・Feature・Place・Fillの色）、「加工」、「レイヤー」（Type Layoutなど残すレイヤー）に分かれている。
- 世界のコンポーネントのMIDIパッドは `WorldMidiActions` でまとめて登録・解除する（押したときだけ動き、トグルは今の値を反転）。

## Labsからの変更

- namespaceは `Krab.Shows.ShirtMeetsLausbub.World.*`、シェーダーは `Hidden/Krab/Shows/ShirtMeetsLausbub/*`、設定UIはRosettaUIではなくConsole（`Modules/Console/Runtime/Prefs/`：`IConsoleSettings` と `ConsoleSettingsUi`）、MIDIは `World.Arbor.*`、設定のキーは `World.` 付き。
- `SkylineLayout`：区画(0,0)を原点に置く。中央の空き地（`ClearHalf`）。区画ごとの範囲（カリング用）。中心の下町（`LowRadius`）。
- `SentoLayout`：天井・湯気抜き・屋根・煙突・玄関の庇（もとは天井のない部屋だけ）。`SentoBath` は描画範囲を煙突と庭まで広げた。
- `ArborLayout` / `ArborForest`：輪の森（`Inner Radius`）。道からの帯（`Path Band`）。長い道のための節の数とサンプル数。格子による近さの判定（木が数千本でも配置が速い）。
- `ArborCameraRig`：世界ごとのショットの高さの倍率（`HeightScale`）。
- `ArborPathway`：道の地図を2048pxにした（森が広くなったため）。

## Sceneを作り直す

`Samples/World.unity` を消してから、メニュー `Krab/Shows/2612/Create World Scene` を実行する。本番Sceneへは、世界とコンソールのない状態で開いてアクティブにし、`Krab/Shows/2612/Add World And Console To Show Scene`（Graphy・出力プレビュー・RosettaUI（UiBuilderとMIDIのシミュレーター・バインドUI）も外す。設定の保存先 `PrefsKvsPathCustom` は `Common/Prefs Path` に移す）。
