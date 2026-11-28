# 同梱プリセット（Motion / Mono / Gen）

`Assets/StreamingAssets/Krab/ShapeSynth/` に入っている演奏用プリセットの方針と作り方。共通Valueの仕組みは [共通Valueライブラリ](SharedValueLibrary.md)。見た目と動きの評価は本人がGalleryとValue Galleryで行い、対話で調整する。

## 共通の方針

- 1つのプリセットは1種類のShape（Layoutによる複製は可）、色は白、共有Valueだけを使うワンショット。Staging・Solid Drawing・Appealのような原則は単独のプリセットにせず、全体で守る指針とする。
- 一打は0.5〜3拍程度。主役は1つ。
- 名前は `group/NNN 名前`（Gen、Mono、Motion、グループなし）で、全体で通し番号を持つ。IDは名前を変えても変わらない（MIDI割り当てはそのまま）。
- 位置は決まった位置（画面の1/5・1/4・1/2など）から出すために、RandomのStepsとAnchorを使う（[Random / Delay / Flip](Variation.md)、[アンカー](ShapeGroupTransform.md)）。

## Motion：12原則

[ディズニーの12原則（R38）](../../../Docs/VJ/References.md#r38--アニメーションの12原則)を、ShapeSynthの機能だけで表した5個。地面・支点などの「物」を置かず、白い線と正方形だけで、原則を動きの質として表す。動きの「語彙」は共有Valueの **Motion** グループに置き、プリセットが組み合わせる。プリセット固有の調整はそのプリセットのローカルValueで行う。

### 共有Value（Motion）

単位は拍。いずれもADSR 1つ。

| Value | Attack | Decay | Sustain | Hold | Release | 形 |
| --- | --- | --- | --- | --- | --- | --- |
| Motion/Pop | 0.25 OutBack | 0 | 1 | 0.75 | 0 | 0→1で少し行き過ぎて止まる（決めポーズ） |
| Motion/Windup | 0.5 InBack | 0 | 1 | 0.5 | 0 | 一度0より下（約−0.1）へ振れてから1へ（予備動作） |
| Motion/Drop | 0 | 0 | 1 | 0 | 1 OutBounce | 1から0へ落ち、弾みながら止まる |
| Motion/Wobble | 0.5 OutElastic | 0 | 1 | 0.5 | 0 | 1の周りで揺れて収まる |
| Motion/Impact | 0.36 InExpo | 0.15 OutQuad | 0 | 0 | 0 | ほぼ0のまま待ち、0.36拍で一瞬だけ1。DropのOutBounceが最初に着地する時刻に合わせた |
| Motion/Fade | 0 | 0 | 1 | 0.5 | 0.5 InQuad | 1のまま、最後の0.5拍で消える |

### プリセット

座標はCanvas中央が原点、Y上向き。大きさと位置は画面の短辺に対する比（xMin）。

| プリセット | 主な原則 | 構成 |
| --- | --- | --- |
| Motion/Squash | Squash & Stretch、Timing | 横長の棒1本。横1.6倍・縦0.3倍に潰れた状態で現れ、Wobbleで元の形へ揺れ戻る（ScaleX = 1.6 − 0.6 × Wobble、ScaleY = 0.3 + 0.7 × Wobble）。OpacityはFade |
| Motion/Anticipate | Anticipation、Exaggeration | 放射状の短い線16本（Layout Circle、FaceOutward）。Radius = 0.12 + 0.33 × Windupで、一度内へ寄ってから大きく広がる |
| Motion/Follow | Follow-through、Overlapping Action | 縦線9本（Row、Delay 0.05拍・CenterOut）。ScaleY = Wobbleで、中央から順に伸び、少し行き過ぎて収まる |
| Motion/Arc | Arcs | 円周上の正方形6個（FaceOutward）のGroupを、Rotation = −90 + 90 × Sweepで4分の1周だけ弧に沿って回し、揺れて止める。Sweepはこのプリセットのローカル値（Attack 1拍 OutElastic、Hold 0.5拍） |
| Motion/Pose | Pose to Pose、Slow in/out | 正方形25個（Grid 5列、Delay 0.03拍・CenterOut）。Scale = Pop、Rotation = 45 − 45 × Popで、中央から順に回り込んで決めのポーズで止まる |

Motion/DropとMotion/Impactは、これらのプリセットでは使っていない（共有Valueとしてだけ残している）。

## Mono

全てRectangle（Layout複製は可）だけで作った短い一打。画面の1/5・1/4・1/2のような決まった位置・大きさを使う。例：Column Rise（幅1/5の柱が5か所のどれかで下から伸びて戻る。Anchor Bottom、X Steps 5）、Band Wipe、Full Wipe、Grid Pop、Tick Burst（Windupで一度寄って広がる）、Line Curtain、Corner Grow（Anchor BottomLeft）、Quarter Turn、Flash など。一覧はGalleryの `Mono/` を参照。

## Gen：自動生成

出力の絵を想定せずにランダムにバインドし、数値で「マシな動き」だけを残したもの（`Gen/NNN …`、名前は「番号 形 Layout 動かしたParameter」）。

- 生成：Rectangle / Circleの1ノード（Layout複製は可）、白。大きさ、Anchor、枠線、Layout（None / Row / Column / Grid / Circle、数、間隔、FaceOutward、Delayと順番）、単独のときは位置のSteps 3か5をランダムに選ぶ。OpacityにはADSRのValue（Eased / Motion / ADSR/Fast）を必ずバインドして一打の長さにする。動かすParameterを1〜2個選び、Eased / Motion / LFOのValueをバインドする。乱数の種は固定。
- ふるい分け（一打を24点で評価）：長さ0.5〜4拍、図形の中心の85%以上が画面内、24点の30%以上で不透明度0.2超、動きの量（中心位置と大きさの変化の合計）が0.08〜6、すでに残したもの（保存済みの全プリセットを含む）と動きの曲線の平均差が0.02以上。
- 生成スクリプト：`Assets/Krab/Modules/ShapeSynth/Samples/Generators/` の `GenPresets.csx.txt`（最初の100個）、`GenPresetsMore.csx.txt`（追加分。合計が目標数になるまで作る）、`GenPresetsRedo.csx.txt`（既存の番号とIDを保ったまま中身を作り直す）。Unity CLIの `script eval_file` 用で、型名を完全修飾名に置き換えてから実行する。同名は飛ばすので、途中で止まっても再実行できる。
- 追加・作り直しのあとは、全プリセットの名前をグループ順（Gen、Mono、Motion、グループなしは最後）・元の番号順に001から付け直す。IDは変えない。Visualウィンドウで開いている未保存のプリセットは書き換えない。

Gen / Monoの見た目の良し悪しは未確認で、Galleryで選ぶ。
