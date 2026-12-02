ドアが閉まります / EGG 展示版

この版は零夜から2夜までを遊べます。タイトルの「はじめる」で開始します。
ゲーム内の進行は保存しません。操作がない状態が2分続くとタイトルに戻ります。

Windows
ZIPをすべて展開して、Homecoming-Windows フォルダ内の Start-Exhibition.bat を起動します。
無音で起動する場合は、コマンドラインから Start-Exhibition.bat -mute を実行します。

Mac
ZIPをFinderで展開して、Homecoming-Mac フォルダ内の Start-Exhibition.command を開きます。
展示版は Developer ID 署名・公証を行っていません。作者から入手したファイルで
あることを確かめてから、同梱の Homecoming.app を一度開いて起動を許可してください。
macOSが起動を止めた場合は、起動ファイルを実行中ならターミナルで Control＋C を押して止めます。
Homecoming.app の起動を試した後、システム設定の「プライバシーとセキュリティ」で
「このまま開く」を選びます。許可後にアプリが開いたら「持ち主の設定」から終了します。
Start-Exhibition.command も初回は同じ手順で許可します。開こうとして止められたら、
システム設定の「プライバシーとセキュリティ」で「このまま開く」を選びます。
Appleの案内 https://support.apple.com/ja-jp/102445
Apple SiliconとIntelに対応します。初期表示はボーダーレス全画面（1920 × 1200）、画質は高です。
重い場合は「持ち主の設定」で解像度または画質を下げてください。

持ち主の設定と終了
タイトル画面で Shift を押しながら O を2秒間押し続けます。
解像度・全画面／ウィンドウ・画質・fps表示・音量・視点感度・明るさを調整できます。
持ち主の設定は展示版の保存先に記録され、再起動しても残ります。
来場者の設定は、クリア・放置・ポーズの「タイトルへ」で持ち主の設定に戻ります。
「持ち主の設定」は操作がないまま60秒経つとタイトルへ戻ります。
係員が終えるときは「終了」を選び、確認画面の「終了する」を押します。
起動ファイルは、ゲームが予期せず終了すると約3秒後に起動し直します。
2分以内に5回予期せず終了すると、自動再起動を止めてメッセージを出します。
「持ち主の設定」から終了すると、再起動せずに起動ファイルも終了します。

Macを無人で運用する前に
1. 電源につなぎます。電源接続中のスリープ、自動で画面をオフにする設定、
   自動で画面をロックする設定、スクリーンセーバーを切ります。
2. 集中モードの「おやすみモード」をオンにします。
3. トラックパッドの Mission Control、アプリ切り替え、デスクトップ切り替えの
   ジェスチャーと、デスクトップとDockの「ホットコーナー」を切ります。
4. 外付けマウスをつなぎ、ヘッドホンまたはスピーカーを選んで音量を決めます。
5. 同梱の Start-Exhibition.command から起動します。起動後はゲーム画面を前に出します。
6. クラッシュ時のダイアログを止めるには、ターミナルで下の1行目を実行します。
   展示後に元に戻すときは2行目を実行します。
   defaults write com.apple.CrashReporter DialogType none
   defaults write com.apple.CrashReporter DialogType crashreport

困ったとき
持ち主の設定を初期値に戻すには、確認画面から展示版を終了し、以下の場所の
profile.json と、あれば profile.json.bak を削除します。再起動すると初期値が適用されます。
Windows: %USERPROFILE%\AppData\LocalLow\DefaultCompany\Homecoming Exhibition\Exhibition\
Mac: ~/Library/Application Support/DefaultCompany/Homecoming Exhibition/Exhibition/
ゲームが固まったら、Macは Cmd＋Option＋Esc、Windowsはタスクマネージャーで
ゲーム本体を強制終了します。起動ファイルが動いていれば、上の再起動条件に従って起動し直します。
「5 times within 2 minutes」で止まったら、Player.logなどで原因を確認し、起動ファイルを開き直します。
Player.logの場所: Windows は %USERPROFILE%\AppData\LocalLow\DefaultCompany\Homecoming Exhibition\Player.log、
Mac は ~/Library/Logs/DefaultCompany/Homecoming Exhibition/Player.log です。
Macでは、停止したランチャーのターミナルウィンドウを閉じてから開き直します。

操作
WASDで移動、Shiftで走る、マウスで視点を動かす、左クリックで調べる／操作します。
マウスでのプレイを推奨します。Escでポーズし、設定や「タイトルへ」を選べます。

素材の利用条件とクレジットは同梱の licenses フォルダを参照してください。
