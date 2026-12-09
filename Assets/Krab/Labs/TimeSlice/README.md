# TimeSlice

同じ場所を時刻順に写したN枚の画像（タイムラプスのコマなど）を、画面の帯ごとに少しずつずらして再生する試作です（time slice）。参考は [Fong Qi Wei「Time is a Dimension」](https://mymodernmet.com/time-slice-landscape-photography-fong-qi-wei) と [Then and Now（ニューヨーク）](https://www.youtube.com/watch?v=m-Z14iLg7ds)。事例は [Docs/VJ/Ideas/Split.md](../../Docs/VJ/Ideas/Split.md)。

最終的には素材を生成AIで作る。AIの出力をそのまま流すのではなく、Krabで帯に切り刻み、帯ごとの時刻のずらし方を叩いて変えるところを芸にする。

状態：**試作中**。段階1（読み込み・帯・設定UI・検証Scene）と、帯ごとのオフセットのパターン、MIDIのパッドまで。

## 試す

1. `Samples/TimeSlice.unity` を開いてPlayする。素材の読み込みに数秒かかる（設定UIに進み具合が出る）。
2. `D` キーで設定UIを開き、`Labs` タブの `Time Slice` を開く。

全部の帯が同じ再生位置（Playhead）を共有し、帯ごとに「オフセット × Spread」だけずれた時刻を出します。再生は範囲の端で折り返す（往復）ので、ループしない素材でも飛びません。

| 項目 | 内容 |
| --- | --- |
| Set | 素材のセット（フォルダ名）。Restartで再生位置を先頭に戻す |
| Slices | 帯の数（1〜64）。Fewer・Moreで半分・倍 |
| Angle | 帯の角度。0°で縦の帯（左右に並ぶ）、斜めも可 |
| Feather | 帯の境目で、隣の帯の時刻へなめらかにつなぐ幅 |
| Slice Step | 1小節ごとに帯を2 → 4 → 8 …と倍にし、Slice Step Maxで2に戻る |
| Pattern | 帯ごとのオフセットの付け方（下の表） |
| Spread | オフセットの大きさ。0で全部の帯が同じ時刻、1で範囲いっぱいにずれる |
| Reverse | オフセットの向きを逆にする |
| Seed / Reseed | Randomのときの乱数 |
| Play Beats | 範囲を片道再生するのにかける拍数（0で止まる）。BPMに同期する |
| Range Start / End | 素材のうち使う範囲 |
| Blend Frames | コマの間をなめらかにつなぐ（オフでコマ送り） |
| Cover | 画面を埋めてはみ出しを切る（オフで全体を収める） |

| Pattern | 帯ごとのオフセット |
| --- | --- |
| Gradient | 端から端へ少しずつ（時刻のグラデーション） |
| Odd / Even | 奇数の帯と偶数の帯で2つの時刻 |
| Mirror | 中央から左右対称（中央が同じ時刻、両端ほどずれる） |
| Random | 帯ごとにばらばら（Reseedで並べ替え） |

Restart、Fewer、More、Reverse、Reseed、各Patternの横のMIDIボタンから、パッドを割り当てられます（MPD218など）。設定はPrefsGUIに保存されます（`⌘S`）。

## 素材

`Assets/StreamingAssets/Private/Labs/TimeSlice/<セット名>/`（Git対象外）、または `Assets/StreamingAssets/Krab/Labs/TimeSlice/<セット名>/`（公開）に、同じ大きさの画像を時刻順の名前（`000.jpg`、`001.jpg` …）で置きます。PNGとJPEGが使えます。読み込み時にDXT1へ圧縮するので、1280×720なら1枚約0.5MBです。

| セット | 中身 |
| --- | --- |
| `Test`（公開） | `--test` で作った、空が昼から夜に変わるだけのテスト素材（24枚） |
| `Moonrise`（Private） | 本人から受け取った、夜の街に月が昇るタイムラプス（約30秒、4K）から240枚 |

### `Tools~/extract_frames.sh`

```bash
FORMAT=jpg Assets/Krab/Labs/TimeSlice/Tools~/extract_frames.sh <出力フォルダ> <枚数> <幅> <動画…>
```

- 動画（複数なら順につなぐ）から、等間隔に指定の枚数を取り出す。幅・高さは4の倍数にそろえる。
- `--test` を動画の代わりに渡すと、テスト素材を作る。
- `FORMAT=jpg` でJPEG（長いセットは読み込みが速く小さい）。省略するとPNG。

### AIで作るとき（段階3）

1. 元の写真を1枚撮る（三脚などで固定）。
2. 画像編集系のモデル（Nano Banana、GPT-Imageの編集、Flux Kontext、IC-Lightなど）で、時刻だけ変えた画像を作る（夕方、夜など）。
3. 始点・終点フレームを指定できる動画生成（Klingなど）で、それらの間をつなぐ。プロンプトは「三脚で固定したカメラ、タイムラプス」。
4. 動画を `extract_frames.sh` に通す。

## 作り

- `Scripts/TimeSliceLayer.cs`：再生位置（BPMに同期）を進め、帯の設定をシェーダーへ渡して、Overlay Cameraに全画面で描く。
- `Scripts/TimeSliceLayer.UI.cs`：設定UIとMIDIのパッド。
- `Scripts/TimeSliceFrames.cs`：画像を1フレームに1枚ずつ読み込み、DXTに圧縮してTexture2DArrayにまとめる。
- `Shaders/TimeSlice.shader`：帯の判定、パターンごとのオフセット、往復再生、コマの間の補間。
- `Editor/TimeSliceSceneBuilder.cs`：メニュー `Krab/Labs/Time Slice/Create Sample Scene` で検証Sceneを作る。

## この先

| 段階 | 内容 |
| --- | --- |
| 3 | AIで素材を作り、差し替える。帯の継ぎ目がどれくらい目立つかを見る |
| 4 | 継ぎ目が気になったら、「形は元の写真、明るさと色だけAIの画像から取る」合成モードと、位置合わせ（`--align`） |

- パターンを増やす候補：中央から外へ波のように広がる、拍ごとにランダムな帯だけ跳ぶ、など。
- SplitMatteの窓（円など）と組み合わせるか。
