# ShapeSynth ドキュメント

## 操作と仕様

- [Preset Editor](PresetEditorWorkspace.md)：編集・Gallery・保存・CLIからの作成
- [共通Valueライブラリ](SharedValueLibrary.md)：Valueの保存、ローカルValue、group/name
- [ユーザープリセットの演奏UI](UserPresetPerformance.md)：Trigger / MIDI / Hold
- [8スロットルーパー](Looper.md)
- [同梱プリセット](MotionPresets.md)：Motion（12原則）、Mono、Gen
- [検証Sceneの操作手順](../Samples/README.md)
- [実装方針と未決事項](ShapeSynthImplementationPlan.md)

## Coreと描画

- [Modulator / Parameter / Binding](ParameterAndBinding.md)：ADSR、LFO、カーブ、Reference
- [Shape / Group / Transform / 色](ShapeGroupTransform.md)：階層、Direction / Distance、アンカー、HSB、Stroke
- [Voiceと寿命](VoiceAndLifetime.md)
- [Random / Delay / Flip](Variation.md)
- [p5.Unite描画Adapter](RenderingAdapter.md)

数値Coreは `Runtime/Core/`、Unity接続は `Runtime/Unity/`、演奏UIは `Runtime/Performance/`、編集UIは `Runtime/PresetEditor/` に置く。
テストと検証SceneはGit管理し、実行ごとのログ・画像・JSON/XMLはプロジェクト直下の `Reports/`（gitignore対象）へ出力する。
