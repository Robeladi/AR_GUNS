# Modelli delle armi

Script Python che preparano i modelli low poly in `Assets/ARGuns/Models/Weapons` partendo dagli OBJ
dell'Ultimate Gun Pack di Quaternius (CC0). Non servono per compilare il gioco: servono solo per rigenerare i modelli.

1. Scarica e scompatta `ultimate_gun_pack_by_quaternius.zip` da OpenGameArt.
2. Imposta `SRC` in `build_guns.py` sulla cartella `OBJ` del pack.
3. `python3 build_guns.py ../../Assets/ARGuns/Models/Weapons` (scala, orienta, aggiunge red dot/ACOG/bipiede, crea le granate).
4. In Unity: menu **AR Guns > Aggiorna modelli delle armi** (lo fa anche la compilazione dell'APK).

I colori realistici sono in `palette.py` e, per Unity, in `Assets/ARGuns/Editor/WeaponAssets.cs`.
`preview.png` è un'anteprima dei modelli con questi colori.
