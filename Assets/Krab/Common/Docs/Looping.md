# イベントルーパーCore

ShapeSynthのルーパーから利用する、Unity非依存の記録・再生処理。

## 責務と依存

`Assets/Krab/Common/Runtime/Looping/Core/` の `Krab.Common.Looping.Core` は `noEngineReferences: true`。Unity、BPMManager、MIDI、描画、ShapeSynthを参照しない。

`EventLooper<T>` が記録するのは、呼び出し元が渡したPayloadと時刻の組である。秒か拍かはCoreには定義しない。同じ単調な時計・単位でStart／Record／Finish／Advanceを呼ぶ。ShapeSynthはPayloadに `LoopNote`（プリセットIDとTrigger／Hold開始／Hold終了）、時計にスロットごとの実時間の秒（`Time.unscaledTimeAsDouble`）または拍（`IBPMManager.Beat`）を使う。

```text
Common.Looping.Core  ←  ShapeSynth.Performance
                        ├ 実時間の秒を渡す
                        ├ 手動TriggerでプリセットIDを記録
                        ├ 再生イベントでShapeSynthを発火
                        └ 設定UIと既存MIDIへの接続
```

将来、文字や画像等にも適用する場合は、それぞれがPayloadと発火処理を用意する。共通Coreへ描画種別を追加しない。現段階では共通の汎用イベントバスや永続化まで広げない。

## 8スロットのバンクとUI・MIDI

- `LooperBank<T>`（Core）：複数のEventLooper。時計は全スロット共通の `Func<double>` か、スロットごとの `Func<int, double>` で渡す。スロットごとのグリッド長 `Func<int, double>`（0で自由長）を渡すと、録音停止時にそのグリッドへ合わせる（`GetGridLength(slot)`）。時計の単位を変えるスロットは先にClearする。`Cycle(slot)` で Idle → Recording → Playing → Idle（p5版の1ボタン操作）、`Clear(slot)`、`Record(payload)` は録音中の全スロットへ記録、`Advance(slot, output)` で再生。状態が変わると `StateChanged(slot)`。
- `ILooperBank`（Core）：Payloadに依存しない操作面。UIやMIDIなどの入力部品はこれだけを見る。
- `LooperBankUi`（`Views/`、namespace `Krab.Common.Looping.Views`）：`ISettingsUi` で作る行（Cycle・Clear・状態）。`LooperBankMidi` の接頭辞を渡すとボタンにMIDIのIDが付き（ConsoleでLearnできる）、`IMidiBindingUi` を渡すと各ボタンの横にMIDI設定ボタンが付く。スロットごとの設定（時計の切り替えなど）は `Func<int, VisualElement>` で差し込む。
- `LooperBankMidi`（`Midi/`、namespace `Krab.Common.Looping.Midi`）：任意。`MidiBindingManager` に、スロットごとの3状態Cycle（LED：灰／赤／緑）とClearのActionを `{接頭辞}.{番号}.Cycle|Clear` で登録する。保存されたState値は復元せず、常に実際のスロット状態へ揃える。Disposeで登録を解除する。

ViewsとMidiはCommon本体（`Krab.Common`）の同じasmdefに入るため、Coreのasmdef（`noEngineReferences`）でMIDI非依存を保証し、ViewsとMidiはフォルダとnamespaceで分ける（ViewsはMIDIのIDとボタンを受け取るだけ）。MIDIを使わない利用側は `LooperBankMidi` を生成しなければよい。

## 操作とAPI

- `StartRecording(position)`：旧内容を消して録音開始。
- `Record(payload, position)`：Recording中だけ記録。録音開始からの相対位置と入力順を保持。
- `FinishRecording(position)`：実際の経過位置をループ長にし、停止位置を再生の原点としてPlayingへ。空録音／長さ0はIdleへ戻る。
- `FinishRecording(position, origin, duration, playbackStart)`：明示したループ枠でPlayingへ。各イベントは `origin` からの位置を `duration` で折り返して並べ直し（同時刻は録音順）、最初の周は `playbackStart`（`position` 以降）から始まる。空録音はIdleへ戻る。
- `LoopWindow.SnapToGrid(recordStart, stop, gridLength)`：原点を最寄りのグリッド線、長さを最寄りの整数グリッド数（最低1）、再生開始を `stop` 以降の最初のグリッド線にした枠を返す。浮動小数の誤差で1グリッド遅れないよう、グリッド線直後（1e-6以内）の停止はその線として扱う。
- `Advance(position, output)`：現在位置までに到来したイベントをoutputへ追記。各イベントのPositionは予定された絶対位置。同じ時刻を再度渡しても二重発火しない。
- `Clear()`：内容・カーソル・状態を初期化。

StateはIdle、Recording、Playing。Coreはクリック順や8スロットを知らない。それらは接続側の操作方針である。

## 境界条件

- NaN／Infinity、処理中の時計の逆行を拒否する。新しいStartRecordingは時計の原点を取り直せる。
- 同時刻のイベントは録音順。前周末尾と次周先頭が同じ時刻の場合は、前周末尾を先に返す。
- フレームが複数周をまたいでもイベントを列挙する。ただしAdvance一回につき先頭256件を上限にし、それ以外の期限超過分は破棄する。次フレームに同じ滞留分を再放出しない。
- 破棄数はDroppedEventCountに累積し、上限では飽和する。利用側で表示・計測に使える。
- Coreはコールバックを実行しない。返却リストを利用側で処理し、再生が再録音されるか等も接続側で決める。

## テスト

`Assets/Krab/Common/Tests/Editor/Looping/`（asmdef `Krab.Common.Looping.Core.Tests`）。グリッド合わせ、同時刻・周回の順序、空・長さ0、再録、時刻不正、長い停止からの復帰などを確かめる。

ShapeSynth接続と使用手順は [ShapeSynth Looper](../../Modules/ShapeSynth/Docs/Looper.md) を参照。
