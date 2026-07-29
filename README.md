# Color Karuta

Unity1Week お題「しろ」向けに制作中の、微妙な色差を見分けてCPUより早く取る色かるたゲームです。

## Play

- [Play in browser](https://nikuudon511.github.io/ColorKaruta/)

## Download

Windows test build:

- [ColorKaruta_Windows_Test01.zip](Releases/ColorKaruta_Windows_Test01.zip)

ZIPを解凍し、`ColorKaruta.exe` を起動すると遊べます。

## Rule

- 画面上部のお題色と同じ色の丸を探してクリックします。
- CPUより先に5枚取ると勝ちです。
- 間違えるとそのラウンドはお手付きになり、CPUに取られる可能性が高くなります。
- ラウンドが進むほど色の差が細かくなり、候補数も増えていきます。

## Concept

「白って200色ある」という言葉を、観察力と早取りの対戦ゲームに落とし込む実験です。

白を単なる背景色ではなく、見分ける対象、記憶する対象、奪い合う対象にすることで、シンプルなクリック操作でも緊張感が出るゲームを目指しています。

## Current Prototype

- PvEの色かるたバトル
- マウスだけで遊べる簡単操作
- CPUとの5点先取ラウンド制
- 正解時、CPU取得時、お手付き時のカットイン演出
- Unity UI上でプロシージャルに描画する高解像度の円

## Feedback Wanted

友人にテストしてもらう時は、特に以下を見たいです。

- 正解色を探す瞬間が気持ちいいか
- もう一度遊びたくなるか
- CPUとの競争が熱中につながっているか
- 色の判別難易度が理不尽ではないか
- 見た目やUIで安っぽく見える箇所がないか

## Environment

- Unity 6000.5.5f1
- Windows build target

## Status

Game jam prototype. Public test build 01.
