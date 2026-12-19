using System;
using UnityEngine;

namespace ARGuns
{
    public enum SoloMode { None, Range, Drones }

    /// <summary>
    /// Modalità singleplayer per provare il gioco con un solo telefono. Avvia una partita "host" locale
    /// (nessuna rete, nessun marker) così armi, colpi, granate e HUD sono gli stessi del multiplayer.
    /// - Poligono: 60 secondi, sagome che compaiono nella stanza; punti, precisione e record.
    /// - Droni: ondate sempre più numerose e aggressive; finisce quando vieni abbattuto.
    /// </summary>
    public class SoloGame : MonoBehaviour
    {
        public static SoloGame Instance { get; private set; }

        public const float RangeDuration = 60f;
        const int RangeMaxTargets = 4;
        const float RangeSpawnEvery = 1.1f;

        public SoloMode Mode { get; private set; }
        public bool Running { get; private set; }
        public int Score { get; private set; }
        public int Wave { get; private set; }
        public int Shots { get; private set; }
        public int Hits { get; private set; }
        public float TimeLeft => Mathf.Max(0, endTime - Time.time);
        public int DronesLeft { get; private set; }
        public float Accuracy => Shots == 0 ? 0 : Hits / (float)Shots;

        /// <summary>Fine partita: titolo e riepilogo.</summary>
        public event Action<string, string> Ended;

        float endTime, nextSpawn, nextWaveAt;
        int lastTick = -1;

        /// <summary>Tic del conto alla rovescia quando cambia il secondo (ultimi 3 secondi).</summary>
        void CountdownTick(float remaining)
        {
            int sec = Mathf.CeilToInt(remaining);
            if (sec >= 1 && sec <= 3 && sec != lastTick) AudioFx.Play(SoundBank.UiCountdown, 0.7f);
            lastTick = sec;
        }
        bool pendingStart;

        void Awake() => Instance = this;

        void Start()
        {
            WeaponController.Instance.Fired += () => { if (Running) Shots++; };
            NetworkBootstrap.Instance.Disconnected += StopMode;
        }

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
            Score = Shots = Hits = 0;
            Wave = 0;
            lastTick = -1;
            ClearTargets();
            if (Mode == SoloMode.Range)
            {
                endTime = Time.time + RangeDuration;
                nextSpawn = Time.time + 1f;
            }
            else
            {
                endTime = float.MaxValue;
                nextWaveAt = Time.time + 2f;
            }
        }

        public void StopMode()
        {
            Running = false;
            pendingStart = false;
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

            if (Mode == SoloMode.Range) UpdateRange(me);
            else UpdateDrones(me);
        }

        // ------------------------------------------------------------------ Poligono

        void UpdateRange(PlayerNet me)
        {
            if (Time.time >= endTime)
            {
                End("TEMPO SCADUTO", RangeSummary());
                return;
            }
            CountdownTick(TimeLeft);
            int alive = 0;
            foreach (var t in SoloTarget.All) if (!t.Dead) alive++;
            if (alive < RangeMaxTargets && Time.time >= nextSpawn)
            {
                nextSpawn = Time.time + RangeSpawnEvery * UnityEngine.Random.Range(0.6f, 1.3f);
                Vector3 p = RandomAround(me, 2.5f, 6f, 70f);
                p.y = me.FloorY.Value + UnityEngine.Random.Range(0.8f, 1.9f);
                var t = RangeTarget.Spawn(p);
                t.Lifetime = Mathf.Lerp(4.5f, 2.5f, 1f - TimeLeft / RangeDuration); // più veloci verso la fine
            }
        }

        string RangeSummary()
        {
            int best = PlayerPrefs.GetInt("ARGuns.RangeBest", 0);
            bool record = Score > best;
            if (record) PlayerPrefs.SetInt("ARGuns.RangeBest", Score);
            return $"Punti: {Score}   Precisione: {Accuracy * 100:0}%\n" + (record ? "NUOVO RECORD!" : $"Record: {best}");
        }

        public void OnTargetExpired(RangeTarget t) { }

        // ------------------------------------------------------------------ Droni

        void UpdateDrones(PlayerNet me)
        {
            int alive = 0;
            foreach (var t in SoloTarget.All) if (t is Drone && !t.Dead) alive++;
            DronesLeft = alive;
            if (alive > 0) return;

            if (nextWaveAt <= 0) nextWaveAt = Time.time + 3f; // pausa tra le ondate
            if (Time.time < nextWaveAt) { CountdownTick(nextWaveAt - Time.time); return; }
            nextWaveAt = 0;
            lastTick = -1;
            AudioFx.Play(SoundBank.UiGo, 0.8f);
            Wave++;
            int count = 1 + Wave;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = RandomAround(me, 4f, 7f, 180f);
                p.y = me.FloorY.Value + 2f;
                Drone.Spawn(p, Wave);
            }
            DronesLeft = count;
        }

        /// <summary>Il giocatore è stato abbattuto (solo modalità droni).</summary>
        public void OnPlayerDied()
        {
            if (Mode != SoloMode.Drones || !Running) return;
            int best = PlayerPrefs.GetInt("ARGuns.DronesBest", 0);
            bool record = Wave > best;
            if (record) PlayerPrefs.SetInt("ARGuns.DronesBest", Wave);
            End("ABBATTUTO", $"Ondata raggiunta: {Wave}   Punti: {Score}\n" + (record ? "NUOVO RECORD!" : $"Record: ondata {best}"));
        }

        // ------------------------------------------------------------------ Comune

        /// <summary>Un colpo (o un'esplosione) ha preso un bersaglio. Chiamato dal server.</summary>
        public void OnTargetHit(SoloTarget t, bool crit, bool killed, bool fromShot)
        {
            if (!Running) return;
            if (fromShot) Hits++;
            if (!killed) return;
            if (t is RangeTarget) Score += crit ? 100 : 50;
            else if (t is Drone) Score += 100 + Wave * 10;
        }

        void End(string title, string summary)
        {
            Running = false;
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
