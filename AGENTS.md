# 作業方針

簡単で独立した作業は、軽量モデルのサブエージェントへ積極的に委任する。目的・背景・期待する出力を簡潔に伝え、親エージェントが結果を確認して統合する。トークン消費とコンテキスト使用量を抑える。

## プロジェクト概要

KrabはUnity製の映像制作・ライブパフォーマンス用プロジェクト。MIDI操作、BPM同期、設定UI、RenderTextureとSyphon / Spoutによる映像出力を共通基盤として持ち、図形シンセ（ShapeSynth）を段階的に開発している。

- Unityのバージョンは `ProjectSettings/ProjectVersion.txt` を正とする（現在 `6000.3.12f1`）。
- パッケージは `Packages/manifest.json` と `Packages/packages-lock.json` を確認する。現在URP `17.3.0`、Unity Pipeline `0.9.0-exp.1`、Test Framework `1.6.0` を使用。
- 主な実装は `Assets/Krab/` 配下。Rector用のパス・Installer・専用コマンドを前提にしない。

## 構成と既存基盤

Assets/Krab/ 直下は「共通基盤・機能モジュール・試作・公演・全体資料」の5種類だけを置く。

| パス | 役割 |
| --- | --- |
| `Assets/Krab/Common/` | 共通基盤。`Runtime/`（Timing、Midi、Output、Views、Looping、Utils）、`Editor/`、`Tests/`、`Prefabs/`、`Docs/` |
| `Assets/Krab/Common/Runtime/Timing/` | `IBPMManager` / `BPMManager`、Tap Tempo、フレームレート設定 |
| `Assets/Krab/Common/Runtime/Midi/` | MIDI入出力、Action、Binding、APC mini mk2 / MPD218対応 |
| `Assets/Krab/Common/Runtime/Views/` | `ISettingsTarget` と `UiBuilder` による設定UIの集約。部品は `ISettingsUi` 経由で使う |
| `Assets/Krab/Common/Runtime/Output/` | Camera→RenderTexture、プレビュー、Syphon（macOS）/ Spout（Windows）出力、`Layers/`（描画レイヤーの重なり順） |
| `Assets/Krab/Common/Resources/ProjectContainer.prefab` | プロジェクト共通のDI構成 |

- asmdef：Commonは `Krab.Common`（Runtime）・`Krab.Common.Editor`。モジュールは `Core`・`Unity`・`Performance` などフォルダごとに `Krab.<名前>.<フォルダ>`。ShowsとLabsはasmdefを持たずAssembly-CSharpに入る。モジュールのasmdefからShows・Labsは参照できない。

| `Assets/Krab/Modules/<名前>/` | 機能モジュール（`ShapeSynth`、`TypeLayout`、`Console`）。ImageLayerと各Labsの試作は12/12公演の前に消した（Gitの履歴に残る）。将来は別パッケージへ切り出す可能性がある |
| `Assets/Krab/Modules/<名前>/Runtime/` | `Core/`（Unity非依存・`noEngineReferences`）、`Unity/`（Unity接続）、`Performance/`（演奏UI）など |
| `Assets/Krab/Modules/<名前>/Tests/` / `Samples/` / `Docs/` | テスト、検証Scene（作るツールは `Samples/Editor/` の `〜SceneBuilder`）、設計資料と計画 |
| `Assets/Krab/Labs/<名前>/` | 使い心地を試す試作モジュール。asmdef・Core分割・テストは不要。良ければ `Modules/` へ移す（`Assets/Krab/Labs/README.md`） |
| `Assets/Krab/Shows/<公演>/` | 公演ごとのSceneと、その組み立て用Editorツール・検証Scene |
| `Assets/Krab/Docs/` | プロジェクト全体の資料（`CodingStyle.md`、`WindowsSupport.md`、`VJ/`） |
| `Assets/StreamingAssets/Krab/<名前>/` | モジュールが実行時に読み書きするデータ（フォント、画像ライブラリ、プリセット）。Git管理で公開される |
| `Assets/StreamingAssets/Private/` | イベントの画像やロゴ、有料のフォントや素材など公開しない素材。Git対象外（`Assets/Krab/Docs/PrivateAssets.md`） |

- namespaceはフォルダに対応させ、配置だけのための `Modules` と `Runtime` は含めない（例：`Modules/ShapeSynth/Runtime/Core/Voices/` → `Krab.ShapeSynth.Core.Voices`、`Shows/2612_shirt-meets-lausbub/Editor/` → `Krab.Shows.ShirtMeetsLausbub.Editor`）。
- DIはUnitySimpleContainerを使用。既存のContainer・`[Inject]` による注入方式を確認して接続する。
- 設定UIは `ISettingsTarget.CreateSettings(ISettingsUi)` を `UiBuilder` が集約し、Sceneに置くプレハブで描き方を選ぶ（RosettaUIの `Common/Prefabs/RosettaSettingsWindow.prefab`、Consoleの `Modules/Console/Prefabs/SettingsWindow.prefab`。公演の本番SceneだけがConsole）。部品は `ISettingsUi` だけを通して使い、RosettaUIやConsoleの具象型（`ConsoleUi`・`kc-*` クラス）に直接依存しない。設定保存はPrefsGUIを使用。
- MIDI関連はMinis、映像出力はKlak Syphon（macOS）とKlak Spout（Windows）（`Assets/Krab/Docs/WindowsSupport.md`）、描画にはp5.Uniteが利用可能。実装前に実際の利用箇所とAPIを確認する。
- 出力は `OutputTextureProvider` / `IOutputTextureContainer` を再利用し、`TextureChanged` の通知と購読解除を維持する。
- 設計資料の計画と実装済み機能を区別する。ShapeSynthの後続フェーズは `Assets/Krab/Modules/ShapeSynth/Docs/ShapeSynthImplementationPlan.md` を参照し、今回の依頼範囲を越えて実装しない。

## コード変更のルール

- 命名・メンバー順・書式・Unity接続の書き方は `Assets/Krab/Docs/CodingStyle.md` に従う。`Common/Runtime/` のMidi以外がオーナーの手本コード。
- 既存のnamespace（`Krab.Common.*`、`Krab.ShapeSynth.*`）と周辺コードの書式に合わせる。機能と無関係な一括整形・リファクタリングは避ける。
- 継承を想定しないクラスは `sealed` を検討し、単純なプロパティにはauto-propertyや式形式を使う。UnityのInspector表示・シリアライズが必要なフィールドは維持する。
- ファイルが300行を超える場合は責務ごとの分割を検討する。分割自体を目的にしない。
- MonoBehaviourのライフサイクルに合わせ、イベント購読、InputAction、RenderTextureなどの解放を管理する。
- 非同期処理には原則 `Async` 接尾辞と末尾の `CancellationToken` を使い、所有者の寿命に合わせてキャンセル・破棄する。`async void` は必須のイベントハンドラー以外で避ける。
- UniTask・R3など参考文書だけに登場する依存を前提にしない。非同期の戻り値やfire-and-forgetの方式は実際に導入済みのライブラリに合わせる。
- 整形が必要な場合は対象の生成済み `.csproj` を確認し、`dotnet format <対象.csproj> --include <変更ファイル>` などで変更範囲に限定する。`Rector.csproj` は使用しない。
- コンパイル確認に `dotnet build` を使わず、Unity Editorで確認する。生成された `.csproj` / `.sln` を手編集しない。
- 作業開始時に `git status` を確認し、既存の未コミット変更・未追跡ファイルを保護する。関連しない変更の取り消しやコミットをしない。
- Unity資産の移動・削除では `.meta` とGUID参照を維持する。`Library/`、`Temp/`、`Logs/` などの生成物をソースとして編集しない。

## Unity CLI / Pipeline

- 実際の `unity --help`、`unity command --help` とコマンド一覧から利用可能な操作・引数を確認する。参考文書の古いコマンド名をそのまま使わない。
- `unity status` と利用可能な接続オプションで、起動中の対象プロジェクトへ接続する。他プロジェクトのEditorを操作しない。
- group/subcommandは別引数で渡す（例：`unity command editor status`）。zshで複数の引数を一つの文字列にまとめて渡さない。
- コンパイル、Test Runner、Console、Scene操作、Play Mode、画像取得は、その環境で確認できたコマンドを使う。利用できない操作は未実施と報告する。
- 確認のためだけにEditorを前面表示・再起動しない。モーダルダイアログによる待機を、処理の完了と扱わない。
- CLIとPackageの不整合を見つけても、無関係なアップグレードを実施しない。必要な変更は明示して扱う。
- ビルド用のPipeline設定やDevelopment Build設定を無断で変更しない。Player接続は実際の設定と対応コマンドを確認して行う。
- Editorが保持しているScene・Prefabなどは原則Editor経由で変更・保存し、ディスク上の直接編集との競合を避ける。

## 図形シンセの開発・検証

- 数値Coreは可能な限りUnity非依存に保つ。`Krab.ShapeSynth.Core.asmdef` の `noEngineReferences` を維持し、CoreからCommon・UI・描画へ依存させない。
- 数値Coreの変更には境界条件や状態の独立性などを確かめる意味のある単体テストを追加し、Unityで実行できるテストは実際に実行する。
- Unityとの接続では既存のShapeSynth CoreとBPM・DI・UI・Prefs・映像出力を再利用し、検証用コードを正式なRendererやVoice管理へ拡張し過ぎない。
- 時間単位・時計・BPMの適用タイミングは既存設計に合わせる。`IBPMManager.CurrentBpm` は現在有効なBPMであり、予約値と混同しない。
- Unity連携や描画の変更には専用の検証Sceneを用意する。CodexがGameObject・Component・参照・Inspector値を設定し、Unity Editorを通してSceneを保存する。ユーザーにHierarchyの組み立てを任せない。
- 本番Sceneや既存設定へ不用意に変更を加えない。開いているSceneのdirty状態とPlay Modeを確認し、未保存の作業を保護する。必要がなければEditorを再起動しない。
- コンパイル、Test Runner、Scene保存、参照、Play Mode、Consoleなど自動確認できる項目はCodexが実行する。テスト成功・失敗・未実施、画像取得・目視未確認を区別する。
- 最終的な見た目や演出の評価はユーザーが行う。完了報告にはSceneのパス、操作方法、確認済み項目と未検証項目を記載し、Sceneを開いてPlayするだけで確認できる状態にする。
- 新しく実装したPhaseは、ユーザーの目視確認とコミットの指示があるまで自動コミットしない。大きな仕様変更はユーザーと合意してから行う。
- 文書のみの変更ではUnityのコンパイルやScene作成は不要。変更内容に応じた確認を行い、実行していない検証を成功として報告しない。

## ドキュメントと検証成果物の配置

- 機能は `Assets/Krab/Modules/<名前>/` に置く。モジュールから `Shows/` を参照しない。
- 試作は `Assets/Krab/Labs/<名前>/` に置く。LabsはCommon・Modulesを参照してよいが、Modules・Showsの本番SceneからLabsを参照しない。
- 設計・調査・計画は、モジュール固有なら `Modules/<名前>/Docs/`、Common固有なら `Common/Docs/`、全体に関わるものは `Assets/Krab/Docs/` に置き、Git管理する。
- `Tests/` のテストコード・asmdef・meta、および `Samples/` の検証Scene・デモは、再現可能な検証に必要なソースとしてGit管理する。
- このリポジトリは公開される。画像・フォント・映像などの素材を `Private/` 以外へ追加・コミットするときは、公開・再配布してよい素材かをユーザーに確かめる。非公開の素材やそれが写った画像を、資料・コミット・Issue・Pull Requestに含めない（`Assets/Krab/Docs/PrivateAssets.md`）。
- 実行ごとのレポート・ログ・JSON/XML・画像はプロジェクト直下の `Reports/` に出力し、gitignore対象とする。長期参照する仕様や手順はDocsまたはSamplesのREADMEへ残す。
- 12/12公演（in the blue shirt）の操作仕様書は `Assets/Krab/Shows/2612_shirt-meets-lausbub/Docs/Spec/ShowSpec.html`。この公演の操作・設定項目・初期値・MIDI id・パネル構成・キーを変えたときは、同じ作業の中で仕様書の該当節・版・基準コミットを更新する。
