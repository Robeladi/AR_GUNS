using System;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace ARGuns
{
    /// <summary>Avvia host/client su Wi-Fi locale e limita i giocatori in base alla modalità scelta dall'host.</summary>
    [RequireComponent(typeof(NetworkManager))]
    public class NetworkBootstrap : MonoBehaviour
    {
        public static NetworkBootstrap Instance { get; private set; }

        [SerializeField] LanDiscovery discovery;

        public string Status { get; set; } = "";

        /// <summary>Modalità scelta nella lobby; vale quando questo telefono crea la partita.</summary>
        public MatchMode SelectedMode { get; set; } = MatchMode.Duel;
        public event Action Disconnected;

        NetworkManager nm;
        UnityTransport transport;

        void Awake()
        {
            Instance = this;
            nm = GetComponent<NetworkManager>();
            transport = GetComponent<UnityTransport>();
            if (!discovery) discovery = FindAnyObjectByType<LanDiscovery>();
        }

        void Start()
        {
            nm.NetworkConfig.ConnectionApproval = true;
            nm.ConnectionApprovalCallback = Approve;
            nm.OnClientDisconnectCallback += OnClientDisconnect;
            nm.OnClientConnectedCallback += id =>
            {
                if (id == nm.LocalClientId) Status = nm.IsHost ? "In attesa degli altri giocatori..." : "Connesso";
            };
            discovery.StartListening();
        }

        void Approve(NetworkManager.ConnectionApprovalRequest req, NetworkManager.ConnectionApprovalResponse res)
        {
            bool ok = nm.ConnectedClientsIds.Count < (Solo ? 1 : MatchRules.MaxPlayers(SelectedMode));
            res.Approved = ok;
            res.CreatePlayerObject = ok;
            res.Reason = ok ? "" : "Partita piena";
        }

        public void Host()
        {
            Solo = false;
            string ip = LanDiscovery.LocalIPv4();
            transport.SetConnectionData(ip, GameConfig.GamePort, "0.0.0.0");
            if (nm.StartHost())
            {
                discovery.StopListening();
                discovery.StartAdvertising($"{SystemInfo.deviceName.Replace('|', ' ')} · {MatchRules.Name(SelectedMode)}", GameConfig.GamePort);
                Status = $"Partita {MatchRules.Name(SelectedMode)} creata: codice {JoinCode.FromIp(ip)}";
            }
            else Status = "Impossibile creare la partita";
        }

        /// <summary>Partita locale per il singleplayer: nessun annuncio in rete, nessun altro giocatore.</summary>
        public void HostSolo()
        {
            Solo = true;
            transport.SetConnectionData("127.0.0.1", GameConfig.GamePort, "127.0.0.1");
            if (nm.StartHost())
            {
                discovery.StopListening();
                Status = "Allenamento";
            }
            else
            {
                Solo = false;
                Status = "Impossibile avviare l'allenamento";
            }
        }

        public bool Solo { get; private set; }

        public void Join(string ip)
        {
            transport.SetConnectionData(ip.Trim(), GameConfig.GamePort);
            Status = nm.StartClient() ? $"Connessione a {ip}..." : "Impossibile connettersi";
            if (nm.IsClient) discovery.StopListening();
        }

        public void Leave()
        {
            discovery.StopAdvertising();
            nm.Shutdown();
            discovery.StartListening();
            Status = "";
            Solo = false;
            Disconnected?.Invoke();
        }

        void OnClientDisconnect(ulong id)
        {
            if (nm.IsServer && id != nm.LocalClientId)
            {
                Status = "Un giocatore si è disconnesso";
                return;
            }
            // Siamo noi a essere stati disconnessi (o rifiutati).
            Status = string.IsNullOrEmpty(nm.DisconnectReason) ? "Disconnesso" : nm.DisconnectReason;
            discovery.StopAdvertising();
            if (nm.IsListening) nm.Shutdown();
            discovery.StartListening();
            Solo = false;
            Disconnected?.Invoke();
        }

        public bool InSession => nm && (nm.IsClient || nm.IsServer);
        public bool IsHost => nm && nm.IsHost;
        public int PlayerCount => PlayerNet.All.Count;
    }
}
