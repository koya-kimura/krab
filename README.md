# Krab

Unity製の映像制作・ライブパフォーマンス用プロジェクト。BPM同期、MIDI操作、設定UIを共通基盤として持ち、図形シンセ（ShapeSynth）・文字（TypeLayout）・画像（ImageLayer）の描画レイヤーを重ねて出力する。

- Unity `6000.3.12f1`（URP）。バージョンは `ProjectSettings/ProjectVersion.txt` を正とする。
- 映像出力：macOSはSyphon、WindowsはSpout（[WindowsSupport.md](Assets/Krab/Docs/WindowsSupport.md)）。
- MIDI機器：APC mini mk2、AKAI MPD218。未接続でも画面上のSimulatorで操作できる。

## 構成

```text
Assets/Krab/
├── Common/    共通基盤（BPM、MIDI、出力、設定UI、ルーパー）
├── Modules/   機能モジュール：ShapeSynth / TypeLayout / ImageLayer（各READMEを参照）
├── Labs/      使い心地を試す試作モジュール（Labs/README.md を参照）
├── Shows/     公演ごとのScene
└── Docs/      プロジェクト全体の資料
Assets/StreamingAssets/Krab/      フォント、画像ライブラリ、プリセット（Git管理・公開）
Assets/StreamingAssets/Private/   イベントの画像やロゴ、有料フォントなど非公開の素材（Git対象外）
```

## 再生

1. Unity Hubでこのフォルダを開く。
2. `Assets/Krab/Shows/2612_shirt-meets-lausbub/2612_shirt-meets-lausbub.unity` を開いてPlayする。
3. `D` キーで設定UIを開閉する。`⌘S`（またはUIの `Save`）で設定とプリセットを保存する。
   - `Layers` タブ：3つのレイヤーの重なり順と表示
   - `ShapeSynth` / `TypeLayout` / `ImageLayer` タブ：各レイヤーの演奏操作
   - `Common` タブ：BPM、出力解像度、Syphon/Spout
4. 出力はSyphon/Spoutで他のアプリへ送られる。Game Viewにもプレビューが出る。

各モジュールの単体の検証Sceneは `Assets/Krab/Modules/<名前>/Samples/` にある。

## 開発

- 作業ルール：[AGENTS.md](AGENTS.md)
- コーディングスタイル：[CodingStyle.md](Assets/Krab/Docs/CodingStyle.md)
- 公開してよい素材と非公開の素材：[PrivateAssets.md](Assets/Krab/Docs/PrivateAssets.md)
- テスト：Unity Test RunnerのEditModeで実行する。
