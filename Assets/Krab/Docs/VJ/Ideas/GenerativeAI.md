# 生成AIで映像素材を作る事例

12/12のVJで使う映像素材を、生成AIで作るための参考です（2026-12-01調査）。生成AIならではの、大胆な映像の発想（「大喜利」）を、アイデアの型ごとに並べます。コメディやミームとしての面白さではなく、映像のアイデアとして使えるかで選んでいます。

画像は権利が分からないので置かず、リンクだけを残します。キャプチャは手元の `Reports/VJ/Ideas/GenerativeAI.md` にあります（Git管理外）。

前提：生成AIで映像素材を作ることは決まっている。モノの写真は撮れるが、大量に撮影する時間はない。素材は、許可されたもの（自分で撮ったもの、フリー素材）を出発点にし、AIで手を加えて面白くしたい。

動画は、特記がなければ数カ所を止めて見た段階で、全編は鑑賞していない。

## A. 一つのモノから、たくさんの動き・素材を出す

| 事例 | 内容 |
| --- | --- |
| [パソコン音楽クラブ「hikari (feat. 長谷川白紙)」（監督：平牧和彦、2025）](https://www.youtube.com/watch?v=LRwhhTu7E5Y) | 卓上の2つのコップの静止画だけを撮り、生成した映像をしりとりのようにつなぐ。人や有機物が出た結果は外し、コップと水だけに絞る。氷と水しぶきを3分割で並べる場面もある。[記事](https://music.spaceshower.jp/contents/1013895) |
| [AI ASMR（ガラスの果物を切る）](https://knowyourmeme.com/memes/ai-asmr) | 2025年6月ごろ流行。同じ「切る」動作のまま、素材だけをガラス・金・宝石・溶岩などに変えたものが大量に作られた。[Fast Company](https://www.fastcompany.com/91353440/ai-generated-asmr-is-taking-over-tiktok) |

Krabでは：1つのモノを数枚撮り、同じ動作で素材や動きだけ違うバリエーションを数十本作る。拍ごとに切り替える、分割画面に並べる（[Split.md](Split.md)）。

## B. モノに物理法則を無視させる

| 事例 | 内容 |
| --- | --- |
| [Pika 1.5「Pikaffects」（2024）](https://petapixel.com/2024/10/02/pikas-latest-ai-video-model-lets-you-melt-explode-and-cake-ify-objects-1-5) | 写真の中のモノを、溶かす（Melt）、膨らませる（Inflate）、爆発させる（Explode）、潰す（Squish、Crush）、切るとケーキになる（Cake-ify）。のちに、崩れる・溶け消える・浮く・はがれる なども追加された。[TechRadar](https://www.techradar.com/computing/artificial-intelligence/pika-15-takes-ai-video-making-beyond-physics) |

Krabでは：撮ったモノ1つに、変形のお題を全部かける。「溶ける」「膨らむ」「潰れる」をMPDのパッドに割り当てて、叩いた瞬間にそのクリップを出す。

## C. 境目なくつなぐ（しりとり、ループ、無限ズーム）

| 事例 | 内容 |
| --- | --- |
| [始点・終点フレーム（Kling など）](https://www.youtube.com/watch?v=XFxO20DiEQA) | 2枚の画像の間の動きを生成する。始点と終点を同じ画像にするとループに、前のクリップの最後のコマを次の最初にすると、しりとりのように長くつながる。[Higgsfieldの解説](https://higgsfield.ai/blog/Kling-Start-End-Frames) |
| [Washed Out「The Hardest Part」（監督：Paul Trillo、2024）](https://www.youtube.com/watch?v=-Nb-M1GAOX8) | Soraで作ったMV。前へ進み続けるカメラ（無限ズーム）で、カップルの数十年を1本につなぐ。[解説](https://nofilmschool.com/ai-music-video) |
| [再帰的な無限ズーム](https://www.youtube.com/watch?v=F7e_r1QbuD4) | 生成画像の中心に次の画像を描き足し続け、どこまでもズームし続ける映像（目の中に宇宙、など）。作り方の解説動画 |
| [Stable Diffusion Deforum のMV](https://www.youtube.com/watch?v=yooduA07liE) | 1枚の画像からカメラを動かしながら、コマごとに絵が別のものへ変わり続ける。2023年ごろのAI映像の典型。[Deforum の音楽ビジュアライザー](https://nickpadd.github.io/DeforumMusicVisualizer/intro.html) |

Krabでは：ループ素材は継ぎ目が出ないのでVJ向き。しりとりや無限ズームは、30分の章をまたいで一本の流れを作るのに使える。

## D. ありえない被写体を、本物の撮り方で

| 事例 | 内容 |
| --- | --- |
| [猫の高飛び込み（Hailuo 02、2025）](https://www.youtube.com/watch?v=Ob3gcE-LZAs) | 五輪中継そっくりの会場・カメラワークで、猫が高飛び込みをする。中継の「撮り方」はそのままに、被写体だけを差し替える発想。[TechRadar](https://www.techradar.com/computing/artificial-intelligence/forget-virtual-pets-the-next-ai-video-craze-is-cats-doing-olympic-diving-and-its-all-thanks-to-this-new-google-veo-3-rival) |
| [muque「Level up」（監督：田向潤）](https://www.youtube.com/watch?v=55qvePvDEqM) | 実写の人物が、部屋の中で宙返りや浮遊をする |
| カメラワークのプリセット（[Higgsfield](https://higgsfield.ai/camera-controls)） | バレットタイム（止まった瞬間の周りを回る）、クラッシュズーム、ドリーズーム など、名前のついたカメラの動きを選んで生成する |

Krabでは：撮ったモノを、スポーツ中継・監視カメラ・商品紹介などの「撮り方」で生成する。同じモノでも撮り方を変えるだけで、章ごとに違う見え方になる。

## E. 架空の時代・記録映像の質感

| 事例 | 内容 |
| --- | --- |
| [Jacob Adler「Total Pixel Space」（2025）](https://www.youtube.com/watch?v=zpAeygE4d1A) | Runway AI Film Festival 2025のグランプリ。古いテレビやコンピューターに埋もれた記録映像風の場面から、抽象的な格子の空間まで、「ありうるすべての画像」をめぐる映像エッセイ。[AIFF](https://aiff.runwayml.com) |
| [TOWA TEI「APPLE」feat. 椎名林檎](https://www.youtube.com/watch?v=9K_4qe3DMoo) | 古い映画のような質感の、魔法使いの部屋や60年代風の研究室 |

Krabでは：[Split.md](Split.md) の「同じ場所、別の時間」（Doo Wop、Then and Now）を、AIで作った「架空の昔」で再現できる。撮った写真を「1970年代の記録映像風」に変えて、元の写真と左右に並べる。

## F. 実写と生成を重ねる

| 事例 | 内容 |
| --- | --- |
| [LAUSBUB「golden lighter」（監督：山口祐果）](https://www.youtube.com/watch?v=DTSDjgFV2f8) | 切り抜いたメンバーを、生成した夜の森や巨大なアイスの前に置く |
| [香取慎吾「Circus Funk (feat. Chevon)」（監督：YP）](https://realsound.jp/2025/04/post-1979820.html) | 本人は実写で出演し、背景などを生成する。監督は「いろんな完成形を作り、そこから選んでいく作業」と語っている |

Krabでは：ImageLayer（切り抜き）やSplitMatte（被写体のマスク）と組み合わせ、撮ったモノはそのまま、周りだけをAIで作る。

## G. 同じお題を並べて見せる

| 事例 | 内容 |
| --- | --- |
| [Veo・Sora・Kling の比較動画](https://www.youtube.com/watch?v=k9lcJUWsxW4) | 同じプロンプトを複数のモデルに渡し、結果を分割画面で並べる。比較のための形式だが、「同じお題・別の答え」を並べると、それ自体が見せ物になる |

Krabでは：同じ写真から作ったバリエーションを、分割画面に並べて拍ごとに入れ替える（[Split.md](Split.md) とAの組み合わせ）。

## 補足：「MV with Gemini」

A・D・E・Fの事例のうち、hikari、muque、TOWA TEI、LAUSBUBは、Googleが2025年10月に始めた「MV with Gemini」（Veo 3でMVを作るプロジェクト）の作品。LAUSBUBは12/12の公演の出演者。[紹介記事（AdverTimes）](https://www.advertimes.com/?p=532930)

## 素材の権利について（調べること）

- フリー素材は、サイトごとに条件が違う（[Pexelsのライセンス](https://www.pexels.com/license/)、[Pixabayのライセンス](https://pixabay.com/service/license-summary/)）。使う前に、商用・改変・クレジット表記の条件を確かめる。
- 生成AIツールの出力は、ツールとプランごとに利用条件・透かしの有無が違う。使うツールを決めたら、その利用規約を確かめる。
- 実在の人物・ロゴ・既存の作品に似た結果は使わない。
- ここに書いた条件は、まだ一次情報で確かめていない。
