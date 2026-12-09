# Console

演奏用の操作画面（コンソール）を組むためのUIライブラリ。UI Toolkitで、Ayu Dark配色の「タイトルバー・パネルのドック・ステータスバー」と、つまみ・フェーダー・パッドなどの部品を提供する。各公演やモジュールは、パネルを登録するだけで画面に並べられる。

Commonの設定UI（`Common/Runtime/Views` の `ISettingsTarget`・`UiBuilder`）を描く部品と窓も、ここが提供する（`Runtime/Settings/ConsoleSettingsUi.cs`・`ConsoleSettingsWindow.cs`、`Prefabs/SettingsWindow.prefab`）。見た目の元は `Shows/2612_shirt-meets-lausbub/Docs/UIMock/`（HTMLモック）。

状態：**試作中**（ライブラリと検証Sceneのみ。公演への接続はまだない）。

| フォルダ | 内容 |
| --- | --- |
| `Runtime/Core/` | Unity非依存のCore（`Krab.Console.Core`、`noEngineReferences`）。ドックのレイアウト（列・パネル・重み・折りたたみ・移動）とテキスト形式、共有パラメーター |
| `Runtime/Unity/` | UI Toolkit側（`Krab.Console.Unity`）。`ConsoleRoot`（共通ログ `Log` と log パネル付き）、ドック（`Dock/`）、部品（`Controls/`）、テーマ（`Resources/KrabConsole/`） |
| `Runtime/Midi/` | CommonのMIDIバインドへの橋渡し（`Krab.Console.Midi`）。`ConsoleMidi`（右クリックのLearn）、MPD218パネル |
| `Runtime/Settings/` | Commonの設定UI（`ISettingsUi` / `ISettingsWindow`）の実装（`Krab.Console.Settings`） |
| `Samples/Editor/` | 検証Sceneの構築ツール |
| `Tests/Editor/` | CoreのEditModeテスト |
| `Samples/` | HTMLモックをこのライブラリで組み直した検証Scene |
| `Docs/` | 設計と使い方。[Docs/Console.md](Docs/Console.md) |

## 試す

1. `Samples/ConsoleSample.unity` を開いてPlayする。
2. パネルの見出しをドラッグして組み替える（別パネルの上半分・下半分へ落とすと上下に積む、列の左右の端へ落とすと新しい列）。すき間をドラッグで大きさを変える。見出しのダブルクリックか ▾ で折りたたみ、× で閉じる。View メニューで表示・非表示、Perform・Edit・Compact でレイアウトの切り替え。
3. キー：`1`〜`4` 世界、`T` タップ、`B` ブラックアウト、`Space` 次のショットへカット。パッドはクリックで押せる。
4. MPD218をつなぐと、パッド（バンクA・B）とつまみ（バンク1・2）がそのまま効く。MPD218 パネルのパッド・つまみを右クリックすると「名前を変える」「Learn」「割り当てを外す」。Learn の後に画面のボタン・カード（パッドのとき）か、つまみ・フェーダー（つまみのとき）を押すと割り当たる（右クリックで取り消し）。Log は Edit レイアウトにある。

- 幅が820px未満になると、パネルが1列に積まれてスクロールする。
- 並べたレイアウトは `PlayerPrefs` に保存され、次のPlayで復元される（`ConsoleRoot` の Layout Key ごと）。
- Sceneを作り直すには、`Samples/ConsoleSample.unity` を消してから メニュー `Krab/Console/Create Sample Scene`。

## 依存

- Coreは何にも依存しない。UnityはCoreとUI Toolkitだけに依存し、Common・PrefsGUI・DIには依存しない（他のモジュールや公演と独立に使えるように）。
- `Runtime/Midi/`（`Krab.Console.Midi`）と `Runtime/Settings/`（`Krab.Console.Settings`）だけがCommon（`Krab.Common`）を参照する。MidiはDI（UnitySimpleContainer）、SettingsはPrefsGUIも使う。
- `Samples/`（`Krab.Console.Samples`）と `Samples/Editor/`（`Krab.Console.Samples.Editor`）にもasmdefがある。Samplesだけが Input System を使う。検証SceneにはCommonの SceneContainer・BPMManager・MidiInputManager を置く。
