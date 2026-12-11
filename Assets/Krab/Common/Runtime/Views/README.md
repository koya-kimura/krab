# Settings UI

コンポーネントの設定画面は、`ISettingsTarget` を実装して `ISettingsUi` で組み立てる。どう描くか（見た目・MIDIラーン）は `ISettingsUi` の実装側が決めるので、CommonはUIライブラリに依存しない。

```csharp
[SettingsCategory("Common/Timing", 0)]
public sealed class BPMManager : MonoBehaviour, IBPMManager, ISettingsTarget
{
    public string SettingsTitle => "BPM";

    public VisualElement CreateSettings(ISettingsUi ui) => ui.Column(ui.Slider(_bpm, "BPM", 40f, 240f));
}
```

## APIの約束

- モジュール・公演・試作は `ISettingsTarget` / `ISettingsUi` / `ISettingsWindow` だけを使う。Consoleの具象型（`ConsoleSettingsUi`・`ConsoleUi`・`FloatingWindow`）や `kc-*` クラスに触らない。Consoleの見た目や中身が変わっても、設定画面のコードは変えずに済む。
- 部品が返す `VisualElement` には、表の列幅・並び・色のような配置だけをUI Toolkitで足してよい（例：`Modules/ShapeSynth/Runtime/PresetEditor/ShapeSynthPresetEditor.Layout.cs`）。部品の中身（子要素の構造）を前提にしない。
- 足りない部品は、使う側で作り込まず `ISettingsUi` に汎用の形で足し、RosettaUI版とConsole版の両方が実装する。既存のメソッドの意味は変えず、変えるときは新しいメソッドを足す。
- 公演の大きな演奏画面（`Shows/.../ShowConsole`）だけは、Consoleの部品を直接組み立ててよい。

| 型 | 役割 |
| --- | --- |
| `ISettingsTarget` | 設定画面を持つコンポーネント。`SettingsTitle` と `CreateSettings(ISettingsUi)` |
| `ISettingsUi` | 部品を作る（Column・Row・Fold・Scroll・Slider・Toggle・Choice・Dropdown・Number・Text・Color・Tabs・Dynamic・Every…）。PrefsGUIの設定や get / set に追従する |
| `ISettingsWindow` | `ISettingsUi.Window` で作る浮かぶ窓。`Open(anchor)` で押したボタンの横に開き、`Close()` で閉じる |
| `SettingsCategoryAttribute` | `UiBuilder` での置き場所。`/` 区切りで、最初が見出し、それ以降は折りたたみ。`Order` の小さい順、同じならタイトル順 |
| `UiBuilder` | 設定ウインドウ。Scene内のすべての `ISettingsTarget` を、見出し・カテゴリ・対象の木（`SettingsNode`）にまとめてプレハブ側に渡す |
| `ISettingsUiProvider` | `SettingsNode` の木をどう並べ、何の部品で描くかを決める。同じGameObjectに置く |
| `IUiSaveTarget` | `Save` ボタンと ⌘S で、Prefsの保存と一緒に呼ばれる（例：Preset Editorの未保存の変更） |

- 描き方は、Sceneに置く設定ウインドウのプレハブで選ぶ。どちらにも `UiBuilder` とPrefsGUIの保存先（`PrefsKvsPathCustom`）が入っている。保存先を `StreamingAssets` の下にしてGitに残すときは、`PrefsKvsPathCustom` の代わりに `PrefsPathStreamingAssets`（フォルダを指定）を置く。PrefsGUIは最初に見つけた保存先を使うので、Sceneには1つだけにする。
  - `Assets/Krab/Common/Prefabs/RosettaSettingsWindow.prefab`：RosettaUIで描く（`Views/Rosetta/` の `RosettaSettingsWindow` と `RosettaSettingsUi`、asmdefは `Krab.Common.Views.Rosetta`）。公演以外の検証Sceneと、`SampleSceneBuilder` で作るSceneはこちら。
  - `Assets/Krab/Modules/Console/Prefabs/SettingsWindow.prefab`：Consoleの部品で描く（`ConsoleSettingsWindow`）。12/12公演の本番SceneとLayerMixerはこちら。
- RosettaUI版の設定ウインドウは、以前のRosettaUIの素の形にする。見出しごとのタブ、カテゴリの折りたたみ、対象ごとのボタン（WindowLauncher）で、押すとその設定が横に別窓で開く。
- Console版は、見出しを太字で、カテゴリと対象を折りたたみで縦に並べる。
- RosettaUI版の `ISettingsUi` は、部品をその場でRosettaUIで作り、そのUI Toolkitの要素を返す。列・行・折りたたみ・タブ・窓はRosettaUIの入れ物で、渡された要素を包む。`Krab.Common` 本体はRosettaUIに依存しない。
- RosettaUI版では、`midiId` を付けたボタンとトグルの横に、Sceneの `IMidiBindingUi` のMIDIボタンが出る。スライダーのMIDIラーン（Console版の右クリック）はない。
- 表示切り替えキー（D）は、入力欄に文字を入力している間は効かない。窓はタイトルバーでドラッグできる。
- 公演のConsoleでは、同じ `ISettingsTarget` が「保管庫」にも並ぶ（`Modules/Console/Runtime/Settings/ConsoleSettingsPanels.cs`）。
- MIDIの割り当て（APC mini mk2・MPD218のLearn）は、`IMidiBindingUi`（`Midi/Views/MidiBindingUi.cs`）の `CreateButton(ui, id, name)` で、パラメーターの横にボタンを出す。
- 設定の項から別の窓を開くときは `ISettingsUi.Window(title, content)` を使う（例：ShapeSynthのPreset Editor）。窓は設定ウインドウと同じ文書に浮かび、Dで一緒に隠れる。

現在の分類:

| 見出し | カテゴリ | 設定 |
| --- | --- | --- |
| Common | Timing | BPM, Tap Tempo |
| Common | Application | Frame Rate |
| Common | Output | Output Texture, Syphon, Spout |
| Layers | — | Layers（描画レイヤーの重なり順と表示） |
| MIDI | Devices | APC mini mk2 Simulator, MPD218 Simulator |
| ShapeSynth | Performance | Performance |
| TypeLayout | Performance | Type Layout |
| Labs | — | 各試作 |
| Other | — | 属性のない対象（公演の世界など） |
