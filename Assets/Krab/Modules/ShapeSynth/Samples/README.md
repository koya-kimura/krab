# ShapeSynth 検証Scene

Sceneを開いてPlayすれば確認できる。どのSceneも共通のDI・UI・出力（Main Camera → `OutputTextureProvider` のRT → Preview / Syphon）をCommonの構成から引き継ぐ。ShapeSynthのPrefab・Component以外の共通部分は変更しない。

| Scene | 用途 |
| --- | --- |
| `ShapeSynthPresetEditor.unity` | Preset Editorで編集・Galleryで比較する（[Preset Editor](../Docs/PresetEditorWorkspace.md)） |
| `ShapeSynthPerformance.unity` | 保存済みプリセットをTrigger / MIDIで演奏する（[演奏UI](../Docs/UserPresetPerformance.md)） |
| `ShapeSynthLooper.unity` | ルーパーの確認（[ルーパー](../Docs/Looper.md)） |
| `ShapeSynthSmokeTest.unity` | Core・描画・Voiceの数値確認デモ（下記） |
| `UiHierarchyValidation.unity` | Settings UIのカテゴリ分け確認（[Views](../../../Common/Runtime/Views/README.md)） |

保存済みプリセットは `Assets/StreamingAssets/Krab/ShapeSynth/` にある。SettingsのShapeSynth → Authoring がPreset Editor、ShapeSynth → Performance がPerformance。

## Smoke Test

`ShapeSynthSmokeTest.unity` のデモは、`ShapeSynth` 配下の4つのGameObject（`Modulator Comparison`、`Group Hierarchy`、`Renderer Checks`、`Voice Lifetime`）で、それぞれ `TargetCameraCanvas`（UCanvas）を持ち、同じOutput Cameraだけへ描く。これらは検証用のコードで、正式なShape / Binding / Voice管理の代わりではない。

- **Modulator Comparison**（`ShapeSynthSmokeTest`）
  - 上段左：シアンの円がADSRで直径を変える。上段右：オレンジの円がLFOで左右へ往復する。
  - 下段左（紫）：同じDiameter ParameterへADSRとLFOを加算する。下段右（緑）：紫と同じADSR InstanceをOpacityへ接続して明滅する（直径は一定）。
  - Inspectorで拍単位のADSR、最大直径（出力の短辺に対する割合）、色、Auto Repeat、LFOのCycles Per Beat / Phase Offset / Waveform（初期値Sine、0.25 cycles/beat）、Parameter / Binding comparisonのBase・Depth・Reference係数を変えられる。Play中の変更は開始時刻・BPMを保持して再評価するので、位相が飛ぶことがある。
  - 検証用の配置は出力Cameraの寸法から計算し、RT / Previewでは小さいYが画面の上に見える。
- **Group Hierarchy**（`HierarchySmokeTest`）：右上Aは2図形が同一Pivotの周りに回転。右中央Bは親子GroupのTransform合成（非等方・負Scaleを含む）。右下CはLFOでGroup Rotation、共有ADSRでCircleの直径とRectangleのPosition Xを変調する。灰色の点がPivot。
- **Renderer Checks**（`RendererSmokeTest`）：上端にCircle・Rectangle・Polygon。下端左は反転 / 非等方Scaleとshear、下端中央はcyan → orange → pinkの半透明3図形の重なり。静的で操作は不要。
- **Voice Lifetime**（`VoiceSmokeTest` + `ShapeSynthController`）：上部に横並びでTimer、ADSR+Timer、保持ADSR+Timerのデモ。起動時にTimer（青）とADSR+Timer（ピンク）を1つずつSpawnする。Game View左上にVoice数・現在BPM・最後のTrigger BPMと操作キーを出す（OnGUIのため、SyphonのRTには描かない）。

### 操作（Game Viewにキーボードフォーカスが必要）

| キー | 動作 |
| --- | --- |
| Space | Modulator ComparisonのADSRを再Trigger |
| R | ADSRを現在値から外部Release |
| L | LFOだけを再開始し、その時点のBPMを取得 |
| D | 共通設定UIの表示切替 |
| Z | 青のTimer-only CircleをSpawn（LFOで移動、Timer 8拍で終了） |
| X | ピンクのADSR+TimerをSpawn（ADSR 8拍、Timer 2拍。Timerが先に終わってもADSR終了まで残る） |
| V | Xで作った対象だけをRestart（青・黄のVoiceには影響しない） |
| C | 黄の保持ADSR+TimerをSpawn（Timerが終わっても残る） |
| H | Cで作ったVoiceのADSRをRelease（Release完了で終了） |

- BPMは `IBPMManager.CurrentBpm`（現在有効な値）を使い、Voiceは生成時のBPMを保持する。BPMを変更し、次拍で有効になってからZ / X / Cで再Spawnすると、新旧のVoiceがそれぞれの開始時BPMで動く。
- Core座標はCanvas中央原点・Y上向き。`Invert Target Y` でこのRT / Preview出力へ合わせる（[描画Adapter](../Docs/RenderingAdapter.md)）。

## Sceneの再構築

`Krab > Shape Synth` のメニュー（`Create Smoke Test Scene` / `Create Performance Scene` / `Create Preset Editor Scene`）が、`Editor/Scenes/` のBuilderで検証Sceneを作る。既存のSceneファイルがあるときは上書きを拒否するので、作り直すときは既存のSceneを退避してから実行する。意図的な上書きはSmoke Test Builderの `BuildFromReference(true)` をEditorから呼ぶ（参照Sceneまたは既存のSmoke Testに未保存変更があると拒否する）。Looper SceneはPerformance Sceneと同じ構成で、Editorツールはない。

## ディレクトリ

- `Scripts/`：検証用MonoBehaviour（`Krab.ShapeSynth.Samples`）。
- `Settings/`：Preset Editor Sceneが使うUI設定資産（`WorkspacePanelSettings.asset`）。
- `Generators/`：Gen系プリセットの生成スクリプト（[同梱プリセット](../Docs/MotionPresets.md)）。
