# 公開してよい素材と非公開の素材

このリポジトリは公開する（仕組みを公開するため）。イベントの画像やアーティストのロゴ、有料のフォントや素材など、公開すべきでない・再配布できない素材はGitに入れず、このPCの中だけに置く。共有はしない。

## 置き場所

| 区分 | 場所 | 置くもの |
| --- | --- | --- |
| 公開（Git管理） | `Assets/StreamingAssets/Krab/` | 自作の素材、再配布してよいフリー素材など公開してよいもの。ライセンス表記が要るものは同じフォルダに置く（例：`TypeLayout/Fonts/OFL.txt`） |
| 非公開（Git対象外） | `Assets/StreamingAssets/Private/` | イベントから受け取った画像、アーティストのロゴ、フライヤー、人物の写真、有料・購入したフォントや素材、ライセンスで再配布が許されないもの、権利がはっきりしないもの |

- `Private/` と `Private.meta` は `.gitignore` で除外している。
- 公開してよいか迷う素材は `Private/` に置く。フリー素材でも、再配布が禁止されていれば `Private/` に置く。
- イベント名などの文字は、公開してよいものだけを使う前提で、専用の置き場は設けない。

## Private/ の中の並び

`Krab/` と同じ並びにする。今はTypeLayoutのフォントが対応している（ImageLayerは消した。画像の置き方はGitの履歴を参照）。

| 内容 | 場所 |
| --- | --- |
| 画像ライブラリ | `Private/ImageLayer/Libraries/<ライブラリ名>/` |
| そのライブラリのImageエントリ | `Private/ImageLayer/Presets/Images/<ライブラリ名>.json`（保存時に自動でこちらへ） |
| TypeLayoutのフォント | `Private/TypeLayout/Fonts/<ファイル名>` |
| 12/12公演のロゴ（白い線・透明な背景。受け取った黒いロゴから作った） | `Private/Shows/2612/logo-white.png`（`CreditsLogo` が読み、Type Layout のクレジットと、並べるもの のロゴに使う。なければロゴなし） |

- 設定UIのLibraryには、公開と非公開のライブラリが一緒に並ぶ。同じ名前があれば非公開の方を使う。
- Layoutプリセット（`Layouts.json`）は画像を含まないので、公開側に置いたまま共有する。
- フォントは `TypeLayoutFont` のInspectorでファイル名を指定する。`Private/` → `Krab/` の順に探し、どちらにもなければ同梱のJostで表示する（Sceneに書いたファイル名は公開されるが、フォント本体は公開されない）。
- ほかのモジュールで画像や素材ファイルを扱うときも、`Private/<モジュール名>/` に同じ並びで置けるようにする。

## 気をつけること

- `Private/` はどこにもバックアップされない。公演の前に自分でコピーを取る。
- ビルドしたアプリには `Private/` も入る。ビルドは自分の本番用PCだけで使い、配布しない。
- 非公開の画像を、資料・コミット・Issue・Pull Requestに貼らない。`Reports/` のスクリーンショットに写っていることがあるので、そこから貼るときも確かめる。
- 公開側に画像やフォントを足すときは、出典とライセンス（再配布してよいか）を確かめてから入れる。

## 今の公開素材

| 場所 | 中身 |
| --- | --- |
| `ImageLayer/Libraries/Sequences/` | 12セット。公開してよいことを確認済みの素材 |
| `TypeLayout/Fonts/` | Jost（`OFL.txt`）、Inter Display Bold（`OFL-Inter.txt`、rsms/inter v4.1）、Archivo Expanded Regular / Medium（`OFL-Archivo.txt`、Omnibus-Type/Archivo）。いずれもSIL Open Font License |
| `ShapeSynth/` | プリセットと共通ValueのJSON。画像は含まない |

Gitで管理している画像ファイルは、`Sequences/` の中だけ。
