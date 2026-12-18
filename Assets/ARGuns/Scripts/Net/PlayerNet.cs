using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ARGuns
{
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
        public static event Action<ulong> MatchOver;                        // id client vincitore
        public static event Action MatchRestarted;
        public static event Action<Vector3, Vector3, ulong, WeaponType> ShotFx; // origine, fine (spazio condiviso), tiratore, arma
        public static event Action<GrenadeType, Vector3, Vector3, ulong> GrenadeThrown;

        public NetworkVariable<Vector3> SharedPos =
            new(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<Quaternion> SharedRot =
            new(Quaternion.identity, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public NetworkVariable<bool> Calibrated =
            new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public NetworkVariable<int> Health = new(GameConfig.MaxHealth);
        public NetworkVariable<bool> Alive = new(true);
        public NetworkVariable<int> Kills = new(0);
        public NetworkVariable<int> Deaths = new(0);

        public string DisplayName => OwnerClientId == NetworkManager.ServerClientId ? "Host" : $"Giocatore {OwnerClientId}";

        // --- Stato solo server ---
        static bool serverMatchOver;
        float spawnProtectedUntil;
        readonly float[] lastShotTime = { -99, -99, -99 };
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
            if (!IsOwner || !IsSpawned) return;
            var space = SharedSpace.Instance;
            var cam = Camera.main;
            if (space == null || cam == null) return;
            if (Calibrated.Value != space.IsCalibrated) Calibrated.Value = space.IsCalibrated;
            if (!space.IsCalibrated) return;
            SharedPos.Value = space.WorldToSharedPoint(cam.transform.position);
            SharedRot.Value = space.WorldToSharedRot(cam.transform.rotation);
        }

        public PlayerHitShape HitShape => PlayerHitShape.FromPhone(SharedPos.Value, SharedRot.Value);

        // ------------------------------------------------------------------ Sparo

        [Rpc(SendTo.Server)]
        public void ShootRpc(byte weapon, Vector3 origin, Vector3 dir, bool bodyUnderCrosshair, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (!Alive.Value || serverMatchOver || weapon > 2) return;
            var w = WeaponData.Get((WeaponType)weapon);

            // Controllo leggero della cadenza di fuoco (tollera il jitter di rete).
            if (Time.time - lastShotTime[weapon] < w.FireInterval * 0.75f) return;
            lastShotTime[weapon] = Time.time;

            dir = dir.normalized;
            PlayerNet best = null;
            float bestAlong = float.MaxValue;
            bool bestHead = false;

            foreach (var p in All)
            {
                if (p == this || !p.Alive.Value || !p.Calibrated.Value) continue;
                var shape = p.HitShape;
                float headDist = HitGeometry.RaySegmentDistance(origin, dir, w.Range, shape.Head, shape.Head, out float headAlong);
                float bodyDist = HitGeometry.RaySegmentDistance(origin, dir, w.Range, shape.BodyTop, shape.BodyBottom, out float bodyAlong);

                bool head = headDist <= GameConfig.HeadRadius + GameConfig.AimTolerance;
                float bodyTol = GameConfig.BodyRadius + GameConfig.AimTolerance + (bodyUnderCrosshair ? GameConfig.BodyDetectTolerance : 0);
                bool body = bodyDist <= bodyTol;
                if (!head && !body) continue;

                float along = head ? headAlong : bodyAlong;
                if (along < bestAlong)
                {
                    bestAlong = along;
                    best = p;
                    bestHead = head;
                }
            }

            Vector3 end = origin + dir * (best ? bestAlong : w.Range);
            ShotFxRpc(origin, end, weapon);

            if (best == null) return;
            float dmgF = w.Damage * (bestHead ? w.HeadMultiplier : 1f);
            if (bestAlong > w.FalloffStart)
            {
                float k = Mathf.InverseLerp(w.FalloffStart, w.Range, bestAlong);
                dmgF *= Mathf.Lerp(1f, w.MinDamageFactor, k);
            }
            bool killed = best.ServerApplyDamage(Mathf.RoundToInt(dmgF), this, w.Name, bestHead);
            if (best.IsProtected) return;
            HitConfirmRpc(bestHead, killed, RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.Everyone)]
        void ShotFxRpc(Vector3 origin, Vector3 end, byte weapon) => ShotFx?.Invoke(origin, end, OwnerClientId, (WeaponType)weapon);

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

            GrenadeThrownRpc(type, origin, velocity);
            StartCoroutine(DetonateLater((GrenadeType)type, origin, velocity));
        }

        [Rpc(SendTo.Everyone)]
        void GrenadeThrownRpc(byte type, Vector3 origin, Vector3 velocity) =>
            GrenadeThrown?.Invoke((GrenadeType)type, origin, velocity, OwnerClientId);

        IEnumerator DetonateLater(GrenadeType type, Vector3 origin, Vector3 velocity)
        {
            var g = GrenadeData.Get(type);
            yield return new WaitForSeconds(g.Fuse);
            Vector3 pos = GrenadeBallistics.PositionAt(origin, velocity, g.Fuse);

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

        /// <returns>true se il colpo ha ucciso il giocatore.</returns>
        bool ServerApplyDamage(int amount, PlayerNet attacker, string cause, bool headshot)
        {
            if (!IsServer || !Alive.Value || serverMatchOver || IsProtected) return false;
            Health.Value = Mathf.Max(0, Health.Value - amount);
            if (Health.Value > 0) return false;

            Alive.Value = false;
            Deaths.Value++;
            bool suicide = attacker == this;
            if (!suicide) attacker.Kills.Value++;
            string msg = suicide
                ? $"{DisplayName} si è eliminato ({cause})"
                : $"{attacker.DisplayName} ha eliminato {DisplayName} ({cause}{(headshot ? ", colpo alla testa" : "")})";
            KillFeedRpc(msg);

            if (!suicide && attacker.Kills.Value >= GameConfig.KillsToWin)
            {
                serverMatchOver = true;
                MatchOverRpc(attacker.OwnerClientId);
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

        void ServerRespawn()
        {
            Health.Value = GameConfig.MaxHealth;
            Alive.Value = true;
            spawnProtectedUntil = Time.time + GameConfig.SpawnProtection;
            ResetLoadout();
        }

        void ResetLoadout()
        {
            for (int i = 0; i < grenadesLeft.Length; i++) grenadesLeft[i] = GrenadeData.Catalog[i].PerLife;
        }

        [Rpc(SendTo.Everyone)]
        void KillFeedRpc(string msg) => KillFeed?.Invoke(msg);

        [Rpc(SendTo.Everyone)]
        void MatchOverRpc(ulong winner) => MatchOver?.Invoke(winner);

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
            if (All.Count > 0) All[0].MatchRestartedRpc();
        }

        [Rpc(SendTo.Everyone)]
        void MatchRestartedRpc() => MatchRestarted?.Invoke();
    }
}
