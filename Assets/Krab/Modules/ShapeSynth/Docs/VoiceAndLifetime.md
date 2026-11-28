# Voiceと寿命

数値CoreがTriggerごとの信号・寿命状態を所有し、Unity側の `ShapeSynthController` が時計・BPM・描画を接続する。

## 生成と所有

- `TriggerTarget`：1つのTrigger配置を識別し、再利用可能な `GroupDefinition` を参照する。同じDefinitionを使う別配置は別々のTriggerTargetにする。
- `VoiceCollection.Spawn(target, nowSeconds, bpm, voiceSeed = 0)`：呼出し時刻とBPMを `VoiceTime` に固定してVoiceを追加する。時計・BPM管理はCoreにない。
- `VoiceCollection.Restart`：同じTriggerTarget参照のVoiceだけを置き換える。置換Voiceを先に生成・検証するので、生成に失敗しても既存Voiceは残る。同じDefinitionを参照する別TriggerTargetには影響しない。
- VoiceはそのTrigger専用のModulatorとLifetimeを所有する。共有Definitionを複数Voiceで使っても実行状態は共有しない。`VoiceSeed` は [Random](Variation.md) の起点。
- `VoiceCollection.Evaluate` は挿入順で評価し、終了判定を先に行う。終了時刻ちょうどから描画対象外にして一覧から除く。この除去は破壊的で、過去時刻へ戻しても復元しない。
- Triggerされた階層には、ADSRまたはTimerが少なくとも1つ必要（LFOのみは無効）。寿命は信号が0かどうかではなく、すべての `ILifetime.IsFinished(nowSeconds)` がtrueかで決まる。

## GroupのscopeとBinding

`GroupDefinition` の各出現位置が実行scopeを持つ。`GroupRuntimeDefinition` の `modulators: null` は親scopeのModulator一覧を継承する。明示的な空リストを含めModulatorリストを指定すると、そのGroup出現に新しいscopeを作る。Bindingの添字は、最寄りの明示scope内の順序付きslotを指す。

Timerは `GroupRuntimeDefinition.Timers` に置き、Group出現ごとにVoice開始時の `VoiceTime` で計時する。TimerはBinding slotにならない。`modulators: null` で信号を継承してもTimerは追加できる。`GroupRuntimeDefinition` 自体がnullなら親scopeをそのまま通す。

同じscopeの複数slotが同一のsource Definitionを参照する場合、実行Instanceは1つにまとめ、scope内の各slotから同じ状態を参照する。別のGroup出現や別Voiceではまとめない。同一ADSR sourceを同じscope内で異なる `AutoRelease` にすると拒否する。

```csharp
var runtime = new GroupRuntimeDefinition(
    modulators: new[] { new ModulatorSlotDefinition(adsr), new ModulatorSlotDefinition(lfo) },
    timers: new[] { new TimerDefinition(8) });
var target = new TriggerTarget(new GroupDefinition(transform, runtime, shape));
var voice = collection.Spawn(target, nowSeconds, currentBpm);
```

## 寿命とRelease

ADSRは `IModulator` と `ILifetime`、Timerは `ILifetime` のみ、LFOは `IModulator` のみを実装する（[Modulator / Parameter / Binding](ParameterAndBinding.md)）。

- Timer：拍数のDurationをVoice開始時BPMで秒へ換算し、開始時刻以上かつ経過拍がDuration以上で終了する。0拍Timerは開始時刻で終了する（開始より前の評価では終了扱いにならない）。Timerの終了は他のLifetimeに作用せず、自動Releaseも起こさない。
- `VoiceInstance.Release(nowSeconds)`：Voice内のADSRだけへ外部Releaseを送る。`AutoRelease` が無効なADSRは、これを受けるまでSustainを保つ。
- ADSRが終了してもTimerなど別のLifetimeが残れば、Voiceは存続する。Timerが終了しても保持中のADSRが残れば同様。
- Delayのある複製があるときは、Lifetimeを `now − MaxDelay` で判定し、遅れた最後の複製が終わるまでVoiceを残す。
- 検証：Durationは有限かつ非負、BPMは有限かつ正、時刻は有限。負の絶対時刻はVoiceTimeと同じく許容する。

## Unity接続

`ShapeSynthController`（`Krab.ShapeSynth.Unity`）は `TargetCameraCanvas` とOutput Cameraを使い、`Time.timeAsDouble` と呼出側が渡す現在有効なBPM（`IBPMManager.CurrentBpm`。予約値ではない）でSpawn / Restart / Releaseする。毎フレーム `VoiceCollection` を評価し、`DrawItem` をCameraへ送る。ControllerはBPMを取得しない。

## 未対応

永続的なVoice ID、任意Voiceの検索・個別停止、Voice数の制限・Pooling、配置の保存形式。必要になったとき設計する（[実装方針と未決事項](ShapeSynthImplementationPlan.md)）。
