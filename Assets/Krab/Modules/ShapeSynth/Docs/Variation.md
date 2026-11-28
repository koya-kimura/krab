# Random / Delay / Flip

複製ごと・Triggerごとの差を表す3つの仕組み。

| 機能 | どこで決まるか | 単位・範囲 |
| --- | --- | --- |
| Random（Base / Depth / Delayへの加算） | 評価器の構築時（Voice生成時）に、Voice Seedと出現パスから1回だけ | 各値と同じ単位。毎フレームは変わらない |
| Delay（Bindingの遅れ） | 固定値はCompile時、Random分は構築時 | 拍。0以上 |
| Flip（Depthの符号反転） | Preset Compile時（複製の番号から） | +1 / −1 |

## Core API

```csharp
var rotation = new ParameterDefinition(new ReferenceDefinition(ReferenceSource.Absolute), 90)
    .WithBaseRandom(RandomRange.Spread(45));             // 45〜135度（出現ごと・Seedごと）
var binding = new BindingDefinition(slot, depth: 0,
    depthRandom: new RandomRange(-0.04, 0.04, salt: 1), // Depthへ加算
    delayBeats: 0.25,                                     // 0.25拍前の信号を読む
    delayRandom: new RandomRange(0, 1));                  // さらに0〜1拍
```

- `RandomRange(min, max, salt, steps = 0)` / `RandomRange.Spread(±)`：有限・min<=max。値は**加算**される。`steps` が0か1なら範囲内の任意の値。2以上ならMinからMaxまで（両端を含む）を等間隔に分けたsteps個のどれか（上限1000）。
- `RandomContext(voiceSeed, path...)`：Seedと出現パスから決定的な乱数の起点を作る。`SeededRandom.Range` は同じMix64ハッシュで単発の値を返す。
- `RandomResolver.Resolve(definition, context, parameterKey)`：Random分を足した通常のDefinitionを返す。チャンネルは `(parameterKey << 32) | component`（0=Base、i+1=Binding iのDepth）。**DelayのRandomは全Bindingで共通のチャンネル**（`DelayChannel`）を使い、1つの出現（1つの複製）は1つの遅れで動く。
- `ParameterEvaluator` はRandom未解決のDefinitionを拒否する。Delay>0のBindingは `IDelayableModulator.EvaluateDelayed(now, delayBeats)` を呼ぶ（ADSR / LFOが実装。Voice開始時のBPMで拍→秒）。Delayに対応しない信号は構築時に拒否する。
- `HierarchyEvaluator.MaxDelayBeats`：全出現の最大Delay。`VoiceInstance` はこの分だけ寿命判定を遅らせ、遅れた最後の複製が終わるまでVoiceを残す。
- 遅れたADSRは開始前0、遅れたLFOは開始前は位相0の値を保つ。外部Releaseも同じだけ遅れて効く（後ろの複製が遅れて消える）。

## Preset Editor

- **Layout欄**：`Delay (beats)` と `Delay Order`。複製の遅れ = Delay × 順番の値。順番はIndex / Reverse / CenterOut（中央からの距離）/ Column / Row / Random（各複製が0〜Delayのランダム。Trigger＝Seedごとに変わる）。Layout=NoneでもRandomを選べばTriggerごとにランダムに遅れる。
- **表のRand列**：Baseに加える±の幅（Baseと同じ単位）。複製ごと・Triggerごとに別の値。例：Rotation Base 0 / Rand 180で全方向を向く。
- **Steps**：Randが0以外のときだけ、その行の下に出る。例：PositionXをCanvasWidth基準でBase 0、Rand 0.4、Steps 5にすると、毎回−0.4／−0.2／0／+0.2／+0.4（画面幅比）のどれかから出る。叩くたびに順番に巡る方式（Cycle）は未実装。
- **表のFlip列**：Bind中かつLayoutに複製があるときだけ選べる。None / Alternate（番号の偶奇）/ Column / Row / Checker（市松）で、該当する複製のDepthを反転する。
- 複製は1つずつ別のShapeDefinitionにCompileする（Flip / Delayが複製ごとに違うため）。ShapeのPositionも各複製のTransformに入れる。
- Previewは、遅れたBindingだけ `Beat − Delay` の時点で信号を計算する。Loopの長さはADSRの長さ＋最大Delay（最大8拍）。Loopで先頭へ戻るたびにPreviewのSeedを進める（[Preset Editor](PresetEditorWorkspace.md)）。
- 保存データ：`PresetParameter.Random` / `RandomSteps` / `Flip`、`PresetLayout.Delay` / `DelayOrder`。既定値は0 / 0 / None / 0 / Indexで、見た目は変わらない。
