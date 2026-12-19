using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace ARGuns
{
    /// <summary>
    /// Ricerca partite in rete locale tramite broadcast UDP.
    /// L'host annuncia "ARGUNS1|nome|porta" ogni secondo; i client ascoltano e mostrano l'elenco.
    /// Nota iOS: per ricevere broadcast serve l'entitlement Multicast di Apple; in alternativa
    /// si inserisce a mano l'IP mostrato dall'host.
    /// </summary>
    public class LanDiscovery : MonoBehaviour
    {
        public struct Found
        {
            public string Address;
            public string Name;
            public ushort Port;
            public float LastSeen;
        }

        public IReadOnlyDictionary<string, Found> Games => games;
        readonly Dictionary<string, Found> games = new();
        readonly ConcurrentQueue<Found> incoming = new();

        UdpClient sender;
        UdpClient listener;
        Thread listenThread;
        volatile bool listening;
        float nextBroadcast, nextRefresh;
        string advertiseName;
        ushort advertisePort;

        public bool IsAdvertising => advertising;
        bool advertising;
        readonly List<(UdpClient client, IPAddress broadcast)> senders = new();

        public void StartAdvertising(string name, ushort port)
        {
            StopAdvertising();
            advertiseName = name;
            advertisePort = port;
            advertising = true;
            OpenSenders();
        }

        public void StopAdvertising()
        {
            advertising = false;
            foreach (var s in senders) s.client.Close();
            senders.Clear();
            sender?.Close();
            sender = null;
        }

        /// <summary>
        /// Un socket per ogni rete locale (Wi‑Fi, hotspot), che invia al broadcast della sua sottorete.
        /// Così l'annuncio esce anche dall'hotspot e non solo dalla rete dati mobile.
        /// Più un socket generico verso 255.255.255.255 come ripiego.
        /// </summary>
        void OpenSenders()
        {
            foreach (var (addr, mask) in LocalNetworks())
            {
                try
                {
                    var c = new UdpClient(new IPEndPoint(addr, 0)) { EnableBroadcast = true };
                    senders.Add((c, DirectedBroadcast(addr, mask)));
                }
                catch (Exception e) { Debug.LogWarning($"[LanDiscovery] Interfaccia {addr} non usabile: {e.Message}"); }
            }
            try { sender = new UdpClient { EnableBroadcast = true }; } catch (Exception) { sender = null; }
        }

        static IPAddress DirectedBroadcast(IPAddress addr, IPAddress mask)
        {
            byte[] a = addr.GetAddressBytes(), m = mask.GetAddressBytes(), b = new byte[4];
            for (int i = 0; i < 4; i++) b[i] = (byte)(a[i] | ~m[i]);
            return new IPAddress(b);
        }

        public void StartListening()
        {
            if (listening) return;
            games.Clear();
            try
            {
                listener = new UdpClient();
                listener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                listener.Client.Bind(new IPEndPoint(IPAddress.Any, GameConfig.DiscoveryPort));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LanDiscovery] Impossibile ascoltare: {e.Message}");
                return;
            }
            listening = true;
            listenThread = new Thread(ListenLoop) { IsBackground = true };
            listenThread.Start();
        }

        public void StopListening()
        {
            listening = false;
            listener?.Close();
            listener = null;
        }

        void ListenLoop()
        {
            var any = new IPEndPoint(IPAddress.Any, 0);
            while (listening)
            {
                try
                {
                    byte[] data = listener.Receive(ref any);
                    var parts = Encoding.UTF8.GetString(data).Split('|');
                    if (parts.Length == 3 && parts[0] == GameConfig.DiscoveryTag && ushort.TryParse(parts[2], out var port))
                        incoming.Enqueue(new Found { Address = any.Address.ToString(), Name = parts[1], Port = port });
                }
                catch (Exception)
                {
                    // socket chiuso o pacchetto non valido
                }
            }
        }

        void Update()
        {
            while (incoming.TryDequeue(out var f))
            {
                f.LastSeen = Time.unscaledTime;
                games[f.Address] = f;
            }
            // Rimuove le partite non più annunciate.
            List<string> stale = null;
            foreach (var kv in games)
                if (Time.unscaledTime - kv.Value.LastSeen > 4f) (stale ??= new()).Add(kv.Key);
            if (stale != null) foreach (var k in stale) games.Remove(k);

            if (advertising && Time.unscaledTime >= nextBroadcast)
            {
                nextBroadcast = Time.unscaledTime + 1f;
                var msg = Encoding.UTF8.GetBytes($"{GameConfig.DiscoveryTag}|{advertiseName}|{advertisePort}");
                foreach (var (c, bc) in senders)
                {
                    try { c.Send(msg, msg.Length, new IPEndPoint(bc, GameConfig.DiscoveryPort)); }
                    catch (Exception) { /* interfaccia sparita (es. hotspot spento) */ }
                }
                try { sender?.Send(msg, msg.Length, new IPEndPoint(IPAddress.Broadcast, GameConfig.DiscoveryPort)); }
                catch (Exception) { }
                // Se le reti cambiano (hotspot acceso dopo), riapre i socket ogni tanto.
                if (Time.unscaledTime >= nextRefresh)
                {
                    nextRefresh = Time.unscaledTime + 10f;
                    foreach (var x in senders) x.client.Close();
                    senders.Clear();
                    sender?.Close();
                    OpenSenders();
                }
            }
        }

        void OnDestroy()
        {
            StopAdvertising();
            StopListening();
        }

        /// <summary>
        /// Reti locali IPv4 (indirizzo e maschera), dalla più adatta: Wi‑Fi e hotspot prima,
        /// la rete dati mobile (rmnet, ccmni...) e le VPN escluse.
        /// </summary>
        public static List<(IPAddress addr, IPAddress mask)> LocalNetworks()
        {
            var list = new List<(IPAddress, IPAddress, int)>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up && ni.OperationalStatus != OperationalStatus.Unknown) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    string n = (ni.Name ?? "").ToLowerInvariant();
                    if (n.StartsWith("rmnet") || n.StartsWith("ccmni") || n.StartsWith("pdp") || n.StartsWith("tun") ||
                        n.StartsWith("ppp") || n.StartsWith("dummy") || n.StartsWith("clat") || n.StartsWith("v4-")) continue;
                    int score = n.StartsWith("ap") || n.Contains("softap") || n.StartsWith("swlan") || n.StartsWith("wlan") || n.StartsWith("en") || n.StartsWith("bridge") ? 2 : 1;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        var a = ua.Address;
                        if (a.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(a)) continue;
                        byte[] b = a.GetAddressBytes();
                        if (b[0] == 169 && b[1] == 254) continue; // nessun indirizzo assegnato
                        bool priv = b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] < 32) || (b[0] == 192 && b[1] == 168);
                        IPAddress mask = null;
                        try { mask = ua.IPv4Mask; } catch (Exception) { }
                        if (mask == null || mask.Equals(IPAddress.Any)) mask = IPAddress.Parse("255.255.255.0"); // Android a volte non la fornisce
                        list.Add((a, mask, score + (priv ? 2 : 0)));
                    }
                }
            }
            catch (Exception) { }
            list.Sort((x, y) => y.Item3.CompareTo(x.Item3));
            var result = new List<(IPAddress, IPAddress)>();
            foreach (var x in list) result.Add((x.Item1, x.Item2));
            return result;
        }

        public static string LocalIPv4()
        {
            var nets = LocalNetworks();
            if (nets.Count > 0) return nets[0].addr.ToString();
            // Ripiego: socket UDP "connesso" per scoprire l'interfaccia predefinita.
            try
            {
                using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0);
                s.Connect("8.8.8.8", 65530);
                return ((IPEndPoint)s.LocalEndPoint).Address.ToString();
            }
            catch (Exception) { return "127.0.0.1"; }
        }
    }
}
