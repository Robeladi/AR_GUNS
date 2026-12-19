using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ARGuns
{
    public enum MatchOutcome : byte { Draw = 0, PlayerWon = 1, TeamWon = 2 }

    /// <summary>
    /// Un giocatore in rete. Il proprietario invia la posa del telefono (spazio condiviso);
    /// il server (il telefono che ospita) calcola colpi, danni, morti e respawn.
    /// </summary>
    public class PlayerNet : NetworkBehaviour
    {
        public static readonly List<PlayerNet> All = new();
        public static PlayerNet Local { get; private set; }

        // Eventi lato client per HUD ed effetti.
        public static event Action<bool, bool> LocalHitConfirmed;           // headshot, kill
        public static event Action<float> LocalFlashed;                     // intensità 0..1
        public static event Action<string> KillFeed;
        public static event Action<MatchOutcome, ulong> MatchOver;          // esito + id client o squadra vincitrice
        public static event Action MatchRestarted;
        public static event Action<Vector3, Vector3, ulong, WeaponType, bool> ShotFx; // origine, fine (spazio condiviso), tiratore, arma, colpito
        public static event Action<GrenadeType, Vector3, Vector3, float, ulong> GrenadeThrown; // tipo, origine, velocità, pavimento, lanciatore

        public NetworkVariable<Vector3> SharedPos =
            new(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<Quaternion> SharedRot =
            new(Quaternion.identity, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<float> FloorY =
            new(-1.4f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<bool> Calibrated =
            new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public NetworkVariable<int> Health = new(GameConfig.MaxHealth);
        public NetworkVariable<bool> Alive = new(true);
        public NetworkVariable<int> Kills = new(0);
        public NetworkVariable<int> Deaths = new(0);
        public NetworkVariable<byte> Team = new(MatchRules.NoTeam);

        // Stato della partita: lo porta solo il giocatore dell'host.
        public NetworkVariable<byte> ModeNv = new((byte)MatchMode.Duel);
        public NetworkVariable<double> ShieldEnd = new(0); // ora del server a cui finisce lo scudo di rinascita
        public NetworkVariable<double> MatchEnd = new(0); // ora del server a cui scade il tempo (0 = non partito)

        /// <summary>Il giocatore dell'host, che porta modalità e timer.</summary>
        public static PlayerNet HostPlayer
        {
            get
            {
                foreach (var p in All) if (p.OwnerClientId == NetworkManager.ServerClientId) return p;
                return null;
            }
        }

        public static MatchMode CurrentMode => HostPlayer ? (MatchMode)HostPlayer.ModeNv.Value : MatchMode.Duel;
        public static bool TeamsMode => MatchRules.IsTeams(CurrentMode);

        /// <summary>Secondi rimasti; negativo se il timer non è ancora partito.</summary>
        public static float TimeLeft
        {
            get
            {
                var h = HostPlayer;
                var nm = NetworkManager.Singleton;
                if (!h || nm == null || h.MatchEnd.Value <= 0) return -1f;
                return Mathf.Max(0f, (float)(h.MatchEnd.Value - nm.ServerTime.Time));
            }
        }

        public bool IsTeammateOf(PlayerNet other) =>
            other && other != this && TeamsMode && Team.Value != MatchRules.NoTeam && Team.Value == other.Team.Value;

        /// <summary>Punteggio che conta per la vittoria: le eliminazioni del giocatore, o la somma della squadra.</summary>
        public static int TeamScore(int team)
        {
            int sum = 0;
            foreach (var p in All) if (p.Team.Value == team) sum += p.Kills.Value;
            return sum;
        }

        public int WinScore => TeamsMode ? TeamScore(Team.Value) : Kills.Value;

        public string DisplayName => OwnerClientId == NetworkManager.ServerClientId ? "Host" : $"Giocatore {OwnerClientId}";

        // --- Stato solo server ---
        static bool serverMatchOver;
        float spawnProtectedUntil;
        float lastDamagedAt, regenCarry;
        readonly float[] lastShotTime = InitShotTimes();
        static float[] InitShotTimes() { var a = new float[WeaponData.Count]; for (int i = 0; i < a.Length; i++) a[i] = -99; return a; }
        readonly int[] grenadesLeft = new int[2];

        RemotePlayerMarker marker;

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            if (IsOwner) Local = this;
            if (IsServer)
            {
                if (NetworkManager.ConnectedClientsIds.Count <= 1) serverMatchOver = false;
                ResetLoadout();
                ServerGrantShield(); // scudo anche appena entri in partita
                ServerOnPlayerJoined();
            }
            if (!IsOwner) marker = RemotePlayerMarker.Create(this);
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            if (Local == this) Local = null;
            if (marker) Destroy(marker.gameObject);
        }

        void Update()
        {
            if (IsServer && IsSpawned && OwnerClientId == NetworkManager.ServerClientId) ServerCheckTimer();
            if (IsServer && IsSpawned) ServerRegen();
            if (!IsOwner || !IsSpawned) return;
            var space = SharedSpace.Instance;
            var cam = Camera.main;
            if (space == null || cam == null) return;
            if (Calibrated.Value != space.IsCalibrated) Calibrated.Value = space.IsCalibrated;
            if (!space.IsCalibrated) return;
            SharedPos.Value = space.WorldToSharedPoint(cam.transform.position);
            SharedRot.Value = space.WorldToSharedRot(cam.transform.rotation);
            if (Mathf.Abs(FloorY.Value - space.FloorY) > 0.05f) FloorY.Value = space.FloorY;
        }

        public PlayerHitShape HitShape => PlayerHitShape.FromPhone(SharedPos.Value, SharedRot.Value, FloorY.Value);

        // ------------------------------------------------------------------ Sparo

        /// <summary>
        /// Colpo. Con il riconoscimento del corpo attivo (zone != Unavailable) il colpo è valido solo se il
        /// telefono di chi spara ha visto una persona sotto il mirino; la posizione AR serve solo a capire
        /// quale avversario è (quello più vicino alla direzione di tiro). Senza riconoscimento si usano le hitbox.
        /// </summary>
        [Rpc(SendTo.Server)]
        public void ShootRpc(byte weapon, Vector3 origin, Vector3 dir, byte zone, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (!Alive.Value || serverMatchOver || weapon >= WeaponData.Count) return;
            var w = WeaponData.Get((WeaponType)weapon);

            // Controllo leggero della cadenza di fuoco (tollera il jitter di rete).
            if (Time.time - lastShotTime[weapon] < w.FireInterval * 0.75f) return;
            lastShotTime[weapon] = Time.time;

            dir = dir.normalized;
            PlayerNet best = null;
            float bestAlong = float.MaxValue;
            bool bestHead = false;
            var bodyZone = (BodyZone)zone;

            if (bodyZone == BodyZone.Unavailable)
                FindGeometricHit(origin, dir, w.Range, out best, out bestAlong, out bestHead);
            else if (bodyZone != BodyZone.None)
            {
                best = FindTargetByDirection(origin, dir, w.Range, out bestAlong);
                bestHead = bodyZone == BodyZone.Head;
            }

            // Bersagli virtuali (singleplayer): test geometrico, indipendente dal riconoscimento del corpo.
            var solo = SoloTarget.RaycastAll(origin, dir, w.Range, out float soloDist, out bool soloCrit);
            if (solo && (best == null || soloDist < bestAlong))
            {
                ShotFxRpc(origin, origin + dir * soloDist, weapon, true);
                float bonus = SoloGame.Instance ? SoloGame.Instance.DamageMultiplier : 1f; // premio "danno +10%" delle ondate
                bool soloKilled = solo.ApplyDamage(Mathf.RoundToInt(w.Damage * (soloCrit ? w.HeadMultiplier : 1f) * w.DamageFactorAt(soloDist) * bonus), soloCrit);
                SoloGame.Instance?.OnTargetHit(solo, soloCrit, soloKilled, true);
                HitConfirmRpc(soloCrit, soloKilled, RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));
                return;
            }

            Vector3 end = origin + dir * (best ? bestAlong : w.Range);
            ShotFxRpc(origin, end, weapon, best != null);

            if (best == null) return;
            float dmgF = w.Damage * (bestHead ? w.HeadMultiplier : 1f);
            dmgF *= w.DamageFactorAt(bestAlong);
            bool killed = best.ServerApplyDamage(Mathf.RoundToInt(dmgF), this, w.Name, bestHead);
            if (best.IsProtected) return;
            HitConfirmRpc(bestHead, killed, RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));
        }


        /// <summary>Avversario più vicino alla linea di tiro, entro un cono largo (tollera errori di calibrazione).</summary>
        PlayerNet FindTargetByDirection(Vector3 origin, Vector3 dir, float range, out float distance)
        {
            PlayerNet best = null;
            float bestAngle = GameConfig.IdentifyMaxAngle;
            distance = 0;
            foreach (var p in All)
            {
                if (p == this || !p.Alive.Value || !p.Calibrated.Value) continue;
                Vector3 to = p.HitShape.Center - origin;
                float d = to.magnitude;
                if (d > range || d < 0.01f) continue;
                float angle = Vector3.Angle(dir, to);
                if (angle < bestAngle)
                {
                    bestAngle = angle;
                    best = p;
                    distance = d;
                }
            }
            return best;
        }

        /// <summary>Ripiego senza riconoscimento del corpo: intersezione del raggio con le hitbox.</summary>
        void FindGeometricHit(Vector3 origin, Vector3 dir, float range, out PlayerNet best, out float bestAlong, out bool bestHead)
        {
            best = null;
            bestAlong = float.MaxValue;
            bestHead = false;
            foreach (var p in All)
            {
                if (p == this || !p.Alive.Value || !p.Calibrated.Value) continue;
                var shape = p.HitShape;
                float headDist = HitGeometry.RaySegmentDistance(origin, dir, range, shape.Head, shape.Head, out float headAlong);
                float bodyDist = HitGeometry.RaySegmentDistance(origin, dir, range, shape.BodyTop, shape.BodyBottom, out float bodyAlong);
                bool head = headDist <= GameConfig.HeadRadius + GameConfig.AimTolerance;
                bool body = bodyDist <= GameConfig.BodyRadius + GameConfig.AimTolerance;
                if (!head && !body) continue;
                float along = head ? headAlong : bodyAlong;
                if (along < bestAlong)
                {
                    bestAlong = along;
                    best = p;
                    bestHead = head;
                }
            }
        }

        [Rpc(SendTo.Everyone)]
        void ShotFxRpc(Vector3 origin, Vector3 end, byte weapon, bool hit) => ShotFx?.Invoke(origin, end, OwnerClientId, (WeaponType)weapon, hit);

        [Rpc(SendTo.SpecifiedInParams)]
        void HitConfirmRpc(bool head, bool kill, RpcParams rpcParams) => LocalHitConfirmed?.Invoke(head, kill);

        // ------------------------------------------------------------------ Granate

        [Rpc(SendTo.Server)]
        public void ThrowGrenadeRpc(byte type, Vector3 origin, Vector3 velocity, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (!Alive.Value || serverMatchOver || type > 1) return;
            if (grenadesLeft[type] <= 0) return;
            grenadesLeft[type]--;
            if (velocity.magnitude > GrenadeData.ThrowSpeed * 1.5f) velocity = velocity.normalized * GrenadeData.ThrowSpeed;

            float floor = FloorY.Value;
            GrenadeThrownRpc(type, origin, velocity, floor);
            StartCoroutine(DetonateLater((GrenadeType)type, origin, velocity, floor));
        }

        [Rpc(SendTo.Everyone)]
        void GrenadeThrownRpc(byte type, Vector3 origin, Vector3 velocity, float floorY) =>
            GrenadeThrown?.Invoke((GrenadeType)type, origin, velocity, floorY, OwnerClientId);

        IEnumerator DetonateLater(GrenadeType type, Vector3 origin, Vector3 velocity, float floorY)
        {
            var g = GrenadeData.Get(type);
            yield return new WaitForSeconds(g.Fuse);
            Vector3 pos = GrenadeBallistics.PositionAt(origin, velocity, floorY, g.Fuse);

            foreach (var t in SoloTarget.All.ToArray())
            {
                if (!t || t.Dead) continue;
                float d = Vector3.Distance(pos, t.SharedPos);
                if (d >= g.Radius) continue;
                if (type == GrenadeType.Explosive)
                {
                    bool killed = t.ApplyDamage(Mathf.RoundToInt(g.MaxDamage * (1f - d / g.Radius)), false);
                    SoloGame.Instance?.OnTargetHit(t, false, killed, false);
                }
                else t.OnFlashed(Mathf.Sqrt(1f - d / g.Radius));
            }

            foreach (var p in All.ToArray())
            {
                if (!p.Alive.Value || !p.Calibrated.Value) continue;
                var shape = p.HitShape;
                if (type == GrenadeType.Explosive)
                {
                    float d = Mathf.Min(HitGeometry.PointSegmentDistance(pos, shape.BodyTop, shape.BodyBottom),
                                        Vector3.Distance(pos, shape.Head));
                    if (d >= g.Radius) continue;
                    int dmg = Mathf.RoundToInt(g.MaxDamage * (1f - d / g.Radius));
                    if (dmg > 0) p.ServerApplyDamage(dmg, this, g.Name, false);
                }
                else
                {
                    float d = Vector3.Distance(pos, p.SharedPos.Value);
                    if (d >= g.Radius) continue;
                    Vector3 toGrenade = (pos - p.SharedPos.Value).normalized;
                    float facing = Vector3.Dot(p.SharedRot.Value * Vector3.forward, toGrenade);
                    float facingFactor = facing > 0 ? Mathf.Lerp(0.5f, 1f, facing) : 0.25f;
                    float intensity = Mathf.Sqrt(1f - d / g.Radius) * facingFactor;
                    p.FlashedRpc(intensity, RpcTarget.Single(p.OwnerClientId, RpcTargetUse.Temp));
                }
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void FlashedRpc(float intensity, RpcParams rpcParams) => LocalFlashed?.Invoke(intensity);

        // ------------------------------------------------------------------ Danno / morte / respawn (server)

        bool IsProtected => Time.time < spawnProtectedUntil;

        /// <summary>La vita si rigenera da sola dopo GameConfig.RegenDelay secondi senza essere colpiti.</summary>
        void ServerRegen()
        {
            if (!Alive.Value || serverMatchOver || Health.Value >= GameConfig.MaxHealth) { regenCarry = 0; return; }
            if (Time.time - lastDamagedAt < GameConfig.RegenDelay) return;
            regenCarry += GameConfig.RegenPerSecond * Time.deltaTime;
            int add = Mathf.FloorToInt(regenCarry);
            if (add <= 0) return;
            regenCarry -= add;
            Health.Value = Mathf.Min(GameConfig.MaxHealth, Health.Value + add);
        }

        /// <summary>Danno dall'ambiente (droni del singleplayer).</summary>
        public void ServerEnvironmentDamage(int amount, string cause)
        {
            if (IsServer) ServerApplyDamage(amount, null, cause, false);
        }

        /// <returns>true se il colpo ha ucciso il giocatore.</returns>
        bool ServerApplyDamage(int amount, PlayerNet attacker, string cause, bool headshot)
        {
            if (!IsServer || !Alive.Value || serverMatchOver || IsProtected) return false;
            Health.Value = Mathf.Max(0, Health.Value - amount);
            lastDamagedAt = Time.time;
            regenCarry = 0;
            if (Health.Value > 0) return false;

            Alive.Value = false;
            Deaths.Value++;
            bool suicide = attacker == this || attacker == null;
            bool teamKill = !suicide && attacker.IsTeammateOf(this);
            if (teamKill) attacker.Kills.Value--;           // fuoco amico: -1 alla squadra
            else if (!suicide) attacker.Kills.Value++;
            string msg = attacker == null ? $"{DisplayName} è stato abbattuto ({cause})"
                : suicide ? $"{DisplayName} si è eliminato ({cause})"
                : teamKill ? $"FUOCO AMICO: {attacker.DisplayName} ha eliminato il compagno {DisplayName} (-1)"
                : $"{attacker.DisplayName} ha eliminato {DisplayName} ({cause}{(headshot ? ", colpo alla testa" : "")})";
            KillFeedRpc(msg);

            var soloGame = SoloGame.Instance;
            if (soloGame && soloGame.Mode == SoloMode.Drones)
            {
                soloGame.OnPlayerDied(); // nel singleplayer con i droni si ricomincia dall'inizio
                return true;
            }
            if (!suicide && !teamKill && attacker.WinScore >= GameConfig.KillsToWin)
            {
                if (TeamsMode) ServerEndMatch(MatchOutcome.TeamWon, attacker.Team.Value);
                else ServerEndMatch(MatchOutcome.PlayerWon, attacker.OwnerClientId);
            }
            else StartCoroutine(RespawnLater());
            return true;
        }

        IEnumerator RespawnLater()
        {
            yield return new WaitForSeconds(GameConfig.RespawnDelay);
            if (serverMatchOver) yield break;
            ServerRespawn();
        }

        /// <summary>Singleplayer: premio "vita piena" tra le ondate.</summary>
        public void ServerHealFull()
        {
            if (IsServer && Alive.Value) Health.Value = GameConfig.MaxHealth;
        }

        /// <summary>Singleplayer: premio "granate" tra le ondate (+n di ogni tipo).</summary>
        public void ServerGiveGrenades(int n)
        {
            if (!IsServer) return;
            for (int i = 0; i < grenadesLeft.Length; i++) grenadesLeft[i] += n;
        }

        void ServerRespawn()
        {
            Health.Value = GameConfig.MaxHealth;
            Alive.Value = true;
            ServerGrantShield();
            ResetLoadout();
        }

        void ServerGrantShield()
        {
            spawnProtectedUntil = Time.time + GameConfig.SpawnProtection;
            ShieldEnd.Value = NetworkManager.ServerTime.Time + GameConfig.SpawnProtection;
        }

        /// <summary>Secondi di scudo rimasti (0 = nessuno scudo). Valido su tutti i telefoni.</summary>
        public float ShieldLeft => IsSpawned && Alive.Value ? Mathf.Max(0f, (float)(ShieldEnd.Value - NetworkManager.ServerTime.Time)) : 0f;

        void ResetLoadout()
        {
            for (int i = 0; i < grenadesLeft.Length; i++) grenadesLeft[i] = GrenadeData.Catalog[i].PerLife;
        }

        [Rpc(SendTo.Everyone)]
        void KillFeedRpc(string msg) => KillFeed?.Invoke(msg);

        [Rpc(SendTo.Everyone)]
        void MatchOverRpc(byte outcome, ulong winner) => MatchOver?.Invoke((MatchOutcome)outcome, winner);

        // ------------------------------------------------------------------ Modalità, squadre e timer (server)

        void ServerOnPlayerJoined()
        {
            var net = NetworkBootstrap.Instance;
            var mode = net && !net.Solo ? net.SelectedMode : MatchMode.Duel;
            var host = OwnerClientId == NetworkManager.ServerClientId ? this : HostPlayer;
            if (host == this) { ModeNv.Value = (byte)mode; MatchEnd.Value = 0; }

            // Squadra: quella con meno giocatori (a parità i Blu).
            if (MatchRules.IsTeams(mode))
            {
                int blue = 0, red = 0;
                foreach (var p in All)
                {
                    if (p == this) continue;
                    if (p.Team.Value == 0) blue++; else if (p.Team.Value == 1) red++;
                }
                Team.Value = (byte)(red < blue ? 1 : 0);
            }
            else Team.Value = MatchRules.NoTeam;

            // Il tempo parte quando c'è almeno un avversario.
            if (host && host.MatchEnd.Value <= 0 && All.Count >= 2)
                host.MatchEnd.Value = NetworkManager.ServerTime.Time + MatchRules.MatchDuration;
        }

        /// <summary>Passa all'altra squadra, se non è piena.</summary>
        [Rpc(SendTo.Server)]
        public void ChangeTeamRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || !TeamsMode || serverMatchOver) return;
            int target = Team.Value == 0 ? 1 : 0;
            int count = 0;
            foreach (var p in All) if (p.Team.Value == target) count++;
            if (count >= MatchRules.TeamSize(CurrentMode)) return;
            Team.Value = (byte)target;
            KillFeedRpc($"{DisplayName} passa ai {MatchRules.TeamName(target)}");
        }

        void ServerCheckTimer()
        {
            if (serverMatchOver || MatchEnd.Value <= 0 || NetworkManager.ServerTime.Time < MatchEnd.Value) return;
            if (TeamsMode)
            {
                int blue = TeamScore(0), red = TeamScore(1);
                if (blue == red) ServerEndMatch(MatchOutcome.Draw, 0);
                else ServerEndMatch(MatchOutcome.TeamWon, blue > red ? 0UL : 1UL);
            }
            else
            {
                PlayerNet best = null;
                bool tie = false;
                foreach (var p in All)
                {
                    if (best == null || p.Kills.Value > best.Kills.Value) { best = p; tie = false; }
                    else if (p.Kills.Value == best.Kills.Value) tie = true;
                }
                if (best == null || tie) ServerEndMatch(MatchOutcome.Draw, 0);
                else ServerEndMatch(MatchOutcome.PlayerWon, best.OwnerClientId);
            }
        }

        void ServerEndMatch(MatchOutcome outcome, ulong winner)
        {
            serverMatchOver = true;
            MatchOverRpc((byte)outcome, winner);
        }

        /// <summary>Solo l'host può avviare la rivincita.</summary>
        public static void ServerRestartMatch()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            serverMatchOver = false;
            foreach (var p in All)
            {
                p.StopAllCoroutines();
                p.Kills.Value = 0;
                p.Deaths.Value = 0;
                p.ServerRespawn();
            }
            var host = HostPlayer;
            if (host) host.MatchEnd.Value = All.Count >= 2 ? nm.ServerTime.Time + MatchRules.MatchDuration : 0;
            if (All.Count > 0) All[0].MatchRestartedRpc();
        }

        [Rpc(SendTo.Everyone)]
        void MatchRestartedRpc() => MatchRestarted?.Invoke();
    }
}
