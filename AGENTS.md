# GraduationProject

日本語でやり取りする。Windows向けの一人称ホラー「ドアが閉まります」（Unity 6000.3.14f1 / URP 17.3.0）。

## 今の方針（WORK-008、2026-11-28）

- 手元のデータ（本編Homecoming）を最高のゲームにすることだけを考える。学内評価・販売時期・締切は考えない。最終目標はSteamでの販売（届かなければitch.ioなど）。EekanjinoGameGakkaiにはその時点の版を出す。
- 旧仕様・旧計画は白紙。`docs/archive/2026-11-28/` は参考資料であり、従う規則ではない。
- 新しい仕様はユーザーとの問答で詰め切ってから [docs/GAME_SPEC.md](docs/GAME_SPEC.md) に書く。詰め切るまでゲームの実装はしない。実装後は遊びながら柔軟に変える。
- いつでも遊べる状態を保つ。遊べないままcommit/pushしない。Windowsビルドを作れる状態にしておく。
- 再開時は [docs/PROJECT_STATUS.md](docs/PROJECT_STATUS.md)、`git status`、`python tools/orchestra/sol.py status` を確認する。決定は [docs/DECISIONS.md](docs/DECISIONS.md)、手順は [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md)。

## 体制

- **リーダー**: Claude Code（Opus）。ユーザーとの設計の問答、Solへのブリーフ、確認、記録、commit/push。Unityの確認（Play・撮影・Console）はMCPで行い、ゲームの変更はしない。
- **実装**: Codex Sol（gpt-6.2-sol・xhigh、`tools/orchestra/sol.py`）。どうしても難しいときはAstra（gpt-6.2-astra・xhigh）。
- **審査**: 独立Opus（`.claude/agents/opus-reviewer.md`）。状態の進行・入力・保存に触る変更か、summary.jsonに警告があるときだけ。それ以外はリーダーが確認する。
- Solとして起動された場合は `tools/orchestra/sol-contract.md` に従う（ブリーフが正本。PROJECT_STATUS／DECISIONSを編集せず、gitの保存をしない）。
- 同じcheckoutでUnityを操作するのは一度に1担当。

## ユーザーに確認すること

- ゲームの体験・仕様の決定（問答で決める）。質問は既存の決定で解けないものに限り、案を付けて聞く。
- 有料サービス・支出、公開・リリース・Steamへの登録、新しい外部サービス。
- エンジン・描画基盤の移行。
- ファイル・データの削除（使い終わった撮影は除く）。破壊的なgit操作（reset --hard、clean、変更を捨てるrestore／checkout、ブランチ削除、amend／rebase、force-push）。
- 上記の既定以外のモデル設定。

## 素材

- 仮置きのAI生成物は承認なしで置いてよい。音はLumina SFX 1.5が候補（ダメならOpusかAstraが生成）。3Dと質感はAstra（gpt-6.2-astra・xhigh）が作り、無料で商用可のCC0素材（Poly Haven・ambientCGなど）で補う（VIS-001）。貼り紙などの画像はGPT Image 2.6。
- 有料のものは事前に相談する。素材ごとに作り方・出典・利用条件を `docs/licenses/` に短く残す（商用利用とSteamのAI使用申告のため）。
- 文章はAIの文のまま行く所も、ユーザーが書く所もある。

## Unity

- 操作前に接続先のproject・scene・未保存状態を確認する。同じprojectに2つ目のEditorやbatchを開かない。
- .metaのGUID、ユーザーの未保存シーン、Play中の変更を守る。シーン／PrefabはUnity APIで扱い、serialized fileを広く書き換えない。変更後はimport／compile／Consoleを確認する。
- 入力の確認は実際の経路（Input System → Raycast → click）で行い、Debugの直接呼び出しで代用しない。見た目はUI・post-processing込みの最終画面を実際に見る。
- テスト／debugコードは製品ビルドから除外する。
- Computer Useはなるべく避ける。使うと他のウィンドウが最小化され、ユーザーがサブモニターでChromeなどを使えなくなるため。画面の確認はまずMCPで行い、Computer Useでないと解決できないときは使ってよい。使うときは一言知らせる。実際の権限拒否は迂回しない。

## Git

- 意味のある単位の検証が済んだら確認なしで自動commitし、区切りで既存upstreamへ通常pushする（WORK-005）。
- stageは対象ファイルを明示する（`git add .`／`-A` は使わない）。Assetsの追加・移動は.metaと一組にする。Library・Temp・ビルド・認証情報を追加しない。
- commit前にstaged差分と `git diff --cached --check` を確認する。メッセージに工程IDと目的を書く。
- 由来不明の差分を混ぜない。未保存作業があるときpull／mergeしない。自動stash・暗黙のrebaseをしない。upstream不明・分岐・拒否のときは推測で送らず報告する。
- GitHub認証はWindows Credential Manager。トークンを平文にしない。

## 証拠と報告

- 撮影はしてよい（見た目の不具合に気づける）。使い終わったら、確認なしでその場で消す（Solの撮影は、リーダーが確かめた後に消す）。テストが自動で撮る物は、最新の1回分だけ残す。消すときは、画像だけを選んだことを消す前に一覧で確かめる。Solの実行記録とテスト結果（テキスト）は残す。ビルドは最新の1つだけ残す。成果物（資料・キービジュアルなど）は残す。
- 記録は軽くする。DECISIONSには決めたこと、PROJECT_STATUSには今どこ・次に何をするかだけを書き、詳細はcommit本文に書く。
- 報告では、実装・コンパイル・自動テスト・実画面・人の評価を区別する。技術検証だけで面白さ・怖さを認定しない。
