# 開発の手順

詳しい旧版（Mac試遊版、Computer Useの接続確認の経緯など）は [archive](archive/2026-11-28/DEVELOPMENT.md)。

## 環境

- Unity 6000.3.14f1 / URP 17.3.0、Input System 1.19.0、Test Framework 1.6.0。
- CoplayDev unity-mcp v10.2.0。packages-lock.json と `tools/unity-agent/uv.lock` で固定している。サーバーとUnityパッケージの片方だけを更新しない。
- MCPは `http://127.0.0.1:8080/mcp`（このPC内のみ）。
- **起動**: `./tools/UnityAgent.ps1 Launch`
  - MCPサーバーを起動し、このprojectのEditorが開いていなければ起動する。
  - instanceの登録まで最大15分待つ。
  - 起動済みのEditorは検出して、2つ目を開かない。
- **ほかのコマンド**: `Status`（状態の確認）、`Setup`（別PCや環境を作り直すとき）。
- **接続したら**: `mcpforunity://instances` と `mcpforunity://project/info` で、projectRootがこのリポジトリと一致することを確かめてから操作する。

## Solへの依頼（WORK-008）

1. **ブリーフを書く**: `artifacts/orchestra/briefs/<ID>.md` に次を書く。
   - 目的
   - 完了条件
   - 変更してよい範囲
   - 読むべき仕様の見出し
   - 必要な検証
   - 現在地（必要な事実だけ）
2. **起動する**: `python tools/orchestra/sol.py run --task <ID> --brief <ブリーフ> --scope '<glob>' --unity`
   - **既定**:
     - gpt-6.2-sol・xhigh。workspace-write＋`--approve-for-me`。1試行90分（`--timeout-min`）。
     - どうしても難しいときは `--model gpt-6.2-astra`。調査だけなら `--read-only`。
   - **実行の条件**:
     - 新規の実行は、作業ツリーがcleanなときだけ。差し戻しは `--resume <session_id>` で行う。
     - `--unity` は、Launchの後にbuild target・editor state・シーン・Consoleを読み、Play中・未保存・compile中なら拒否する。Unityに触る作業では必ず付ける。
   - **実行中**:
     - バックグラウンドで実行し、終了の通知を待つ。中止は `python tools/orchestra/sol.py stop`。
     - ロック（`artifacts/orchestra/.sol.lock`）がある間は、hook（`tools/orchestra/guard_hook.py`）がリーダーの次の操作を拒否する: リポジトリの編集（briefs／reviewsは除く）、状態を変えるgit、Unity操作。
     - シェル経由の書き込みはhookでは止まらないので、規則として行わない。
   - **止まったとき**:
     - 容量不足は、同じsessionで自動的に再開する。
     - 利用上限とtimeoutは再試行せず、meta.jsonの `stop_reason` に残す。
3. **出力**: `artifacts/orchestra/<ID>/<UTC>/` に、prompt.md、events.jsonl、report.json、meta.json、summary.json ができる。summary.json は次を機械的に出す。
   - 変わったファイル、範囲外のファイル、報告との差。
   - .meta とGUIDの問題、diff check の結果。
   - 失敗したコマンド。
   - Unityの残留状態。
   - 推奨レビュー（full／light）。
4. **レビュー**:
   - **full**（状態の進行・入力・保存・ProjectSettings・Packagesに触る、または警告がある）:
     - `opus-reviewer` を起動し、ブリーフ・実行フォルダ・基準commitを渡す。
     - 結果は `<実行フォルダ>/review-<n>.md` に残す。
     - CHANGES_REQUIRED なら `--resume` で差し戻す。
   - **light**: リーダーがsummary・差分・画面を確認する。疑わしければfullに上げる。
   - レビュー役の定義を作成・変更したセッションでは、名前で起動できない。その場合はgeneral-purpose（model: opus）に定義ファイルを読ませる。
5. **保存**: リーダーが、必要ならPROJECT_STATUSを短く更新し、対象を明示してstage・commit・pushする。撮影は確認したら捨てる。
6. **再開時**: `python tools/orchestra/sol.py status` で、ロックの持ち主と最近の実行を確かめる。

## Unity Agentメニュー（Tools > Unity Agent）

- エレベーターの調整は、Homecoming の Hierarchy 先頭「★エレベーターの調整」で行う。走行速度の横に、加速・減速を含む1階→8階の所要時間が出る。Play中は次の走行・扉の動きから試せる。採用する値はPlayを止めて入力し、シーンを保存する。
- **PlayModeのテスト**（TEST-002）: 結果はすべて `artifacts/tests/<UTC>/playmode.xml` に保存する。未保存シーンがあれば拒否する。Editorは背面のままでよい。
  - **Run Fast PlayMode Tests**: `Slow`・`Endurance` 以外（2026-12-01で65件）。約2分。作業ごとに回す。
  - **Run Slow PlayMode Tests**: 遊びを通すテスト（`Slow`、`RealTime`は除く。2026-12-01で63件）。テストの間だけゲームを早送り（1.25〜4倍）にする。約19分。区切りで回す。
  - **Run RealTime PlayMode Test**: 本物の速さで通す2本（本編の5夜と展示版、`RealTime`）。約10分。ビルドの前に回す。
  - **Run Exhibition Endurance Test**: 展示の流れ（クリア→タイトル、放置→タイトル）を各30回くり返し、メモリとオブジェクトの数が増え続けないかを見る1本（`Endurance`）。約15分。普段は回さず、展示の流れ・タイトル・放置に触ったときだけ回す。測定値は `artifacts/test-results/endurance/latest.csv` に上書きする。
  - **Run Input Regression Tests**: `Endurance` 以外の全件。普段は回さない。
  - **名前で絞る**: MCPの `execute_code` から、テストの完全名を渡して呼ぶ。
    - 例: `GraduationProject.EditorTools.UnityAgentMenu.RunInputTests(new[] { "GraduationProject.Tests.PlayableDemoTests.<テスト名>" })`
    - カテゴリで絞るときは `RunPlayModeTests(null, new[] { "Slow", "!RealTime" })`。
  - **早送りのしくみ**: `PlayableDemoTests` のSetUpで、`Time.timeScale` と、Editor限定の `DemoSession.UnscaledTimeMultiplierForTests` を上げる。TearDownで戻す。テストを足すときは、本物の速さで10秒を超えるなら `[Category("Slow")]` を付ける。
- **Run Serialization Checks**: EditModeを `editmode.xml` に保存する。
- **テストの一時セーブ**: `artifacts/test-temp/<クラス名>/<テスト名>/` を各テストの開始時に空にする。成功時は終了処理で消す。失敗時は同じテストの次回実行まで残す。
- **Capture Game View**: Play中のGame ViewをPNG＋JSONで `artifacts/captures/` に保存する。ファイルができたことを確かめてから開く。
- **Build Homecoming Windows**:
  - 本編HomecomingのWindows64ビルド（Development Buildではない）を作り、`artifacts/builds/<UTC>/build.json` に結果を書く。プラットフォームは自動では変えない。
  - 新しいビルドができたら、古いビルドは消す（WORK-008）。
- **Build Windows Development**: EditorBuildSettingsの有効なシーンを使うが、今は有効なシーンが0件なので使わない。
- **Build Homecoming Mac Playtest**: MAC-001の名残。手順はarchiveのDEVELOPMENT。
- **見た目の作業の補助（VIS-002〜004）**:
  - **一度きりのスクリプト**: `HomecomingCabinFit`・`HomecomingExteriorFit`・`ExteriorHallArt`・`ExteriorNightViewArt` は、その時の移設の記録。流し直さない（板が二重にでき、材質を上書きする）。
  - **重なりの直しを戻すスクリプト**: `EntranceSurfaceArt`・`CabinFittings`・`ExteriorHallArt`・`OtherHomeEntranceArt`・`ShaftLandingFinish`・`HomecomingCabinFit` は、PLAY-001で面の重なりを直す前の形で部品を作る。流し直すと、`PLAY001 Render Seams.asset` の直しが黙って戻る。`CabinFittings` は検査済証を奥の壁の旧い位置に作り（今は扉の上の幕板、操作盤の側）、`ExteriorHallArt` は8階の廊下の入口のタイルを壁から3mmの旧い位置に戻す。どうしても流すときは、後で Tools > Unity Agent > Scan Homecoming Coplanar Faces と `HomecomingCoplanarTests` を通す。
  - **常設のインポーター**: `Assets/Editor/ExteriorCorridorArt.cs` は、`VIS004Exterior.vis004` を読む常設のインポーター（外廊下の扉・金物・手すり・配管のメッシュを作る）。消さない。編集すると再インポートされてUV2が変わるので、変えたら8階を焼き直す。
  - **素材**: 生成スクリプトは `tools/art/`、作り方と出典は `docs/licenses/VIS-00*-*`。
  - **性能の測定**: `tools/art/Run-HomecomingBenchmark.ps1`（測定用ビルドに同梱。測定用のデータとレジストリを片付ける）。
- **補足**:
  - 補助コードは `Assets/Editor` にあり、製品ビルドには入らない。
  - ビルドでURP・Input System・ProBuilderが書き換える設定は、ビルド直前の値に戻す。ProBuilderが既定値を保存し直した差分は残ることがある。

## 画面の確認

- **テストの撮影**: `artifacts/test-shots/<クラス名>/<テスト名>/` に置く。同じテストの開始時に前回分を消し、今回の画像は合否にかかわらず次回まで残す。
- **MCPの撮影**:
  - `capture_source=game_view`、`include_image=true`、`output_folder=artifacts/captures` を指定する。
  - 最終的な合成画面を撮るときは、cameraを指定しない。Scene ViewやCamera単体の画像は補助にとどめる。
- **撮影の注意**:
  - 撮影のためにゲームの照明やデザインを変えない。
  - Play中の一時的な配置は保存せずに終える。
  - Editorはフォーカスを失うと自動でポーズする。
- **Claude側のComputer Use**: なるべく避ける（DECISIONS WORK-008）。使うと他のウィンドウが最小化され、ユーザーがサブモニターで作業できなくなる。Editorの起動は `./tools/UnityAgent.ps1 Launch`、確認はまずMCPで行う。Computer Useでないと解決できないときは、一言知らせてから使う。
  - 許可は `request_access` で求める。
  - スタートメニューの「Unity」は別の版（6000.3.18f1）を指す。プロジェクトのEditorは `C:\Program Files\Unity\Hub\Editor\6000.3.14f1\Editor\Unity.exe` をパスで指定して許可を求める。
  - 前面が許可外のアプリだと、クリックは拒否される。Editorは、PowerShellの `(New-Object -ComObject WScript.Shell).AppActivate(<EditorのPID>)` で前面に出す。
  - `open_application("Unity")` は別の版を起動するおそれがあるので使わない。
  - Windows Playerを操作するときは、そのexeにも許可を求める。
- **長い自動実行の前**: `request_keep_awake` でスリープを防ぐ。

## 怪異確認シーン

`Assets/Scenes/Debug/AnomalyDebug.unity` を開き、Hierarchy の「★怪異の確認」を選ぶ。Inspector で「最初の乗車に出す怪異」と「夜（猶予など）」を選び、Play を押す。入口ロビーでエレベーターを呼んで乗ると、選んだ怪異が最初の乗車で出る。死亡後のやり直しも同じ怪異になる。怪異を切り替えるときは Play を止めて選び直す。

怪異の選択は確認シーンに保存される。Homecoming は Play Mode に読み込み、確認中は本編のセーブを使わない。このシーンは製品のビルド対象外で、起動処理も Editor 限定。

## リーダーの補助スクリプト（`tools/leader/`）

Computer Useを使わずに、Windows Playerを確かめるための道具。PowerShellから `& tools\leader\<名前>` で呼ぶ。

- **音のミュートはUnityだけ**（2026-12-04、ユーザーの指示）: 音が出うる作業（PlayModeテスト、Play、Playerの起動）の前に、Editorは `EditorUtility.audioMasterMute = true`、Playerは `-mute` にする。作業が終わったらEditorのミュートを外す。**PCの出力には触らない**（12/4に作業中のSolがPC全体をミュートし、ユーザーが困った）。
- **`audio_outputs.ps1`**: PCの出力機器（18個）のミュートを扱う。**ユーザーが頼んだときだけ使う**。
  - 使い方は `-Mode status|mute|restore|unmute`。PCが無音になっていたら `unmute` で全部戻す。
  - 既定の出力はVoicemeeter Inputで、その先の実機も別にミュートされる。タスクバーのスピーカーだけでは音は戻らない。
- **`player_registry.ps1`**: Playerの起動がレジストリに残す画面の設定（Window Position・Resolution・Fullscreen modeなど）を片付ける。
  - 起動前に `-Mode save`、Playerの終了後に `-Mode clean`。saveの後に増えた値だけを消す。
  - 既定は展示版のキー。展示版は、テストの起動前の時点で14個の値があった。
- **`capture_window.ps1 -ProcessId <pid> -OutPath <png>`**: Playerのウィンドウを撮る。ほかの窓に隠れていても撮れる。
- **`click_window.ps1 -ProcessId <pid> -FracX <0-1> -FracY <0-1>`**: OSの本物のクリックを送る（Input System → Raycastの経路を通る）。
  - 窓を前面に出してマウスを動かすので、ユーザーのフォーカスを一瞬奪う。
  - Playerが前面にあり、押す位置の窓がPlayerだと確かめてから押す。確かめられなければ押さずに止まる（12/4、前面にできずにClaudeアプリの窓を2回押した）。
  - 1280×800のタイトルの「はじめる」は (0.234, 0.4375)。
- **`sol_watch.py`**: 最新のSol実行を日本語の1行ずつで追う。終わると自分で止まる。
  - ユーザーに見せる端末で `python tools/leader/sol_watch.py` として動かす。
  - 最後の数行だけを見るときは `--once N`。
- **Playerの起動**: `-mute` を付ける。展示版のexeは `artifacts/builds/exhibition-win-*/` のzipを展開した `Homecoming-Windows\Homecoming.exe`。

## 困ったとき

- **MCPが切れた**: `./tools/UnityAgent.ps1 Status` を見てから、Unityの Tools > Unity Agent > Connect Local MCP を実行する。起動直後・compile中・Playの切り替え中は待つ。
  - **Editorの再起動後に、背面のままでつながらない**（2026-11-30、15分待っても0件）: 接続の開始が、Editorが前面に来るまで進まない。PowerShellの `(New-Object -ComObject WScript.Shell).AppActivate(<EditorのPID>)` で一度だけ前面に出すと、数秒でつながる。
  - **Solの起動が失敗する**: Solの起動前の確認（`--unity`）が「No GraduationProject instance reached the MCP server」で失敗したら、上を行ってから起動し直す。
- **新規スクリプトが認識されない**: `refresh_unity` を `scope=all, mode=force` で実行し、その後compileの完了を確認する。
- **ビルドが始まらない**: ビルドのメニューは `EditorApplication.delayCall` で予約するが、Editorが背面にあると予約が実行されない（2026-11-30）。
  - Editorを前面にして待つか、MCPの `execute_code` で `EditorApplication` の内部メソッド `Internal_CallDelayFunctions` をリフレクションで呼ぶ（Unityが予約を流すときと同じ処理）。後者はユーザーのフォーカスを奪わない。
  - 開始を確認する前に、同じ要求を重ねない。
- **PlayModeテストとフォーカス**: ゲームは、フォーカスを失うと一時停止メニューを開き、クレジットはフォーカス中だけ進む（`DemoSession`）。テストでは、PlayableDemoTestsがSetUpでEditor限定の `DemoSession.IgnoreFocusForTests` を入れ、TearDownで戻すので、Editorは背面のままでよい（TEST-001）。製品のこの挙動を確かめる自動テストはないので、Windows Playerで手で確かめる。
- **テストの補助撮影**: タイムアウト時の画像も、そのテストの `artifacts/test-shots/<クラス名>/<テスト名>/` に保存し、同じテストの次回実行まで残す。
- **状態がstale**: 最後のスナップショットの時刻を見て、Console・読み取りの応答と照合する。staleだけからcompile完了を断定しない。
- **Startがバージョン違いを報告する**: 8080番の既存プロセスを勝手に終了せず、起動元を調べる。
- **Playerが見つからない**: 起動APIが「windowなし」を返しても、後の列挙で見つかることがある。重複して起動しない。
- **元に戻したい**: 差分から対象だけを戻す。`git reset --hard`／`clean` は使わない。
- **codexが見つからない**: codex.exeとrg.exeは、Codexアプリの更新で別のフォルダに入る。sol.pyは `%LOCALAPPDATA%\OpenAI\Codex\bin\*\` の最新を使う（`CODEX_CLI_PATH` で上書きできる）。ユーザーのCodex全体設定は変えない。
