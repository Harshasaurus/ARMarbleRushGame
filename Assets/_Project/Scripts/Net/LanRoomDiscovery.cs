using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace MarbleCraft.Net
{
    /// <summary>LAN room summary discovered via local UDP subnet beacon.</summary>
    public readonly struct DiscoveredLanRoom
    {
        public readonly string RoomName;
        public readonly string HostIp;
        public readonly ushort GamePort;
        public readonly byte Mode;
        public readonly bool IsArMode;
        public readonly byte PlayerCount;
        public readonly float LastSeenUnscaledTime;

        public DiscoveredLanRoom(
            string roomName,
            string hostIp,
            ushort gamePort,
            byte mode,
            bool isArMode,
            byte playerCount,
            float lastSeenUnscaledTime)
        {
            RoomName = roomName;
            HostIp = hostIp;
            GamePort = gamePort;
            Mode = mode;
            IsArMode = isArMode;
            PlayerCount = playerCount;
            LastSeenUnscaledTime = lastSeenUnscaledTime;
        }
    }

    /// <summary>
    /// Zero-dependency LAN UDP room announcer &amp; scanner supporting Wi-Fi routers AND Android Mobile Hotspots
    /// (via multi-interface directed subnet broadcast + active client-to-gateway MCAR5_PING unicast probe).
    /// </summary>
    public sealed class LanRoomDiscovery : IDisposable
    {
        public const ushort BroadcastPort = 47777;
        private const string MagicHeader = "MCAR5";
        private const string ProbeMessage = "MCAR5_PING";

        private UdpClient _broadcastClient;
        private UdpClient _listenClient;
        private readonly List<DiscoveredLanRoom> _rooms = new List<DiscoveredLanRoom>(8);
        private readonly IPEndPoint _broadcastEndPoint = new IPEndPoint(IPAddress.Broadcast, BroadcastPort);

        private bool _hasHostedRoom;
        private string _hostedRoomName;
        private string _hostedHostIp;
        private ushort _hostedPort;
        private byte _hostedMode;
        private bool _hostedIsAr;
        private byte _hostedPlayers;
        private float _lastProbeSentTime = -10f;

        public IReadOnlyList<DiscoveredLanRoom> Rooms => _rooms;

        /// <summary>Starts listening for LAN room beacons and discovery probes safely (no-op if sockets blocked).</summary>
        public void StartListening()
        {
            StopListening();
            try
            {
                _listenClient = new UdpClient();
                _listenClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _listenClient.Client.Bind(new IPEndPoint(IPAddress.Any, BroadcastPort));
                _listenClient.EnableBroadcast = true;
            }
            catch
            {
                _listenClient?.Close();
                _listenClient = null;
            }
        }

        /// <summary>Starts broadcasting beacons and opens listener so Host also answers client gateway unicast probes.</summary>
        public void StartBroadcasting()
        {
            StopBroadcasting();
            try
            {
                _broadcastClient = new UdpClient { EnableBroadcast = true };
            }
            catch
            {
                _broadcastClient?.Close();
                _broadcastClient = null;
            }

            if (_listenClient == null)
            {
                StartListening();
            }
        }

        /// <summary>Caches current hosted room metadata for instant unicast reply to incoming MCAR5_PING probes.</summary>
        public void SetHostedRoomInfo(string roomName, string hostIp, ushort gamePort, byte mode, bool isArMode, byte playerCount)
        {
            _hasHostedRoom = true;
            _hostedRoomName = roomName;
            _hostedHostIp = hostIp;
            _hostedPort = gamePort == 0 ? (ushort)7777 : gamePort;
            _hostedMode = mode;
            _hostedIsAr = isArMode;
            _hostedPlayers = playerCount;
        }

        public void ClearHostedRoomInfo()
        {
            _hasHostedRoom = false;
        }

        /// <summary>Sends beacon across both global 255.255.255.255 AND every active Wi-Fi/Hotspot directed subnet broadcast.</summary>
        public void SendHostBeacon(string roomName, string hostIp, ushort gamePort, byte mode, bool isArMode, byte playerCount)
        {
            SetHostedRoomInfo(roomName, hostIp, gamePort, mode, isArMode, playerCount);
            if (_broadcastClient == null)
            {
                return;
            }

            string fallbackPayload = BuildBeaconPayload(roomName, hostIp, gamePort, mode, isArMode, playerCount);
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(fallbackPayload);
                _broadcastClient.Send(bytes, bytes.Length, _broadcastEndPoint);
            }
            catch
            {
                // Ignore default route failure (e.g. cellular primary with hotspot active)
            }

            BroadcastOnEachInterface(roomName, gamePort, mode, isArMode, playerCount);
        }

        /// <summary>Polls queued UDP packets, responds to probes if hosting, probes gateways when scanning, and prunes stale rooms.</summary>
        public bool PollDiscovery(float unscaledNow)
        {
            bool changed = false;

            if (!_hasHostedRoom && unscaledNow - _lastProbeSentTime >= 0.85f)
            {
                _lastProbeSentTime = unscaledNow;
                SendDiscoveryProbe();
            }

            if (_listenClient != null)
            {
                try
                {
                    while (_listenClient.Available > 0)
                    {
                        IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                        byte[] data = _listenClient.Receive(ref remote);
                        string text = Encoding.UTF8.GetString(data);
                        string remoteIp = remote.Address.ToString();

                        if (text == ProbeMessage)
                        {
                            if (_hasHostedRoom && !IsLocalIpAddress(remote.Address))
                            {
                                SendDirectBeaconReply(remote);
                            }

                            continue;
                        }

                        if (!_hasHostedRoom && TryParseBeacon(text, remoteIp, unscaledNow, out DiscoveredLanRoom parsed))
                        {
                            // On hotspot/multi-homed hosts, prefer the actual UDP source address over any fallback IP
                            if (IsPrivateLanIPv4(remote.Address) && !IsLocalIpAddress(remote.Address))
                            {
                                parsed = new DiscoveredLanRoom(
                                    parsed.RoomName,
                                    remoteIp,
                                    parsed.GamePort,
                                    parsed.Mode,
                                    parsed.IsArMode,
                                    parsed.PlayerCount,
                                    parsed.LastSeenUnscaledTime);
                            }

                            if (!IsLoopbackOrLocalIp(parsed.HostIp))
                            {
                                UpsertRoom(parsed);
                                changed = true;
                            }
                        }
                    }
                }
                catch
                {
                    // Ignore receive interruption on teardown/offline
                }
            }

            for (int i = _rooms.Count - 1; i >= 0; i--)
            {
                if (unscaledNow - _rooms[i].LastSeenUnscaledTime > 4.5f)
                {
                    _rooms.RemoveAt(i);
                    changed = true;
                }
            }

            return changed;
        }

        /// <summary>Sends active MCAR5_PING directly to Wi-Fi/Hotspot gateways and subnet broadcasts (bypasses OEM AP broadcast blocks).</summary>
        public void SendDiscoveryProbe()
        {
            if (_listenClient == null)
            {
                return;
            }

            byte[] probeBytes = Encoding.UTF8.GetBytes(ProbeMessage);
            try
            {
                _listenClient.Send(probeBytes, probeBytes.Length, _broadcastEndPoint);
            }
            catch
            {
                // Ignore if default route fails
            }

            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (!IsCandidateInterface(ni))
                    {
                        continue;
                    }

                    IPInterfaceProperties props = ni.GetIPProperties();
                    foreach (GatewayIPAddressInformation gw in props.GatewayAddresses)
                    {
                        if (gw.Address != null && gw.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(gw.Address))
                        {
                            TrySendPacket(_listenClient, probeBytes, gw.Address, BroadcastPort);
                        }
                    }

                    foreach (UnicastIPAddressInformation uni in props.UnicastAddresses)
                    {
                        if (uni.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(uni.Address))
                        {
                            continue;
                        }

                        byte[] ipBytes = uni.Address.GetAddressBytes();
                        // Heuristic Android Hotspot gateway (x.y.z.1 on 192.168.* / 172.* / 10.*) if Mono GatewayAddresses is empty
                        if (ipBytes[0] == 192 && ipBytes[1] == 168 && ipBytes[3] != 1)
                        {
                            var gwGuess = new IPAddress(new byte[] { ipBytes[0], ipBytes[1], ipBytes[2], 1 });
                            TrySendPacket(_listenClient, probeBytes, gwGuess, BroadcastPort);
                        }

                        IPAddress directedBcast = ComputeDirectedBroadcast(uni.Address, uni.IPv4Mask);
                        if (directedBcast != null)
                        {
                            TrySendPacket(_listenClient, probeBytes, directedBcast, BroadcastPort);
                        }
                    }
                }
            }
            catch
            {
                // Ignore transient network changes
            }
        }

        public static bool TryParseBeacon(string raw, string senderIp, float now, out DiscoveredLanRoom room)
        {
            room = default;
            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }

            string[] parts = raw.Split('|');
            if (parts.Length < 7 || parts[0] != MagicHeader)
            {
                return false;
            }

            string name = parts[1];
            string ip = string.IsNullOrWhiteSpace(parts[2]) || parts[2] == "0.0.0.0" ? senderIp : parts[2];
            if (!ushort.TryParse(parts[3], out ushort port) || port == 0) port = 7777;
            byte.TryParse(parts[4], out byte mode);
            bool isAr = parts[5] == "1";
            byte.TryParse(parts[6], out byte players);

            room = new DiscoveredLanRoom(name, ip, port, mode, isAr, players, now);
            return true;
        }

        /// <summary>Returns the device's best Wi-Fi / Hotspot LAN IPv4 address (deprioritizing cellular/VPN interfaces).</summary>
        public static string GetBestLocalIPv4()
        {
            string bestIp = "127.0.0.1";
            int bestScore = int.MinValue;

            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                    {
                        continue;
                    }

                    int ifaceBonus = ScoreInterfaceName(ni);
                    foreach (UnicastIPAddressInformation ipInfo in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ipInfo.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ipInfo.Address))
                        {
                            continue;
                        }

                        int score = ifaceBonus + ScoreIPv4Address(ipInfo.Address);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestIp = ipInfo.Address.ToString();
                        }
                    }
                }
            }
            catch
            {
                // Fallback safely
            }

            return bestIp;
        }

        private void BroadcastOnEachInterface(string roomName, ushort gamePort, byte mode, bool isArMode, byte playerCount)
        {
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (!IsCandidateInterface(ni))
                    {
                        continue;
                    }

                    foreach (UnicastIPAddressInformation uni in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (uni.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(uni.Address))
                        {
                            continue;
                        }

                        string localIpStr = uni.Address.ToString();
                        string payload = BuildBeaconPayload(roomName, localIpStr, gamePort, mode, isArMode, playerCount);
                        byte[] bytes = Encoding.UTF8.GetBytes(payload);

                        try
                        {
                            using var ifaceClient = new UdpClient(new IPEndPoint(uni.Address, 0)) { EnableBroadcast = true };
                            IPAddress directed = ComputeDirectedBroadcast(uni.Address, uni.IPv4Mask);
                            if (directed != null)
                            {
                                TrySendPacket(ifaceClient, bytes, directed, BroadcastPort);
                            }

                            byte[] rawIp = uni.Address.GetAddressBytes();
                            var slash24 = new IPAddress(new byte[] { rawIp[0], rawIp[1], rawIp[2], 255 });
                            if (!slash24.Equals(directed))
                            {
                                TrySendPacket(ifaceClient, bytes, slash24, BroadcastPort);
                            }

                            TrySendPacket(ifaceClient, bytes, IPAddress.Broadcast, BroadcastPort);
                        }
                        catch
                        {
                            // Interface may deny bind temporarily
                        }
                    }
                }
            }
            catch
            {
                // Ignore interface enumeration failures
            }
        }

        private void SendDirectBeaconReply(IPEndPoint remoteClient)
        {
            string replyIp = PickReachableLocalIpForRemote(remoteClient.Address);
            string payload = BuildBeaconPayload(_hostedRoomName, replyIp, _hostedPort, _hostedMode, _hostedIsAr, _hostedPlayers);
            byte[] bytes = Encoding.UTF8.GetBytes(payload);

            UdpClient sender = _listenClient ?? _broadcastClient;
            if (sender != null)
            {
                TrySendPacket(sender, bytes, remoteClient.Address, remoteClient.Port);
                if (remoteClient.Port != BroadcastPort)
                {
                    TrySendPacket(sender, bytes, remoteClient.Address, BroadcastPort);
                }
            }
        }

        private string PickReachableLocalIpForRemote(IPAddress remoteAddress)
        {
            byte[] remoteBytes = remoteAddress.GetAddressBytes();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (!IsCandidateInterface(ni)) continue;
                    foreach (UnicastIPAddressInformation uni in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (uni.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(uni.Address)) continue;
                        byte[] localBytes = uni.Address.GetAddressBytes();
                        if (localBytes[0] == remoteBytes[0] && localBytes[1] == remoteBytes[1] && localBytes[2] == remoteBytes[2])
                        {
                            return uni.Address.ToString();
                        }
                    }
                }
            }
            catch
            {
                // Fallback below
            }

            return string.IsNullOrWhiteSpace(_hostedHostIp) ? GetBestLocalIPv4() : _hostedHostIp;
        }

        private static string BuildBeaconPayload(string roomName, string hostIp, ushort gamePort, byte mode, bool isArMode, byte playerCount)
        {
            string safeName = string.IsNullOrWhiteSpace(roomName) ? "MARBLE TABLE" : roomName.Replace("|", "-");
            return $"{MagicHeader}|{safeName}|{hostIp}|{gamePort}|{mode}|{(isArMode ? 1 : 0)}|{playerCount}";
        }

        private static void TrySendPacket(UdpClient client, byte[] data, IPAddress targetIp, int port)
        {
            try
            {
                client?.Send(data, data.Length, new IPEndPoint(targetIp, port));
            }
            catch
            {
                // Ignore transient send failure
            }
        }

        private static IPAddress ComputeDirectedBroadcast(IPAddress address, IPAddress mask)
        {
            byte[] ipBytes = address.GetAddressBytes();
            byte[] maskBytes = mask != null ? mask.GetAddressBytes() : new byte[] { 255, 255, 255, 0 };
            if (ipBytes.Length != 4 || maskBytes.Length != 4)
            {
                return null;
            }

            var broadcast = new byte[4];
            for (int i = 0; i < 4; i++)
            {
                broadcast[i] = (byte)(ipBytes[i] | ~maskBytes[i]);
            }

            return new IPAddress(broadcast);
        }

        private static bool IsCandidateInterface(NetworkInterface ni)
        {
            if (ni.OperationalStatus != OperationalStatus.Up ||
                ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
            {
                return false;
            }

            string lower = (ni.Name + " " + ni.Description).ToLowerInvariant();
            if (lower.Contains("rmnet") || lower.Contains("ccmni") || lower.Contains("pdp") ||
                lower.Contains("wwan") || lower.Contains("tun") || lower.Contains("dummy"))
            {
                return false;
            }

            return true;
        }

        private static int ScoreInterfaceName(NetworkInterface ni)
        {
            string lower = (ni.Name + " " + ni.Description).ToLowerInvariant();
            if (lower.Contains("rmnet") || lower.Contains("ccmni") || lower.Contains("pdp") || lower.Contains("wwan"))
            {
                return -1000;
            }

            if (lower.Contains("tun") || lower.Contains("tap") || lower.Contains("ppp") || lower.Contains("vpn"))
            {
                return -800;
            }

            if (lower.Contains("wlan") || lower.Contains("ap") || lower.Contains("swlan") || lower.Contains("wifi"))
            {
                return 600;
            }

            if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
            {
                return 550;
            }

            return ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? 300 : 100;
        }

        private static int ScoreIPv4Address(IPAddress addr)
        {
            byte[] b = addr.GetAddressBytes();
            if (b[0] == 192 && b[1] == 168) return 400;
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return 250;
            if (b[0] == 10) return 150;
            return 0;
        }

        private static bool IsPrivateLanIPv4(IPAddress addr)
        {
            if (addr == null || addr.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(addr))
            {
                return false;
            }

            byte[] b = addr.GetAddressBytes();
            return (b[0] == 192 && b[1] == 168) ||
                   (b[0] == 172 && b[1] >= 16 && b[1] <= 31) ||
                   b[0] == 10;
        }

        private static bool IsLoopbackOrLocalIp(string ipStr)
        {
            if (!IPAddress.TryParse(ipStr, out IPAddress parsed))
            {
                return false;
            }

            return IPAddress.IsLoopback(parsed) || IsLocalIpAddress(parsed);
        }

        private static bool IsLocalIpAddress(IPAddress address)
        {
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    foreach (UnicastIPAddressInformation uni in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (uni.Address.Equals(address))
                        {
                            return true;
                        }
                    }
                }
            }
            catch
            {
                // Ignore
            }

            return false;
        }

        private void UpsertRoom(DiscoveredLanRoom room)
        {
            for (int i = 0; i < _rooms.Count; i++)
            {
                if (_rooms[i].HostIp == room.HostIp && _rooms[i].GamePort == room.GamePort)
                {
                    _rooms[i] = room;
                    return;
                }
            }

            _rooms.Add(room);
        }

        public void StopListening()
        {
            _listenClient?.Close();
            _listenClient = null;
            _rooms.Clear();
        }

        public void StopBroadcasting()
        {
            ClearHostedRoomInfo();
            _broadcastClient?.Close();
            _broadcastClient = null;
        }

        public void Dispose()
        {
            StopListening();
            StopBroadcasting();
        }
    }
}
