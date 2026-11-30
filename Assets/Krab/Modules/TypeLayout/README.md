# TypeLayout

文字のレイヤー。スクリプトで書いたパターン（ティッカー、四隅、渦巻きなど）で文字を配置し、BPMに合わせて動かす。UIから変えるのは各パターンのON/OFFとパラメータ、表示する言葉。

| フォルダ | 内容 |
| --- | --- |
| `Runtime/Core/` | 配置計算（`Krab.TypeLayout.Core`、asmdef・`noEngineReferences`） |
| `Runtime/Unity/` | `TypeLayoutCanvas`、フォント読み込み、描画（`Krab.TypeLayout.Unity`、asmdef） |
| `Runtime/Performance/` | `TypeLayoutPerformance`、パターン、言葉の管理（Assembly-CSharp、namespace `Krab.TypeLayout.Performance`） |
| `Tests/Editor/` | CoreのEditModeテスト |
| `Samples/` | 検証Scene（Performance、SmokeTest）。操作は [Samples/README.md](Samples/README.md) |
| `Docs/` | [設計](Docs/TypeLayoutDesign.md) |

- フォントは `TypeLayoutFont` にファイル名で指定し、`Assets/StreamingAssets/Private/TypeLayout/Fonts/`（有料フォントなど、Git対象外）→ `Assets/StreamingAssets/Krab/TypeLayout/Fonts/` の順に探す。見つからなければ同梱のJost。演奏中は設定UIの Display → Font で、両方のフォルダにあるフォントから切り替えられる（選択はPrefsに保存され、空ならInspectorの指定を使う）。
- レイヤーの表示・重なり順は [LayerMixer](../../Common/Docs/LayerMixer.md) で操作する。
- 新しいパターンは `TypePattern` を継承し、`TypeLayoutPerformance` の一覧に加える。
