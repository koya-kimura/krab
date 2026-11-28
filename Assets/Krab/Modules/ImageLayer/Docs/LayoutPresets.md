# ImageLayer：Layoutプリセットと画像のラジオ選択

演奏中に「どう並べるか（Layout）」と「何を並べるか（Image）」を別々のラジオで選ぶ。MIDIのパッド列の1つをLayout、もう1つをImageに割り当て、配置を保ったまま素材だけを差し替えたり、素材を保ったまま配置だけを変えたりする。素材と描画の仕組みは [ImageLayerDesign.md](ImageLayerDesign.md)。

## 用語

| 名前 | 中身 | 保存先 |
|---|---|---|
| Layoutプリセット | ID、名前、配置の種類（下の18パターンのどれか）、パラメータの値 | `StreamingAssets/Krab/ImageLayer/Presets/Layouts.json`（Git管理） |
| Imageエントリ | ID、名前、Set、Clip（-1＝全Clip／番号）、Look、Frames Per Beat | `StreamingAssets/Krab/ImageLayer/Presets/Images/<ライブラリ名>.json`（Git管理） |
| Deck | Layoutラジオ1つ＋Imageラジオ1つ。A・Bの2つ。BがAの手前 | 選択中のIDはPrefs |

- 配置の種類（March、Tunnelなど）はコードで書く。同じ種類から、パラメータの違うプリセットをいくつでも作れる。
- Layoutは画像を持たない。Look（Original／Duotone／Threshold）とFrames Per Beat（連番の再生速度、既定8、拍に同期）は素材ごとに変えたいので、Image側に置く。
- パターンの「Clip」パラメータは、ImageエントリのClip一覧の中での番号になる。エントリが特定のClipに絞られていれば、どの番号でもそのClipになる。
- Imageエントリはライブラリごと。ファイルがなければ、読み込んだライブラリのSetごとに1エントリ（全Clip、Original）を作る。
- JSONはNewtonsoft.Jsonで読み書きし、`SchemaVersion`（現在1）を持つ。未知のパターン名のプリセットは値を保ったまま描かない。

## Deckとラジオ

```text
Deck A  Layout: [Off] [March] [Lineup] [Tunnel] …    Image: [animal] [shirt] [shirt 03] …
Deck B  Layout: [Off] [Center] …                      Image: [walk] …
描画 = Deck A（Layout × Image） → Deck B（Layout × Image）
```

- Layoutラジオの先頭は「Off」（そのDeckを描かない）。
- 押した瞬間に切り替える。拍の位置（BPMの拍数）はDeckをまたいで共通なので、Imageだけを替えても動きの位相は続く。
- MIDIは `MidiBindingManager.RegisterRadio` を使う。選択肢のキーはプリセットIDとエントリIDなので、並べ替え・名前の変更・追加・削除でも割り当ては外れない。選択肢の増減は `SetRadioOptions` で反映する。LEDは選択中だけ明るい（`RadioMidiAction`）。
- アクションIDは `ImageLayer.Deck A.Layout` / `ImageLayer.Deck A.Image`、選択肢のバインドIDは `<アクションID>.Option.<ID>`。
- MIDIの部品（`IMidiBindingProvider` / `IMidiBindingUi`）は任意。無いSceneでもUIのラジオで操作できる（`[Nullable]` で注入）。
- 選択中のIDはPrefs（`ImageLayer Deck A Layout`、`ImageLayer Deck A Image` など）に保存する。プリセットが消えていた場合は先頭（Layoutは「Off」）に戻す。
- 表示の切り替えと重なり順はLayer Mixer（Layersタブ）が受け持つ。ImageLayer自身に表示のトグルは無い。

## UI（設定UIの「ImageLayer」→ Performance → Image Layer）

| タブ | 内容 |
|---|---|
| Decks | All Off。Deck A・Bそれぞれに、Layoutの選択肢とImageの選択肢を縦に並べる。各行は選択ボタンとMIDIボタン。読み込めないものがあれば `Skipped:` で理由を出す |
| Layouts | プリセット一覧。追加（種類を選んでAdd）、Edit（名前とパラメータ）、Copy、↑↓、Delete。Save／Revert |
| Images | エントリ一覧。Add、Edit（Name、Set、Clip、Look、Frames Per Beat）、Copy、↑↓、Delete、Add Missing Sets（エントリの無いSetを補う）。Save／Revert |
| Library | ライブラリの選択、Compress（DXT5）、Reload、読み込み状況、問題の一覧 |
| Display | Duotone／Thresholdに使うDark／Lightの色、Thresholdの明度。全エントリ共通 |

- 編集は即座に描画へ反映する。ファイルへの保存はSaveで行い、Revertで最後に保存した内容へ戻す。Prefsの保存（Cmd+S）とは別。
- 行は、プリセットの増減・並べ替え・名前の変更のときだけ作り直す（行の中にMIDI割り当てのウインドウがあるため）。

## パターン（Layoutの種類）

各パターンは状態を持たない描画で、パラメータの定義を公開し、値を受け取って描く（`ImagePattern`）。BPMに同期し、注入がなければ120BPMで動く。乱数は `TextPicker.Hash`（seed・スロット・ステップ）、ステップは `BeatSteps.Step` を使う。Seedは0〜9999。パラメータの値が範囲外のときは丸める。Setが見つからないなど描けないときは、そのDeckだけ描かずに理由を出す。

| パターン | 配置と動き | パラメータ |
|---|---|---|
| March | 1つのクリップを横に並べた列が行進する。列ごとに向きを交互にできる | Clip, Size, Rows, Cells Per Beat, Position, Alternate |
| Lineup | セットのクリップを横に並べ、1本の基準線に立たせて連番を再生する | Count, Size, Baseline, Stagger |
| Tile | グリッドのセルごとにseed付きでランダムなクリップ。拍で選び直す | Columns, Rows, Beats Per Change, Fill, Seed |
| Scatter | ランダムな位置と角度に散らす。拍で選び直す | Count, Size, Beats Per Change, Spin, Seed |
| Fall | 回転しながら落ちる（または昇る）。通過ごとに位置とクリップを選び直す | Count, Size, Speed, Spin, Rise, Seed |
| Center | 中央に大きく1つ。足元を支点に揺れ、拍で次のクリップへ | Size, Beats Per Change, Swing, Beats Per Swing |
| Mirror | 中央線をはさんで鏡像と向かい合う。拍で呼吸する | Clip, Size, Gap, Breathe |
| Orbit | 中心の周りの円に等間隔で並べ、拍で回る（画像は正立） | Count, Radius, Size, Degrees Per Beat |
| Trail | 1つのクリップが8の字を描き、遅れたコピーが小さく薄くなりながら後を追う | Clip, Size, Copies, Lag, Beats Per Loop, Fade |
| Tunnel | 中心から入れ子に並べたコピーが外へズームし続ける。層ごとにクリップは保たれる | Layers, Size, Ratio, Beats Per Layer, Twist, Seed |
| Wave | 横一列のクリップが順番に上下し、ウェーブになる | Count, Size, Amplitude, Beats Per Wave, Phase Step, Position |
| Spiral | ひまわりの種の配置（黄金角）で中心から並べ、外ほど大きく、拍で回る | Count, Size, Spread, Degrees Between, Degrees Per Beat, Grow |
| Flash | ステップごとに位置・大きさ・クリップ・左右反転が切り替わる。短くするとストロボ | Count, Size, Size Spread, Beats Per Change, Random Flip, Seed |
| Pile | ステップごとに1つずつランダムな位置と角度で積み重なり、満杯で消えて最初から | Max Count, Size, Beats Per Item, Tilt, Seed |
| Columns | 縦の列が交互に上下へスクロールする。セルごとにクリップは保たれる | Columns, Cell Height, Cells Per Beat, Fill, Seed |
| Bounce | 横一列のクリップが拍で跳ね、着地でつぶれる。Staggerで跳ねるタイミングをずらす | Count, Size, Jump, Beats Per Bounce, Stagger, Floor |
| Radial | 1つのクリップを中心の周りに外向きに並べる。輪が回り、拍で膨らむ | Clip, Count, Radius, Size, Degrees Per Beat, Pulse |
| Parade | 奥行きの違う群衆が横切る。遠いほど小さく高く遅い。左右両方向に歩ける | Count, Size, Speed, Horizon, Both Ways, Clips Face Left, Seed |

新しいパターンは `ImagePattern` を継承して `Runtime/Performance/Patterns/` に置き、`ImageLayerPerformance` の一覧に加える。

## 構成

| 場所 | 型 | 役割 |
|---|---|---|
| Core（`Krab.ImageLayer.Core.Presets`、Unity非依存） | `PatternParameter`、`ParameterValues` | パラメータの定義（種類・既定値・範囲）と値 |
| | `LayoutPreset`、`ImageEntry`、`PresetNaming` | プリセットとエントリ、IDと名前の重複回避 |
| Performance | `ImagePattern`（18種） | パターン |
| | `ImageLayerPresetStore` | JSONの読み書き |
| | `ImageDeck` | Layout・Imageの選択とラジオのMIDI |
| | `ImageLayerPerformance`（partial：`.UI`、`.Presets`） | 読み込み、Deckの描画、UI |

Coreのテスト（`Tests/Editor/PresetTests.cs`）で、パラメータの既定値・丸め、値の独立性、IDの重複回避を確かめている。

## 未確認

- UIの操作感、実機のAPC mini mk2でのラジオとLED、見た目の最終評価。
