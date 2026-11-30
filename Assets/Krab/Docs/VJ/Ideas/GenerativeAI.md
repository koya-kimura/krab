# 生成AIで映像素材を作る事例

12/12のVJで使う映像素材を、生成AIで作るための参考です（2026-12-01調査）。画像は権利が分からないので置かず、リンクだけを残します。キャプチャは手元の `Reports/VJ/Ideas/GenerativeAI.md` にあります（Git管理外）。

前提：生成AIで映像素材を作ることは決まっている。モノの写真は撮れるが、大量に撮影する時間はない。素材は、許可されたもの（自分で撮ったもの、フリー素材）を出発点にしたい。フリー素材はそのまま使うより、AIで手を加えて面白くしたい。

動画は、特記がなければ数カ所を止めて見た段階で、全編は鑑賞していない。

## 1. 一つのモノから、たくさんの動きを出す

| 事例 | 内容 | 確認 |
| --- | --- | --- |
| [パソコン音楽クラブ「hikari (feat. 長谷川白紙)」（MV with Gemini、監督：平牧和彦、2025）](https://www.youtube.com/watch?v=LRwhhTu7E5Y) | 卓上の2つのコップの静止画だけを撮り、そこからGemini（Veo 3、Nano Banana）でランダムに生成した映像を、しりとりのようにつなぐ。人や有機物が出た結果は外し、コップと水だけに絞る。途中に、別々に生成したカットを3分割で並べる場面もある。[記事（SPACE SHOWER MUSIC）](https://music.spaceshower.jp/contents/1013895)、[メイキング](https://www.youtube.com/watch?v=UMlJVNDJ228) | 記事本文、動画を4カ所 |
| [AI ASMR（ガラスの果物を切る動画）](https://knowyourmeme.com/memes/ai-asmr) | 2025年6月ごろ、Veo 3の公開とともにTikTokなどで流行。ガラスやゼリーのような果物をナイフで切る短いループ。同じ「切る」動作で、素材だけを金・宝石・溶岩などに変えたものが大量に作られた。[Fast Company](https://www.fastcompany.com/91353440/ai-generated-asmr-is-taking-over-tiktok) | 紹介記事、サムネイル |

Krabでは：1つのモノ（コップ、ライターなど）を撮り、同じ動作・別の素材や別の動きのバリエーションを数十本作る。それを拍ごとに切り替えたり、分割画面に並べたりする（[Split.md](Split.md) と組み合わせる）。

## 2. 静止画から動画をつなぐ（始点・終点フレーム）

| 事例 | 内容 | 確認 |
| --- | --- | --- |
| [Kling などの始点・終点フレーム（Start and End Frames）](https://www.youtube.com/watch?v=XFxO20DiEQA) | 2枚の画像を渡すと、その間の動きを生成する。始点と終点に同じ画像を使うとループになる。前のクリップの最後のコマを次の最初に使うと、長くつなげられる（hikariの「しりとり」と同じ考え方）。[Higgsfield の解説](https://higgsfield.ai/blog/Kling-Start-End-Frames)、[Kaiber の解説](https://helpcenter.kaiber.ai/articles/13889420-how-to-use-start-and-end-frames-to-create-transitions) | ツールの解説ページ（宣伝を含む） |

Krabでは：撮った写真を始点・終点にして、ぴったりループする短い素材を作る。VJでループさせても継ぎ目が出ない。

## 3. 実写の人物と、生成した背景を重ねる

| 事例 | 内容 | 確認 |
| --- | --- | --- |
| [LAUSBUB「golden lighter」（MV with Gemini、監督：山口祐果）](https://www.youtube.com/watch?v=DTSDjgFV2f8) | 実写で切り抜いたメンバーを、生成した夜の森や巨大なアイスの背景に置く。手のアップや街の空撮など、生成したカットも挟む。[メイキング](https://www.youtube.com/watch?v=D8QkeUff8iE) | 動画を3カ所 |
| [香取慎吾「Circus Funk (feat. Chevon)」（監督：YP）](https://realsound.jp/2025/04/post-1979820.html) | 本人は実写で出演し、背景などを生成AIで作る。監督は「いろんな完成形を作り、そこから選んでいく作業」と語っている | 紹介記事 |

Krabでは：ImageLayer（切り抜き画像）やSplitMatte（被写体のマスク）と相性がよい。自分で撮ったモノを切り抜き、背景や周りの動きだけをAIで作る。

## 4. 架空の時代・世界の質感

| 事例 | 内容 | 確認 |
| --- | --- | --- |
| [TOWA TEI「APPLE」feat. 椎名林檎（MV with Gemini）](https://www.youtube.com/watch?v=9K_4qe3DMoo) | 古い映画のような質感で、魔法使いの部屋や60年代風の研究室を生成する | 動画を2カ所 |
| [muque「Level up」（MV with Gemini、監督：田向潤）](https://www.youtube.com/watch?v=55qvePvDEqM) | 実写の人物が、部屋の中で現実にはできない動き（宙返り、浮遊）をする。[メンバーのインタビュー](https://blog.youtube/intl/ja-jp/creator-and-artist-stories/foundry-2026-muque-interview/) | 動画を2カ所 |

Krabでは：[Split.md](Split.md) の「同じ場所、別の時間」（Doo Wop、Then and Now）を、AIで作った「架空の昔」で再現できる。撮った写真を「1930年代のフィルム風」などに変えて、左右に並べる。

## 5. 長くつなぐ（無限ズーム）

| 事例 | 内容 | 確認 |
| --- | --- | --- |
| [Washed Out「The Hardest Part」（監督：Paul Trillo、2024）](https://www.youtube.com/watch?v=-Nb-M1GAOX8) | OpenAIのSoraで作った最初の公式MVとされる。カップルの数十年を、前へ進み続ける1つのカメラ（無限ズーム）でつなぐ。55本ほどのクリップを編集でつないだ。学習データをめぐる批判も受けた。[解説（No Film School）](https://nofilmschool.com/ai-music-video) | 紹介記事、動画を2カ所 |

## まとめ：プロジェクトとしての「MV with Gemini」

Googleが2025年10月に始めた、アーティストと映像作家がGemini（Veo 3）でMVを作るプロジェクト。TOWA TEI、LAUSBUB、muque、パソコン音楽クラブなどが参加し、のちに藤井隆、STUTSなども加わっている。[紹介記事（AdverTimes）](https://www.advertimes.com/?p=532930)。12/12の公演（shirt meets lausbub）と出演者が重なるので、表現の方向をそろえる参考にもなる。

## 素材の権利について（調べること）

- フリー素材は、サイトごとに条件が違う（[Pexelsのライセンス](https://www.pexels.com/license/)、[Pixabayのライセンス](https://pixabay.com/service/license-summary/)）。使う前に、商用・改変・クレジット表記の条件を確かめる。
- 生成AIツールの出力は、ツールとプランごとに利用条件・透かし（ウォーターマーク）の有無が違う。使うツールを決めたら、その利用規約を確かめる。
- 人物・ロゴ・既存の作品に似た結果が出たものは使わない。hikariが「人や有機物が出た結果を外した」のは、表現のためだが、権利の面でも安全側になる。
- ここに書いた条件は、まだ一次情報で確かめていない。
