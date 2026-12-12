# Console の設計と使い方

## 画面の組み立て

`ConsoleRoot`（`UIDocument` と同じGameObjectに付ける）が、Start時に画面を作る。

```
タイトルバー  [TitleLeft: ◆ krab / 副題 …] [TitleCenter …] [TitleRight … プリセット View▾]
ドック        列 | 列 | 列   （各列にパネルを縦に積む）
ステータスバー [StatusLeft …] [StatusCenter …] [StatusRight …]
```

- パネルは `IConsolePanel`、バーの部品は `IConsoleBarItem`。
- コードから `ConsoleRoot.Register(...)` で登録する。Awakeで呼べば最初の画面に入る。画面ができた後に呼ぶと、その場で追加して表示する。Sceneを探して集めることはしない（公演側はDIで受け取った部品から登録する）。
- 1つのコンポーネントで複数のパネルを出すときは、`ConsolePanel` / `ConsoleBarItem` に生成関数を渡す（`Samples/Scripts/ConsoleSample.Panels.cs`）。

```csharp
console.Register(new ConsolePanel("camera", "Camera", () => ConsoleUi.Stack(
    new SegmentedControl(new[] { ("move", "移る"), ("cut", "カット") }, fullWidth: true),
    ConsoleUi.KnobRow(new Knob(zoom), new Knob(fNumber)))));
```

- パネルの中身は、初めて表示されたときに1回だけ作られる。閉じても破棄せず、再表示で同じ要素を戻す。
- `Scrollable`（既定 true）がfalseのパネルは、中身がパネルいっぱいに広がる（プレビューなど）。

## レイアウト

Coreの `DockLayout` が「列の並び・各列のパネル・重み・折りたたみ」を持つ。重みは同じ列（または列どうし）の中での比率。

- 操作は `Move`（`DockDropTarget.Insert(列, 位置)` / `NewColumn(列)`）、`Add`（パネルの少ない列へ）、`Remove`、`ResizeColumns` / `ResizePanels`、`ToggleCollapsed`。どの操作の後も、IDは重複せず、空の列は消える（全部空なら空の列を1つ残す）。
- テキスト形式は `DockLayoutText`。`1.7;program:3,worlds:1.3|1;camera,mpd:2:c` のように、`|` で列、`列の重み;パネル,パネル`、パネルは `id[:重み][:c]`（`c` は折りたたみ）。
- `ConsoleRoot` のプリセットはこの形式でInspectorに書く。最初の画面は、保存済みのレイアウト（`ConsoleStore`（Prefs.json）の `Krab.Console.Layout.<Layout Key>`）、なければ最初のプリセット、それもなければ登録順に3列へ自動で並べる。
- レイアウトにあるが未登録のIDは表示せず、そのまま残す（後から登録されたら出る）。登録済みでレイアウトにないパネルは隠れた状態で、View メニューから出せる。

## パラメーター

`ConsoleParameter`（Core）は、0..1の位置を持つ連続値。`Min`..`Max` へ直線（`Linear`）か指数（`Exponential`：ズーム・F値のように、同じ回し幅で同じ倍率）で写す。

- 同じパラメーターに結んだつまみ・フェーダーは一緒に動く（パネルのつまみとMPDのつまみなど）。
- `Changed` は値が実際に変わったときだけ、変えた側（`Ui` / `Midi` / `Code`）付きで来る。MIDIからの変更をデバイスへ送り返さない、ログに出す、などに使う。
- MIDIのCC（0..127）は `SetMidi`。つまみの割り当て自体はCommonのMidi側で行い、ここでは値を受けるだけにする（下の「MIDI」）。

## ログ

- `ConsoleRoot.Log`（Coreの `ConsoleLog`）が、MIDI・UI・キー・Unityなど出どころを問わない共通のログ。`Log.Add("ui", "matte → Join")`、警告やエラーは `ConsoleLogLevel` を付ける。新しい500件を持つ。
- `ConsoleRoot` が `log` パネル（`LogView`）を自分で登録する（`Log Panel`）。閉じて開き直しても履歴から出し直す。Unityの `Debug.Log` も `unity` として流す（`Mirror Unity Log`、1行目だけ）。
- 出どころの色は `SetLogColor(source, color)`。既定は midi・key・ui・unity。
- 本番のレイアウト（Perform）には入れず、Editなどの準備用のレイアウトに置く想定。

## MIDI（`Runtime/Midi/`）

CommonのMidi（`MidiBindingManager`）に、コンソールの操作を割り当てる。`ConsoleRoot` と同じGameObjectに `ConsoleMidi` を付け、SceneにCommonの `SceneContainer`・`BPMManager` と `MidiInputManager` を置く。

```csharp
midi.RegisterTrigger("World.0", "街へ", ConsolePalette.Foreground, () => SetWorld(0), Mpd218.GetPadNote(0, 0));
midi.RegisterParameter(zoom, Mpd218.GetKnobCc(0, 0));
```

- 自分でCommonのMIDIへOneShotを登録しているコンポーネントのアクションは、`RegisterExternalTrigger(bindingId, label)` で加える（IDに `Id Prefix` を付けない）。コンソールはパッドへのラベル表示とLearnだけを受け持ち、登録・解除はしない。UIには `ConsoleBind.Trigger(element, bindingId)` で印を付ける。

- パッドは `OneShot`、つまみは `Float` のアクションとして登録する。IDは `Id Prefix` + 渡したID。LearnでつないだものはCommonの保存先に残り、まだ何もないときだけ既定のノート・CCをつなぐ（外した割り当ても次の起動で既定に戻る）。
- `ConsoleMidi` は `mpd` パネル（MPD218）を登録する。パッドのバンク（A–C）とつまみのバンク（1–3）を別々に切り替える（実機と同じ）。実機から届いたバンクへ表示が移る。
- パッド・つまみを右クリックすると、メニュー（`ConsoleMenu`）が出る。
  - 名前を変える：その場で入力欄になる（Enterで確定、Escで取り消し、空にすると既定の名前）。
  - コンソールが覚えるもの（レイアウトとプリセット・大きさ・タブ・畳み・設定パネルの選択、MIDIのパッドの名前・並び・場所）は `ConsoleStore` を通してPrefsGUIの保存（Prefs.json）に入り、Saveで書かれる。ビルドにも入る。前にPlayerPrefsにあったものは、初めて読んだときにこちらへ移す。
  - スライダー（`Fader`）の右クリックで `RangePopup`：最小・最大を変える（`ConsoleParameter.SetRange`。値が外に出れば端にしてUiとして知らせる）。範囲は `ParameterRanges` がパラメータidごとに `Krab.Console.Range.<id>` へ残し、Faderを作るときとつまみを登録するときに戻す。
  - 入れ替え（`MidiSwapDrag`・`ConsoleMidi.SwapControls`）：並べ替えと同じモードの間、APC・MPD218パネルのパッド・フェーダー列・つまみを同じ種類の別のものへドラッグすると、2つの割り当てを入れ替える（並びは `ChainRow` ごと、1つの操作は1つの並びとして移す）。パネルの「入れ替え」ボタン（`SwapToggle`）でもオン・オフする。
  - 並べ替え（`ConsoleReorder`）：Viewの「並べ替え」がオンの間、`Enable` した入れ物（設定の Column・Row・Fold、`ConsoleUi.CardGrid`）の子をドラッグで動かす。見出し（`kc-section`）をまたがない。順番はパネルid ごとに `Krab.Console.Order.<panel id>` へ項目の名前（設定の行は検索用の文字、ほかは name か最初の文字）の並びで残し、表示のたびに並べ直す。
  - パッドの右クリックは「編集…」「Learn」「続けて覚える」「割り当てを外す」。「編集…」は `PadEditor`（`FloatingWindow`、1つずつ）で、名前と、操作ごとのカード（番号・名前・画面の場所・▲▼・×、APCだけ10色の見本）を出す。画面の場所（パネル › タブ › 見出し）はLearnで押した部品から `ConsoleMidi.Places.cs` が読み、`ConsoleStore` の `Krab.Console.Midi.Place.<binding id>` に残す（なければ今の画面から探す）。1つだけのパッドでは名前と色はその操作のもの（`SetLabel`・`SetLedChoice`）。操作は `ConsoleMidi.PadEdit.cs`（`GetPadSteps`・`SetPadName`・`SetPadStepLed`・`MovePadStep`・`RemovePadStep`）。フェーダー・つまみの右クリックは名前・Learn・外すのまま。
  - Learn：先にパッド・つまみを選び、次に画面のUIを押して割り当てる。パッドにはトリガーの印が付いたボタン・カード、つまみにはつまみ・フェーダーが光る。押したUIは動かない。右クリックかバナーの「取り消し」でやめる。
  - 続けて覚える（パッドだけ、`BeginLearn(control, append: true)` → `AppendToChain`）：今の割り当ての後ろにトリガーを足し、押すごとに順に実行する並び（`ConsoleMidi.Chains.cs`）にする。並びはそのパッドの1つのOneShot（id `<Id Prefix>Chain.<機材>.<種類>.<ch>.<番号>`、`IsChain`）で、中のトリガーはコンソールのものなら `Press`、外のものはCommonのアクションへ押して離すメッセージを送る。次に実行するのは `SetLight` の isOn がtrueの操作の次（なければ最初、isOn を持つ操作がない並びは前に実行した操作の次）。名前は共通の前置き＋各操作の残り（今の操作に ▸）、LEDは今の操作の色。並びは項目ごとのLEDの色（APC mini mk2の固定色の番号、-1は操作の色）と自分の名前（空なら自動）を持ち、`ConsoleStore`（Prefs.json）の `Krab.Console.Midi.Chains.<Id Prefix>` に1行1パッド（タブ区切りで機材・種類・ch・番号、名前は先頭に \u0001、項目は id と \u0002 のあとに色）で保存し、Startで登録し直す（前の名前も色もない形式も読める）。パッドを別の操作に取られたら（Learn・割り当てを外す）次のUpdateで並びを消す。
  - 割り当てを外す。
- 画面のUIに印を付けるのは `ConsoleBind`。`Knob` と `Fader` は自分のパラメーターで自動で付く。ボタンやカードは `ConsoleBind.Trigger(element, "World.0")` で、`RegisterTrigger` したIDと結ぶ。
- `ConsoleSettingsUi` のボタン・スイッチ・選択肢（1つずつ）は、MIDIのidを持たないものも `MarkOwnTrigger` で `<owner>.<名前>`（選択肢は `<キー>.<番号>`）のトリガーを作ってLearnできる。`ConsoleBind.Trigger` には登録したままのid（`_idPrefix` なし）を付ける（Learnが前に付けて探す）。
- 登録していないパラメーターのつまみ・フェーダーもLearnできる（その場で登録する）。ただし割り当てを次の起動へ残すには、起動時に `RegisterParameter` しておく（Commonの保存は登録したときに読まれるため）。
- ラベルは `ConsoleStore`（Prefs.json）の `Krab.Console.Midi.Label.<ID>` に保存する。空にすると既定のラベルに戻る。
- 画面のパッドは実機のノートとして `Mpd218InputAdapter` に流すので、Learn中に画面のパッドを押しても割り当てられる。MIDIがないSceneでは、そのノートを既定に持つトリガーを直接呼ぶ。
- 入力欄を打っている間は `ConsoleRoot.IsTyping` がtrue。キーボードショートカットはこれを見て止める。

## 部品（`Runtime/Unity/Controls/`）

| 部品 | 用途 |
| --- | --- |
| `Knob` | パラメーターのつまみ。上下ドラッグ（Shiftで細かく）、ホイール、ダブルクリックで初期値 |
| `Fader` | 横・縦のフェーダー。クリック・ドラッグで設定、ダブルクリックで初期値。`ConsoleSettingsUi` のスライダーは、右の数値をダブルクリックすると `InlineEdit` で数値を入力できる（範囲外は端に丸める、整数は四捨五入、Escで取り消し） |
| `PadGrid` / `Pad` | パッド。番号は実機と同じく左下が1。押した瞬間（PointerDown）に発火、`Flash`・`SetLatched`・`BeginEdit`（ラベルの入力欄） |
| `SegmentedControl` | 排他の切り替えボタン |
| `SelectCard` | 色の帯付きのカード（世界・章・ショット）。`Selected`、`SetBadge`（LIVE/NEXT）、`SetProgress` |
| `ToggleChip` / `SwatchRow` | ON/OFFの小さなチップ、色の選択 |
| `TexturePreview` | RenderTextureの表示。隅のタグ、ブラックアウトの幕、`Tint` |
| `BeatIndicator` / `LogView` / `StatusItem` | 拍の表示、新しい順のログ（`ConsoleLog` に追従）、ステータスバーの項目 |
| `ConsoleUi` | ボタン・ラベル・行・欄（`Field`）・つまみの列などの小さな生成関数 |

## テーマ

- `Runtime/Unity/Resources/KrabConsole/ConsoleTheme.uss` が配色と形。クラスはすべて `kc-` で始まり、Unity標準と衝突しない。`ConsoleRoot` が自分のrootにだけ読み込む。
- 自分で描く部品（つまみの弧など）と、色を指定して塗る部品の色は `ConsolePalette`（`ConsoleAccent`）。USSの変数と同じ値なので、色を変えるときは両方を変える。
- `PanelSettings` のテーマには `ConsoleRuntimeTheme.tss`（Unity標準のテーマ＋上のUSS）を使う。

## 公演・モジュールから使うとき

- 公演側（`Shows/<公演>/`）で、`IConsolePanel` を実装したMonoBehaviourを置くか、組み立て用のコンポーネントで `Register` する。Consoleから公演を参照しない。
- Commonを参照するのは `Runtime/Midi/`（`Krab.Console.Midi`）と `Runtime/Settings/`（`Krab.Console.Settings`）だけ。Core・Unity（`Krab.Console.Core` / `Krab.Console.Unity`）はCommonを知らない。パッケージへ切り出すときは、Common（`Krab.Common`）に依存するパッケージになる。
- BPM（`IBPMManager`）・出力（`OutputTextureProvider`）などとの接続は公演側に書く。`TexturePreview.Texture` に出力のRenderTextureを渡し、`TextureChanged` で差し替える。
- 設定ウインドウ（`Prefabs/SettingsWindow.prefab`）は `D` キーで出せる。2つの `UIDocument` が重なるときは `PanelSettings` の Sort Order で前後を決める（設定ウインドウは10）。
