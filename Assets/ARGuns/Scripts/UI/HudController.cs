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
        Image healthFill, damageOverlay, flashOverlay, muzzleFlash;
        DynamicCrosshair crosshair;
        Button swapButton, deadLoadoutButton;
        float diedAt = -1f, nextIpRefresh;
        string myCode = "";
        Image shieldOverlay;
        LoadoutScreen loadout;
        SoloMenu soloMenu;
        OffscreenIndicators indicators;
        RectTransform rewardPanel;

        /// <summary>Premio tra un'ondata e l'altra: tre pulsanti al centro.</summary>
        void BuildRewardPanel()
        {
            rewardPanel = UiFactory.Panel(hud, "Reward", new Vector2(0.22f, 0.32f), new Vector2(0.78f, 0.62f), new Color(0, 0, 0, 0.75f)).rectTransform;
            rewardPanel.GetComponent<Image>().raycastTarget = true;
            UiFactory.Label(rewardPanel, "Title", "Scegli un premio", 40, TextAnchor.MiddleCenter, new Vector2(0, 0.7f), new Vector2(1, 0.95f));
            string[] labels = { "Vita piena", "+1 granata\ndi ogni tipo", "Danno +10%\nprossima ondata" };
            for (int i = 0; i < 3; i++)
            {
                var r = (WaveReward)i;
                float x0 = 0.04f + i * 0.32f;
                UiFactory.Button(rewardPanel, "Rw" + i, labels[i], new Vector2(x0, 0.1f), new Vector2(x0 + 0.28f, 0.62f), () => SoloGame.Instance?.ChooseReward(r), fontSize: 30);
            }
            rewardPanel.gameObject.SetActive(false);
        }
        Button[] grenadeButtons = new Button[2];
        readonly HoldButton[] grenadeHolds = new HoldButton[2];
        readonly bool[] grenadeWasHeld = new bool[2];
        GrenadePreview grenadePreview;
        Button rematchButton;
        HoldButton fireRight, fireLeft, aimHold;
        RectTransform matchOverPanel;
        Text matchOverText, matchOverSub;
        Button exitButton, modeButton, teamButton;

        LanDiscovery disc;
        float skullUntil;
        Image skull;
        float hitMarkerUntil, flashHold, flashFade, recoil, killFeedUntil;
        int lastHealth = GameConfig.MaxHealth;

        void Start()
        {
            var canvas = UiFactory.CreateCanvas("HUD", 10).transform;
            BuildLobby(canvas);
            BuildCalibration(canvas);
            BuildHud(canvas);
            BuildMenu(canvas);
            loadout = new LoadoutScreen(canvas);
            soloMenu = new SoloMenu(canvas);
            indicators = new OffscreenIndicators(hud);
            BuildRewardPanel();
            SoloGame.Popup += msg => { killFeedText.text = msg; killFeedUntil = Time.time + 1.5f; };

            var wc = WeaponController.Instance;
            wc.Fired += () => { recoil = 1f; muzzleFlash.color = new Color(1, 0.85f, 0.5f, 0.35f); Haptics.Shot(wc.Current); };
            wc.ReloadFinished += Haptics.ReloadDone;
            PlayerNet.LocalHitConfirmed += (head, kill) =>
            {
                // X bianca = colpito, X rossa più grande = testa, teschio = eliminato.
                if (kill)
                {
                    skullUntil = Time.time + 0.7f;
                    hitMarkerUntil = 0;
                }
                else
                {
                    hitMarkerUntil = Time.time + (head ? 0.25f : 0.15f);
                    hitMarker.color = head ? new Color(1f, 0.12f, 0.1f) : Color.white;
                    hitMarker.rectTransform.localScale = Vector3.one * (head ? 1.45f : 1f);
                }
            };
            PlayerNet.LocalFlashed += i => { flashHold = i * GrenadeData.Get(GrenadeType.Flash).MaxBlindTime; flashFade = 1.5f; flashOverlay.color = Color.white; };
            PlayerNet.KillFeed += msg => { killFeedText.text = msg; killFeedUntil = Time.time + 4f; };
            PlayerNet.MatchOver += (outcome, winner) =>
            {
                matchOverPanel.gameObject.SetActive(true);
                var me = PlayerNet.Local;
                if (outcome == MatchOutcome.Draw)
                {
                    AudioFx.Play(SoundBank.Defeat, 0.8f);
                    matchOverText.text = "PAREGGIO";
                    matchOverSub.text = "Tempo scaduto";
                }
                else if (outcome == MatchOutcome.TeamWon)
                {
                    bool won = me && me.Team.Value == (byte)winner;
                    AudioFx.Play(won ? SoundBank.Victory : SoundBank.Defeat, 0.8f);
                    matchOverText.text = won ? "HAI VINTO!" : "HAI PERSO";
                    matchOverSub.text = $"Vincono i {MatchRules.TeamName((int)winner)}   ·   Blu {PlayerNet.TeamScore(0)} – {PlayerNet.TeamScore(1)} Rossi";
                }
                else
                {
                    bool won = me && me.OwnerClientId == winner;
                    AudioFx.Play(won ? SoundBank.Victory : SoundBank.Defeat, 0.8f);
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
                    AudioFx.Play(title == "ABBATTUTO" ? SoundBank.Defeat : SoundBank.Victory, 0.8f);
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

            UiFactory.Label(lobby, "ManualTitle", "Oppure scrivi il codice dell'host:", 30, TextAnchor.MiddleLeft, new Vector2(0.06f, 0.42f), new Vector2(0.44f, 0.48f));
            ipField = UiFactory.Input(lobby, "IpField", "Codice o IP dell'host", new Vector2(0.06f, 0.32f), new Vector2(0.32f, 0.41f));
            joinBtn = UiFactory.Button(lobby, "JoinIp", "Entra", new Vector2(0.33f, 0.32f), new Vector2(0.44f, 0.41f), () =>
            {
                if (JoinCode.TryParse(ipField.text, out var hostIp)) NetworkBootstrap.Instance.Join(hostIp);
                else NetworkBootstrap.Instance.Status = "Codice non valido: sono 7 caratteri, es. K3F-9QAB";
            });
            lobbyStatus = UiFactory.Label(lobby, "Status", "", 32, TextAnchor.MiddleCenter, new Vector2(0, 0.14f), new Vector2(1, 0.24f));

            // Modalità da solo: non serve il marker né un secondo telefono.
            UiFactory.Label(lobby, "SoloTitle", "Da solo:", 32, TextAnchor.MiddleRight, new Vector2(0.06f, 0.03f), new Vector2(0.24f, 0.12f));
            UiFactory.Button(lobby, "SoloRange", "Poligono", new Vector2(0.26f, 0.03f), new Vector2(0.48f, 0.12f), () => soloMenu.Open(), fontSize: 34);
            UiFactory.Button(lobby, "SoloDrones", "Ondate di droni", new Vector2(0.50f, 0.03f), new Vector2(0.76f, 0.12f), () => soloMenu.Open(), fontSize: 34);
            UiFactory.Button(lobby, "Loadout", "Equipaggiamento", new Vector2(0.78f, 0.03f), new Vector2(0.97f, 0.12f), () => loadout.Open(), fontSize: 30);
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
            // Bordi rossi quando ti colpiscono (vignetta: trasparente al centro, rossa ai bordi).
            // Bordi blu durante lo scudo di rinascita (sotto quelli rossi del danno).
            shieldOverlay = UiFactory.Panel(hud, "Shield", V00, V11, Color.clear);
            shieldOverlay.sprite = VignetteSprite();
            shieldOverlay.raycastTarget = false;
            damageOverlay = UiFactory.Panel(hud, "Damage", V00, V11, Color.clear);
            damageOverlay.sprite = VignetteSprite();

            // Mirino dinamico
            crosshair = new DynamicCrosshair(hud);
            hitMarker = UiFactory.Label(hud, "HitMarker", "X", 90, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-60, -60), new Vector2(60, 60));
            skull = UiFactory.Panel(hud, "Skull", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Color.white, new Vector2(-48, -48), new Vector2(48, 48));
            skull.sprite = SkullSprite();
            skull.raycastTarget = false;
            skull.enabled = false;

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
            killFeedText = UiFactory.Label(hud, "KillFeed", "", 28, TextAnchor.MiddleCenter, new Vector2(0.2f, 0.78f), new Vector2(0.6f, 0.84f));
            detectorText = UiFactory.Label(hud, "Detector", "", 22, TextAnchor.LowerLeft, new Vector2(0.02f, 0.86f), new Vector2(0.4f, 0.91f));
            centerMsg = UiFactory.Label(hud, "CenterMsg", "", 64, TextAnchor.MiddleCenter, new Vector2(0.2f, 0.55f), new Vector2(0.8f, 0.7f));

            // Cambio arma (in alto a destra): arma principale <-> pistola.
            swapButton = UiFactory.Button(hud, "Swap", "", new Vector2(0.72f, 0.77f), new Vector2(0.9f, 0.88f),
                () => WeaponController.Instance.SwapWeapon(), fontSize: 28);
            // Da morto puoi cambiare l'equipaggiamento (vale dalla vita successiva).
            deadLoadoutButton = UiFactory.Button(hud, "DeadLoadout", "Equipaggiamento", new Vector2(0.38f, 0.40f), new Vector2(0.62f, 0.50f),
                () => loadout.Open(), fontSize: 34);
            // Menu
            UiFactory.Button(hud, "Menu", "Menu", new Vector2(0.91f, 0.9f), new Vector2(0.99f, 0.98f), () => menu.gameObject.SetActive(!menu.gameObject.activeSelf), fontSize: 28);

            // Fuoco (due pulsanti per giocare con entrambi i pollici)
            fireRight = UiFactory.HoldButton(hud, "FireR", "FUOCO", new Vector2(0.84f, 0.08f), new Vector2(0.98f, 0.38f));
            fireLeft = UiFactory.HoldButton(hud, "FireL", "FUOCO", new Vector2(0.02f, 0.30f), new Vector2(0.12f, 0.52f), fontSize: 30);
            fireRight.Pressed += () => WeaponController.Instance.PressTrigger();
            fireLeft.Pressed += () => WeaponController.Instance.PressTrigger();

            aimHold = UiFactory.HoldButton(hud, "Aim", "MIRA", new Vector2(0.72f, 0.24f), new Vector2(0.83f, 0.38f), fontSize: 32); // tieni premuto
            UiFactory.Button(hud, "Reload", "RICARICA", new Vector2(0.72f, 0.08f), new Vector2(0.83f, 0.22f), () => WeaponController.Instance.Reload(), fontSize: 26);
            ammoText = UiFactory.Label(hud, "Ammo", "", 40, TextAnchor.MiddleRight, new Vector2(0.6f, 0.40f), new Vector2(0.98f, 0.48f));
            weaponText = UiFactory.Label(hud, "Weapon", "", 28, TextAnchor.MiddleRight, new Vector2(0.6f, 0.48f), new Vector2(0.98f, 0.54f));

            // Granate (in basso a sinistra)
            // Granate: tieni premuto per vedere la traiettoria, rilascia per lanciare.
            grenadeButtons[0] = UiFactory.Button(hud, "G0", "", new Vector2(0.02f, 0.08f), new Vector2(0.13f, 0.26f), null, fontSize: 26);
            grenadeButtons[1] = UiFactory.Button(hud, "G1", "", new Vector2(0.14f, 0.08f), new Vector2(0.25f, 0.26f), null, fontSize: 26);
            for (int i = 0; i < 2; i++) grenadeHolds[i] = grenadeButtons[i].gameObject.AddComponent<HoldButton>();
            grenadePreview = new GameObject("GrenadePreview").AddComponent<GrenadePreview>();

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

        void BuildMenu(Transform root)
        {
            menu = UiFactory.Panel(root, "Menu", new Vector2(0.35f, 0.3f), new Vector2(0.65f, 0.75f), new Color(0, 0, 0, 0.85f)).rectTransform;
            menu.GetComponent<Image>().raycastTarget = true;
            UiFactory.Button(menu, "Recalib", "Ricalibra", new Vector2(0.1f, 0.69f), new Vector2(0.9f, 0.92f), () => { SharedSpace.Instance.ResetCalibration(); menu.gameObject.SetActive(false); });
            teamButton = UiFactory.Button(menu, "Team", "Cambia squadra", new Vector2(0.1f, 0.385f), new Vector2(0.9f, 0.615f), () => { PlayerNet.Local?.ChangeTeamRpc(); menu.gameObject.SetActive(false); });
            UiFactory.Button(menu, "Leave", "Esci dalla partita", new Vector2(0.1f, 0.08f), new Vector2(0.9f, 0.31f), () => { NetworkBootstrap.Instance.Leave(); menu.gameObject.SetActive(false); });
            menu.gameObject.SetActive(false);
        }

        float shakeUntil;

        static Sprite VignetteSprite()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 0.8f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.15f, r));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Per l'host, finché mancano giocatori: il codice da dare agli altri.</summary>
        string HostCodeHint() => NetworkBootstrap.Instance.IsHost && !NetworkBootstrap.Instance.Solo && myCode != "" ? $"  ·  codice {myCode}" : "";

        void UpdateGrenadeAim(WeaponController wc)
        {
            int held = -1;
            for (int i = 0; i < 2; i++)
            {
                bool h = grenadeHolds[i] && grenadeHolds[i].IsHeld;
                if (grenadeWasHeld[i] && !h) wc.ThrowGrenade((GrenadeType)i); // rilasciato: lancia
                grenadeWasHeld[i] = h;
                if (h) held = i;
            }
            if (held >= 0) grenadePreview.Show((GrenadeType)held);
            else grenadePreview.Hide();
        }

        /// <summary>Converte il rinculo in gradi in uno spostamento sullo schermo (unità del canvas, altezza 1080).</summary>
        static Vector2 RecoilToCanvas(Vector2 deg, float zoom, Camera cam)
        {
            if (!cam || deg.sqrMagnitude < 1e-6f) return Vector2.zero;
            float t = 540f * zoom / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return new Vector2(Mathf.Tan(deg.x * Mathf.Deg2Rad), Mathf.Tan(deg.y * Mathf.Deg2Rad)) * t;
        }

        /// <summary>Teschio bianco disegnato via codice (niente font o immagini esterne).</summary>
        static Sprite SkullSprite()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f; // -1..1, v verso l'alto
                    bool cranium = u * u + (v - 0.18f) * (v - 0.18f) / 0.72f < 0.62f;
                    bool jaw = Mathf.Abs(u) < 0.42f && v > -0.78f && v < -0.25f;
                    bool eyeL = (u + 0.33f) * (u + 0.33f) + (v - 0.08f) * (v - 0.08f) < 0.045f;
                    bool eyeR = (u - 0.33f) * (u - 0.33f) + (v - 0.08f) * (v - 0.08f) < 0.045f;
                    bool nose = v < -0.08f && v > -0.3f && Mathf.Abs(u) < (v + 0.3f) * 0.45f;
                    bool teeth = v < -0.5f && v > -0.78f && Mathf.Abs(u) < 0.42f && Mathf.Repeat(u + 0.42f, 0.21f) < 0.04f;
                    bool fill = (cranium || jaw) && !eyeL && !eyeR && !nose && !teeth;
                    // bordo scuro per leggerlo anche su sfondi chiari
                    bool edge = !fill && (u * u + (v - 0.18f) * (v - 0.18f) / 0.72f < 0.75f || (Mathf.Abs(u) < 0.5f && v > -0.88f && v < -0.2f));
                    px[y * n + x] = fill ? new Color32(255, 255, 255, 255) : edge ? new Color32(0, 0, 0, 150) : new Color32(0, 0, 0, 0);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        // ------------------------------------------------------------------ Aggiornamento

        void Update()
        {
            loadout.Update();
            soloMenu.Update();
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
            if (Time.unscaledTime >= nextIpRefresh) // le reti possono cambiare (hotspot acceso dopo)
            {
                nextIpRefresh = Time.unscaledTime + 3f;
                string ip = LanDiscovery.LocalIPv4();
                myCode = JoinCode.FromIp(ip);
                lobbyIp.text = $"Codice partita: {myCode}   (IP {ip})  ·  stessa rete Wi‑Fi o hotspot di un telefono";
            }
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
            string size = space.MarkerSizeCm > 1f ? $" · foglio da {space.MarkerSizeCm:0.0} cm" : "";
            if (space.IsMarkerCalibrated) return (space.MarkerVisible ? "Calibrato (marker inquadrato)" : "Calibrato") + size;
            if (space.MarkerVisible) return $"Marker trovato: resta a mezzo metro e muovi piano il telefono... {Mathf.RoundToInt(space.Progress * 100)}%";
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
                statusText.text = count < max ? $"{side}  ·  giocatori {count}/{max}" + HostCodeHint() : side;
            }
            else if (mode == MatchMode.Duel)
            {
                scoreText.text = (opp ? $"Tu {me.Kills.Value}  –  {opp.Kills.Value} Avversario   (a {GameConfig.KillsToWin})" : $"Tu {me.Kills.Value}") + timeSuffix;
                statusText.text = !opp ? "In attesa dell'avversario..." + HostCodeHint()
                    : !opp.Calibrated.Value ? "L'avversario sta calibrando..." : "";
            }
            else
            {
                var sb = new System.Text.StringBuilder($"Tu {me.Kills.Value}");
                foreach (var p in PlayerNet.All) if (p != me) sb.Append($"  ·  {p.DisplayName} {p.Kills.Value}");
                sb.Append($"   (a {GameConfig.KillsToWin}){timeSuffix}");
                scoreText.text = sb.ToString();
                statusText.text = count < max ? $"Giocatori {count}/{max}: in attesa..." + HostCodeHint() : "";
            }
        }

        void UpdateHud(NetworkBootstrap net)
        {
            var me = PlayerNet.Local;
            var wc = WeaponController.Instance;
            if (!me) return;

            // Salute + danno ricevuto
            int hp = me.Health.Value;
            if (hp < lastHealth)
            {
                damageOverlay.color = new Color(0.85f, 0, 0, Mathf.Clamp01((lastHealth - hp) / 50f) * 0.5f + 0.5f);
                shakeUntil = Time.time + 0.25f;
                Haptics.Hurt(lastHealth - hp);
            }
            // Tremolio del mirino (l'arma trema per conto suo; la fotocamera AR non si può muovere).
            // Il mirino segue il rinculo (dove andrà davvero il prossimo colpo).
            Vector2 recoilPos = RecoilToCanvas(wc.RecoilOffset, wc.CurrentZoom, Camera.main);
            crosshair.Root.anchoredPosition = recoilPos + (Time.time < shakeUntil ? Random.insideUnitCircle * 10f : Vector2.zero);
            hitMarker.rectTransform.anchoredPosition = recoilPos;
            skull.rectTransform.anchoredPosition = recoilPos;
            lastHealth = hp;
            float h = hp / (float)GameConfig.MaxHealth;
            healthFill.rectTransform.anchorMax = new Vector2(Mathf.Lerp(0.02f, 0.25f, h), 0.96f);
            healthFill.color = Color.Lerp(new Color(0.9f, 0.2f, 0.1f), new Color(0.2f, 0.9f, 0.3f), h);
            healthText.text = hp.ToString();
            // Con poca salute i bordi restano leggermente rossi.
            // Scudo: bordi blu fissi; negli ultimi 3 secondi pulsano per avvisare che sta finendo.
            float shield = me.ShieldLeft;
            float sa = shield <= 0 ? 0f : shield > 3f ? 0.55f : 0.35f + 0.25f * Mathf.Cos(Time.time * Mathf.PI * 4f);
            shieldOverlay.color = new Color(0.15f, 0.5f, 1f, sa);
            var lowHp = new Color(0.85f, 0, 0, hp > 0 && hp <= 30 ? 0.25f : 0f);
            damageOverlay.color = Color.Lerp(damageOverlay.color, lowHp, Time.deltaTime * 2.5f);

            // Punteggio
            PlayerNet opp = null;
            foreach (var p in PlayerNet.All) if (p != me) opp = p;
            var solo = SoloGame.Instance;
            bool inSolo = net.Solo && solo && solo.Mode != SoloMode.None;
            if (inSolo)
            {
                scoreText.text = $"Punti {solo.Score}   ·   precisione {Mathf.RoundToInt(solo.Accuracy * 100)}%";
                statusText.text = solo.StatusLine;
            }
            else UpdateMatchScore(me, opp);
            rewardPanel.gameObject.SetActive(inSolo && solo.AwaitingReward && me.Alive.Value);
            indicators.Update(Camera.main, inSolo && solo.Running);
            if (Time.time > killFeedUntil) killFeedText.text = "";

            // Morte
            bool alive = me.Alive.Value;
            if (alive) diedAt = -1f;
            else if (diedAt < 0) diedAt = Time.time;
            int wait = Mathf.Max(0, Mathf.CeilToInt(GameConfig.RespawnDelay - (Time.time - diedAt)));
            centerMsg.text = alive ? "" : inSolo ? "ELIMINATO" : $"ELIMINATO\nrientri tra {wait} s";

            // Armi
            var w = WeaponData.Get(wc.Current);
            UiFactory.SetButtonLabel(swapButton, "Cambia arma\n→ " + WeaponData.Get(wc.OtherWeapon).ShortName);
            swapButton.interactable = alive;
            deadLoadoutButton.gameObject.SetActive(!alive && !loadout.IsOpen);
            ammoText.text = !wc.Reloading ? $"{wc.Ammo} / {w.MagSize}"
                : wc.ShellByShell ? $"Ricarica {wc.Ammo} / {w.MagSize}"
                : $"Ricarica {Mathf.RoundToInt(wc.ReloadProgress * 100)}%";
            weaponText.text = w.Name + (w.Automatic ? " · automatico" : "") + (wc.DrawProgress < 1f ? " · estrai..." : "");
            aimHold.GetComponent<Image>().color = wc.Aiming ? new Color(1f, 0.55f, 0.1f, 0.8f) : new Color(0.1f, 0.1f, 0.1f, 0.65f);
            for (int i = 0; i < 2; i++)
            {
                var gt = (GrenadeType)i;
                UiFactory.SetButtonLabel(grenadeButtons[i], $"{GrenadeData.Get(gt).Name}\nx{wc.GrenadeCount(gt)}");
                grenadeButtons[i].interactable = wc.GrenadeCount(gt) > 0 && alive;
            }

            UpdateGrenadeAim(wc);
            wc.TriggerHeld = fireRight.IsHeld || fireLeft.IsHeld;
            wc.AimHeld = aimHold.IsHeld;

            recoil = Mathf.MoveTowards(recoil, 0, Time.deltaTime * 6f);
            muzzleFlash.color = Color.Lerp(muzzleFlash.color, Color.clear, Time.deltaTime * 20f);

            hitMarker.enabled = Time.time < hitMarkerUntil;
            skull.enabled = Time.time < skullUntil;
            if (skull.enabled)
            {
                float k = (skullUntil - Time.time) / 0.7f; // compare grande, poi si rimpicciolisce e svanisce
                skull.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.3f, Mathf.Clamp01((k - 0.8f) * 5f));
                skull.color = new Color(1f, 1f, 1f, Mathf.Clamp01(k * 2.5f));
            }

            // Mirino rosso solo quando punti qualcosa di colpibile: una persona (qualsiasi, compagni
            // compresi: riconoscerli tocca al giocatore), un bersaglio o un drone.
            var zone = BodyDetection.QueryDeviated(wc.RecoilOffset, Camera.main);
            bool shootable = zone == BodyZone.Body || zone == BodyZone.Head || AimingAtSoloTarget(w.Range);
            var chColor = shootable ? new Color(1f, 0.15f, 0.1f, 0.95f) : new Color(1, 1, 1, 0.9f);
            crosshair.Refresh(w, wc.CurrentSpread, wc.CurrentZoom, wc.AimAmount, recoil, chColor, Camera.main);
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
