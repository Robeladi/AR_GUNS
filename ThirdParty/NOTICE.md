# Componenti di terze parti

- **YOLOX-Nano** (`Assets/ARGuns/Resources/yolox_nano.onnx`), Megvii-BaseDetection/YOLOX,
  release 0.1.1rc0. Licenza Apache 2.0, vedi `YOLOX-LICENSE.txt`. Usato senza modifiche per
  riconoscere le persone sotto il mirino.
- **Ultimate Gun Pack** di Quaternius (luglio 2019), licenza CC0 (pubblico dominio),
  scaricato da https://opengameart.org/content/low-poly-guns-pack (pagina ufficiale: https://quaternius.com/packs/ultimategun.html).
  Modelli usati e rielaborati in `Assets/ARGuns/Models/Weapons` con gli script in `Tools/weapon_models`:
  Pistol_5 (pistola), SubmachineGun_1 (SMG), Shotgun_3 (pompa), AssaultRifle2_1 (fucile d'assalto),
  AssaultRifle_2 + Bipod (mitragliatrice leggera), SniperRifle_5 senza ottica e bipiede (fucile di precisione).
  Red dot, ACOG e granate sono modelli low poly fatti da noi (stessa licenza del progetto).
- **Suoni** (`Assets/ARGuns/Resources/Sounds`), tutti CC0 (pubblico dominio) da OpenGameArt, tagliati,
  normalizzati e convertiti in OGG con `Tools/sounds/build_sounds.py`:
  - *Free Firearm Sound Library* (Ben Jaszczak e altri): spari di Walther PPQ (pistola), Carl Gustav M45 (SMG),
    Benelli Nova (pompa), AR-15 (fucile d'assalto), AK-47 (mitragliatrice leggera), SKS (fucile di precisione).
  - SpringySpringo, *Gun reload sounds*: ricariche di pistola e fucile.
  - zer0_sol, *Shotgun sounds*: pompa e inserimento cartucce.
  - LFA, *Equipment clicks*: caricatore vuoto, cambio arma, mira.
  - BMacZero, *Metal impact sounds*: bossoli, rimbalzo granate, leva della granata.
  - rubberduck, *25 CC0 bang / firework SFX*: esplosione e granata accecante.
  - *Swishes sound pack*: lancio della granata.
  - Kenney, *Interface Sounds* e *Jingles*: hitmarker, uccisione, pulsanti, conto alla rovescia, vittoria e sconfitta.
