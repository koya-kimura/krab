# VideoPlayback

HAPコーデックの動画を [KlakHap](https://github.com/keijiro/KlakHap)（`jp.keijiro.klak.hap`）で再生するレイヤーです。BPM同期、速度、逆再生、頭出し（キュー）、透過を試します。音声は扱いません。

## 試す

1. `Tools~/convert_to_hap.sh --test Assets/StreamingAssets/Private/Labs/VideoPlayback` で、テスト動画（`test_pattern.mov`、透過の `test_alpha.mov`）を作る。
2. `Samples/VideoPlayback.unity` を開いてPlayする。
3. `D` キーで設定UIを開き、`Labs` タブの `Video Playback` を開く。

| 項目 | 内容 |
| --- | --- |
| Prev / Next / Rescan | クリップの切り替えと、フォルダの読み直し |
| External Folder | リポジトリ外の素材フォルダ（絶対パス）。外付けSSDなど |
| Sync To Beat | オンでBPMに同期する。クリップ全体を `Loop Beats` 拍で1周する |
| Loop Beats (sync) | 同期中、1周にかける拍数 |
| Speed (free) | 同期しないときの再生速度（1で等速） |
| Reverse | 逆再生 |
| 1〜8 | 頭出し。クリップを8等分した位置へ飛ぶ（1が先頭） |
| Cover | オンで画面を埋めてはみ出しを切る。オフで全体を収める |
| Opacity | 不透明度 |

Prev・Next・Reverse・1〜8の横のMIDIボタンからパッドを割り当てられます（MPD218など。押すたびに動く）。設定はPrefsGUIに保存されます（`⌘S`）。

## 動画

次の順に探し、見つかった `.mov` をファイル名順に並べます。サブフォルダも探します。

1. `Assets/StreamingAssets/Private/Labs/VideoPlayback/`（Git対象外）
2. `Assets/StreamingAssets/Krab/Labs/VideoPlayback/`（公開）
3. 設定UIの External Folder（リポジトリ外）

選んだクリップはファイル名で覚えるので、同じ名前のファイルを複数のフォルダに置かないでください。

### 変換

`Tools~/convert_to_hap.sh`（ffmpegが必要）。音声は捨て、幅と高さを4の倍数に切り詰めます。

```bash
Assets/Krab/Labs/VideoPlayback/Tools~/convert_to_hap.sh <出力フォルダ> <入力ファイル…>
```

| オプション | 形式 | 用途 |
| --- | --- | --- |
| なし | HAP | 一番小さい。透過なし |
| `--alpha` | HAP Alpha | 透過あり。入力にアルファが必要（ProRes 4444、PNG連番、透過WebMなど） |
| `--quality` | HAP Q | グラデーションや写真がきれい。HAPの約2倍の大きさ |
| `--height N` / `--fps N` | | 縮小・フレームレート変更 |

大きさの目安は1080p・30fpsのHAPで1秒あたり約3MB（テスト動画8秒で23MB）。HAP AlphaとHAP Qはその約2倍です。

## 作り

- `Scripts/VideoPlaybackLayer.cs`：再生位置を毎フレーム計算して `HapPlayer.time` に渡し、デコード結果のRenderTextureをOverlay Cameraに全画面で描く。クリップを替えるときは `HapPlayer` を作り直す（1つのHapPlayerは1回しか開けない）。
- `Scripts/VideoPlaybackLayer.UI.cs`：設定UIとMIDIアクション。
- `Shaders/VideoPlayback.shader`：Cover / Containの合わせ方と、アルファでの重ね。
- `Editor/VideoPlaybackSceneBuilder.cs`：メニュー `Krab/Labs/Video Playback/Create Sample Scene` で検証Sceneを作る。
- `Tools~/convert_to_hap.sh`：HAPへの変換とテスト動画の作成（`~` 付きなのでUnityは取り込まない）。

## 分かったこと・次に試すこと

- 再生位置は差分で進めるので、速度・拍数・向きを変えても位置は飛ばない。BPM同期はタップテンポの拍に追従するが、キューを押した瞬間を拍頭に揃える処理はまだない。
- 逆再生と2倍速以上では、KlakHapが毎フレーム同期デコードになる。1080pで重くないかは要確認。
- 2つ以上の同時再生（Deck A / B）や、LayerMixerへの登録はまだしていない。
- （使ってみた感想をここに書く）
