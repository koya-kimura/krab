# ShapeSynthの8スロットルーパー

Performanceの上部に、8スロットのルーパーがある。プリセットのTrigger / Holdを録音して反復再生する。

## 構成

ルーパーはCommonの3層に分かれ、MIDIは任意の追加部品にしている（詳細は [Commonのルーパー](../../../Common/Docs/Looping.md)）。

```text
Common/Runtime/Looping/
  Core/   EventLooper・LooperBank（8スロットの録音→再生→クリア）  ← Unity・MIDIに非依存
  Views/  LooperBankUi（RosettaUIの行）                          ← MIDIに非依存
  Midi/   LooperBankMidi（Cycle / ClearのMIDI Action・LED）       ← CommonのMidiを使う部分
```

ShapeSynth側（`ShapeSynthPerformance.Looper.cs`）は `LooperBank<LoopNote>` を持ち、時計とプリセットの発火を接続する。MIDIが注入されている場合だけ `LooperBankMidi` を付け、UIにMIDI学習ボタンを差し込む。

## 時計と同期

スロットごとに、状態表示の右の `Sync: Free` / `Sync: BPM` ボタンで切り替える（既定はFree）。切り替えるとそのスロットはクリアされる（位置の単位が秒と拍で違うため）。設定は `ShapeSynth.Looper.{番号}.BpmSync` としてPrefsに保存される（Saveで永続化）。

- **Free**：時計は `Time.unscaledTimeAsDouble`（実時間の秒）。録音開始から停止までの実時間をそのままループ長にし、BPMを変えてもループの長さとリズムは変わらない。クオンタイズ・カウントインはしない（停止が2.075秒なら2.075秒で反復）。長さの単位は `s`。
- **BPM**：時計は `IBPMManager.Beat`（拍）。BPMを変えるとループもテンポに追従する。長さの単位は `beats`。録音を止めたとき、Commonの `LoopWindow.SnapToGrid` で1小節＝4拍のグリッドに合わせる。
  - 原点：録音開始に最も近い小節頭。少し早く押した音はループ末尾へ、少し遅く押した音は先頭付近へ入る。
  - 長さ：原点から停止までを最も近い小節数に丸める（最低1小節）。丸めではみ出した音はループ内へ折り返す。
  - 再生開始：停止した時点以降の最初の小節頭。それまでは発火しない。
  - 個々の音の位置はクオンタイズしない。
  - 例：0.2拍目でRecord、15.7拍目でPlay → 原点0、長さ16拍、16拍目から再生。16.3拍目でPlayすると、長さ16拍、20拍目から再生。

BPMは各Voiceの生成時に使うだけで、Freeのルーパーの時計には使わない。

## 操作

専用検証Scene：`Assets/Krab/Modules/ShapeSynth/Samples/ShapeSynthLooper.unity`（通常の `ShapeSynthPerformance.unity` にも同じUIが出る）。

1. Playして Settings → ShapeSynth → Performance → Performance を開き、上部のLoopersを展開する。
2. Loop 1のRecordを押す。
3. 下のプリセットタブからTriggerする（MIDIで叩いた発火も録音される）。
4. Recording → Playを押すと、その瞬間から反復する。
5. Playing → Clear、またはClearで内容を消して停止する。

8スロットは独立で、複数のスロットへ同時に録音でき、複数のフレーズを重ねて再生できる。空の録音を再生しようとするとIdleへ戻る。

## MIDI

各スロットに2つの割り当てがある。

- 状態ボタンの横のMIDI：1回でRecord → もう1回でPlay → もう1回でClear。LEDはIdle=灰、Recording=赤、Playing=緑。
- Clear横のMIDI：そのスロットだけをクリア。

Action IDは `ShapeSynth.Looper.{1〜8}.Cycle` / `ShapeSynth.Looper.{1〜8}.Clear`。機器への既定割り当ては追加しないので、既存のプリセット操作やフェーダーを奪わない。

ループの内容はセッション中だけ保持する（MIDIの割り当てだけが保存される）。Component無効化・Play終了時は録音内容をクリアし、ルーパーのMIDI Actionを解除する。

## 記録と再生の規則

- 記録対象は、成功した手動のプリセットTriggerとHold。UI / MIDIの入口を共通にする。ループ再生から生まれたTriggerは録音しないので、別スロットの録音に既存ループが混ざらない。
- 一覧の番号ではなくプリセットIDを保存する。名前やタブを変えても対象は変わらない。
- 再生時は既存の経路でプリセットを読み直してCompileする。保存した変更は次の発火から反映し、Seedも新しいVoiceごとに進める。
- プリセットが削除された・不正になったときは、影響を受けたスロットだけ停止してエラーを表示する。他のループや手動演奏は続く。
- Clearは以降の発火を止める。すでに出ているVoiceは元の寿命まで残り、Holdで保持中のVoiceはReleaseされる。
- 長いフレーム停止ではCoreの上限を超える期限超過イベントを破棄し、UIに通知する。
- 再生はフレーム単位の即時Trigger。予定時刻へさかのぼってVoiceを生成する仕組みはない。

### Hold（押している間だけ保持）

Hold（OneShot）で叩いた音は、押下と離しを同じHoldIdを持つ2つのイベント（`LoopNote.HoldStart` / `HoldEnd`）として記録する。再生でも押下でSustainを保持したVoiceを作り、離しの位置でReleaseする。

- 離しが記録されていない（録音停止時にまだ押していた）場合は、次の周の同じ押下で前のVoiceをReleaseする。つまりループ長で切れる。
- 小節への折り返しで離しが押下より前に来ても、前の周のVoiceをReleaseする形で長さが保たれる。最初の周に対応する押下のない離しは何もしない。
- スロットをClear / 停止すると、そのスロットが保持中のVoiceをReleaseする。

## 未対応・未検証

録音の保存、オーバーダブ、停止内容を保持した再開は未対応。実機MIDI、長時間のライブ運用、Windowsは未検証。
