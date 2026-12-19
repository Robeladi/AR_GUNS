# AR Guns · prototipo

Sparatutto in realtà aumentata: da 2 a 6 telefoni sulla stessa rete Wi‑Fi (o hotspot), modalità 1v1, 1v1v1, 2v2 e 3v3, più due modalità da solo,
sei armi (pistola, mitraglietta, fucile a pompa, fucile d'assalto, mitragliatrice leggera, fucile di precisione) e due granate (esplosiva, accecante).

## Cosa c'è nel prototipo

| Sistema | Dettagli |
|---|---|
| Armi | Arma principale + pistola (per ora tutte selezionabili). **Munizioni infinite**: si ricarica sempre il caricatore pieno. Mitraglietta (SMG): fortissima sotto i 5 m. Fucile a pompa: 1-2 colpi entro 3 m, quasi inutile oltre gli 8, ricarica lenta. Fucile d'assalto: equilibrato. Mitragliatrice leggera: caricatore da 100, lenta da estrarre e ricaricare, imprecisa in movimento. Fucile di precisione (DMR + cecchino): semiautomatico, circa 1 colpo al secondo, testa = eliminazione, corpo = 2 colpi, impreciso senza mirare. Pistola: secondaria. Calo del danno con la distanza. |
| Mira | Mirino dinamico che si allarga con la raffica e quando ti muovi: croce (pistola, SMG, assalto, mitragliatrice), cerchio largo (pompa), puntino (precisione). Si mira **tenendo premuto** MIRA: 1,2x per pistola, SMG e pompa; red dot 1,5x per fucile d'assalto e mitragliatrice; ACOG 2,5x con reticolo a punta (senza bordo nero) per il fucile di precisione. Lo zoom è digitale (la fotocamera non ha zoom ottico). La dispersione conta davvero: il colpo deviato deve cadere sulla persona riconosciuta. Rinculo vero: a ogni colpo il mirino sale e devia un po' di lato, poi torna al centro da solo; a raffica sale sempre di più (fucile d'assalto con schema fisso e imparabile, mitragliatrice caotica). Le armi automatiche sparano tenendo premuto, le altre un colpo per tocco; niente fuoco automatico sul bersaglio. |
| Granate | 1 esplosiva e 1 accecante per vita. Traiettoria con rimbalzi sul pavimento. Esplosiva: fino a 110 danni nel raggio di 4,5 m. Accecante: schermo bianco fino a 3 s, più forte se la guardi. |
| Partita | L'host sceglie la modalità nella lobby (1v1, 1v1v1, 2v2, 3v3). 100 HP, respawn dopo 5 s con 2 s di invulnerabilità. Vince chi arriva per primo a 10 eliminazioni (in squadra si sommano), altrimenti allo scadere dei 10 minuti vince chi ne ha di più (pari = pareggio). Rivincita dall'host. |
| Squadre | Assegnate in automatico (Blu e Rossi, la squadra con meno giocatori); dal menu "Cambia squadra" se l'altra non è piena. **Fuoco amico attivo**: i compagni non sono segnalati, devi ricordarti tu chi sono. Eliminare un compagno toglie 1 punto alla squadra. |
| Rete | Netcode for GameObjects, l'host è uno dei telefoni e decide colpi e danni. Ricerca automatica della partita in Wi‑Fi, oppure IP a mano. |
| AR | Calibrazione con marker stampato nella lobby, prima di connettersi (vedi sotto). Sopra l'avversario compare nome e barra della salute: se è sopra la sua testa, la calibrazione è buona. |
| Armi in mano e suoni | Modelli low poly dell'Ultimate Gun Pack di Quaternius (CC0) con colori realistici (polimero nero, acciaio brunito, legno, Flat Dark Earth), solo l'arma senza mani, red dot su fucile d'assalto e mitragliatrice e ACOG sul fucile di precisione; granate low poly che ruotano in volo. Visibili in basso a destra con rinculo, ricarica, cambio arma e lampo alla volata. Suoni registrati veri (CC0): sparo diverso per ogni arma con variazioni, ricarica, pompa, caricatore vuoto, cambio arma, mira, bossoli, hitmarker (diverso per testa e uccisione), granate (leva, lancio, rimbalzo, esplosione, fischio dopo l'accecante), pulsanti, conto alla rovescia, vittoria e sconfitta. Ogni telefono suona solo i propri spari, a volume pieno: gli spari degli altri li senti dal loro telefono, quindi dalla direzione giusta (tieni il volume al massimo). |
| HUD | Mirino con rinculo, hitmarker (X bianca = colpito, X rossa più grande = testa, teschio = eliminazione; niente numeri del danno né indicatore di direzione), salute, munizioni, punteggio, kill feed, danno subito, pulsanti fuoco a destra e a sinistra. Vibrazione diversa per ogni arma (secca per pistola e SMG, forte per pompa e precisione, ritmata per la mitragliatrice), quando vieni colpito, per le esplosioni vicine e a ricarica completata (su Android; su iPhone solo gli eventi forti). |
| Animazioni ed effetti | Tutto procedurale, senza mani: rinculo diverso per arma, ricarica con caricatore nuovo che sale, pompa che carica un colpo alla volta (sparare interrompe la ricarica) e si arma dopo ogni colpo, cambio arma (la vecchia scende, la nuova sale), oscillazione camminando. Fiammata con piccola luce, bossoli espulsi (cartucce rosse per il pompa), scie dei proiettili leggerissime per tutte le armi, polvere e scintille dove il colpo tocca il pavimento, lampo rosso sui colpiti (niente sangue). Granata esplosiva con palla di fuoco, onda d'urto a terra e fumo; accecante con lampo di luce. Quando ti colpiscono: bordi rossi e tremolio. |

## Come si colpisce l'avversario

Il telefono riconosce le persone nell'immagine della fotocamera con **YOLOX-Nano** (licenza
Apache 2.0, gira sul telefono, senza internet). Un colpo è valido solo se nel momento dello sparo
c'è una persona sotto il mirino. Il mirino diventa rosso solo quando punti qualcosa di colpibile
(una persona, compagni compresi, un bersaglio o un drone).
La posizione AR condivisa serve solo a capire **chi** è stato colpito: il server sceglie
il giocatore più vicino alla direzione di tiro, entro 35 gradi (con più giocatori vicini tra loro può sbagliare).

Colpo alla testa = il mirino è nella parte alta (18%) del riquadro della persona.
Se il riconoscimento non è disponibile, il gioco torna alle hitbox calcolate dalle posizioni AR.

## Calibrazione con il marker (prima di connettersi)

1. Stampa `ARGuns_marker_A4.pdf`: va bene qualsiasi modo di stampa (anche quello standard "Adatta alla pagina"): il gioco stima da solo la dimensione del foglio. Nella lobby resta a circa mezzo metro e muovi piano il telefono finché arriva al 100%.
2. Mettilo a terra o su un tavolo, piatto e ben illuminato.
3. All'avvio dell'app ogni giocatore lo inquadra finché compare **Calibrato**. Solo dopo si
   attivano "Crea partita" ed "Entra".
4. Durante la partita, ogni volta che il marker torna inquadrato l'allineamento si corregge da solo.

## Modalità da solo (un solo telefono)

Nella lobby, sotto "Da solo", ci sono due modalità che non richiedono il marker né un secondo telefono: il punto in cui ti trovi diventa il centro dell'area di gioco.

Entrambi i pulsanti aprono il menu "Da solo", dove scegli anche lo **spazio** in cui giochi (stanza, normale, all'aperto): cambia la distanza di bersagli e droni.

- **Poligono**, quattro sfide:
  - *Classica*: 60 secondi di bersagli di tutti i tipi.
  - *Riflessi*: 10 bersagli, uno alla volta, ovunque intorno a te; conta il tempo medio di reazione.
  - *Precisione*: bersagli piccoli e lontani per 60 secondi, più punti se sono più lontani.
  - *Prova libera*: senza tempo, per provare armi e rinculo (Menu > Esci per finire).

  Bersagli: normali, piccoli (valgono di più), mobili (arancioni, scorrono di lato), corazzati (2 colpi) e civili azzurri da NON colpire (−150 e combo azzerata). Ogni colpo a segno consecutivo alza la **combo** fino a ×2; un colpo mancato la azzera. Record e medaglie (bronzo, argento, oro) sono salvati per ogni arma.
- **Ondate di droni**, con difficoltà facile, normale o difficile: droni normali, **kamikaze** gialli che ti vengono addosso lampeggiando ed esplodono, **corazzati** grossi e resistenti, **cecchini** che ti puntano un laser rosso prima di sparare (quando il laser lampeggia hai mezzo secondo per spostarti) e un **boss** ogni 5 ondate con raffiche e ventagli di colpi. I proiettili sono lenti e luminosi, si schivano spostandosi. Tra un'ondata e l'altra scegli un premio: vita piena, una granata in più di ogni tipo o danno +10% per l'ondata successiva. L'accecante stordisce i droni, l'occhio è il punto critico.
- **Frecce sul bordo dello schermo** indicano dove sono i bersagli e i droni fuori visuale (colore per tipo; i civili no).

A fine partita vedi punti, precisione e record (salvato sul telefono), con i pulsanti "Rigioca" ed "Esci". Le modalità da solo usano le stesse armi, granate e HUD della 1v1.

## Creare l'APK Android dal PC

1. **Unity Hub > Installs > Install Editor**: scegli **Unity 6000.7.1f1** (Unity 6.7) e spunta **Android Build Support** con *OpenJDK* e *Android SDK & NDK Tools*.
2. Scarica il progetto: su GitHub **Code > Download ZIP** ed estrailo (oppure clonalo con GitHub Desktop).
3. **Unity Hub > Projects > Add > Add project from disk** e scegli la cartella estratta. Aprila e
   aspetta che Unity scarichi i pacchetti. Se compare un avviso sull'Input System, riavvia Unity.
4. Menu in alto **AR Guns > Compila APK Android**. Alla fine si apre la cartella con `ARGuns.apk`.
5. Copia `ARGuns.apk` sui due telefoni (cavo USB, Google Drive, Telegram...) e aprilo per installarlo,
   consentendo l'installazione da origini sconosciute.

iOS si compila solo da un Mac con Xcode e un account sviluppatore Apple.

Esiste anche un workflow GitHub Actions ("Compila APK Android", avvio manuale) con GameCI, ma con
la licenza Unity Personal l'attivazione sui server di GitHub oggi non è affidabile.

## Come provarlo

1. I due telefoni sulla stessa rete Wi‑Fi (o uno fa da hotspot all'altro).
2. Entrambi inquadrate il marker finché compare "Calibrato".
3. Telefono A: "Crea partita". Telefono B: tocca la partita trovata, oppure scrive l'IP mostrato da A.

Su iPhone la ricerca automatica potrebbe non trovare la partita (Apple richiede un permesso speciale
per il broadcast): usate l'IP a mano. Al primo avvio iOS chiede il permesso "Rete locale": accettate.

## Limiti noti (prossimi passi)

- Niente musica né voce dell'annunciatore (scelta per ora); i modelli delle armi sono low poly a tinta unita (niente texture dipinte).
  Si sostituiscono con modelli e registrazioni veri senza toccare la logica.
- Lo zoom del cecchino (x4) è digitale, quindi l'immagine è un po' sgranata.
- I colpi e le granate attraversano muri e mobili. Si può usare la mesh della stanza (LiDAR / ARCore Depth).
- In futuro la calibrazione definitiva: ancore condivise nel cloud (ARCore Cloud Anchors) più
  correzione automatica continua quando un telefono vede l'avversario.
- Sicurezza di rete minima: va bene per giocare tra amici, non per partite pubbliche.

## Struttura del codice

```
Assets/ARGuns/
  Scripts/Core/GameConfig.cs         costanti (salute, respawn, porte, hitbox)
  Scripts/AR/SharedSpace.cs          calibrazione e conversione mondo AR <-> spazio condiviso
  Scripts/AR/BodyDetection.cs        interfaccia del riconoscimento del corpo
  Scripts/AR/PersonDetector.cs       YOLOX-Nano: persona/testa sotto il mirino
  Marker/                            marker di calibrazione e libreria immagini AR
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
  Scripts/Audio/*                    suoni (registrazioni CC0 in Resources/Sounds) e riproduzione 2D/3D
  Editor/PrototypeSceneBuilder.cs    menu "AR Guns > Crea scena prototipo"
  Editor/ProjectSetup.cs             configurazione automatica (XR, input, player)
  Editor/CiBuild.cs                  compilazione automatica dell'APK
  Editor/IosPostBuild.cs             permesso "Rete locale" su iOS
```

## Bilanciamento (blocco 6)

100 punti vita, che si rigenerano da soli dopo 5 secondi senza essere colpiti e tornano pieni in 3 secondi; si rinasce dopo 15 secondi. Quando entri in partita e a ogni rinascita hai 10 secondi di scudo: non prendi danno e i bordi dello schermo diventano blu (pulsano negli ultimi 3 secondi). Colpo alla testa ×2 (×2,5 per il fucile di precisione).

| Arma | Danno corpo | Colpi per uccidere | Distanza ideale |
|---|---|---|---|
| Pistola | 25 | 4 | 0-8 m |
| SMG | 18 | 6 | 0-5 m |
| Pompa | 8 pallini × 12 | 1-2 | 0-3 m |
| Fucile d'assalto | 25 | 4 | 3-12 m |
| Mitragliatrice | 22 | 5 | 3-12 m |
| Fucile di precisione | 55 | 2 (1 alla testa) | 8-15 m |

Oltre la distanza ideale il danno cala fino al 60%; il pompa invece crolla oltre gli 8 m.
Granate: 1 per tipo, si riprendono solo alla rinascita. Tieni premuto il pulsante per vedere l'arco del lancio, rilascia per lanciare. L'esplosiva fa 100 danni al centro e cala fino a 4 m; l'accecante acceca fino a 3 secondi se la guardi. Le tue granate feriscono o accecano anche te se esplodono vicino.


## Equipaggiamento (blocco 7)

Nella lobby il pulsante **Equipaggiamento** apre la scelta dell'arma principale fra SMG, pompa, fucile d'assalto, mitragliatrice leggera e fucile di precisione, con il modello 3D che ruota e le barre di danno, cadenza, distanza e controllo. Pistola, 1 granata esplosiva e 1 accecante sono sempre incluse, e ogni arma ha la sua ottica di serie. La scelta resta salvata sul telefono. In partita, mentre aspetti di rinascere, puoi cambiarla: vale dalla vita successiva. Nell'HUD un solo pulsante passa dall'arma principale alla pistola e viceversa.

## Giocare senza Wi‑Fi (hotspot)

Un telefono accende l'hotspot e gli altri si collegano alla sua rete. La ricerca automatica annuncia la partita su ogni rete locale del telefono (Wi‑Fi e hotspot), non solo su quella dati. Se la partita non compare nell'elenco, l'host legge il **codice partita** (7 caratteri, es. `30A-GAR1`, mostrato in lobby e in alto mentre aspetta i giocatori) e gli altri lo scrivono in "Oppure scrivi il codice dell'host". Il codice contiene l'indirizzo dell'host, quindi non serve nessun server esterno; va bene anche scrivere l'IP con i punti. La calibrazione col marker funziona allo stesso modo, perché non dipende dalla rete.
