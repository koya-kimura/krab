# Preset Editor

プリセットの編集・比較UI。操作は設定UI（`Krab.Common.Views.ISettingsUi`）の部品（Window / Tabs / Fold / Number / Text / Dropdown / Button）だけで組み、見た目は設定ウインドウ（Console）に任せる。表の列幅や行の並びだけはUI Toolkitで直接決める（`ShapeSynthPresetEditor.Layout.cs`）。説明文やステータスバーも置かず、表示するのは処理に失敗したときのエラー文だけ。色分けは `PresetEditorPalette` にまとめ、記号はUI既定フォントにあるもの（○ ◻ ▲ ■ ● ◆ ▼ ►）に限る。

## 開き方

`Assets/Krab/Modules/ShapeSynth/Samples/ShapeSynthPresetEditor.unity` を開いてPlayし、設定ウインドウ（Dで表示切り替え）の **ShapeSynth → Authoring → Preset Editor** のボタンで次のウィンドウを開く・閉じる（自動では開かない）。編集中のプリセットは常に背景の出力へ描画される。

| ウィンドウ | 役割 |
| --- | --- |
| Preset Editor - Visual | 開いているプリセットの編集と再生 |
| Preset Editor - Values | 共通Valueの編集（[共通Valueライブラリ](SharedValueLibrary.md)） |
| Preset Editor - Gallery | 保存済みプリセットの比較・評価 |
| Preset Editor - Value Gallery | 共通Valueを全てグラフで一覧 |
| Preset Editor - Bind | Bind列のボタンから開く。Valueの選択（popup） |
| Preset Editor - Parameters | Galleryのセルの名前から開く。そのプリセットの読み取り専用の内訳（popup） |

## Visual

- **上部**：`Name (group/name)`、New、Duplicate、保存済みのDropdownとOpen、保存状態（`● Unsaved (Cmd+S)` / `Saved`）。`group/name` の名前はPerformanceのタブ名になる。
- **再生**（Visual / Values共通）：Play / Stop、Loop、BPM、Beatスライダー。現在のBeatで評価した静止Hierarchyを背景へ描き、Playでは最長ADSRの寿命＋最大Delay（最大8拍）でループする。編集は0.3秒後に自動でCompileする。Loopで先頭へ戻るたびにプレビューのSeedを進める（編集しただけでは変わらず、調整中に値が飛ばない）。
- **Hierarchy**：Nodeをボタンで選択する（選択中は青）。種類は記号（■ Group、○ Circle、◻ Rectangle、▲ Polygon）。`▼` / `►` でGroupを開閉する。Drag & Dropで並べ替え・入れ子を変更する（端は前後、Groupの中央は子）。ドロップ先は暗い緑、今ドロップする行は明るい緑、ドラッグ中のNodeは灰色で示す。ShapeのDropdownと `+ Shape` / `+ Group` / `Delete`。
- **Inspector**：Name、Transform / Shape / Layout / StyleのFold（GroupはName / Transformのみ）。Parameterは表形式で、1行が「名前 | Base | Rand | Depth | Unit | Now | Flip | Bind」。
  - Rand / Steps / Flip / Delayは [Random / Delay / Flip](Variation.md)。
  - Depthは未接続なら灰色の「-」。Nowは、接続中・画面基準の単位・Randありのときだけ、プレビューBeatでの `Base + Depth × 信号` を出す。Rand / Flip / Delayで複製ごとに値が変わるときは先頭に「~」を付ける（それらは反映しない基準値）。
  - 必要な項目だけを出す：Fill ON時はFill Color（ピッカー）とHue / Saturation / Brightness、Stroke ON時はStroke Color・Width・Hue / Saturation / Brightness。Layoutは種類に応じた項目だけ。ShapeのFoldの先頭でAnchorを選ぶ。
- **単位**：Position / Distance / Size / Spacing / Radius は `px / xW / xH / xMin / xMax`（画面基準は倍率。0.1 xW = 画面幅 × 0.1）、Rotation / Direction / Hue は `deg / turn`、Scaleは `x`、Opacityは `0-1`。単位を変えるとBaseとDepthを換算し、出力は変わらない。保存形式は変えず、`PresetUnits` が既存のReference / Multiplier / AbsoluteValueへ対応付ける（AbsoluteValueは常に1）。Reference / Multiplier / Absolute ValueはUIに出さない。
- **Bind列**：ボタンでBindウィンドウを開く。Valueを選ぶとDepthは種類ごとの既定値（Position 100、Rotation 90deg、Hue 360deg / 1turn など）で接続する。別のValueへ切り替えたときはDepthを維持する。
- 開いているプリセットは、スクリプトの再読み込みで消える（シリアライズしない）。そのときは新規Documentに置き換えてエラー欄に表示する。保存していない編集は失われる。

## 保存と複製

- 個別のSaveボタンはなく、保存はSettingsウィンドウの **Save** ボタンか **Cmd+S**（どちらも `IUiSaveTarget.Save()`。Prefsの保存と同じ入口）。未保存の変更があるときだけ、共通Value → プリセットの順に書き込む。
- Visualの **Duplicate**：開いているプリセットを、新しいIDと「… Copy」（同名があれば番号付き）の名前で複製して開く。未保存なので、残すならSaveする。Valueは共有のまま。
- 入力欄に文字を入力している間は、UIの表示切り替えキー（D）が効かない。
- 保存先を約1秒ごとに確認し、追加・変更・削除をOpen一覧とGalleryへ反映する。読めないファイルは一覧に出さず、理由を警告行に出す。

## Values / Value Gallery

- Valuesウィンドウ：Value一覧（選択中は青）と `+ Value`、Duplicate。出力グラフ（0〜4拍、1拍ごとの補助線）にComponentを細線（ADSRは青、LFOは橙、Weight込み）、合計を白の太線で描き、Beat位置に縦線を引く。縦軸は±1を基本に、合計がはみ出すと自動で広げる。その下にName、各ComponentのFold（Weight、ADSR 5項目とAttack / Decay / ReleaseのCurve、LFO 3項目、Remove Component）、`+ ADSR` / `+ LFO`、Remove Value。
- Value Gallery：全ValueをValuesと同じ描き方の小さなグラフで6列に並べ、下に名前を出す。縦線のカーソルはVisualのPlay / Loop / Beatに従い（Value Galleryに独自の再生操作はない）、4拍より先ではグラフの右端に留まる。Valuesでの編集はその場で反映される。

## Gallery

保存済みプリセットを同時に動かして比較する。

- 6列×4行（24個）ごとのページに分け、◀ ▶ で切り替える。描画とRenderTextureは表示中のページの分だけ。Sortは Name（グループを除いた名前の順）/ Group（グループ順→名前）/ Rating（●の多い順→名前）。
- 評価：各セルの名前の下の○5つを押すとその数だけ●になり、同じ数をもう一度押すと外れる。押すたびに `StreamingAssets/Krab/ShapeSynth/Ratings.json` へ保存し、プリセットのファイルは書き換えない。
- 再生：Play / Loop / Restart、BPM、Beat欄（Visualとは独立）。Loopは各プリセットの長さ（ADSR＋最大Delay、Previewと同じ上限）で反復する。GalleryのSeedは、セルごとの「何回目のループか」から決まる。
- セルの名前を押すと「Preset Editor - Parameters」を開く。Nodeごとに、バインドされたParameterを1行ずつ「そのValueの小さなグラフ（カーソルはGalleryのBeat）」「← Value名 × Depth」「from Base（Rand・Steps）」で並べる。動かさないが既定値から変えた設定は、Nodeごとに「Fixed:」の1行にまとめる。Nodeの見出しにはAnchor・Fill/Stroke・Layoutを既定から変えたものだけを出す。ローカルValueはADSR / LFOの中身も出す。編集はVisualで行う。
- 比較対象は保存済みデータ。Visual / Valuesで編集中の未保存Documentを置き換えたり、自動保存したりしない。
- Galleryを開いている間だけ、320×180のセル用Camera / RenderTextureを生成して描く。閉じる・Component無効化でイベント購読と描画リソースを解放する。基準1920×1080でCoreを評価して縮小するので、細いStrokeの見え方は本出力と異なる場合がある。出力用Camera / RenderTextureと編集プレビューの描画先は変えない。
- 名前のボタン（Gallery、Values、Bind、InspectorのBind列）は左揃えで、入りきらない文字は「…」で切る。

## Play中にCLIからプリセットを作る

Playを止めずに、Unity CLIで作ったプリセットをGalleryで見ながら対話して調整するときの決まり。

- 作り方：`unity command script eval_file --file <C#>` で `PresetRepository` からプリセット（とValue）を保存する。evalはその場でコンパイルされるだけでドメインのリロードを起こさないので、Play中でも編集中の未保存の内容は消えない。保存の前に `PresetCompiler.Compile` を通す。
- 反映：Preset Editorが約1秒ごとに保存先を確かめ、GalleryとOpenの一覧を読み直す。Loadの操作は不要。共有Valueの扱いは [共通Valueライブラリ](SharedValueLibrary.md)。
- 開いているプリセットは書き換えない。Visualで開いているプリセットはディスクから読み直されず、次のCmd+Sでエディターの内容に上書きされるため。
- C#のコード変更はPlay中に行わない。このプロジェクトはPlay中も再コンパイルして続行する設定で、リロードにより開いているプリセットの未保存の編集が消える。コード変更が必要なときはPlayを止める。

## 実装メモ

- 窓は `ISettingsUi.Window` で作り、設定ウインドウの **ShapeSynth → Authoring → Preset Editor** のボタンから開く。Bindの選び窓とGalleryの詳細窓は押したボタンの横に開く。
- 閉じた窓は表示から外れて更新も止まり、次に開くときに作り直す。Galleryは窓が見えている間だけ描画し、閉じるとRenderTextureを解放する。
- 保存形式はSchemaVersion 7。Bindingは `ValueId` でValueを指す（[共通Valueライブラリ](SharedValueLibrary.md)）。
