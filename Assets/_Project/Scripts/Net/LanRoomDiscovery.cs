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

    /// <summary>Zero-dependency LAN UDP room announcer & scanner for 2-player local Wi-Fi matchmaking.</summary>
    public sealed class LanRoomDiscovery : IDisposable
    {
        public const ushort BroadcastPort = 47777;
        private const string MagicHeader = "MCAR5";

        private UdpClient _broadcastClient;
        private UdpClient _listenClient;
        private readonly List<DiscoveredLanRoom> _rooms = new List<DiscoveredLanRoom>(8);
        private readonly IPEndPoint _broadcastEndPoint = new IPEndPoint(IPAddress.Broadcast, BroadcastPort);

        public IReadOnlyList<DiscoveredLanRoom> Rooms => _rooms;

        /// <summary>Starts listening for LAN room beacons safely (no-op if sockets blocked).</summary>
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

        /// <summary>Starts broadcasting a host beacon on the local subnet.</summary>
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
        }

        /// <summary>Sends a single lightweight UDP beacon describing the hosted lobby room.</summary>
        public void SendHostBeacon(string roomName, string hostIp, ushort gamePort, byte mode, bool isArMode, byte playerCount)
        {
            if (_broadcastClient == null)
            {
                return;
            }

            try
            {
                string safeName = string.IsNullOrWhiteSpace(roomName) ? "MARBLE TABLE" : roomName.Replace("|", "-");
                string payload = $"{MagicHeader}|{safeName}|{hostIp}|{gamePort}|{mode}|{(isArMode ? 1 : 0)}|{playerCount}";
                byte[] bytes = Encoding.UTF8.GetBytes(payload);
                _broadcastClient.Send(bytes, bytes.Length, _broadcastEndPoint);
            }
            catch
            {
                // Ignore transient Wi-Fi unavailable errors
            }
        }

        /// <summary>Polls queued UDP packets non-blockingly and prunes stale rooms (> 4s old).</summary>
        public bool PollDiscovery(float unscaledNow)
        {
            bool changed = false;

            if (_listenClient != null)
            {
                try
                {
                    while (_listenClient.Available > 0)
                    {
                        IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                        byte[] data = _listenClient.Receive(ref remote);
                        if (TryParseBeacon(Encoding.UTF8.GetString(data), remote.Address.ToString(), unscaledNow, out DiscoveredLanRoom parsed))
                        {
                            UpsertRoom(parsed);
                            changed = true;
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

        /// <summary>Returns the device's best active local IPv4 address for LAN connections, or 127.0.0.1 fallback.</summary>
        public static string GetBestLocalIPv4()
        {
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }

                    foreach (UnicastIPAddressInformation ipInfo in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ipInfo.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ipInfo.Address))
                        {
                            return ipInfo.Address.ToString();
                        }
                    }
                }
            }
            catch
            {
                // Fallback safely
            }

            return "127.0.0.1";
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
