using System;
using UnityEngine;

namespace ARGuns
{
    public enum SoloMode { None, Range, Drones }
    public enum RangeChallenge { Classic, Reflex, Precision, Free }
    public enum SoloDifficulty { Easy, Normal, Hard }
    public enum SoloSpace { Room, Medium, Open }
    public enum WaveReward { Heal, Grenades, Damage }

    /// <summary>Moltiplicatori della difficoltà delle ondate di droni.</summary>
    public struct SoloDifficultyData
    {
        public float Health, Damage, FireInterval, ShotSpeed;
        public int ExtraDrones;

        public static SoloDifficultyData Get(SoloDifficulty d) => d switch
        {
            SoloDifficulty.Easy => new SoloDifficultyData { Health = 0.8f, Damage = 0.6f, FireInterval = 1.4f, ShotSpeed = 0.8f, ExtraDrones = -1 },
            SoloDifficulty.Hard => new SoloDifficultyData { Health = 1.25f, Damage = 1.4f, FireInterval = 0.75f, ShotSpeed = 1.2f, ExtraDrones = 1 },
            _ => new SoloDifficultyData { Health = 1f, Damage = 1f, FireInterval = 1f, ShotSpeed = 1f, ExtraDrones = 0 },
        };
    }

    /// <summary>
    /// Modalità singleplayer per provare il gioco con un solo telefono. Avvia una partita "host" locale
    /// (nessuna rete, nessun marker) così armi, colpi, granate e HUD sono gli stessi del multiplayer.
    /// - Poligono: sfide Classica (60 s), Riflessi (10 bersagli, tempo di reazione), Precisione (lontani e piccoli)
    ///   e Prova libera (senza tempo). Bersagli normali, piccoli, mobili, corazzati e civili; combo; record e medaglie per arma.
    /// - Droni: ondate con droni normali, kamikaze, corazzati, cecchini e un boss ogni 5 ondate; premio tra le ondate;
    ///   tre difficoltà. Finisce quando vieni abbattuto.
    /// </summary>
    public class SoloGame : MonoBehaviour
    {
        public static SoloGame Instance { get; private set; }

        const float ClassicDuration = 60f, PrecisionDuration = 60f;
        const int ReflexTargets = 10;

        public SoloMode Mode { get; private set; }
        public RangeChallenge Challenge { get; private set; }
        public bool Running { get; private set; }
        public int Score { get; private set; }
        public int Combo { get; private set; }
        public float Multiplier => 1f + Mathf.Min(Combo, 10) * 0.1f;
        public int Wave { get; private set; }
        public int Shots { get; private set; }
        public int Hits { get; private set; }
        public float TimeLeft => Mathf.Max(0, endTime - Time.time);
        public int DronesLeft { get; private set; }
        public float Accuracy => Shots == 0 ? 0 : Hits / (float)Shots;
        public bool AwaitingReward { get; private set; }
        public float DamageMultiplier { get; private set; } = 1f;
        public int ReflexDone { get; private set; }
        public float ReflexAverage => reflexCount == 0 ? 0 : reflexTotal / reflexCount;

        // Impostazioni salvate sul telefono.
        public static SoloDifficulty Difficulty
        {
            get => (SoloDifficulty)PlayerPrefs.GetInt("ARGuns.SoloDifficulty", (int)SoloDifficulty.Normal);
            set { PlayerPrefs.SetInt("ARGuns.SoloDifficulty", (int)value); PlayerPrefs.Save(); }
        }
        public static SoloSpace Space
        {
            get => (SoloSpace)PlayerPrefs.GetInt("ARGuns.SoloSpace", (int)SoloSpace.Medium);
            set { PlayerPrefs.SetInt("ARGuns.SoloSpace", (int)value); PlayerPrefs.Save(); }
        }
        /// <summary>Scala delle distanze: stanza 0,65, normale 1, all'aperto 1,4.</summary>
        public static float DistScale => Space switch { SoloSpace.Room => 0.65f, SoloSpace.Open => 1.4f, _ => 1f };
        public static string SpaceName(SoloSpace s) => s switch { SoloSpace.Room => "Stanza", SoloSpace.Open => "All'aperto", _ => "Normale" };
        public static string DifficultyName(SoloDifficulty d) => d switch { SoloDifficulty.Easy => "Facile", SoloDifficulty.Hard => "Difficile", _ => "Normale" };
        public static string ChallengeName(RangeChallenge c) => c switch
        {
            RangeChallenge.Reflex => "Riflessi", RangeChallenge.Precision => "Precisione", RangeChallenge.Free => "Prova libera", _ => "Classica",
        };

        /// <summary>Fine partita: titolo e riepilogo.</summary>
        public event Action<string, string> Ended;
        /// <summary>Messaggio breve per l'HUD (es. civile colpito).</summary>
        public static event Action<string> Popup;

        float endTime, nextSpawn, nextWaveAt;
        int lastTick = -1;
        bool pendingStart;
        float pendingShotAt = -1f, lastHitAt = -10f;
        float reflexTotal; int reflexCount;
        RangeTarget reflexTarget;
        readonly int[] killsByWeapon = new int[WeaponData.Count];
        SoloDifficulty runDifficulty;
        bool damageBonusNextWave;

        void Awake() => Instance = this;

        void Start()
        {
            WeaponController.Instance.Fired += () =>
            {
                if (!Running) return;
                Shots++;
                pendingShotAt = Time.time; // se entro poco non arriva un colpo a segno, è un colpo mancato
            };
            NetworkBootstrap.Instance.Disconnected += StopMode;
        }

        // ------------------------------------------------------------------ Avvio

        public void StartRange(RangeChallenge c) { Challenge = c; StartMode(SoloMode.Range); }
        public void StartDrones(SoloDifficulty d) { Difficulty = d; StartMode(SoloMode.Drones); }

        public void StartMode(SoloMode mode)
        {
            var space = SharedSpace.Instance;
            if (!space.IsCalibrated) space.CalibrateHere();
            Mode = mode;
            if (!NetworkBootstrap.Instance.InSession) NetworkBootstrap.Instance.HostSolo();
            pendingStart = true; // aspetta che il giocatore locale sia creato
        }

        public void Restart()
        {
            ClearTargets();
            PlayerNet.ServerRestartMatch();
            pendingStart = true;
        }

        void BeginRound()
        {
            pendingStart = false;
            Running = true;
            Score = Shots = Hits = Combo = 0;
            Wave = 0;
            lastTick = -1;
            pendingShotAt = -1f;
            AwaitingReward = false;
            DamageMultiplier = 1f;
            damageBonusNextWave = false;
            reflexTotal = 0; reflexCount = 0; ReflexDone = 0; reflexTarget = null;
            Array.Clear(killsByWeapon, 0, killsByWeapon.Length);
            runDifficulty = Difficulty;
            ClearTargets();
            if (Mode == SoloMode.Range)
            {
                endTime = Challenge switch
                {
                    RangeChallenge.Classic => Time.time + ClassicDuration,
                    RangeChallenge.Precision => Time.time + PrecisionDuration,
                    _ => float.MaxValue,
                };
                nextSpawn = Time.time + 1f;
            }
            else
            {
                endTime = float.MaxValue;
                nextWaveAt = Time.time + 3f;
            }
        }

        public void StopMode()
        {
            Running = false;
            pendingStart = false;
            AwaitingReward = false;
            Mode = SoloMode.None;
            ClearTargets();
        }

        static void ClearTargets()
        {
            foreach (var t in SoloTarget.All.ToArray()) if (t) Destroy(t.gameObject);
            foreach (var s in FindObjectsByType<DroneShot>(FindObjectsSortMode.None)) Destroy(s.gameObject);
        }

        void Update()
        {
            if (Mode == SoloMode.None) return;
            var me = PlayerNet.Local;
            if (pendingStart && me && me.IsSpawned) BeginRound();
            if (!Running || !me) return;

            // Colpo mancato: azzera la combo.
            if (pendingShotAt > 0 && Time.time - pendingShotAt > 0.15f)
            {
                if (lastHitAt < pendingShotAt) Combo = 0;
                pendingShotAt = -1f;
            }

            if (Mode == SoloMode.Range) UpdateRange(me);
            else UpdateDrones(me);
        }

        /// <summary>Tic del conto alla rovescia quando cambia il secondo (ultimi 3 secondi).</summary>
        void CountdownTick(float remaining)
        {
            int sec = Mathf.CeilToInt(remaining);
            if (sec >= 1 && sec <= 3 && sec != lastTick) AudioFx.Play(SoundBank.UiCountdown, 0.7f);
            lastTick = sec;
        }

        // ------------------------------------------------------------------ Poligono

        void UpdateRange(PlayerNet me)
        {
            if (Challenge == RangeChallenge.Classic || Challenge == RangeChallenge.Precision)
            {
                if (Time.time >= endTime) { EndRange(); return; }
                CountdownTick(TimeLeft);
            }
            if (Challenge == RangeChallenge.Reflex) { UpdateReflex(me); return; }

            bool precision = Challenge == RangeChallenge.Precision;
            int maxTargets = precision ? 2 : 4;
            float every = precision ? 2f : 1.1f;
            int alive = 0;
            foreach (var t in SoloTarget.All) if (!t.Dead && t is RangeTarget rt && rt.Kind != RangeTargetKind.Civilian) alive++;
            if (alive >= maxTargets || Time.time < nextSpawn) return;
            nextSpawn = Time.time + every * UnityEngine.Random.Range(0.6f, 1.3f);

            float d = DistScale;
            if (precision)
            {
                Vector3 p = RandomAround(me, 7f * d, 13f * d, 80f);
                p.y = me.FloorY.Value + UnityEngine.Random.Range(0.8f, 2.0f);
                var t = RangeTarget.Spawn(p, RangeTargetKind.Small, 0.8f);
                t.Lifetime = 6f;
                return;
            }
            var kind = PickRangeKind();
            Vector3 pos = RandomAround(me, 2.5f * d, 6f * d, 100f);
            pos.y = me.FloorY.Value + UnityEngine.Random.Range(0.8f, 1.9f);
            var target = RangeTarget.Spawn(pos, kind);
            float progress = Challenge == RangeChallenge.Classic ? 1f - TimeLeft / ClassicDuration : 0.3f;
            target.Lifetime = Mathf.Lerp(4.5f, 2.5f, progress) * (kind == RangeTargetKind.Armored ? 1.4f : 1f); // più veloci verso la fine
            // Un civile ogni tanto compare accanto a un bersaglio vero.
            if (kind != RangeTargetKind.Civilian && UnityEngine.Random.value < 0.15f)
            {
                var c = RangeTarget.Spawn(pos + Quaternion.Euler(0, 90, 0) * (pos - me.SharedPos.Value).normalized * 0.7f, RangeTargetKind.Civilian);
                c.Lifetime = target.Lifetime;
            }
        }

        static RangeTargetKind PickRangeKind()
        {
            float r = UnityEngine.Random.value;
            if (r < 0.55f) return RangeTargetKind.Normal;
            if (r < 0.70f) return RangeTargetKind.Small;
            if (r < 0.83f) return RangeTargetKind.Moving;
            if (r < 0.93f) return RangeTargetKind.Armored;
            return RangeTargetKind.Civilian;
        }

        void UpdateReflex(PlayerNet me)
        {
            if (reflexTarget && !reflexTarget.Dead) return;
            if (ReflexDone >= ReflexTargets) { EndRange(); return; }
            if (nextSpawn < 0) { nextSpawn = Time.time + UnityEngine.Random.Range(0.6f, 1.5f); return; }
            if (Time.time < nextSpawn) return;
            nextSpawn = -1f;
            // Ovunque intorno a te: segui la freccia.
            Vector3 p = RandomAround(me, 2.5f * DistScale, 5f * DistScale, 180f);
            p.y = me.FloorY.Value + UnityEngine.Random.Range(0.9f, 1.8f);
            reflexTarget = RangeTarget.Spawn(p);
            reflexTarget.Lifetime = 999f;
        }

        public void OnTargetExpired(RangeTarget t) { }

        void EndRange()
        {
            if (Challenge == RangeChallenge.Free) return;
            var weapon = RecordWeapon();
            string key = $"ARGuns.Best.{Challenge}.{weapon}";
            string wname = WeaponData.Get(weapon).Name;
            if (Challenge == RangeChallenge.Reflex)
            {
                int ms = Mathf.RoundToInt(ReflexAverage * 1000f);
                int best = PlayerPrefs.GetInt(key, 0);
                bool record = best == 0 || ms < best;
                if (record) PlayerPrefs.SetInt(key, ms);
                string medal = MedalName(Challenge, ms);
                End("TEMPO MEDIO " + (ms / 1000f).ToString("0.00") + " s",
                    (medal != "" ? $"Medaglia: {medal}   ·   " : "") + $"Precisione: {Accuracy * 100:0}%\n" +
                    (record ? $"NUOVO RECORD con {wname}!" : $"Record con {wname}: {(best / 1000f):0.00} s"));
                return;
            }
            int bestScore = PlayerPrefs.GetInt(key, 0);
            bool rec = Score > bestScore;
            if (rec) PlayerPrefs.SetInt(key, Score);
            string m = MedalName(Challenge, Score);
            End("TEMPO SCADUTO", $"Punti: {Score}   Precisione: {Accuracy * 100:0}%" + (m != "" ? $"   Medaglia: {m}" : "") + "\n" +
                (rec ? $"NUOVO RECORD con {wname}!" : $"Record con {wname}: {bestScore}"));
        }

        WeaponType RecordWeapon()
        {
            int best = -1, bestKills = 0;
            for (int i = 0; i < killsByWeapon.Length; i++) if (killsByWeapon[i] > bestKills) { bestKills = killsByWeapon[i]; best = i; }
            return best >= 0 ? (WeaponType)best : Loadout.Active;
        }

        /// <summary>Medaglia: per Riflessi il valore è il tempo medio in ms (più basso è meglio), per le ondate l'ondata raggiunta.</summary>
        public static string MedalName(RangeChallenge c, int value)
        {
            int b, s, g;
            switch (c)
            {
                case RangeChallenge.Reflex:
                    if (value <= 0) return "";
                    return value <= 1000 ? "Oro" : value <= 1500 ? "Argento" : value <= 2200 ? "Bronzo" : "";
                case RangeChallenge.Precision: b = 1000; s = 2000; g = 3000; break;
                case RangeChallenge.Classic: b = 1500; s = 3000; g = 4500; break;
                default: return "";
            }
            return value >= g ? "Oro" : value >= s ? "Argento" : value >= b ? "Bronzo" : "";
        }

        public static string DronesMedal(int wave) => wave >= 15 ? "Oro" : wave >= 10 ? "Argento" : wave >= 5 ? "Bronzo" : "";

        /// <summary>Testo del record per il menu del singleplayer.</summary>
        public static string BestText(RangeChallenge c, WeaponType w)
        {
            int v = PlayerPrefs.GetInt($"ARGuns.Best.{c}.{w}", 0);
            if (c == RangeChallenge.Free || v == 0) return "";
            string medal = MedalName(c, v);
            string val = c == RangeChallenge.Reflex ? $"{v / 1000f:0.00} s" : v.ToString();
            return medal != "" ? $"{val} · {medal}" : val;
        }

        public static string BestDronesText(SoloDifficulty d)
        {
            int v = PlayerPrefs.GetInt($"ARGuns.Best.Drones.{d}", 0);
            if (v == 0) return "";
            string medal = DronesMedal(v);
            return $"ondata {v}" + (medal != "" ? $" · {medal}" : "");
        }

        // ------------------------------------------------------------------ Droni

        void UpdateDrones(PlayerNet me)
        {
            int alive = 0;
            foreach (var t in SoloTarget.All) if (t is Drone && !t.Dead) alive++;
            DronesLeft = alive;
            if (alive > 0 || AwaitingReward) return;

            if (nextWaveAt <= 0)
            {
                // Ondata finita: prima scegli il premio, poi 3 secondi di pausa.
                DamageMultiplier = 1f;
                if (Wave > 0) { AwaitingReward = true; return; }
                nextWaveAt = Time.time + 3f;
            }
            if (Time.time < nextWaveAt) { CountdownTick(nextWaveAt - Time.time); return; }
            nextWaveAt = 0;
            lastTick = -1;
            AudioFx.Play(SoundBank.UiGo, 0.8f);
            Wave++;
            DamageMultiplier = damageBonusNextWave ? 1.1f : 1f;
            damageBonusNextWave = false;
            SpawnWave(me);
        }

        void SpawnWave(PlayerNet me)
        {
            var diff = SoloDifficultyData.Get(runDifficulty);
            float d = DistScale;
            int count = 0;
            if (Wave % 5 == 0)
            {
                Vector3 p = RandomAround(me, 5f * d, 6f * d, 60f);
                p.y = me.FloorY.Value + 2.5f;
                Drone.Spawn(p, Wave, DroneKind.Boss, diff, d);
                count = 1 + Wave / 5 - 1 + Mathf.Max(0, diff.ExtraDrones);
                for (int i = 0; i < count; i++) SpawnDrone(me, DroneKind.Normal, diff, d);
                DronesLeft = count + 1;
                return;
            }
            count = Mathf.Max(1, 1 + Wave + diff.ExtraDrones);
            int snipers = 0;
            for (int i = 0; i < count; i++)
            {
                var kind = PickDroneKind();
                if (kind == DroneKind.Sniper && ++snipers > 2) kind = DroneKind.Normal;
                SpawnDrone(me, kind, diff, d);
            }
            DronesLeft = count;
        }

        void SpawnDrone(PlayerNet me, DroneKind kind, SoloDifficultyData diff, float d)
        {
            Vector3 p = kind == DroneKind.Sniper ? RandomAround(me, 6f * d, 8f * d, 180f) : RandomAround(me, 4f * d, 7f * d, 180f);
            p.y = me.FloorY.Value + 2f;
            Drone.Spawn(p, Wave, kind, diff, d);
        }

        DroneKind PickDroneKind()
        {
            float wN = 1f, wK = Wave >= 2 ? 0.35f : 0f, wA = Wave >= 3 ? 0.3f : 0f, wS = Wave >= 4 ? 0.25f : 0f;
            float r = UnityEngine.Random.value * (wN + wK + wA + wS);
            if ((r -= wN) < 0) return DroneKind.Normal;
            if ((r -= wK) < 0) return DroneKind.Kamikaze;
            if ((r -= wA) < 0) return DroneKind.Armored;
            return DroneKind.Sniper;
        }

        /// <summary>Premio scelto tra un'ondata e l'altra.</summary>
        public void ChooseReward(WaveReward r)
        {
            if (!AwaitingReward) return;
            var me = PlayerNet.Local;
            switch (r)
            {
                case WaveReward.Heal: me?.ServerHealFull(); break;
                case WaveReward.Grenades:
                    me?.ServerGiveGrenades(1);
                    WeaponController.Instance.AddGrenades(1);
                    break;
                case WaveReward.Damage: damageBonusNextWave = true; break;
            }
            AudioFx.Play(SoundBank.UiGo, 0.6f);
            AwaitingReward = false;
            nextWaveAt = Time.time + 3f;
        }

        /// <summary>Il giocatore è stato abbattuto (solo modalità droni).</summary>
        public void OnPlayerDied()
        {
            if (Mode != SoloMode.Drones || !Running) return;
            string key = $"ARGuns.Best.Drones.{runDifficulty}";
            int best = PlayerPrefs.GetInt(key, 0);
            bool record = Wave > best;
            if (record) PlayerPrefs.SetInt(key, Wave);
            string medal = DronesMedal(Wave);
            End("ABBATTUTO", $"Ondata raggiunta: {Wave} ({DifficultyName(runDifficulty)})   Punti: {Score}" + (medal != "" ? $"   Medaglia: {medal}" : "") + "\n" +
                (record ? "NUOVO RECORD!" : $"Record: ondata {best}"));
        }

        // ------------------------------------------------------------------ Comune

        /// <summary>Un colpo (o un'esplosione) ha preso un bersaglio. Chiamato dal server.</summary>
        public void OnTargetHit(SoloTarget t, bool crit, bool killed, bool fromShot)
        {
            if (!Running) return;
            if (fromShot) { Hits++; lastHitAt = Time.time; }
            if (t is RangeTarget rt && rt.Kind == RangeTargetKind.Civilian)
            {
                Combo = 0;
                Score = Mathf.Max(0, Score + rt.Points(crit));
                Popup?.Invoke("CIVILE COLPITO  −150");
                return;
            }
            if (!killed) return;
            killsByWeapon[(int)WeaponController.Instance.Current]++;
            int basePts;
            if (t is RangeTarget r)
            {
                basePts = r.Points(crit);
                if (Challenge == RangeChallenge.Precision)
                {
                    var me = PlayerNet.Local;
                    float dist = me ? Vector3.Distance(me.SharedPos.Value, r.SharedPos) : 0f;
                    basePts = (crit ? 200 : 100) + Mathf.RoundToInt(dist * 10f);
                }
                if (Challenge == RangeChallenge.Reflex && r == reflexTarget)
                {
                    reflexTotal += r.Age;
                    reflexCount++;
                    ReflexDone++;
                }
            }
            else if (t is Drone d)
                basePts = (d.Kind switch { DroneKind.Kamikaze => 120, DroneKind.Armored => 200, DroneKind.Sniper => 200, DroneKind.Boss => 1000, _ => 100 }) + Wave * 10;
            else basePts = 50;
            Combo++;
            Score += Mathf.RoundToInt(basePts * Multiplier);
        }

        /// <summary>Riga di stato per l'HUD.</summary>
        public string StatusLine
        {
            get
            {
                if (!Running) return "";
                string combo = Combo >= 2 ? $"   ·   combo x{Multiplier:0.0}" : "";
                if (Mode == SoloMode.Range)
                    return Challenge switch
                    {
                        RangeChallenge.Classic => $"Classica · {Mathf.CeilToInt(TimeLeft)} s · {Score} punti{combo}",
                        RangeChallenge.Precision => $"Precisione · {Mathf.CeilToInt(TimeLeft)} s · {Score} punti{combo}",
                        RangeChallenge.Reflex => $"Riflessi · {ReflexDone}/{ReflexTargets}" + (reflexCount > 0 ? $" · media {ReflexAverage:0.00} s" : ""),
                        _ => $"Prova libera · colpi {Hits}/{Shots} · precisione {Accuracy * 100:0}% · {Score} punti{combo}   (Menu > Esci per finire)",
                    };
                if (AwaitingReward) return $"Ondata {Wave} superata! Scegli un premio";
                string bonus = DamageMultiplier > 1f ? " · danno +10%" : "";
                return DronesLeft > 0 ? $"Ondata {Wave} · droni rimasti {DronesLeft} · {Score} punti{bonus}{combo}" : $"Ondata {Wave + 1} in arrivo...";
            }
        }

        void End(string title, string summary)
        {
            Running = false;
            AwaitingReward = false;
            ClearTargets();
            Ended?.Invoke(title, summary);
        }

        static Vector3 RandomAround(PlayerNet me, float minDist, float maxDist, float halfAngle)
        {
            Vector3 fwd = me.SharedRot.Value * Vector3.forward;
            fwd.y = 0;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            float a = UnityEngine.Random.Range(-halfAngle, halfAngle);
            Vector3 dir = Quaternion.Euler(0, a, 0) * fwd.normalized;
            return me.SharedPos.Value + dir * UnityEngine.Random.Range(minDist, maxDist);
        }
    }
}
