# Performance：ユーザープリセットの演奏UI

Performanceで使うのは、Preset Editorで作って保存したプリセット（ユーザープリセット）だけ。コードで定義する組み込みプリセットは持たない。実装は `Runtime/Performance/ShapeSynthPerformance*.cs`（`Krab.ShapeSynth.Performance`）。

Settings → ShapeSynth → Performance → **Performance** から開く。上部にLoopers（[ルーパー](Looper.md)）、その下に保存済みプリセットの一覧が並ぶ。

## 一覧

プリセットは `group/name` の `group` ごとのタブに分かれる（`group` のないものは最後の **Ungrouped**）。タブの中は名前順で、1行に1プリセット。選択中のタブは一覧を作り直しても保たれる。

```text
[プリセット名] | Trigger | MIDI | Hold MIDI
```

- **Trigger**：そのプリセットのVoiceを1つ生成する。Trigger時にファイルを読み直してCompileするので、Preset Editorで保存した変更は次のTriggerから反映される。
- **MIDI**：MIDI割り当てのウィンドウを開く（割り当て方は共通のMIDI UIと同じ）。割り当てたNoteやボタンを押すとTriggerされ、離しでは何も起きない。割り当てはプリセットIDで保存されるので、名前を変えても外れない。Action IDは `ShapeSynth.UserPreset.{プリセットID}`。割り当ての保存は、ほかのMIDI設定と同じPrefsの保存（Settingsの「Save」かCmd+S）。
- **Hold MIDI**：OneShot（押している間だけtrue）のMIDI割り当て。押すと `AutoRelease` を切ってCompileしたVoiceを作り、離すまでSustain Levelを保つ（Sustain Timeは無視）。離すとそのVoiceへReleaseを送り、Release Curveに沿って消える。Attack / Decayの途中で離したときはその時点の値からRelease。Action IDは `ShapeSynth.UserPresetHold.{プリセットID}`。TriggerとHoldは別々に割り当てられ、Holdに割り当てたパッドではHoldの挙動になる。画面上のボタンでは押下と離しを取れないので、HoldはMIDIからだけ使える。
  - 離す前にもう一度押下が来た場合（Note Offの取りこぼしなど）は、前のVoiceをReleaseしてから新しく作る。MIDIのリセットやComponentの無効化でも、保持中のVoiceはReleaseされる。
- プリセットがないときは「No presets yet. Save one in the Preset Editor.」と表示する。
- 読めないファイルやTriggerの失敗（ADSRがないプリセット、SchemaVersionが合わないファイルなど）は、一覧の下に赤い行で表示する。

## 一覧の更新

Refreshボタンはない。約1秒ごとに保存フォルダのファイル名と更新時刻を確認し、変わったときだけ読み直す。Preset Editorを別のSceneで使っていても、保存すれば一覧に反映される（保存先は `Assets/StreamingAssets/Krab/ShapeSynth/`）。

行を作り直すのは、プリセットの増減か名前の変更があったときだけ。行にはMIDI割り当てのウィンドウが含まれるので、中身の保存のたびには作り直さない。

## 乱数

Triggerのたびに、Voiceに渡すSeedを1つ進める（初期値1234）。Randは叩くたびに変わる。Seedの入力欄はない。
