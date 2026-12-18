# AR Guns · prototipo 1v1

Sparatutto in realtà aumentata 1 contro 1: due telefoni sulla stessa rete Wi‑Fi (o hotspot),
tre armi (pistola, fucile d'assalto, cecchino) e due granate (esplosiva, accecante).

## Cosa c'è nel prototipo

| Sistema | Dettagli |
|---|---|
| Armi | Pistola 26 danni, semiautomatica, 12 colpi · Fucile d'assalto 20 danni, automatico, 30 colpi · Cecchino 95 danni, 5 colpi, cannocchiale con zoom x4. Testa x2 (fucile x1,75), calo del danno con la distanza, ricarica, dispersione ridotta mirando. |
| Granate | 1 esplosiva e 1 accecante per vita. Traiettoria con rimbalzi sul pavimento. Esplosiva: fino a 110 danni nel raggio di 4,5 m. Accecante: schermo bianco fino a 3 s, più forte se la guardi. |
| Partita | 100 HP, respawn dopo 5 s con 2 s di invulnerabilità, vince chi arriva a 10 eliminazioni, rivincita dall'host. |
| Rete | Netcode for GameObjects, l'host è uno dei due telefoni e decide colpi e danni. Ricerca automatica della partita in Wi‑Fi, oppure IP a mano. |
| AR | Calibrazione condivisa (vedi sotto). Sopra l'avversario compare nome e barra della salute: se è sopra la sua testa, la calibrazione è buona. |
| Armi in mano e suoni | Pistola, fucile e cecchino visibili in basso a destra con rinculo, ricarica, cambio arma e lampo alla volata. Suoni di sparo (anche 3D per quelli dell'avversario), ricarica, esplosione, fischio dopo l'accecante, hitmarker. |
| HUD | Mirino con rinculo, hitmarker (giallo = testa, rosso = eliminazione), salute, munizioni, punteggio, kill feed, danno subito, pulsanti fuoco a destra e a sinistra. |

## Come si colpisce l'avversario

Ogni telefono invia la propria posizione nello "spazio condiviso". Il server ricostruisce attorno
a ogni telefono una hitbox (testa + busto, il telefono è tenuto davanti al viso) e controlla se
il raggio del colpo la attraversa.

È già predisposto l'approccio ibrido: `BodyDetection.Current` (in `Scripts/AR/BodyDetection.cs`)
è il punto dove collegare MediaPipe o ML Kit. Quando il rilevatore vede una persona sotto il
mirino, il server allarga la hitbox di 50 cm per assorbire gli errori di calibrazione. Nel
prototipo il rilevatore è vuoto, quindi conta solo la posizione AR.

## Calibrazione (da fare su entrambi i telefoni)

1. **Con il nastro (consigliata, ~10-20 cm di errore):** mettete a terra un pezzo di nastro
   adesivo lungo 1-2 m. Premete "Calibra con nastro A→B", puntate il mirino su un'estremità
   (sempre la stessa per entrambi!) e premete "Conferma punto", poi sull'altra estremità.
   Prima inquadrate un po' il pavimento finché ARKit/ARCore lo riconoscono.
2. **Rapida (ripiego):** a turno, mettetevi nello stesso punto guardando nella stessa direzione
   e premete "Calibrazione rapida".

## Scaricare l'APK già compilato (Android)

Ogni modifica su `main` viene compilata da GitHub Actions (scheda **Actions**, workflow
"Compila APK Android"). Alla fine della compilazione, in fondo alla pagina c'è l'artefatto
**ARGuns-android-apk**: scaricalo, estrai `ARGuns.apk` e installalo sul telefono (bisogna
consentire l'installazione da origini sconosciute).

La prima volta servono tre segreti in *Settings > Secrets and variables > Actions*:

| Segreto | Valore |
|---|---|
| `UNITY_EMAIL` | l'email del tuo account Unity |
| `UNITY_PASSWORD` | la password del tuo account Unity |
| `UNITY_LICENSE` | il contenuto del file di licenza `Unity_lic.ulf` (vedi sotto) |

Il file `Unity_lic.ulf` si crea attivando la licenza Personal (gratuita) in Unity Hub sul tuo computer:
- Windows: `C:\ProgramData\Unity\Unity_lic.ulf`
- macOS: `/Library/Application Support/Unity/Unity_lic.ulf`
- Linux: `~/.local/share/unity3d/Unity/Unity_lic.ulf`

Aprilo con un editor di testo e incolla tutto il contenuto nel segreto.

## Aprirlo in Unity

1. Installa da Unity Hub **Unity 6000.3.28f1** (Unity 6.3 LTS) con i moduli Android Build Support
   e/o iOS Build Support.
2. Unity Hub > Add > seleziona questa cartella. Al primo avvio Unity scarica i pacchetti
   (AR Foundation, ARCore, ARKit, Netcode, Input System) e il progetto si configura da solo
   (XR, impostazioni del player). Se te lo chiede, riavvia Unity.
3. Menu in alto **AR Guns > Crea scena prototipo**.
4. File > Build Profiles > Android (o iOS) > Build And Run con il telefono collegato.

iOS si compila solo da un Mac con Xcode e un account sviluppatore Apple.

## Come provarlo

1. I due telefoni sulla stessa rete Wi‑Fi (o uno fa da hotspot all'altro).
2. Telefono A: "Crea partita". Telefono B: tocca la partita trovata, oppure scrive l'IP mostrato da A.
3. Entrambi calibrate. Poi giocate.

Su iPhone la ricerca automatica potrebbe non trovare la partita (Apple richiede un permesso speciale
per il broadcast): usate l'IP a mano. Al primo avvio iOS chiede il permesso "Rete locale": accettate.

## Limiti noti (prossimi passi)

- Armi e suoni sono segnaposto: armi costruite con forme semplici e suoni sintetizzati via codice.
  Si sostituiscono con modelli e registrazioni veri senza toccare la logica.
- Lo zoom del cecchino (x4) è digitale, quindi l'immagine è un po' sgranata.
- I colpi e le granate attraversano muri e mobili. Si può usare la mesh della stanza (LiDAR / ARCore Depth).
- Riconoscimento del corpo da collegare (MediaPipe Pose).
- Sicurezza di rete minima: va bene per giocare tra amici, non per partite pubbliche.

## Struttura del codice

```
Assets/ARGuns/
  Scripts/Core/GameConfig.cs         costanti (salute, respawn, porte, hitbox)
  Scripts/AR/SharedSpace.cs          calibrazione e conversione mondo AR <-> spazio condiviso
  Scripts/AR/BodyDetection.cs        aggancio per MediaPipe / ML Kit
  Scripts/Combat/WeaponData.cs       statistiche di armi e granate (bilanciamento qui)
  Scripts/Combat/WeaponController.cs munizioni, ricarica, mira, lancio granate (locale)
  Scripts/Combat/HitGeometry.cs      hitbox e intersezioni raggio/capsula
  Scripts/Combat/GrenadeBallistics.cs traiettoria deterministica condivisa da server e client
  Scripts/Combat/CombatEffects.cs    traccianti, granate ed esplosioni visibili in AR
  Scripts/Net/PlayerNet.cs           giocatore in rete: posa, salute, colpi, granate, morte, respawn
  Scripts/Net/NetworkBootstrap.cs    host/client, massimo 2 giocatori
  Scripts/Net/LanDiscovery.cs        ricerca partite in Wi‑Fi (broadcast UDP)
  Scripts/UI/*                       lobby, calibrazione, HUD (generati via codice)
  Scripts/Visual/WeaponViewModel.cs  armi in prima persona con rinculo, ricarica e lampo
  Scripts/Visual/ScopeZoom.cs        zoom digitale del cecchino
  Scripts/Audio/*                    suoni sintetizzati e riproduzione 2D/3D
  Editor/PrototypeSceneBuilder.cs    menu "AR Guns > Crea scena prototipo"
  Editor/ProjectSetup.cs             configurazione automatica (XR, input, player)
  Editor/CiBuild.cs                  compilazione automatica dell'APK
  Editor/IosPostBuild.cs             permesso "Rete locale" su iOS
```
