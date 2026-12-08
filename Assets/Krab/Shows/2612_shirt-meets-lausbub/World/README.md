# World（12/12公演の世界）

LabsのSkyline（街）・Sento（の海）・Arbor（森）をこの公演用にコピーし、1つの地続きの世界にしたものです。銭湯は外し、海は街の真ん中の湖（Lake）に作り直しました。このVJ専用なので、Modulesには昇格しません。元のLabsとは別物で、ここで直した内容はLabsに戻りません。

状態：**統合の第1段階**。3つの世界の配置、世界の切り替え（霧のホワイトアウトで移る）、森と街のカリングまで。カメラはArborのリグのままで、Cameraworkの結果は後で取り込む。塗り・線・モザイク・コマ落としは4つの世界すべてで効く（下の「Look」）。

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
| Lake（湖） | 原点。半径40m（`LakeLife.Radius`）の丸い湖で、水面は地面の高さ、底は中心で深さ6mのすり鉢。岸に石が並ぶ。街は半径44m（`LakeClearRadius`）を空け、ビル・歩道・湖を渡る道を置かない。カメラは水の上（半辺32m、水面から1.6m）の四角いループを回る |
| Under the Lake（湖の中） | 水面の下。緑の水で、岩・水草・魚の群れ・大きな魚・泡がある。カメラは高さ -2.2m、半辺18mの四角いループを回る |
| Skyline（街） | 半径300m。中心から60m（`LowRadius`）までは家の大きさの区画に低い家（6〜12m）が並ぶ下町で、180mあたりから高層になる |
| Arbor（森） | 半径330〜480mの輪。森の道は輪の真ん中を一周し、木は道から60m以内に3000本 |

- 草はカメラのまわりに生える作りなので、森の輪の内側（街）には生やさない（`_ArborForestRing`）。カメラのまわりの草の範囲がまるごと輪の内側にあるとき（街・湖・湖の中）は、草を描かない。
- 1つのレイヤー（`World`）が、空と全部の世界を描く。

## 世界の切り替え（World Zones）

- 切り替えると、`Fade Beats` 拍かけて空・霧・光が移る。真ん中で霧が濃くなり（`Whiteout` 倍）、その瞬間にカメラのループを次の世界へ切り替える。
- 世界ごとに見た目（空の3色、霧、環境光、光の向き、Grade・Dust・Focus・光の筋のオンオフ、カメラのループの拍数と周回）を持つ。その世界にいる間に変えた値は、離れるときと1秒ごとに保存される（`World Zone N Look`）。`Reset This World's Look` で初期値に戻す。
- MIDI：`World.Zones.Zone.0`〜`3`（City・Lake・Under the Lake・Forest）、`World.Zones.Next`。

## カリング

`WorldCulling`：カメラが描く直前（`beginCameraRendering`）に、視錐台と距離で判定する。カット直後の1フレームが、前のショットで判定されることはない。

| 対象 | 単位 | 設定 |
| --- | --- | --- |
| 街のビル | 区画ごと | `Skyline City` の `Cull Distance`（初期値1500、0で視錐台だけ） |
| 森の木（幹と葉） | 木1本ごと | `Arbor Forest` の `Cull Distance`（初期値600） |
| 湖・車・草・動物 | Unity標準の描画範囲（Bounds）による判定のみ | なし |
| 街のビル・森の木（霧） | 上と同じ単位 | `Arbor Atmosphere` の `Fog` → `Cull`（初期値オン） |

- 霧のカリング：霧で完全に隠れる（霧の量99.9%以上）区画・木を描かない。高さで薄くなる霧も考えて、箱の中でいちばん霧の少ない点で判定する。霧が切り替えの途中のときと、空がオフ（後ろのレイヤーが見える）のときは働かない。4つの世界で、オンとオフの画像の差が0なのを確かめた（12/7）。湖の中では、霧で見えない街と森の分の描画がなくなる（三角形 約170万→15万）。

- 木は見えている番号のリストを経由して描くので、切り抜きの木のIDは変わらない。
- 状態欄に、描いた数と全体の数が出る（`Skyline City`、`Arbor Forest`）。

## 塗り・線・モザイク・コマ落とし（Look）

`ArborCutoutFill`（被写体層の選び方とパス）・`ArborLayerEffects`（見た目）は、Worldカメラの `IWorldCutoutSubjects` が描くID（物体ごとに1つ、0は何もなし）と深度から、画面効果（霧・色調・ぼかし）の後の絵を作り直す。IDの範囲は `WorldCutoutIds`。

| 対象 | ID | 描くもの |
| --- | --- | --- |
| 動物 | 1〜 | `ArborFauna` |
| 湖の魚・岩・石・水草（湖底と泡は除く） | 10000〜 | `LakeWater`（`LakeLifeId` パス） |
| 車・バス | 14000〜 | `SkylineTraffic`（`SkylinePieceId` パス） |
| 街のビル（歩道は除く） | 20000〜 | `SkylineCity`（`SkylineBuildingId` パス） |
| 森の木 | 40000〜 | `ArborForest` |

- IDを持たない草・道・空・地面・塵・光芒、湖底と水面は背景として扱う。世界のコンポーネントが無効のときはIDを描かない。
- **塗り**：IDを持つ物体を、パレットの色（IDのハッシュで決め、`色を選び直す` で選び直し）で塗る。陰は深度から復元した法線と固定の光（左上・少し手前から）で付け、霧の影響を受けない。`陰の濃さ` と `陰の段階`（0でなめらか）で強さを決める。`背景単色` は、IDのない部分をパレットの1色（`背景の色` で送る）で塗り、物体はそれ以外の色から選ぶ。
- **パレット**：5つ（accent5・vivid5・base4・warmBase4・mix5）、それぞれ最大5色。色と色の数は保管庫の `Arbor Look` で編集でき、PrefsGUIに保存される。Hidden シェーダーはプロパティを宣言しないので、色はC#で `.linear` にして渡す。
- **線**：`輪郭` はIDが変わる境目（手前の物体の側、または背景との境）に `輪郭の太さ` で引く。`線画` は明るさの差（Sobel）で引き、モザイク中は基準のセル単位で調べる。線の色は `線の色` か物体のパレットの色。
- **モザイク**：物体ごとにセルの大きさを `基準の大きさ` ± `ランダム幅`（＋1、＋0.5、0、−0.5、−1倍の5段階のどれか、`選び直す` で選び直し）にする。大きいセルから順に「セルの中心の物体がその大きさを持つか」を確かめて読む位置を決めるので、物体ごとにセルが揃い、輪郭もセルの形になる。セルは画面の中心を基準に並ぶ。
- **残像**：被写体の層を毎フレーム、前のフレームまでの残像の上に重ねて保存し（半精度のテクスチャ2枚を交互に使う）、残像は `残り` の割合で薄めながら、画面の中心を基準に `ズーム`・`回転`・`横へ`・`縦へ` ずつ動かして読む。残像は背景の上、今の被写体の下に出る。`消す` で消える。
- **引き伸ばし**：背景の層だけ、縦の帯ごとに1列を横へ引き伸ばす（`帯の幅`・`割合`・`届く範囲`、`選び直す`）。読んだ列が物体を横切ると、その物体も色ごと引き伸ばされる。
- **被写体の層**：動物・湖の生き物・車・桶（今は無し）・ビル・木の種類ごとのオンオフ（キーはもとの `Arbor Cutout Animals` などのまま）と、その中で選ぶ割合（`Arbor Fill Share`、`選び直す`）。コマ落としの対象と引き伸ばしで背景と分けるのに使う。
- **コマ落とし**：fpsは `ShowFrameRate` の固定（30）のまま、絵の更新だけを 15 / 12 / 10 / 7.5（フレーム数から。12は3・2フレームの交互）か、1/4拍・1/2拍・1拍ごとに減らす。対象は全体・背景・被写体。背景を止めると、止めた絵に前の被写体が残り、今の被写体が上に乗る。被写体を止めると、今の被写体の場所は `背景単色` なら単色、そうでなければ今の絵のまま見える。
- パスは `ArborCutoutFillPass`（IDを描く → 見た目と層のマスク → 残像 → コマ落としの合成）。シェーダーは `ArborLayerEffects.shader`（パス0が見た目、パス1がコマ落とし、パス2が残像）。設定キーは `Arbor Look …`、MIDIは `World.Arbor.Look Paint` など、コマ落としは `World.Arbor.Frames Next` / `Frames Target` / `Frames Off`。
- それまでの静（時間を止めて切り抜きをずらす）と、層ごとのモザイク・ポスタリゼーション・モノクロ・反転・単色のエフェクトは外した。`WorldClock` は残っていて、世界の動き（動物・車・風・草・塵・湖・光芒・カメラ・霧の拍）は今も `WorldClock` を読む（止める仕組みはない）。
- コンソールのPerformは「塗り」（一番上に今の状態、タブは塗り・線とモザイク・残像と引き伸ばし）、「コマ」（コマ落としと被写体の層）、「文字・演出」（文字タブはType Layoutのパターンのチップ、`ソロ`・`次だけ`・`全部オフ`、パッドは `Text.<パターン名>`・`Text.Next`・`Text.Off`。演出タブは世界の切り替え・白飛び・霧・ズーム・揺れ・レイヤー表示だけ）。それ以外の世界の設定は保管庫にある。古いSceneは `Krab/Shows/2612/Update Show Console And Layers`（公演Scene）と `Krab/Shows/2612/Update World Sample Cutout`（`Samples/World.unity`）で今の形にする。
- 世界のコンポーネントのMIDIパッドは `WorldMidiActions` でまとめて登録・解除する（押したときだけ動き、トグルは今の値を反転）。

## Labsからの変更

- namespaceは `Krab.Shows.ShirtMeetsLausbub.World.*`、シェーダーは `Hidden/Krab/Shows/ShirtMeetsLausbub/*`、設定UIはRosettaUIではなくConsole（`Modules/Console/Runtime/Prefs/`：`IConsoleSettings` と `ConsoleSettingsUi`）、MIDIは `World.Arbor.*`、設定のキーは `World.` 付き。
- `SkylineLayout`：区画(0,0)を原点に置く。中央の丸い空き地（`ClearRadius`、湖の分）。湖を渡る道の車を走らせない（`SkylineStreets` の穴）。区画ごとの範囲（カリング用）。中心の下町（`LowRadius`）。
- `SentoSea` → `LakeWater`・`SentoSeaLife` → `LakeLife`：四角い海を丸い湖に（すり鉢の湖底・岸の石・水草・緑の水、珊瑚なし）。水面は湖の円の外を描かない。銭湯（`SentoBath`・`SentoLayout`）は外した。
- `ArborLayout` / `ArborForest`：輪の森（`Inner Radius`）。道からの帯（`Path Band`）。長い道のための節の数とサンプル数。格子による近さの判定（木が数千本でも配置が速い）。
- `ArborCameraRig`：世界ごとのショットの高さの倍率（`HeightScale`）。
- `ArborPathway`：道の地図を2048pxにした（森が広くなったため）。

## Sceneを作り直す

`Samples/World.unity` を消してから、メニュー `Krab/Shows/2612/Create World Scene` を実行する。本番Sceneへは、世界とコンソールのない状態で開いてアクティブにし、`Krab/Shows/2612/Add World And Console To Show Scene`（Graphy・出力プレビュー・RosettaUI（UiBuilderとMIDIのシミュレーター・バインドUI）も外す。設定の保存先 `PrefsKvsPathCustom` は `Common/Prefs Path` に移す）。
