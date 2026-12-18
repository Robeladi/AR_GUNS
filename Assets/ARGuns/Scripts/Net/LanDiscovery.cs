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
        float nextBroadcast;
        string advertiseName;
        ushort advertisePort;

        public bool IsAdvertising => sender != null;

        public void StartAdvertising(string name, ushort port)
        {
            StopAdvertising();
            advertiseName = name;
            advertisePort = port;
            sender = new UdpClient { EnableBroadcast = true };
        }

        public void StopAdvertising()
        {
            sender?.Close();
            sender = null;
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

            if (sender != null && Time.unscaledTime >= nextBroadcast)
            {
                nextBroadcast = Time.unscaledTime + 1f;
                var msg = Encoding.UTF8.GetBytes($"{GameConfig.DiscoveryTag}|{advertiseName}|{advertisePort}");
                try { sender.Send(msg, msg.Length, new IPEndPoint(IPAddress.Broadcast, GameConfig.DiscoveryPort)); }
                catch (Exception e) { Debug.LogWarning($"[LanDiscovery] Broadcast fallito: {e.Message}"); }
            }
        }

        void OnDestroy()
        {
            StopAdvertising();
            StopListening();
        }

        public static string LocalIPv4()
        {
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ua.Address))
                            return ua.Address.ToString();
                }
            }
            catch (Exception) { }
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
