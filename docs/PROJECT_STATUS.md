# 今どこ・次に何

更新: 2026-11-30

## 今どこ

- 制作の方針と体制を白紙から決め直した（DECISIONSのWORK-008）。旧仕様・旧記録は `docs/archive/2026-11-28/`。
- 設計の問答は2026-11-30に一区切りした。合意した内容はすべてGAME_SPECにある。残る未定は、まれな死の見せ方の中身と、夜ごとの細かい数字で、どちらも実装して遊びながら決める。
- 見せる用の企画仕様書の資料は [handoff/GEMINI_BRIEF.md](handoff/GEMINI_BRIEF.md) と `docs/handoff/images/` にある。ユーザーがGemini Neonに書かせる。
- ゲーム本体は2026-09-20の状態のまま（旧仕様に沿った版）。本編Homecomingには、入口、エレベーター、廊下、6種類の怪異、全4夜、保存、メニューがある。人による試遊は0回。
- **Windows（WIN-001、2026-11-30）**:
  - Editorのビルド対象をWindows（StandaloneWindows64）に切り替えた。追跡ファイルの差分はなし。
  - 「Build Homecoming Windows」で `artifacts/builds/20261129-153525-140` を作った（エラー0）。古いビルドは消した。
  - そのビルドを起動し、タイトル画面の描画を確かめた。Player.logに例外・エラーはない。夜を通して遊ぶ確認と、ノートパソコンでの性能は未確認。
- **テストの基準（TEST-001、2026-11-30）**: テストの環境依存（フォーカスによる一時停止、消えた画像の保存先）を直した。Editorが背面のままで、PlayMode 63件すべてが通る（`artifacts/tests/20261129-165027-233/playmode.xml`）。EditMode 2件も通る。ゲームの挙動は変えていない。
  - 未確認: Windows Playerで、フォーカスを失ったときの一時停止とクレジットの止まり方（自動テストがないので手で確かめる）。
- **試作の片付け（CLEAN-001、2026-11-30）**: 試作シーン（PlayableDemo・M1NormalRoute・M2VerticalSlice）と、それを使うテスト11件、作成・ビルド用のEditorコードを消した。PlayModeは52件すべてが通る（`artifacts/tests/20261130-034331-150/playmode.xml`）。ビルドの入口は「Build Homecoming Windows」。「Apply Apartment Visual Pass」と文章の再生成（GameTextAuthoringのInstall）は、本編には対応していない。文章の編集そのものは、本編でもできる。
- Unity EditorとMCPは起動中。

## 次に何

1. 実装を続ける（Sol）。仕組み（夜の構成、入力と結果の表、+1／+2と合図）と全系統を具体1〜2個ずつで先に作り、偽8階の大きな見せ場は後から足す。