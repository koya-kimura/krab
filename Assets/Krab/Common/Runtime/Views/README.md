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

| 型 | 役割 |
| --- | --- |
| `ISettingsTarget` | 設定画面を持つコンポーネント。`SettingsTitle` と `CreateSettings(ISettingsUi)` |
| `ISettingsUi` | 部品を作る（Column・Row・Fold・Slider・Toggle・Choice・Text・Tabs・Dynamic・Every…）。PrefsGUIの設定や get / set に追従する |
| `SettingsCategoryAttribute` | `UiBuilder` での置き場所。`/` 区切りで、最初が見出し、それ以降は折りたたみ。`Order` の小さい順、同じならタイトル順 |
| `UiBuilder` | 設定ウインドウ。Scene内のすべての `ISettingsTarget` を、見出しと折りたたみで縦に並べる |
| `ISettingsUiProvider` | `UiBuilder` が描くときに使う部品と窓。同じGameObjectに置く |
| `IUiSaveTarget` | `Save` ボタンと ⌘S で、Prefsの保存と一緒に呼ばれる（例：Preset Editorの未保存の変更） |

- Sceneには `Assets/Krab/Modules/Console/Prefabs/SettingsWindow.prefab` を置く。`UiBuilder` と、Consoleの部品で描く `ConsoleSettingsWindow`、PrefsGUIの保存先（`PrefsKvsPathCustom`）が入っている。
- 表示切り替えキー（D）は、入力欄に文字を入力している間は効かない。窓はタイトルバーでドラッグできる。
- 公演のConsoleでは、同じ `ISettingsTarget` が「保管庫」にも並ぶ（`Modules/Console/Runtime/Prefs/ConsoleSettingsPanels.cs`）。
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
| ImageLayer | Performance | Image Layer |
| Labs | — | 各試作 |
| Other | — | 属性のない対象（公演の世界など） |
