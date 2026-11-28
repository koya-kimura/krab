# Modulator / Parameter / Binding

数値Coreの信号（ADSR・LFO）と、それをParameterへ接続する仕組み。Unity・p5.Unite・MIDI・Prefsには依存しない。

## 信号の土台

| 型 | 役割 |
| --- | --- |
| `IModulatorDefinition` | 種類ごとの不変設定。`Create(VoiceTime)` でTriggerごとの独立した状態（`IModulator`）を作る。ADSR / LFOが実装する |
| `IModulator` | `Evaluate(double nowSeconds)` で数値を返す |
| `IDelayableModulator` | `EvaluateDelayed(now, delayBeats)`。Delayに対応する信号（ADSR / LFO） |
| `IReleasable` | Voiceのrelease通知を受ける信号。`VoiceInstance` はADSRを名指しせずこれに通知する |
| `ModulatorSlotDefinition` | `Definition` とADSR専用の `AutoRelease` を持つスロット |
| `PresetCompiler.ModulatorDefinition(PresetComponent)` | 編集DTOからCore設定への唯一の変換。Preset EditorのSignal Graphもここを通して標本化する |

新しい種類を足すときは、Definition・Instance・`ModulatorKind`・`PresetComponent` のフィールド・`ModulatorDefinition` の分岐・Editorの表示を揃える。

時刻とBPMは `VoiceTime`（開始時刻と開始BPMを固定）が持つ。評価は指定秒の値を直接返し、更新順や呼出回数に依存しない。

## ADSR

0→1（Attack）→Sustain Levelへ減衰（Decay）→Sustain Timeの保持→0（Release）。時間は拍で、開始時のBPMで秒へ換算する。

- `AutoRelease` が有効ならAttack+Decay+Sustain Time後にReleaseへ進む。無効なら外部Releaseを待つ（Holdで使う）。
- 外部Releaseは、その時点の値からRelease Curveに沿って0へ下がる。最初のRelease時刻だけを記録し、繰り返しのReleaseでランプを再開しない。
- 各区間（Attack / Decay / Release）に `EasingCurve` を付けられる。区間の値は「始まりの値 + (終わりの値 − 始まりの値) × カーブ(進み)」。既定はすべてLinear。Sustainは一定値でカーブを持たない。
- `EasingCurve`：Linear、Sine / Quad / Cubic / Expo / Back / Elastic / Bounce のIn・Out・InOut（22種、式はeasings.net準拠）。`EasingFunctions.Evaluate` は進みを0〜1にClampし、両端は全種類で正確に0と1。Back・Elasticは途中で範囲外へ出る（意図した挙動）。NaNは例外。
- 値が戻らない動きは1回のTriggerの中で表す。Triggerをまたいで値を積み重ねる仕組みはない。

## LFO

- `LfoDefinition(cyclesPerBeat, phaseOffset = 0, waveform = Sine)`：不変で共有可能。`LfoInstance` がVoiceTimeの開始BPMを固定して評価する。
- CyclesPerBeatは有限かつ非負。0は位相オフセットで停止。負の周波数（逆再生）は未対応。
- PhaseOffsetは1周期=1。任意の有限値を `[0, 1)` へラップする。開始前はElapsedBeats=0として、その位相の値を返す（ADSRのような開始前の無音化はしない）。
- 波形：Sineは `sin(2πphase)`。Triangleは位相0で0、1/4で+1、3/4で-1。Sawtoothは-1から上昇し1周期で-1へ戻る。Squareは前半+1、後半-1（1/2境界は-1）。
- 数値安定性のため、経過拍を `1 / CyclesPerBeat` の周期で剰余してから乗算する。VoiceTimeの減算・拍換算がオーバーフローする極端な時刻は `ArgumentOutOfRangeException`。
- LFOは寿命を持たない。TriggerにはADSRまたはTimerが必要（[Voiceと寿命](VoiceAndLifetime.md)）。

## Parameter / Binding

```csharp
var definition = new ParameterDefinition(
    new ReferenceDefinition(ReferenceSource.Absolute, absoluteValue: 400),
    baseValue: 0.5,
    new BindingDefinition(modulatorIndex: 0, depth: 0.5),
    new BindingDefinition(modulatorIndex: 1, depth: 0.2));
var parameter = new ParameterEvaluator(definition, new IModulator[] { adsr, lfo });
var value = parameter.Evaluate(nowSeconds, new ReferenceContext(1920, 1080));
```

式は `Reference × (Base + Σ Depth × Signal)`。加算はBindingの順序どおりで、正規化やClampはしない（出力は負数や1超でも返す）。

- `BindingDefinition(modulatorIndex, depth)`：呼出側が用意する信号一覧のスロット番号とDepth。実行状態を持たない。ランダム・遅れの拡張は [Random / Delay / Flip](Variation.md)。
- `ParameterDefinition`：不変の数値レシピ。
- `ParameterEvaluator`：生成時にBindingのスロットを既存Instanceへの参照として解決し保持する。Instanceの生成・複製・Releaseはしない。呼出側の一覧を後から差し替えても接続は変わらない。再Triggerで新Instanceを使うときはEvaluatorを作り直す。
- 同じスロットを複数Parameterが参照すると、同じInstanceを共有する。ReleaseはそのADSRへ一度送れば全参照先へ反映される。

### Reference

| Source | 評価値 |
| --- | --- |
| Absolute | AbsoluteValue × Multiplier |
| CanvasWidth | Context.CanvasWidth × Multiplier |
| CanvasHeight | Context.CanvasHeight × Multiplier |
| MinDimension | min(Width, Height) × Multiplier |
| MaxDimension | max(Width, Height) × Multiplier |

`ReferenceContext(width, height)` は有限かつ非負のCanvas寸法（単位は呼出側で統一）。評価時に解決するので、別寸法を渡せばリサイズに追従する。実際の出力では出力CameraのRTピクセル寸法を渡し、UCanvasの寸法には依存しない。

### 検証

不明なReferenceSource、負のスロット、NaN/Infinity、負のCanvas寸法、null、欠落した参照先スロットは拒否する。信号・各寄与・加算途中・最終積が非有限なら例外にし、ReferenceやDepthが0でも不正な信号を隠さない。

### 制約

- スロットは小さなローカル番号で、永続IDやグラフではない。順序を変えるときはBinding番号も対応させる。
- Modulatorの生成・寿命・所有権は呼出側（Voice）にある。
- Coreの型はUnityのシリアライズ都合で崩さない。保存・編集用のDTO（`Preset*`）とは分ける。
- Commonの `Krab.Common.Midi.Core.Param<T>` とは独立で、変更通知やMIDI割り当てを扱わない。
