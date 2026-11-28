# 共通Valueライブラリ

Valueは全プリセット共通の部品。プリセットは「Visual（図形の階層とパラメーター）＋バインド」だけを持ち、バインドは共通ValueをValue IDで参照する。共有Valueを直すと、それを使う全プリセットが一緒に変わる。

## 用語

- **プリセット**：1回Triggerすると出る映像1つ分。名前、Visual（Root Group以下の図形の木）、各パラメーターのバインド（Value IDとDepth）を持つ。
- **Value**：ADSR / LFOのComponentを重み付きで足した信号 `Σ Weight × Component`。
- **Visual**：プリセットごとに1つ。部品化していない。

## 保存

JSONで、保存先は `Assets/StreamingAssets/Krab/ShapeSynth/`（Git管理。`PresetRepository` が読み書きする）。

| ファイル | 中身 |
| --- | --- |
| `Values.json` | 共通Value（`{"SchemaVersion": 1, "Values": [...]}`） |
| `Presets/{ID}.json` | プリセット（SchemaVersion 7。共有Valueは持たず、専用の `LocalValues` だけ持つ） |
| `Ratings.json` | Galleryの評価（プリセットIDごと0〜5。プリセットのファイルは書き換えない） |

- `PresetDocument.Values` は保存しない（`[NonSerialized]`）。読み込み時に `PresetRepository` が共通Valueを付ける。`List()` で読んだプリセットは同じValue一覧を共有する。
- `Values.json` がなければ空のライブラリ。読めなければ一覧に1件のエラーを出し、プリセットは読み込まない。
- 保存は検証してから一時ファイル経由で置き換える。
- SchemaVersion 6は「ローカルValueのない7」として読む（次のSaveで7になる）。それ以外の版は読み込まず、自動移行もしない。

## Compile

Compileでモジュレーターになるのは、そのプリセットがバインドしているValueだけ（`PresetDocument.BoundValues()`）。共通ライブラリの未使用ValueでVoiceが長くならないようにするため。Triggerには、バインドしたValueの中にADSRが1つ以上必要。

1つのParameterにBindできるValueは1つ。複数の信号が必要なときはValue内のComponentを足し合わせる。Value同士の乗算や、ADSRによるLFOの振幅包絡はできない。CompilerはBound Valueを「Componentごとに Depth × Weight のBinding」へ展開するので、Runtimeの `ParameterDefinition` の合算は変わらない。

## Preset Editorでの扱い

- Valuesウィンドウには、どのプリセットを開いていても共通Valueが並ぶ。選択は、プリセットを開き直しても保たれる。
- Save（Cmd+S）で共通Value → プリセットの順に書き込む。`Values.json` が読めなかったときは、空の一覧で上書きしないようSaveを止めてエラーを出す。
- Remove Valueは、開いているプリセットと保存済みの全プリセットのどれにもバインドされていないValueだけ有効。
- Newは、ADSRを含む共通Valueへ円のOpacityをバインドする。ADSRを含むValueが1つもないときだけ「Default ADSR」を共通Valueに足す。
- 保存先の変更検知（約1秒ごと）は `Values.json` も対象にする。Valueに未保存の編集がなければ、エディター内のValueも読み直す。未保存の編集があれば読み直さず、Valuesウィンドウに「Saveすると上書きする」警告を出す。PerformanceとGalleryは、次の一打・一覧更新から新しいValueを使う。

## プリセット専用のValue（ローカルValue）

共有のValueを部品として保ちつつ、そのプリセットだけで値を直せる。

- プリセットのJSONの `LocalValues` に持つ。`Values.json` には入らず、編集しても他のプリセットは変わらない。IDは共有Valueと重ならない（重なるとValidateで拒否）。バインドはどちらもIDで指す。
- **Bindウィンドウ**（Preset Editor - Bind）：InspectorのBind列のボタンで開く。ValueをタブごとにValue Galleryと同じグラフで並べ、名前のボタンでバインドする。**None**で外す。値の編集はここではしない（ローカルValueを除く）。
- **Copy & Bind**：今バインドしているValueをローカルValueとして複製し、バインドを付け替える（Depthは維持）。
- バインド中のValueがローカルなら、Bindウィンドウ上部にそのグラフと編集欄（Name、各Component、+ ADSR / + LFO）が出て、その場で直せる。共有のValueは、Valuesウィンドウで直すかCopy & Bindしてから直す。
- Valuesウィンドウ・Value Gallery・Bindは、ローカルValueがあると先頭に **This Preset** タブを出す。そこで `+ Value` を押すとローカルValueを足す。Duplicateは共有なら共有に、ローカルならローカルに複製する。
- Valuesウィンドウは、Nameの下に「This preset only.」か、共有なら「Shared. Editing changes N preset(s): …」（使っているプリセット名）を出す。
- 未実装：似たローカルValueを共有ライブラリへまとめる操作（AIで候補を出して人が確認する形を検討中）。

## 階層（group/name）

Valueの名前もプリセットと同じ `group/name`（`PresetPath`）。保存形式は変わらず、最初の `/` までがグループ。

- Valuesウィンドウの一覧はグループごとのタブ。順序はグループ名順で、`/` のない名前は最後の **Ungrouped**。タブの中は残りの名前の順（`PresetPathGroups.Of`）。Value Galleryはタブにせず、全グループを見出し付きで縦に並べる。
- 一覧とギャラリーには残りの名前だけを出し、Bindのプルダウンには `group/name` 全体を同じ並びで出す。
- `+ Value` はグループなしの「New Value」（同名があれば「New Value 2」…）を足し、Ungroupedのタブを開く。

## 同梱の共有Value

| グループ | 中身 |
| --- | --- |
| All Shapes | ADSRの代表形16個（Rise、Rise Hold、Rise Fall、Fall Hold、Hold など）。Linearの基準 |
| Eased | All Shapesの16個にAttack OutSine・Decay InOutSine・Release InSineを掛けた版（Slow in / Slow out） |
| Motion | 動きの語彙（[同梱プリセット](MotionPresets.md)） |
| LFO | Sine / Triangle / Sawtooth / Square × 0.25 / 0.5 / 1 / 2 周期/拍のLFO単体。揺れ用で、一打の長さは別のADSR（Opacityなど）で決める |
| ADSR | 短い一打用（`ADSR/Fast`、`ADSR/Low`） |
