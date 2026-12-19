using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ARGuns
{
    /// <summary>Lobby, calibrazione e HUD di gioco, tutto generato via codice.</summary>
    public class HudController : MonoBehaviour
    {
        static readonly Vector2 V00 = Vector2.zero, V11 = Vector2.one;

        RectTransform lobby, calib, hud, menu;
        Text lobbyStatus, lobbyIp, calibMsg;
        Button hostBtn, joinBtn;
        Text lobbyCalib, detectorText;
        PersonDetector detector;
        RectTransform gamesList;
        readonly List<Button> gameButtons = new();
        InputField ipField;

        Text healthText, scoreText, ammoText, weaponText, statusText, killFeedText, hitMarker, centerMsg;
        Image healthFill, damageOverlay, flashOverlay, muzzleFlash, scopeOverlay;
        RectTransform crosshair;
        Button[] weaponButtons = new Button[3];
        Button[] grenadeButtons = new Button[2];
        Button aimButton, rematchButton;
        HoldButton fireRight, fireLeft;
        RectTransform matchOverPanel;
        Text matchOverText, matchOverSub;
        Button exitButton, modeButton, teamButton;

        LanDiscovery disc;
        float hitMarkerUntil, flashHold, flashFade, recoil, killFeedUntil;
        int lastHealth = GameConfig.MaxHealth;

        void Start()
        {
            var canvas = UiFactory.CreateCanvas("HUD", 10).transform;
            BuildLobby(canvas);
            BuildCalibration(canvas);
            BuildHud(canvas);
            BuildMenu(canvas);

            var wc = WeaponController.Instance;
            wc.Fired += () => { recoil = 1f; muzzleFlash.color = new Color(1, 0.85f, 0.5f, 0.35f); };
            PlayerNet.LocalHitConfirmed += (head, kill) =>
            {
                hitMarkerUntil = Time.time + (kill ? 0.5f : 0.15f);
                hitMarker.color = kill ? Color.red : head ? new Color(1, 0.8f, 0.1f) : Color.white;
            };
            PlayerNet.LocalFlashed += i => { flashHold = i * GrenadeData.Get(GrenadeType.Flash).MaxBlindTime; flashFade = 1.5f; flashOverlay.color = Color.white; };
            PlayerNet.KillFeed += msg => { killFeedText.text = msg; killFeedUntil = Time.time + 4f; };
            PlayerNet.MatchOver += (outcome, winner) =>
            {
                matchOverPanel.gameObject.SetActive(true);
                var me = PlayerNet.Local;
                if (outcome == MatchOutcome.Draw)
                {
                    matchOverText.text = "PAREGGIO";
                    matchOverSub.text = "Tempo scaduto";
                }
                else if (outcome == MatchOutcome.TeamWon)
                {
                    bool won = me && me.Team.Value == (byte)winner;
                    matchOverText.text = won ? "HAI VINTO!" : "HAI PERSO";
                    matchOverSub.text = $"Vincono i {MatchRules.TeamName((int)winner)}   ·   Blu {PlayerNet.TeamScore(0)} – {PlayerNet.TeamScore(1)} Rossi";
                }
                else
                {
                    bool won = me && me.OwnerClientId == winner;
                    matchOverText.text = won ? "HAI VINTO!" : "HAI PERSO";
                    matchOverSub.text = won ? "" : $"Vince {PlayerName(winner)}";
                }
                UiFactory.SetButtonLabel(rematchButton, "Rivincita");
                rematchButton.gameObject.SetActive(NetworkBootstrap.Instance.IsHost);
                exitButton.gameObject.SetActive(true);
            };
            if (SoloGame.Instance)
                SoloGame.Instance.Ended += (title, summary) =>
                {
                    matchOverPanel.gameObject.SetActive(true);
                    matchOverText.text = title;
                    matchOverSub.text = summary;
                    UiFactory.SetButtonLabel(rematchButton, "Rigioca");
                    rematchButton.gameObject.SetActive(true);
                    exitButton.gameObject.SetActive(true);
                };
            PlayerNet.MatchRestarted += () => matchOverPanel.gameObject.SetActive(false);
            NetworkBootstrap.Instance.Disconnected += () => matchOverPanel.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ Costruzione

        void BuildLobby(Transform root)
        {
            lobby = UiFactory.Panel(root, "Lobby", V00, V11, new Color(0, 0, 0, 0.3f)).rectTransform;
            UiFactory.Label(lobby, "Title", "AR GUNS", 72, TextAnchor.MiddleCenter, new Vector2(0, 0.85f), V11);
            lobbyIp = UiFactory.Label(lobby, "Ip", "", 30, TextAnchor.MiddleCenter, new Vector2(0, 0.78f), new Vector2(1, 0.85f));
            lobbyCalib = UiFactory.Label(lobby, "Calib", "", 34, TextAnchor.MiddleCenter, new Vector2(0.05f, 0.72f), new Vector2(0.95f, 0.78f));
            hostBtn = UiFactory.Button(lobby, "Host", "Crea partita", new Vector2(0.06f, 0.59f), new Vector2(0.44f, 0.70f), () => NetworkBootstrap.Instance.Host(), fontSize: 44);
            modeButton = UiFactory.Button(lobby, "Mode", "", new Vector2(0.06f, 0.495f), new Vector2(0.44f, 0.575f), () =>
            {
                var net = NetworkBootstrap.Instance;
                int i = System.Array.IndexOf(MatchRules.All, net.SelectedMode);
                net.SelectedMode = MatchRules.All[(i + 1) % MatchRules.All.Length];
            }, fontSize: 32);

            UiFactory.Label(lobby, "FoundTitle", "Partite trovate in Wi‑Fi:", 32, TextAnchor.MiddleLeft, new Vector2(0.56f, 0.66f), new Vector2(0.94f, 0.72f));
            gamesList = UiFactory.Rect(lobby, "Games", new Vector2(0.56f, 0.30f), new Vector2(0.94f, 0.66f));

            UiFactory.Label(lobby, "ManualTitle", "Oppure inserisci l'IP dell'host:", 30, TextAnchor.MiddleLeft, new Vector2(0.06f, 0.42f), new Vector2(0.44f, 0.48f));
            ipField = UiFactory.Input(lobby, "IpField", "192.168.1.x", new Vector2(0.06f, 0.32f), new Vector2(0.32f, 0.41f));
            joinBtn = UiFactory.Button(lobby, "JoinIp", "Entra", new Vector2(0.33f, 0.32f), new Vector2(0.44f, 0.41f), () =>
            {
                if (!string.IsNullOrWhiteSpace(ipField.text)) NetworkBootstrap.Instance.Join(ipField.text);
            });
            lobbyStatus = UiFactory.Label(lobby, "Status", "", 32, TextAnchor.MiddleCenter, new Vector2(0, 0.14f), new Vector2(1, 0.24f));

            // Modalità da solo: non serve il marker né un secondo telefono.
            UiFactory.Label(lobby, "SoloTitle", "Da solo:", 32, TextAnchor.MiddleRight, new Vector2(0.06f, 0.03f), new Vector2(0.24f, 0.12f));
            UiFactory.Button(lobby, "SoloRange", "Poligono", new Vector2(0.26f, 0.03f), new Vector2(0.48f, 0.12f), () => SoloGame.Instance?.StartMode(SoloMode.Range), fontSize: 34);
            UiFactory.Button(lobby, "SoloDrones", "Ondate di droni", new Vector2(0.50f, 0.03f), new Vector2(0.76f, 0.12f), () => SoloGame.Instance?.StartMode(SoloMode.Drones), fontSize: 34);
        }

        void BuildCalibration(Transform root)
        {
            calib = UiFactory.Panel(root, "Calibration", new Vector2(0, 0), new Vector2(1, 0.22f), new Color(0, 0, 0, 0.6f)).rectTransform;
            calibMsg = UiFactory.Label(calib, "Msg", "", 36, TextAnchor.MiddleCenter, new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.95f));
        }

        void BuildHud(Transform root)
        {
            hud = UiFactory.Rect(root, "Hud", V00, V11);

            // Overlay a tutto schermo (dietro ai controlli)
            muzzleFlash = UiFactory.Panel(hud, "Muzzle", V00, V11, Color.clear);
            damageOverlay = UiFactory.Panel(hud, "Damage", V00, V11, Color.clear);
            scopeOverlay = BuildScope(hud);

            // Mirino
            crosshair = UiFactory.Rect(hud, "Crosshair", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-40, -40), new Vector2(40, 40));
            var white = new Color(1, 1, 1, 0.9f);
            UiFactory.Panel(crosshair, "T", new Vector2(0.5f, 0.65f), new Vector2(0.5f, 1f), white, new Vector2(-2, 0), new Vector2(2, 0));
            UiFactory.Panel(crosshair, "B", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.35f), white, new Vector2(-2, 0), new Vector2(2, 0));
            UiFactory.Panel(crosshair, "L", new Vector2(0f, 0.5f), new Vector2(0.35f, 0.5f), white, new Vector2(0, -2), new Vector2(0, 2));
            UiFactory.Panel(crosshair, "R", new Vector2(0.65f, 0.5f), new Vector2(1f, 0.5f), white, new Vector2(0, -2), new Vector2(0, 2));
            UiFactory.Panel(crosshair, "Dot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), white, new Vector2(-2, -2), new Vector2(2, 2));
            hitMarker = UiFactory.Label(hud, "HitMarker", "X", 90, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-60, -60), new Vector2(60, 60));

            // Salute (in alto a sinistra)
            UiFactory.Panel(hud, "HealthBg", new Vector2(0.02f, 0.92f), new Vector2(0.25f, 0.96f), new Color(0, 0, 0, 0.5f));
            healthFill = UiFactory.Panel(hud, "HealthFill", new Vector2(0.02f, 0.92f), new Vector2(0.25f, 0.96f), new Color(0.2f, 0.9f, 0.3f, 0.9f));
            healthText = UiFactory.Label(hud, "HealthText", "100", 30, TextAnchor.MiddleCenter, new Vector2(0.02f, 0.92f), new Vector2(0.25f, 0.96f));

            // Punteggio e stato (in alto al centro)
            scoreText = UiFactory.Label(hud, "Score", "", 44, TextAnchor.MiddleCenter, new Vector2(0.27f, 0.9f), new Vector2(0.89f, 0.98f));
            scoreText.supportRichText = true;
            scoreText.resizeTextForBestFit = true;
            scoreText.resizeTextMinSize = 24;
            scoreText.resizeTextMaxSize = 44;
            statusText = UiFactory.Label(hud, "Status", "", 30, TextAnchor.MiddleCenter, new Vector2(0.25f, 0.84f), new Vector2(0.75f, 0.9f));
            killFeedText = UiFactory.Label(hud, "KillFeed", "", 28, TextAnchor.MiddleCenter, new Vector2(0.2f, 0.78f), new Vector2(0.8f, 0.84f));
            detectorText = UiFactory.Label(hud, "Detector", "", 22, TextAnchor.LowerLeft, new Vector2(0.02f, 0.86f), new Vector2(0.4f, 0.91f));
            centerMsg = UiFactory.Label(hud, "CenterMsg", "", 64, TextAnchor.MiddleCenter, new Vector2(0.2f, 0.55f), new Vector2(0.8f, 0.7f));

            // Armi (in alto a destra)
            for (int i = 0; i < 3; i++)
            {
                var t = (WeaponType)i;
                float x0 = 0.62f + i * 0.125f;
                weaponButtons[i] = UiFactory.Button(hud, "W" + i, WeaponData.Get(t).Name, new Vector2(x0, 0.76f), new Vector2(x0 + 0.12f, 0.86f),
                    () => WeaponController.Instance.Select(t), fontSize: 26);
            }
            // Menu
            UiFactory.Button(hud, "Menu", "Menu", new Vector2(0.91f, 0.9f), new Vector2(0.99f, 0.98f), () => menu.gameObject.SetActive(!menu.gameObject.activeSelf), fontSize: 28);

            // Fuoco (due pulsanti per giocare con entrambi i pollici)
            fireRight = UiFactory.HoldButton(hud, "FireR", "FUOCO", new Vector2(0.84f, 0.08f), new Vector2(0.98f, 0.38f));
            fireLeft = UiFactory.HoldButton(hud, "FireL", "FUOCO", new Vector2(0.02f, 0.30f), new Vector2(0.12f, 0.52f), fontSize: 30);
            fireRight.Pressed += () => WeaponController.Instance.PressTrigger();
            fireLeft.Pressed += () => WeaponController.Instance.PressTrigger();

            aimButton = UiFactory.Button(hud, "Aim", "MIRA", new Vector2(0.72f, 0.24f), new Vector2(0.83f, 0.38f), () => WeaponController.Instance.ToggleAim());
            UiFactory.Button(hud, "Reload", "RICARICA", new Vector2(0.72f, 0.08f), new Vector2(0.83f, 0.22f), () => WeaponController.Instance.Reload(), fontSize: 26);
            ammoText = UiFactory.Label(hud, "Ammo", "", 40, TextAnchor.MiddleRight, new Vector2(0.6f, 0.40f), new Vector2(0.98f, 0.48f));
            weaponText = UiFactory.Label(hud, "Weapon", "", 28, TextAnchor.MiddleRight, new Vector2(0.6f, 0.48f), new Vector2(0.98f, 0.54f));

            // Granate (in basso a sinistra)
            grenadeButtons[0] = UiFactory.Button(hud, "G0", "", new Vector2(0.02f, 0.08f), new Vector2(0.13f, 0.26f), () => WeaponController.Instance.ThrowGrenade(GrenadeType.Explosive), fontSize: 26);
            grenadeButtons[1] = UiFactory.Button(hud, "G1", "", new Vector2(0.14f, 0.08f), new Vector2(0.25f, 0.26f), () => WeaponController.Instance.ThrowGrenade(GrenadeType.Flash), fontSize: 26);

            flashOverlay = UiFactory.Panel(hud, "Flash", V00, V11, Color.clear);

            // Fine partita
            matchOverPanel = UiFactory.Panel(hud, "MatchOver", new Vector2(0.28f, 0.25f), new Vector2(0.72f, 0.75f), new Color(0, 0, 0, 0.8f)).rectTransform;
            matchOverPanel.GetComponent<Image>().raycastTarget = true;
            matchOverText = UiFactory.Label(matchOverPanel, "Text", "", 72, TextAnchor.MiddleCenter, new Vector2(0, 0.68f), V11);
            matchOverSub = UiFactory.Label(matchOverPanel, "Sub", "", 32, TextAnchor.MiddleCenter, new Vector2(0.05f, 0.32f), new Vector2(0.95f, 0.68f));
            rematchButton = UiFactory.Button(matchOverPanel, "Rematch", "Rivincita", new Vector2(0.06f, 0.06f), new Vector2(0.48f, 0.28f), () =>
            {
                if (SoloGame.Instance && SoloGame.Instance.Mode != SoloMode.None) SoloGame.Instance.Restart();
                else PlayerNet.ServerRestartMatch();
                matchOverPanel.gameObject.SetActive(false);
            }, fontSize: 38);
            exitButton = UiFactory.Button(matchOverPanel, "Exit", "Esci", new Vector2(0.52f, 0.06f), new Vector2(0.94f, 0.28f), () =>
            {
                matchOverPanel.gameObject.SetActive(false);
                NetworkBootstrap.Instance.Leave();
            }, fontSize: 38);
            matchOverPanel.gameObject.SetActive(false);
        }

        Image BuildScope(Transform parent)
        {
            // Mirino da cecchino: bordi neri che lasciano un quadrato centrale, più il reticolo.
            var root = UiFactory.Panel(parent, "Scope", V00, V11, Color.clear);
            var black = new Color(0, 0, 0, 0.92f);
            UiFactory.Panel(root.transform, "L", V00, new Vector2(0.5f, 1), black, Vector2.zero, new Vector2(-380, 0));
            UiFactory.Panel(root.transform, "R", new Vector2(0.5f, 0), V11, black, new Vector2(380, 0), Vector2.zero);
            UiFactory.Panel(root.transform, "T", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1), black, new Vector2(-380, 380), new Vector2(380, 0));
            UiFactory.Panel(root.transform, "B", new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), black, new Vector2(-380, 0), new Vector2(380, -380));
            UiFactory.Panel(root.transform, "H", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), black, new Vector2(-380, -1), new Vector2(380, 1));
            UiFactory.Panel(root.transform, "V", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), black, new Vector2(-1, -380), new Vector2(1, 380));
            UiFactory.Label(root.transform, "ZoomLbl", $"x{ScopeZoom.Zoom:0}", 30, TextAnchor.LowerRight, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(200, -370), new Vector2(370, -320));
            root.gameObject.SetActive(false);
            return root;
        }

        void BuildMenu(Transform root)
        {
            menu = UiFactory.Panel(root, "Menu", new Vector2(0.35f, 0.3f), new Vector2(0.65f, 0.75f), new Color(0, 0, 0, 0.85f)).rectTransform;
            menu.GetComponent<Image>().raycastTarget = true;
            UiFactory.Button(menu, "Recalib", "Ricalibra", new Vector2(0.1f, 0.69f), new Vector2(0.9f, 0.92f), () => { SharedSpace.Instance.ResetCalibration(); menu.gameObject.SetActive(false); });
            teamButton = UiFactory.Button(menu, "Team", "Cambia squadra", new Vector2(0.1f, 0.385f), new Vector2(0.9f, 0.615f), () => { PlayerNet.Local?.ChangeTeamRpc(); menu.gameObject.SetActive(false); });
            UiFactory.Button(menu, "Leave", "Esci dalla partita", new Vector2(0.1f, 0.08f), new Vector2(0.9f, 0.31f), () => { NetworkBootstrap.Instance.Leave(); menu.gameObject.SetActive(false); });
            menu.gameObject.SetActive(false);
        }

        static void Vibrate()
        {
#if UNITY_ANDROID || UNITY_IOS
            Handheld.Vibrate();
#endif
        }

        // ------------------------------------------------------------------ Aggiornamento

        void Update()
        {
            var net = NetworkBootstrap.Instance;
            var space = SharedSpace.Instance;
            bool inSession = net.InSession;
            bool calibrated = space.IsCalibrated;

            lobby.gameObject.SetActive(!inSession);
            calib.gameObject.SetActive(inSession && !calibrated);
            hud.gameObject.SetActive(inSession && calibrated);
            if (!inSession) menu.gameObject.SetActive(false);
            teamButton.gameObject.SetActive(inSession && !net.Solo && PlayerNet.TeamsMode);

            if (!inSession) UpdateLobby(net);
            else if (!calibrated) UpdateCalibration(space);
            else UpdateHud(net);
        }

        void UpdateLobby(NetworkBootstrap net)
        {
            lobbyIp.text = $"Il tuo IP: {LanDiscovery.LocalIPv4()}  ·  stessa rete Wi‑Fi o hotspot";
            lobbyStatus.text = net.Status;
            bool calibrated = SharedSpace.Instance.IsMarkerCalibrated;
            lobbyCalib.text = CalibText(SharedSpace.Instance);
            lobbyCalib.color = calibrated ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.85f, 0.3f);
            hostBtn.interactable = calibrated;
            var mode = net.SelectedMode;
            UiFactory.SetButtonLabel(modeButton, $"Modalità: {MatchRules.Name(mode)}  ({MatchRules.MaxPlayers(mode)} giocatori)  ▸");
            joinBtn.interactable = calibrated;

            disc ??= FindAnyObjectByType<LanDiscovery>();
            int i = 0;
            foreach (var g in disc.Games.Values)
            {
                if (i >= 4) break;
                if (i >= gameButtons.Count)
                {
                    float y1 = 1f - i * 0.25f;
                    gameButtons.Add(UiFactory.Button(gamesList, "Game" + i, "", new Vector2(0, y1 - 0.23f), new Vector2(1, y1), null, fontSize: 30));
                }
                var b = gameButtons[i];
                b.gameObject.SetActive(true);
                b.interactable = calibrated;
                UiFactory.SetButtonLabel(b, $"{g.Name}  ({g.Address})");
                b.onClick.RemoveAllListeners();
                string addr = g.Address;
                b.onClick.AddListener(() => NetworkBootstrap.Instance.Join(addr));
                i++;
            }
            for (; i < gameButtons.Count; i++) gameButtons[i].gameObject.SetActive(false);
        }

        static string CalibText(SharedSpace space)
        {
            if (space.IsMarkerCalibrated) return space.MarkerVisible ? "Calibrato (marker inquadrato)" : "Calibrato";
            if (space.MarkerVisible) return $"Marker trovato, tieni fermo il telefono... {Mathf.RoundToInt(space.Progress * 100)}%";
            return "Inquadra il marker stampato (foglio AR GUNS) per calibrare";
        }

        void UpdateCalibration(SharedSpace space)
        {
            calibMsg.text = CalibText(space);
        }

        static bool AimingAtSoloTarget(float range)
        {
            if (SoloTarget.All.Count == 0) return false;
            var cam = Camera.main;
            var space = SharedSpace.Instance;
            if (!cam || !space || !space.IsCalibrated) return false;
            var origin = space.WorldToSharedPoint(cam.transform.position);
            var dir = space.WorldToSharedDir(cam.transform.forward).normalized;
            return SoloTarget.RaycastAll(origin, dir, range, out _, out _) != null;
        }

        static string PlayerName(ulong clientId)
        {
            foreach (var p in PlayerNet.All) if (p.OwnerClientId == clientId) return p.DisplayName;
            return $"Giocatore {clientId}";
        }

        static string FormatTime(float t) => t < 0 ? "" : $"{(int)t / 60}:{(int)t % 60:00}";

        void UpdateMatchScore(PlayerNet me, PlayerNet opp)
        {
            var mode = PlayerNet.CurrentMode;
            int max = MatchRules.MaxPlayers(mode);
            int count = PlayerNet.All.Count;
            string time = FormatTime(PlayerNet.TimeLeft);
            string timeSuffix = time == "" ? "" : $"   ·   {time}";

            if (MatchRules.IsTeams(mode))
            {
                int myTeam = me.Team.Value;
                scoreText.text = $"<color=#{ColorUtility.ToHtmlStringRGB(MatchRules.TeamColor(0))}>Blu {PlayerNet.TeamScore(0)}</color>  –  " +
                                 $"<color=#{ColorUtility.ToHtmlStringRGB(MatchRules.TeamColor(1))}>{PlayerNet.TeamScore(1)} Rossi</color>   (a {GameConfig.KillsToWin}){timeSuffix}";
                string side = myTeam == MatchRules.NoTeam ? "" : $"Sei nei {MatchRules.TeamName(myTeam)}";
                statusText.text = count < max ? $"{side}  ·  giocatori {count}/{max}" : side;
            }
            else if (mode == MatchMode.Duel)
            {
                scoreText.text = (opp ? $"Tu {me.Kills.Value}  –  {opp.Kills.Value} Avversario   (a {GameConfig.KillsToWin})" : $"Tu {me.Kills.Value}") + timeSuffix;
                statusText.text = !opp ? "In attesa dell'avversario..."
                    : !opp.Calibrated.Value ? "L'avversario sta calibrando..." : "";
            }
            else
            {
                var sb = new System.Text.StringBuilder($"Tu {me.Kills.Value}");
                foreach (var p in PlayerNet.All) if (p != me) sb.Append($"  ·  {p.DisplayName} {p.Kills.Value}");
                sb.Append($"   (a {GameConfig.KillsToWin}){timeSuffix}");
                scoreText.text = sb.ToString();
                statusText.text = count < max ? $"Giocatori {count}/{max}: in attesa..." : "";
            }
        }

        void UpdateHud(NetworkBootstrap net)
        {
            var me = PlayerNet.Local;
            var wc = WeaponController.Instance;
            if (!me) return;

            // Salute + danno ricevuto
            int hp = me.Health.Value;
            if (hp < lastHealth) { damageOverlay.color = new Color(0.8f, 0, 0, Mathf.Clamp01((lastHealth - hp) / 60f) * 0.6f + 0.15f); Vibrate(); }
            lastHealth = hp;
            float h = hp / (float)GameConfig.MaxHealth;
            healthFill.rectTransform.anchorMax = new Vector2(Mathf.Lerp(0.02f, 0.25f, h), 0.96f);
            healthFill.color = Color.Lerp(new Color(0.9f, 0.2f, 0.1f), new Color(0.2f, 0.9f, 0.3f), h);
            healthText.text = hp.ToString();
            damageOverlay.color = Color.Lerp(damageOverlay.color, Color.clear, Time.deltaTime * 2f);

            // Punteggio
            PlayerNet opp = null;
            foreach (var p in PlayerNet.All) if (p != me) opp = p;
            var solo = SoloGame.Instance;
            bool inSolo = net.Solo && solo && solo.Mode != SoloMode.None;
            if (inSolo)
            {
                scoreText.text = $"Punti {solo.Score}   ·   precisione {Mathf.RoundToInt(solo.Accuracy * 100)}%";
                statusText.text = !solo.Running ? ""
                    : solo.Mode == SoloMode.Range ? $"Poligono · {Mathf.CeilToInt(solo.TimeLeft)} s"
                    : solo.DronesLeft > 0 ? $"Ondata {solo.Wave} · droni rimasti {solo.DronesLeft}"
                    : $"Ondata {solo.Wave + 1} in arrivo...";
            }
            else UpdateMatchScore(me, opp);
            if (Time.time > killFeedUntil) killFeedText.text = "";

            // Morte
            bool alive = me.Alive.Value;
            centerMsg.text = alive ? "" : inSolo ? "ELIMINATO" : "ELIMINATO\nrientri tra pochi secondi";

            // Armi
            var w = WeaponData.Get(wc.Current);
            for (int i = 0; i < 3; i++)
                weaponButtons[i].GetComponent<Image>().color = i == (int)wc.Current ? new Color(1f, 0.55f, 0.1f, 0.8f) : new Color(0.1f, 0.1f, 0.1f, 0.65f);
            ammoText.text = wc.Reloading ? $"Ricarica {Mathf.RoundToInt(wc.ReloadProgress * 100)}%" : $"{wc.Ammo} / {w.MagSize}";
            weaponText.text = w.Name + (w.Automatic ? " · automatico" : "");
            aimButton.GetComponent<Image>().color = wc.Aiming ? new Color(1f, 0.55f, 0.1f, 0.8f) : new Color(0.1f, 0.1f, 0.1f, 0.65f);
            for (int i = 0; i < 2; i++)
            {
                var gt = (GrenadeType)i;
                UiFactory.SetButtonLabel(grenadeButtons[i], $"{GrenadeData.Get(gt).Name}\nx{wc.GrenadeCount(gt)}");
                grenadeButtons[i].interactable = wc.GrenadeCount(gt) > 0 && alive;
            }

            wc.TriggerHeld = fireRight.IsHeld || fireLeft.IsHeld;

            // Mirino: rinculo + mirino da cecchino
            bool scoped = wc.Aiming && w.HasScope;
            scopeOverlay.gameObject.SetActive(scoped);
            crosshair.gameObject.SetActive(!scoped);
            float spread = wc.Aiming ? w.AdsSpread : w.HipSpread;
            crosshair.localScale = Vector3.one * (0.7f + spread * 0.25f + recoil * w.Recoil * 0.02f);
            recoil = Mathf.MoveTowards(recoil, 0, Time.deltaTime * 6f);
            muzzleFlash.color = Color.Lerp(muzzleFlash.color, Color.clear, Time.deltaTime * 20f);

            hitMarker.enabled = Time.time < hitMarkerUntil;

            // Mirino rosso solo quando punti qualcosa di colpibile: una persona (qualsiasi, compagni
            // compresi: riconoscerli tocca al giocatore), un bersaglio o un drone.
            var zone = BodyDetection.Query();
            bool shootable = zone == BodyZone.Body || zone == BodyZone.Head || AimingAtSoloTarget(w.Range);
            var chColor = shootable ? new Color(1f, 0.15f, 0.1f, 0.95f) : new Color(1, 1, 1, 0.9f);
            foreach (var img in crosshair.GetComponentsInChildren<Image>()) img.color = chColor;
            detector ??= FindAnyObjectByType<PersonDetector>();
            detectorText.text = detector == null ? "Riconoscimento: assente"
                : detector.IsReady ? $"Riconoscimento: attivo ({detector.Fps:0} al s)"
                : $"Riconoscimento: {detector.Status}";

            // Accecante
            if (flashHold > 0) { flashHold -= Time.deltaTime; flashOverlay.color = Color.white; }
            else if (flashFade > 0)
            {
                flashFade -= Time.deltaTime;
                flashOverlay.color = new Color(1, 1, 1, Mathf.Clamp01(flashFade / 1.5f));
            }
            else flashOverlay.color = Color.clear;
        }
    }
}
