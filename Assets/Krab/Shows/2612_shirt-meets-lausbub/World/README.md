# World（12/12公演の世界）

LabsのSkyline（街）・Sento（の海）・Arbor（森）をこの公演用にコピーし、1つの地続きの世界にしたものです。銭湯は外し、海は街の真ん中の湖（Lake）に作り直しました。このVJ専用なので、Modulesには昇格しません。元のLabs（Arbor・Sento・Skyline）は2026-12-09に削除しました。

状態：**本番用（12/12）**。街・湖の中・森の3つの世界と切り替え（霧のホワイトアウトで移る）、カメラ、層ごとの塗りパターン・コマ落とし（下の「Look」）、配置、照明（スポットライト・ムービングビーム・客席を向いた灯の丸・プリセット）。本番はビルドしたアプリで動かす。

操作する人向けの仕様書（何を押すと何が起きるか、設定の場所と初期値、MIDI一覧）は `Docs/Spec/ShowSpec.html`。仕様を変えたら同じ作業の中で更新する。

## 試す

1. 本番は `2612_shirt-meets-lausbub.unity`（TypeLayoutのレイヤーの奥に世界）、世界だけを試すときは `Samples/World.unity` を開いてPlayする。最初は街から始まる。Stats パネルがフレームレート・CPU / GPU時間・描画数・メモリを出す（Graphyの代わり）。本番Sceneに設定ウインドウ（SettingsWindow）はない：モジュールのレイヤー（Performance・Image Layer・Type Layout）の設定も保管庫に出る。
2. 画面はConsole（`Modules/Console`）。右上（またはF1〜F4）で4つのレイアウトを切り替える。
   - Perform（F1）：本番。Program・Worlds・Camera・エフェクト・配置・APC mini mk2・文字・照明。
   - Light（F4）：照明。Program・照明（演奏）と、照明の編集（すべての設定とプリセットの保存）。このレイアウトのあいだは、Programも出力も照明を見るためのニュートラルな絵にする（`ShowConsole.LightStage.cs`）：世界は4 Bare Land、カメラはWalkをその位置で止める（`WorldCameraRig.Neutral`）、エフェクト（`WorldCutoutFill` を止める）・配置（`WorldArrangement.Hidden`）・文字（`LayerMixer.SetHidden`）は出さない。設定は書き換えず、ほかのレイアウトに替えると元に戻る。
   - Bind（F2）：MIDIの割り当て。APC mini mk2（とMPD218）のパッド・つまみを右クリック→Learn→画面の部品を押す。右クリック→「続けて覚える」で同じパッドに操作を並べ、押すごとに順に切り替える（`ConsoleMidi.Chains.cs`、2つでトグル、3つ以上でステータス）。名前・順番・項目ごとのLEDの色はパッドの右クリック「編集…」のウインドウ（`PadEditor`、Escで閉じる）。
   - APC mini mk2 パネルのパッドは、実機のLEDに今出ている色と明るさ（オンや押している間は100%、ほかは25%。実機の固定の色と段に丸める）で塗られ、割り当てのないパッドは黒い（`ApcMiniMk2Panel.ShowLeds`、`ApcMiniMk2LedPalette.ToLitColor`）。
   - Tune（F3）：保管庫。全コンポーネントの全設定。検索欄で名前やコンポーネント名から絞り込む。
   - フレームレートは初期値で30fpsに固定（Console の `ShowFrameRate`：保管庫の Frame Rate で 24 / 30 / 60 と固定のオンオフ。固定中はVSyncオフ）。Commonの `ApplicationFrameSetting` は設定のキーが他のSceneと共通なので、このSceneには置かない。バーには「今のfps / 目標」が出る。
   - パネルに出す設定は `Performance/ShowConsole.Settings.cs` の `WorldSettings`・`CameraSettings`・`TextSettings` と、各コンポーネントの `Live`（PrefsGUIのキーと表示名）で決める。保存は右上の Save か Cmd/Ctrl+S。

## 地図

すべて原点を中心に重ねて置いています。

| 世界 | 場所 |
| --- | --- |
| Lake（湖） | 原点。半径40m（`LakeLife.Radius`）の丸い湖で、水面は地面の高さ、底は中心で深さ12mのすり鉢。岸に石が並ぶ。街は半径44m（`LakeClearRadius`）を空け、ビル・歩道・湖を渡る道を置かない。湖の上の世界はなく、街の中から見える |
| Under the Lake（湖の中） | 水面の下。緑の水で、岩・水草・魚の群れ・大きな魚・泡がある。カメラは高さ -5m、半辺18mの四角いループを回る |
| Skyline（街） | 半径300m。中心から60m（`LowRadius`）までは家の大きさの区画に低い家（6〜12m）が並ぶ下町で、180mあたりから高層になる |
| Arbor（森） | 半径480mの円盤（世界ごとに独立させたので、街を囲む輪はやめた）。森の道は半径の0.55倍あたりを一周し、木は道から60m以内に3000本 |

- 草はカメラのまわりに生える作りなので、森の輪の内側（街）には生やさない（`_ArborForestRing`）。カメラのまわりの草の範囲がまるごと輪の内側にあるとき（街・湖の中）は、草を描かない。
- 1つのレイヤー（`World`）が、空と全部の世界を描く。

## 世界の切り替え（World Zones）

- 切り替えると、`Fade Beats` 拍かけて空・霧・光が移る。真ん中で霧が濃くなり（`Whiteout` 倍）、その瞬間にカメラのループを次の世界へ切り替える。
- 世界ごとに見た目（空の3色、霧、環境光、光の向き、Grade・Dust・Focus・光の筋のオンオフ、カメラのループの拍数と周回）を持つ。その世界にいる間に変えた値は、離れるときと1秒ごとに保存される（`World Zone N Look`）。`Reset This World's Look` で初期値に戻す。
- **世界ごとに自分のものだけ**：`WorldZone` の `ShowsCity`・`ShowsLake`・`ShowsForest` で、その世界に入ったときに描くものを決める。Cityは街（ビル・車）だけ、Under the Lakeは湖（水・生き物）だけ、Forestは森（木・草・動物）だけで、森の奥に街が見えたりしない。`Bare Land` はどれも描かない、地面と石の道だけの世界。描かないものは `Hidden` で、見えないまま動き続ける。配置で出す物はどの世界でも出る。
- MIDI：`World.Zones.Zone.0`〜`3`（City・Under the Lake・Forest・Bare Land）、`World.Zones.Next`、`World.Zones.Cut Next`（`Fade Beats` にかかわらず1フレームで次の世界へ。カメラは新しい世界のループの同じ位置へ飛ぶので、カメラに固定した配置は残り、背景の世界だけが変わる。Consoleの Worlds パネルの `カットで次の世界へ`）。
- カメラ（`WorldCameraRig`）：ショットは `切り替え` が `カット` ならCinemachineのブレンドを使わずに一度に変わる（`なめらか` で秒数のブレンド）。`時間を飛ばす` は同じショットのまま、動きの1/4〜3/4先へ一度に飛ぶ（ダンピングで滑らないよう、その場で置き直す）。`拍ごとに切り替える` がオンの間、`間隔`（1・2・4・8・16・32拍、拍0から数えた拍の頭。オン/オフとは別）で、`ショット`（ランダムな別のショット）・`時間`・`両方`（どちらかをランダム）・`ライト`（灯が出るWalk・Low・Truckの中で別のショットへ。パッドは `World.Arbor.Camera.Lit Shuffle`、Cameraパネルの `ライトのショットへ`）を変える。`ロール`（度／拍）で画面が回り続け、その角度は全ショット共通なのでカットや世界の切り替えをまたいで続く（`Dutch` に足す。カメラに固定した配置は画面と一緒に回るので、背景の世界だけが回って見える）。`ロールを戻す` で角度を0に戻す（速さはそのまま）。`静止`（`World.Arbor.Camera.Freeze`、押すたびにオン・オフ）でカメラがその場で止まる（道・周回・ロール・手ぶれ・拍ごとの切り替えも止まり、離すと止めたところから続く）。パッドは `World.Arbor.Camera.Next` / `Shuffle` / `Jump` / `Roll Reset` / `Freeze`。

## オブジェクトの配置（World Arrangement）

`WorldArrangement`（Worldカメラ）：世界の物を秩序から外し、カメラに固定して前方40mに浮かべる。カメラが動いても画面の同じ位置に見え、世界の上に重ねた層のように描く。

- **並べ方**：ラジオ1つ。`オフ` のほかは `ArrangementSamplers` の `IArrangementSampler`（`一点`（真ん中に1つだけ、流れでゆっくり回る）・`一列`・`円`・`格子`）。サンプラーは数・広さ・間隔（1つの長さ）・流れの進み（`Flow`、1で並び1周分）・基準の大きさ・画面の幅から、中心からの位置と向きを並びの順に返す。新しい並べ方はサンプラーを1つ足して `All` に入れる（保存された番号が長い一覧のものでオフにする）。
- **流れ**：`流れ`（周／16拍、マイナスで逆向き）で、並べ方ごとに物自身が動く。円は周回、一列はベルトのように横へ流れて反対の端から入り直す（列が画面より長ければ画面の外から入って外へ抜ける）、格子は行ごとに左右交互にスライド、一点はゆっくり回る。速さを変えても位置は飛ばない（拍の差分で進める）。流れの速さは数によらず物1つの動く速さで決まり（一列・格子は24個のときの速さに合わせる）、`大きさ` でも変わらない。物の大きさは種類によらず、一番長い辺が `大きさ` × 4m にそろう（魚もビルも同じ）。
- **ひっくり返す**（`WorldArrangement.Flip.cs`）：パッドの `ひっくり返す`（MIDI `World.Arrangement.Flip`）で、配置全体が画面の横の軸で4拍かけて上下逆さになり、もう一度押すと戻る。以前の `動き方`・`全体の回転`・`ゆれ`・`カメラからの距離` の設定はなくした。
- **落として戻す**（`WorldArrangement.Cycle.cs`）：`周期（拍）`（`Cycle Beats`、0でオフ）ごとに、周期の頭から `落ち始める拍`（`Cycle Drop Beat`、初期6）の拍目で `Drop` と同じに落とし、次の周期の頭で元の並べ方を新しいseedで出し、1拍かけて小さい所から大きくなる（`AppearScale`）。落ちた物は片付けずに残す（`Drop` と同じく、見えなくなるか刺さると消える）。拍の0から数えるので、周期は拍の格子に合う。
- **残像**（`WorldArrangement.Trail.cs`）：`残像`（0〜8個）と `残像の間隔`（1/16〜1拍）で、物ごとに少し前の位置へ同じ物を不透明に残す（3Dの軌跡）。配置自身の枠で覚えるので、カメラではなく流れ・動き方・ひっくり返すの跡になる。種類ごとのid（400）を越えないよう、残像の総数は `400 − 数` までで、多いときは古いほうから出ない。
- **向き**：`水平`（カメラの前に寝かせる）・`正面`（並びの面を起こして画面と平行にする。円なら画面の縁を回る）。
- **もの**：`車`（バスも）・`魚`・`小物`（岩・水草・桶・箱）・`木`（幹と葉）・`動物`（止まった姿）・`ビル`（箱ごと、`大きさ` 1で一番長い辺14m）・`まぜる`。どれも元のシェーダーで描くので見た目はそのまま。IDは種類にかかわらず `WorldCutoutIds.Arranged`（60000）からの帯（車・小物・魚など・ビル・木・動物の順に400ずつ）で、`WorldLayerEffects` は配置した物を必ず被写体の層として塗る。複製は木と動物は `ArborForest.Copies`・`ArborFauna.Copies`、ほかは `ArrangementCopies.cs`。各シェーダーに、四元数で回すバッファとIDのずらしを足した。
- 元の物（街の車・湖の魚・森の動物など）は消さずにそのまま動く。
- **置く場所**：毎フレーム、カメラの位置から前方40mを中心にし（持っているあいだは `OverlayClip` でクリップ座標のxyを `tan(画角/2)/tan(27.5°)` 倍し、どのショット・ズームでも画角55°のレンズで描く。`_ArrangementLens.x` が持っているレンズの割合で、落とすと `世界の光へ移る` 拍で一定の速さで0になる）、カメラの向きで並べる。CinemachineのBrainがカメラを動かした後（`CinemachineCore.CameraUpdatedEvent`）に置いて描く。
- **落とす**（`WorldArrangement.Drop.cs`）：`落とす`（MIDI `World.Arrangement.Drop`）で、そのとき並んでいる物がその場で世界の物になって真下に落ち、配置はオフになる（もう一度出すと新しいseedで別の物が出る）。落ちるのは物理（物ごとに大きさの箱、少し弾み、物どうしもぶつかって積み重なる）で、`重力`（m/s²）で速さが変わる。地面は高さ0、湖が出ているときは湖底（`LakeLife.Bed`）。落ちているあいだは前面の層（id `WorldCutoutIds.Falling` 62400〜）、地面か着地した物に触れたところで被写体の層（`WorldCutoutIds.Dropped` 64000〜）になる。前面の層は60000〜63999。着地した物は、カメラの視錐台から外れたら消える（世界を切り替えるとカメラが移るので消える）。落ちているあいだは、画面の外に出ても着地するまで残る。一度に249個まで（超えると古いものから）。`片付ける`（`World.Arrangement.Clear Dropped`）で全部消す。世界の静止中は宙で止まる。
- **光と描き方**（`Shaders/WorldOverlay.hlsl`、`WorldArrangement.DropLook.cs`）：持っているあいだは、各シェーダーの `OverlayClip` で、配置の一番手前から一番奥までの奥行きをカメラのnear面の1.2〜2.5倍の薄い範囲に詰め込み（`_ArrangementLook.zw`、カメラの投影行列から求めるz/wの一次変換）、世界の上に重ねた層にする（地面の下や木の向こうでも見える。物どうしの前後は保つ）。位置と大きさは本当の場所のままで、霧もその距離のぶん。落とすと詰め込みをやめ、同じ場所の世界の物になる。持っているあいだは太陽・空・時刻の光を使わず、カメラの左上に固定した光（`持っている間の光`）で塗る。落とすと `世界の光へ移る`（拍）のあいだに世界の光へ移る（落としたときから数え、組ごとの値なので、移る途中で次を落とすと前の組も持っている光に戻る）。スポットライトはどちらでも当たる。落とす瞬間に地面（または湖底）に刺さっている物は落とさず、その場で1拍かけてディザで消える。木の複製は風を止める（風は世界の場所で決まるので、カメラと一緒に動くと毎フレーム揺れるため）。
- **動き**：`全体の回転`（度／拍）、`ころがり`（1つずつ自分の軸で、度／拍）、`ゆれ`（上下）、`大きさ`（倍、0.05〜3倍。`広さ` は0.2〜40m）。`拍ごとに並べ方` で、N拍ごとにランダムな別の並べ方へ一度に変わる。`seed` は、ものの混ざり方・種類・色・ころがりの軸・散らばりの乱数を変える。
- **カメラ**：配置専用のカメラはない。`WorldCameraRig` に配置を外から回って撮るショット `Around` がある（`IWorldCameraSubject`、スクリプトで動かす1台のCinemachineカメラ）。このショットのあいだ、配置はカットした瞬間の位置で世界に置かれ、ころがりは続く。重ね描き（奥行きをカメラのすぐ前に詰める）は続けるので、建物の向こうでも隠れない（レンズはカメラのもの）。ほかのショットに戻るとまたカメラに固定される。配置がオフのときは世界の中心（`World Focus`）を撮る。
- コンソールは `配置` パネル（Perform・Bindのレイアウトに入れた。`落として戻す` のグループもある）。MIDIは `World.Arrangement.Shuffle`（seed）、`On`（オフと直前の並べ方を行き来）・`Next`（次の並べ方）。古いSceneは `Krab/Shows/2612/Update World Arrangement` で加える（公演Sceneと `Samples/World.unity` は加えてある）。

## 照明（World Spotlights）

`WorldSpotlights`（Worldカメラ）：ライブのスポットライト。画面の上の端に固定したバーに最大8灯を吊り（カメラから `奥行き` の距離、画角に合わせて画面上の大きさを保つ）、各灯は画面の横軸のまわりに首を振る（`向き` 0 真下・90 カメラを真っすぐ・マイナスで奥、`横の向き`・`扇`）。下や奥を向くと世界を照らし、カメラへ向くと光はカメラの前の `スクリーン面` で切れ、光の軸がその面を横切る所に、そこでの円錐の太さの丸が文字のすぐ下の「Light Circles」レイヤーに出る（`WorldLightCircles`。画面の下から上がってくる）。丸が画面の下の端から上がってきた割合だけ（左右・上へのはみ出しは数えない）、その灯の世界への光と筋が弱まる。世界の中の照明と、演者を照らす照明を行き来させるためのもの。上から見下ろすショットと Around では消える（`WorldCameraRig.HidesHungLights`）。

- **灯体**（`WorldSpotlights.Rig.cs`）：バー（数にかかわらず画面の幅いっぱい）・ヨーク・灯体・レンズ（灯の色で光る）・4枚のバーンドアを `Skyline/Shaders/SkylinePiece.shader` の粘土の部品で描く。色は世界の粘土の色をグレーに寄せる。奥行きは `WorldOverlay.hlsl` の `OverlayClip`（`_ArrangementLook` の z・w）でニアのすぐ先の薄い層（ニアの 1.02〜1.18 倍、配置の 1.2〜2.5 倍より手前）に押し込み、世界のどの物より手前に出す。カットアウトの id は全部品 `WorldCutoutIds.Rig`（65535）で、`WorldLayerEffects.shader` は塗りをかけず（層マスク 0.5）、コマ落としの被写体の下にもしない。`灯体`（`Show Rig`、MIDI `World.Spotlights.Fixtures`）で、バー・灯とムービングビームの灯体をまとめて消せる。
- **光**：世界の全シェーダー（街のビル・車・湖の生き物・木・草・動物・配置した物、地面）が `Shaders/WorldSpot.hlsl` の `WorldSpotLight` で足す（グローバルの配列 `_WorldLightPositions` など、`WorldAtmosphere.hlsl` から読み込む）。円錐の中心ほど明るく、`届く距離` で弱まる。スクリーン面より手前は `WorldSpotBeyondScreen`（`_WorldSpotScreen`）で切る。影はない。
- **光の筋**：`Shaders/WorldSpotBeams.shader` が1灯に1つの円錐を加算で描く（面がカメラを向くところほど明るく、縁・先・霧の中で薄れる）。`光の筋` で強さ。スクリーン面より手前は描かない。
- **暗転**：オンのあいだ、空・霧・環境光・太陽・光芒（`WorldGodRays`）を `暗転` の割合だけ落とす湖の水の色・きらめき・水の中の光の模様も落とす（`WorldAtmosphere` が `_ArborLightParams.z` に暗転の量を渡し、`Lake.hlsl` の `LakeLit` が読む）（`WorldAtmosphere` と `WorldGodRays` が `Dim` を読む。保存されている見た目の値は変えない）。光芒を落とさないと、暗い中でスポットライトの筋に見える。
- **エフェクト**（`WorldLightEffect.cs`）：照明卓のエフェクトの考え方で、縦振り（向きに足す）・横振り（横の向きに足す）・明るさ（灯の明るさを下げる）の3つ。それぞれ `波形`（なし・サイン・矩形・ノコギリ・往復・ランダム・点滅・順番。点滅は1周ごとに灯ごとに上か下かを半々で選ぶ。順番は1周ごとに `順番` の並びで1灯（同じ位置の対は一緒に）だけ上、ほかは下）・`1周`（1/4〜8拍）・`振れ幅`・`ずらし`（最初の灯から最後の灯までの位相差）・`順番`（左→右・右→左・中央→外・外→中央・ランダム）・`ウィング`（左右対称）。
- **色**：塗りのパレットから左の灯へ順に。`拍で回す` で拍ごとにずれる。
- **形（ゴボ）**：`形` は丸・四角・横長・縦長・ドット・リング・スリット・木漏れ日・れんこん（円周上の7つの穴と真ん中の穴）で、全灯で同じ（`WorldSpotlights.LightShape`、`_WorldSpotShape`。`縦横比`・`スリットの数`・`ドットの数` は `_WorldSpotShapeParams`）。`Shaders/WorldSpot.hlsl` の `WorldSpotOutline`（外形）と `WorldSpotPattern`（中の抜き）で、灯体の横（`_WorldLightRights`）と縦に沿った2Dの座標（1 が円錐の縁）から切り抜く。光の筋（`WorldSpotBeams.shader`）は外形を形に合わせ、中は縁の少し内側の抜きを筋の長さ方向に伸ばす。客席側は `WorldLightCircles.Shapes.cs` が同じ形を p5.Unite で描く（ドットは同じ格子とハッシュ、木漏れ日は灯ごとの決まった丸の集まり、れんこんは同じ位置の穴を `BeginContour` で抜く）。
- **形の回転（ゴボローテーション）**：`形の回転`（`Gobo Spin`、回／小節）で、形が光の軸のまわりに回る。角度は時間×BPMで足していくので、拍の時計（タップや小節にそろえて動く）に左右されず一定の速さで回り、速さを変えても飛ばない（`WorldSpotlights.Spin`）。回すのは灯の横（`_WorldLightRights`）で、世界の形と客席側の丸が同じ角度で回る。
- **プリセット（キュー）**（`Performance/LightPresets.cs`・`ShowConsole.Lights.cs`）：`WorldSpotlights.PresetKeys` と `WorldMovingBeams.PresetKeys` の設定（オン/オフ・向き・形・回転・エフェクト）を名前付きで `Assets/StreamingAssets/Krab/ShirtMeetsLausbub/LightPresets.json` に保存する。キーは `PrefsParam.allDic` から探す（登録時に `World.` が前に付くので、後ろが一致するものも探す）。選ぶと `Show Light Fade Beats` 拍かけて数値を移し（0 ですぐ）、整数とオンオフは始めに切り替える。コンソールは「照明」パネル（演奏：チップ・次・オンオフ・暗転・フェード）と「照明の編集」パネル（すべての設定と保存・上書き・名前・並べ替え・消す）に分かれ、Lightレイアウト（F4）に並ぶ。MIDI は `Lights.Preset 1`〜`8` と `Lights.Next`。
- **客席を向いた灯の丸**（`Scripts/Shapes/WorldLightCircles.cs`）：位置と大きさは `WorldSpotlights` が計算する（`CircleCenter`・`CircleSize`・`CircleShare`、形の向きは `CircleRight`・`CircleUp`）。スポットの丸は、ショットの画角によらず `CircleFieldOfView`（55°、ズームは入れない）で吊った同じ灯から計算するので、Walk・Low・Truckで同じ丸になる（世界の光と光の筋はショットの画角のまま。ムービングビームの丸はショットの画角のまま）。p5.Unite の `TargetCameraCanvas` で描く。`最大の濃さ`（初期値 0.6）が 1 未満なら加算、1 なら上に塗る（p5.Unite の描画マテリアルは公開されていないので、`_drawingContext._material` をリフレクションで取ってブレンドを変える）。レイヤーは「Light Circles」（Unityのレイヤー29、OverlayLayerCamera の順番 10）で、`Krab/Shows/2612/Add World Light Circles` が作る。縁のぼかし（`WorldLightCircles.Soft.cs`）：レイヤーのカメラは出力へ直接描くので、p5.Unite のキャンバスは隠したカメラ（「Light Circles Canvas」、このレイヤーだけを見る、深度バッファ付きの専用テクスチャ）へ描き、そのテクスチャを `Shaders/WorldLightCirclesSoft.shader`（円盤状の24点のぼかし）で少しぼかしてレイヤーのカメラに重ねる（加算か上塗りかは丸と同じ）。
- **ムービングビーム**（`WorldMovingBeams.cs`・`.Settings.cs`、Worldカメラ）：画面の上の奥に小さく暗い灯体を横一列に吊り（カメラから `奥行き`、画面の上から `高さ` の同じ位置）、細い光の筋を下へ投げる。`向き` 0 真下・90 カメラ・マイナスで世界の奥、`傾き`・`扇` で画面の中の左右。エフェクトは縦振り（向き）・横振り（傾き）・明るさで、スポットライトとは別の値。ビームはスポットライトの後ろの灯として `WorldSpotlights` が毎フレーム `Hang` を呼び、`SetLight`（`WorldSpotlights.Lights.cs`）で同じ配列に入る（形にかかわらず丸、硬い筋、丸はスポットと同じく画面の下から上がってくる）。光は全部で16まで（`WORLD_SPOT_MAX`）。グローバル配列は最初に設定した長さに固定されるので、8 から 16 に増やしたときに名前を `_WorldLight*`（Positions・Directions・Colors・Rights）に変えた。筋の色と長さは灯ごとに `_WorldSpotBeamColors`。灯体は `SkylinePiece` の暗い粘土で世界と同じ奥行きに描く（カットアウトidなし）。出し入れはスポットライトの `灯体`（`Show Rig`）と共通で、ビーム自身の灯体の設定はない。上から見下ろすショットと Around では消える。
- **時刻**（`WorldAtmosphere.Time.cs`）：`時刻` 0が世界の見た目そのまま（昼）、0.25夕方・0.5夜・0.75霧で、その間はなめらかにつながる。空の3色・環境光の色・太陽の強さと高さ・霧の濃さが変わり、太陽は1日で1周する。`周回`（オフ・16・32・64・128拍で1日）で、物やカメラは普通の速さのまま時刻だけが早回しで回る。変わるのはシェーダーに渡す値だけで、世界ごとに保存される見た目は変えない。
- コンソールは `照明` パネル（演奏：プリセット・照明（スポットとビームをまとめて）と灯体のオンオフ・暗転）と `照明の編集` パネル（スポットライト・ムービングビーム・客席を向いた灯の丸・時刻のすべての設定。Lightレイアウトに入れた）。MIDIは `World.Spotlights.On`・`Fixtures`（灯体）・`Next Move`（次の縦振り）・`Next Flash`（次の明るさ）・`World.Beams.On`・`World.Beams.Next Move`・`Next Swing`（次の横振り）・`Next Flash`・`Lights.On`（照明のオンオフ：オンでプリセットのとおりにスポットとビームを出し、オフで両方隠す）。客席を向いた灯の円は灯体とは別のオンオフ（`World.LightCircles.On`、照明パネルの `円`）。照明がオフのときは出ない。古いSceneには `Krab/Shows/2612/Update World Arrangement` が配置と一緒に加える。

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

## 層ごとの塗りパターン・コマ落とし（Look）

`WorldCutoutFill`（被写体層の選び方とパス）・`WorldLayerEffects`（見た目）は、Worldカメラの `IWorldCutoutSubjects` が描くID（物体ごとに1つ、0は何もなし）と深度から、画面効果（霧・色調・ぼかし）の後の絵を作り直す。IDの範囲は `WorldCutoutIds`。

| 対象 | ID | 描くもの |
| --- | --- | --- |
| 動物 | 1〜 | `ArborFauna` |
| 湖の魚・岩・石・水草（湖底と泡は除く） | 10000〜 | `LakeWater`（`LakeLifeId` パス） |
| 車・バス | 14000〜 | `SkylineTraffic`（`SkylinePieceId` パス） |
| 街のビル（歩道は除く） | 20000〜 | `SkylineCity`（`SkylineBuildingId` パス） |
| 森の木 | 40000〜 | `ArborForest` |

- IDを持たない草・道・空・地面・塵・光芒、湖底と水面は背景として扱う。世界のコンポーネントが無効のときはIDを描かない。
- **層ごと**：背景の層・被写体の層（`WorldCutoutFill` で選んだ種類）・前面の層（カメラの前に配置した物、id 60000〜）が、それぞれ別の設定を持つ（キーは `Arbor Look Background …` / `Arbor Look Subjects …` / `Arbor Look Front …`、MIDIは `World.Arbor.Look Background Pattern` など）。画素の層は、その画素の物体で決まる。コマ落としでは前面も被写体として扱う。
- **塗りパターン**：`パターン` をオンにすると、`種類` の `四角`（モザイク）・`図形`（マスごとにランダムな形）・`三角`・`X`（マスの対角線）で描く（オフはそのまま）。マスは画面の中心から並ぶ格子で、マスの中心の色（中心が別の層ならその画素の色）の形を、層の地の色（パレットの1色、選ばない）の上に描く。設定は `マスの大きさ`・`明るさで大きさ`（暗いところほど形を大きく・線を太く）・`四分木`。キーは `Arbor Look <層> Pattern On` / `Pattern Kind`、MIDIは `World.Arbor.Look <層> Pattern`（オンオフ）・`Pattern Kind`（次の種類）。Consoleの層のタブは、一番上にエフェクトのボタン（パターン・塗り・単色・モノクロ・ポスタリゼーション・輪郭）、その下にパターン・ポスタリゼーション・輪郭の設定が並ぶ。`地の色を黒`（`Arbor Look <層> Black`、MIDI `World.Arbor.Look <層> Black`）をオンにすると、パレットによらずその層の地の色が黒になる（シェーダーでは地の色の番号をパレットの一つ先にして黒を表す）。
- **四分木**：マスの4点の明るさの差と、違う物体が入っているかを見て、しきい値を越えたら4つに分ける（段数 `Quadtree Levels`・しきい値 `Quadtree Detail` は保存される設定で、画面には出していない）。
- **色・加工**：`塗り` は物体をパレットの色（地の色は除く。`色 seed` で選び直し）、IDのないところを地の色にする。`単色` は層を地の次の1色で塗る（`塗り` と一緒なら、IDのないところは地の色）。`モノクロ`・`ポスタリゼーション`（段階）・`輪郭`（IDが変わる境目、手前の物体の側、色は `輪郭の色`）。陰影の作り込み・線画・反転は外した。
- **パレット**：5つ（accent5・vivid5・base4・warmBase4・mix5）、それぞれ最大5色。Consoleの塗りパネルの `パレット` タブに1行ずつ並び、名前を押すとそのパレットを使い（使っている行は左に線）、色を押すと小さなウインドウでカラーホイール（`ColorPopup`）が開いてその色を編集でき、`−`・`+` で色の数を変える。輪郭の色は使っているパレットの色と黒・白から選ぶ。PrefsGUIに保存される。Hidden シェーダーはプロパティを宣言しないので、色はC#で `.linear` にして渡す。
- **被写体の層**：動物・湖の生き物・車・桶（今は無し）・ビル・木の種類ごとのオンオフ（キーはもとの `Arbor Cutout Animals` などのまま）。選んだ種類はすべて被写体の層に入る。コマ落としの対象を背景と分けるのに使う。
- **コマ落とし**：fpsは `ShowFrameRate` の固定（30）のまま、絵の更新だけを 2・3・4・5・6・8・12コマに1回か、1/4拍・1/2拍・1拍ごとに減らす。塗りのエフェクトの1つで、背景と被写体の層それぞれの `コマ落とし` でオンにする（両方なら全体。前面は被写体と一緒に止まるので、前面のタブにはない）。`更新` は両方で共通（キーは `Arbor Look Frames Speed`、MIDIは `World.Arbor.Look Background Frames` などのオンオフ、`World.Arbor.Frames Next` で次の更新、`Frames Off` で両方オフ）。背景を止めると、止めた絵に前の被写体が残り、今の被写体が上に乗る。被写体を止めると、今の被写体の場所は背景の層に `塗り` があれば背景の地の色、なければ今の絵のまま見える。
- パスは `WorldCutoutFillPass`（IDを描く → 見た目と層のマスク → コマ落としの合成）。シェーダーは `WorldLayerEffects.shader`（パス0が見た目、パス1がコマ落とし）。設定キーは `Arbor Look …`、MIDIは `World.Arbor.Look Background Paint` など、コマ落としは `World.Arbor.Frames Next` / `Frames Off`。残像・引き伸ばし・被写体の割合は廃止した。
- それまでの静（時間を止めて切り抜きをずらす）は外した。`WorldClock` は残っていて、世界の動き（動物・車・風・草・塵・湖・光芒・カメラ・霧の拍）は今も `WorldClock` を読む（止める仕組みはない）。
- コンソールのPerformは「エフェクト」（タブは背景・被写体・前面・パレット）、「文字」（文字を出すか、Type Layoutの8つのパターンと公演のクレジット（`Credits`、`Performance/Credits/CreditsPattern.cs`。`TypeLayoutPerformance.AddPattern` で足す。左上に題と Date・Venue、右上に非公開のロゴ `StreamingAssets/Private/Shows/2612/logo-white.png` を `CreditsLogo` が四角で貼る。文言と配置はコードの定数）のチップ、`並べるもの`（文字・ロゴ・混ぜる。`TypeLayoutPerformance.LogoMode`、同じロゴの画像を `TypeLayoutPerformance.Logo` に渡し、1語をロゴ1つに、混ぜるは1語おきに置き換える。Dial は1文字ずつ。大きさは各パターンが行や升目の間隔に収める（`TypePattern.FitLogo`）。MIDI `Text.Logo Mode`）と `ロゴの大きさ`、`ソロ`・`次だけ`・`全部オフ`、文言のリストと表示のしかた。パッドは `Text.<パターン名>`・`Text.Next`・`Text.Off`）、「配置」、「照明」（Lightレイアウトには「照明の編集」もある）、「出力補正」（Performの右の列の照明の下。出力カメラの `OutputPostEffects`（Common）の設定で、プロジェクター補正とフィルムの質感。MIDIは `Output.Post.On`。`Update Show Console And Layers` がコンポーネントとシェーダーも加える）。世界の切り替え・白飛び・霧・世界を出すかはWorldsパネル、ズーム・揺れ・静止・ロールはCameraパネルにある。それ以外の設定は保管庫にあり、世界・空気と光・塗り・カメラ・文字・テンポと出力・MIDIのグループごとに日本語の名前で並ぶ（`ConsoleSettingsPanels.SetDirectory`）。レイアウトの保存キーは `2612.15`（`WorldSceneBuilder.Show.ConsoleLayoutKey`）。タイトルバーの `配置を保存` で、今のパネルの配置と大きさを今のプリセット（Perform など）として保存し、プリセットを押すとそれに戻る（View ▾ の `保存した配置を消す` で元のプリセットに戻す）。キーは ⌘S 設定の保存、F1〜F4 Perform・Bind・Tune・Light、`D` プログラムだけを全面に（`Preview` プリセット。もう一度で戻る）、Enter タップテンポ、`P` 一時停止・再生（`Time.timeScale` を 0 にして拍・世界・カメラ・文字をその瞬間で止める。タイトルバーの `一時停止 P` も同じ）、Esc カラーホイールのウインドウを閉じる、⌘F 保管庫の検索欄へ（保管庫が出ていなければTune）。`−`・`+` で部品の大きさを変え（数字を押すと100%、⌘ = / ⌘ - / ⌘ 0 でも）、レイアウトの保存キーごとに覚える。古いSceneは `Krab/Shows/2612/Update Show Console And Layers`（公演Scene。Sceneに残った `World Shapes` のオブジェクトも消す）と `Krab/Shows/2612/Update World Sample Cutout`（`Samples/World.unity`）で今の形にする。
- 「次の〜」は、本番で使うものだけ画面にボタンを置く（Cameraの `次のショット`、エフェクトの `次の更新`、照明の `次`）。選択肢は1つずつのボタンにして、それぞれ別のパッドに割り当てられるようにする（文字の `並べるもの`、エフェクトの `地の色` など。押すたびに替えたいときは「続けて覚える」で1つのパッドに並べる）。ほかのMIDI id（`World.Zones.Next`・`World.Arbor.Look Background Pattern` など）はパッド用に残っている。乱数を変えるボタンは `seed`（`色 seed`）。
- 世界のコンポーネントのMIDIパッドは `WorldMidiActions` でまとめて登録・解除する（押したときだけ動き、トグルは今の値を反転）。

## スクリプトの構成

世界全体で使うものは `Scripts/` に、世界ごとのものは `Arbor/`（森）・`Skyline/`（街）・`Lake/`（湖）・`Arrangement/`（配置）に置きます。フォルダごとに名前空間（`Krab.Shows.ShirtMeetsLausbub.World.<フォルダ>`、`Scripts` は含めない）を分けています。

| フォルダ | 中身 |
| --- | --- |
| `Scripts/` | 世界の切り替え（`WorldZones`）、時計、カリング、MIDIパッド、設定キーの接頭辞（`WorldPrefsScope`） |
| `Scripts/Cameras/` | カメラリグ（`WorldCameraRig`）、撮る対象（`IWorldStage`・`IWorldCameraSubject`）、被写界深度（`WorldFocus`） |
| `Scripts/Atmosphere/` | 空・霧・光（`WorldAtmosphere`）、チリ、光の筋、色調整、スポットライト（`WorldSpotlights`）・ムービングビーム（`WorldMovingBeams`）とそのエフェクト（`WorldLightEffect`） |
| `Scripts/Shapes/` | 客席を向いた灯の丸（`WorldLightCircles`） |
| `Scripts/Cutout/` | 被写体の層（`WorldCutoutFill`）と、層ごとの塗りパターン・コマ落とし（`WorldLayerEffects`） |
| `Shaders/` | 上のシェーダーと、各世界のシェーダーが読む霧・光（`WorldAtmosphere.hlsl`） |
| `Settings/` | 被写界深度のVolume Profile（`WorldVolume.asset`） |
| `Arbor/Scripts/Forest/` | 森（L-systemの木・配置・道・草・風） |
| `Arbor/Scripts/Fauna/` | 動物 |
| `Skyline/Scripts/` | 街（区画・建物・車） |
| `Lake/Scripts/` | 湖と湖の中（水・生き物） |
| `Arrangement/Scripts/` | 配置（並べ方・落とす・落として戻す・ひっくり返す・残像） |
| `../Performance/` | コンソール（`ShowConsole`）、照明のプリセット（`LightPresets`）、フレームレート |

- もとはArbor（森）の部品だったので、設定のキー（`Arbor Fog Density` など）、MIDI id（`World.Arbor.Camera.Next` など）、シェーダーの共通プロパティ（`_ArborFog…` など）、設定UIの見出し（`Arbor Atmosphere` など）は `Arbor` のまま。保存した設定と割り当てを保つため変えない。
- 参照の取り方：同じGameObject（Worldカメラ）の部品は `GetComponent`、別のGameObjectのもの（`WorldZones`・`WorldCameraRig`・`WorldPrefsScope` など）は `[Inject]` で受ける（`Assets/Krab/Docs/CodingStyle.md`）。

## Labsからの変更

- namespaceは `Krab.Shows.ShirtMeetsLausbub.World.*`、シェーダーは `Hidden/Krab/Shows/ShirtMeetsLausbub/*`、設定UIは `Krab.Common.Views.ISettingsTarget`（Consoleでは `Modules/Console/Runtime/Settings/` の `ConsoleSettingsUi` が描く）、MIDIは `World.Arbor.*`、設定のキーは `World.` 付き。
- `SkylineLayout`：区画(0,0)を原点に置く。中央の丸い空き地（`ClearRadius`、湖の分）。湖を渡る道の車を走らせない（`SkylineStreets` の穴）。区画ごとの範囲（カリング用）。中心の下町（`LowRadius`）。
- `SentoSea` → `LakeWater`・`SentoSeaLife` → `LakeLife`：四角い海を丸い湖に（すり鉢の湖底・岸の石・水草・緑の水、珊瑚なし）。水面は湖の円の外を描かない。銭湯（`SentoBath`・`SentoLayout`）は外した。
- `ArborLayout` / `ArborForest`：円盤の森（輪にする `Inner Radius` は公演ではなくした）。道からの帯（`Path Band`）。長い道のための節の数とサンプル数。格子による近さの判定（木が数千本でも配置が速い）。
- `WorldCameraRig`：世界ごとのショットの高さの倍率（`HeightScale`）。
- `ArborPathway`：道の地図を2048pxにした（森が広くなったため）。

## Sceneを作り直す

`Samples/World.unity` を消してから、メニュー `Krab/Shows/2612/Create World Scene` を実行する。本番Sceneへは、世界とコンソールのない状態で開いてアクティブにし、`Krab/Shows/2612/Add World And Console To Show Scene`（Graphy・出力プレビュー・設定ウインドウ（UiBuilderとMIDIのシミュレーター・バインドUI）も外す。設定の保存先は `Common/Prefs Path` の `PrefsPathStreamingAssets` にし、`StreamingAssets/Krab/ShirtMeetsLausbub/Prefs/Prefs.json` に保存してGitに残す。今あるSceneは `Update Show Console And Layers` で置き換わる）。
