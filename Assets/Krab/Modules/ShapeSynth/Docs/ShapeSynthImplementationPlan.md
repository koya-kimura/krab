# ShapeSynth：実装方針と未決事項

## 実装済み

- Unity非依存のCore：VoiceTime、ADSR、LFO、Parameter / Binding、Shape / Group / Transform、VoiceとLifetime、Random / Delay / Flip。
- p5.Unite描画Adapter。指定Cameraへ描き、既存のCamera → RenderTexture → Preview / Syphonへつなぐ。
- `PresetDocument` / `PresetCompiler` / `PresetRepository`：編集・Compile・JSON保存（現行SchemaVersion 7）。共通Valueとプリセットは `Assets/StreamingAssets/Krab/ShapeSynth/` でGit管理する。
- 設定UI（ISettingsUi）で組んだPreset Editor（Visual / Values / Gallery / Value Gallery）。
- ユーザープリセットの演奏UI、MIDI Trigger / Hold、8スロットルーパー。

対応する仕様は [Docs/README.md](README.md) の各文書を参照。

## 保存データの互換性

旧版のプリセットJSONは読み込まない（SchemaVersion 6だけは「ローカルValueのない7」として読める）。読めないファイルは、一覧にエラーとして出る。移行処理は持たない。

## 既存基盤との接続

- Core asmdefの `noEngineReferences` を維持する。CoreからCommon・UI・描画へ依存しない。
- Trigger時の `IBPMManager.CurrentBpm` とゲーム時間を取得して `VoiceTime` へ渡す。生成済みVoiceのBPMは固定する。累積BeatやBPMの予約値をVoiceの時計にしない。
- 共通のDI、設定UI（UiBuilder / ISettingsUi）、MIDI Action / Bindingを再利用する。MIDI割り当ての永続化は明示的なPrefsのSaveで行い、プリセットJSONの保存とは別。
- `OutputTextureProvider` がRenderTextureの生成・再生成・解放を所有する。Preview / SyphonはTextureChanged経由で更新する。

## 未決（未実装・未合意）

大きな仕様変更は、依頼範囲と仕様を合意してから実装する。

- MIDIの扱い：ベロシティ、同じプリセットを複数のパッドで同時にHoldする扱い。
- 最大Voice数、Pooling、想定負荷・FPS・GCの基準と測定。
- 演奏中のDefinition変更を既存Voiceへ反映する仕様（現在は生成時のスナップショット）。
- ゲーム時間以外の時計、明示的なトランスポート、厳密な拍同期（ルーパーのBPM同期は小節への丸めのみ。[ルーパー](Looper.md)）。
- ADSRの積分値、Triggerをまたいで積み重なる値。
- RandomのCycle（叩くたびに順番に巡る）、似たローカルValueを共有ライブラリへまとめる操作。
- Windows（Spout）での描画・性能、実機MIDI、長時間の公演運用の検証。

検証Sceneの操作は [Samples README](../Samples/README.md)。
