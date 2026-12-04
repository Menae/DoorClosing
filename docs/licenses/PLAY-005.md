# PLAY-005 の素材

柱と非常扉は既存の廊下の仕上げと StairDoor を再利用した。朽ちた玄関の埃、封筒、時計、傷んだ壁はプロジェクト内で手続き生成した。追加の外部素材はない。濡れた805の開口に貼る1階ホールの画像（`Assets/Texture/WetDoorHall.exr`・`WetDoorHallMail.exr`）は、プロジェクト内のHomecomingシーンをUnityで撮影したもの（`Tools/Unity Agent/濡れた805から見えるホールを更新` で撮り直せる）。

PillarImpact.wav は ReturnThud と ConcreteStep3、RunawayClunk.wav は BrakeClunk と CeilingStrain を低速化・低域通過処理し、減衰する低音を加えて合成した。元録音は CC0 1.0 で、出典と作者は [PLAY-003 の音源表](PLAY-003-sfx.md) の E9・B1・E6・E13 に記載している。再生成には `python tools/audio/make_play005_impacts.py` を使う。
