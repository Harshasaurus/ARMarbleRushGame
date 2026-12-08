using System.Collections;
using MarbleCraft.Data;
using MarbleCraft.Net;
using MarbleCraft.Sim;
using MarbleCraft.UI;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace MarbleCraft.Tests.PlayMode
{
    /// <summary>M5 automated tests covering NGO 2 Host+Client matchmaking/replication, LAN beacon parsing, disconnect pause, and Lobby UI.</summary>
    public sealed class M5MultiplayerTests
    {
        private PieceRegistrySO _registry;
        private MatchConfigSO _config;
        private GameObject _hostGo;
        private GameObject _clientGo;
        private NetcodeMatchLink _hostLink;
        private NetcodeMatchLink _clientLink;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _registry = AssetDatabase.LoadAssetAtPath<PieceRegistrySO>("Assets/_Project/Data/PieceRegistry.asset");
            _config = AssetDatabase.LoadAssetAtPath<MatchConfigSO>("Assets/_Project/Data/MatchConfig.asset");
            Assert.IsNotNull(_registry);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _clientLink?.Dispose();
            _hostLink?.Dispose();
            _clientLink = null;
            _hostLink = null;

            if (_clientGo != null) Object.Destroy(_clientGo);
            if (_hostGo != null) Object.Destroy(_hostGo);
            MultiplayerSessionContext.ClearAndDispose();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Ngo2HostAndClient_ReplicatePieces_EnforceDuelLanes_AndBroadcastRaceSnapshots()
        {
            _hostGo = CreateNetObject("TestHostNM", out NetworkManager hostNm);
            _clientGo = CreateNetObject("TestClientNM", out NetworkManager clientNm);

            _hostLink = new NetcodeMatchLink(hostNm, _registry, _config);
            _clientLink = new NetcodeMatchLink(clientNm, _registry, _config);

            string launchedScene = null;
            _clientLink.MatchSceneLaunchRequested += (scene, _) => launchedScene = scene;

            bool clientRejectedWrongLane = false;
            _clientLink.EventReceived += evt =>
            {
                if (evt.Kind == MatchEventKind.CommandRejected)
                {
                    clientRejectedWrongLane = true;
                }
            };

            bool clientReceivedSnapshot = false;
            int snapshotMarbles = 0;
            _clientLink.SnapshotReceived += frame =>
            {
                if (frame.ActiveCount > 0)
                {
                    clientReceivedSnapshot = true;
                    snapshotMarbles = frame.ActiveCount;
                }
            };

            const ushort testPort = 7791;
            Assert.IsTrue(_hostLink.StartHost("127.0.0.1", testPort, GameMode.Duel, isArTabletop: false, "M5 TEST ROOM"));
            Assert.IsTrue(_clientLink.StartClient("127.0.0.1", testPort));

            float waitTimeout = 4.0f;
            while (waitTimeout > 0f && (!_hostLink.RoomState.GuestConnected || !_clientLink.IsConnected))
            {
                waitTimeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(_hostLink.RoomState.GuestConnected, "Host should detect Client join over NGO 2.");
            Assert.IsTrue(_clientLink.IsConnected, "Client should complete NGO 2 connection handshake.");
            Assert.AreEqual(2, _clientLink.LocalOwnerSlot, "Client should be assigned OwnerSlot 2.");

            _clientLink.SetLocalLobbyReady(true);
            float readyTimeout = 2.0f;
            while (readyTimeout > 0f && !_hostLink.RoomState.GuestReady)
            {
                readyTimeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(_hostLink.RoomState.GuestReady, "Host should receive guest Lobby ready state.");

            _hostLink.HostLaunchMatchScene();
            float launchTimeout = 2.0f;
            while (launchTimeout > 0f && launchedScene == null)
            {
                launchTimeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual("Match_Flat", launchedScene,
                $"Client missed Launch! HostGuestConn={_hostLink.RoomState.GuestConnected}, ClientConn={_clientLink.IsConnected}, " +
                $"ClientRoom={_clientLink.RoomState.RoomName}, ClientPhase={_clientLink.StateRunner.Phase}, HostStarted={_hostLink.RoomState.MatchStarted}");
            Assert.AreEqual(MatchPhase.BuildPhase, _hostLink.StateRunner.Phase);
            Assert.AreEqual(MatchPhase.BuildPhase, _clientLink.StateRunner.Phase);

            int hostStartPieces = _hostLink.World.TotalPieceCount;
            // Client tries building inside Host's Duel lane (Z=2) -> must be rejected by host authority
            _clientLink.SendPlacePiece(new PlacePieceCommand(0, 6, 1, 2, 0, 2));
            yield return WaitSeconds(0.25f);
            Assert.IsTrue(clientRejectedWrongLane, "Host must reject Guest building in P1's Duel lane.");
            Assert.AreEqual(hostStartPieces, _hostLink.World.TotalPieceCount);

            // Client builds valid piece in Guest Duel lane (Z=7) -> must replicate to Host & Client GridWorlds
            _clientLink.SendPlacePiece(new PlacePieceCommand(0, 6, 1, 7, 0, 2));
            float syncTimeout = 2.0f;
            while (syncTimeout > 0f && _clientLink.World.TotalPieceCount <= hostStartPieces)
            {
                syncTimeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.Greater(_hostLink.World.TotalPieceCount, hostStartPieces, "Host should accept valid Client placement in lane Z=7.");
            Assert.AreEqual(_hostLink.World.TotalPieceCount, _clientLink.World.TotalPieceCount, "Client mirror GridWorld should match Host piece count.");

            // Both Host and Client press Ready -> enter RacePhase and stream 20 Hz MarbleSnapshots
            _hostLink.SendReadyToggle(1, true);
            _clientLink.SendReadyToggle(2, true);

            float raceTimer = 0f;
            while (raceTimer < 4.5f && !clientReceivedSnapshot)
            {
                float step = 0.02f;
                _hostLink.Tick(step);
                _clientLink.Tick(step);
                raceTimer += step;
                yield return null;
            }

            Assert.AreEqual(MatchPhase.RacePhase, _hostLink.StateRunner.Phase);
            Assert.IsTrue(clientReceivedSnapshot, "Client should receive live 20 Hz RaceSnapshotFrames from Host.");
            Assert.GreaterOrEqual(snapshotMarbles, 2, "Duel race should stream marbles for both P1 and P2.");
        }

        [UnityTest]
        public IEnumerator Ngo2PeerLeave_NotifiesRemainingPlayer_Immediately()
        {
            _hostGo = CreateNetObject("TestHostLeaveNM", out NetworkManager hostNm);
            _clientGo = CreateNetObject("TestClientLeaveNM", out NetworkManager clientNm);

            _hostLink = new NetcodeMatchLink(hostNm, _registry, _config);
            _clientLink = new NetcodeMatchLink(clientNm, _registry, _config);

            string hostNotice = null;
            _hostLink.PeerDisconnectedNotice += msg => hostNotice = msg;

            const ushort testPort = 7793;
            Assert.IsTrue(_hostLink.StartHost("127.0.0.1", testPort, GameMode.Duel, isArTabletop: false, "LEAVE TEST"));
            Assert.IsTrue(_clientLink.StartClient("127.0.0.1", testPort));

            float waitTimeout = 4.0f;
            while (waitTimeout > 0f && (!_hostLink.RoomState.GuestConnected || !_clientLink.IsConnected))
            {
                waitTimeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(_hostLink.RoomState.GuestConnected);
            _hostLink.HostLaunchMatchScene();
            yield return WaitSeconds(0.15f);

            // Guest leaves cleanly -> Host receives immediate notice & pauses
            _clientLink.Dispose();

            float noticeTimeout = 2.0f;
            while (noticeTimeout > 0f && string.IsNullOrEmpty(hostNotice))
            {
                noticeTimeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsFalse(string.IsNullOrEmpty(hostNotice), "Host must be notified when Guest leaves.");
            Assert.AreEqual(MatchPhase.Paused, _hostLink.StateRunner.Phase);
        }

        [Test]
        public void LocalMatchLink_PeerDisconnected_PausesMatchDuringReconnectWindow()
        {
            using var link = new LocalMatchLink(_registry, _config);
            link.StartLocalMatch(GameMode.Duel, loadStarterRamp: true);
            Assert.AreEqual(MatchPhase.BuildPhase, link.StateRunner.Phase);

            link.SetPeerDisconnectedPaused(true);
            Assert.AreEqual(MatchPhase.Paused, link.StateRunner.Phase);
            Assert.AreEqual(PauseReason.PeerDisconnected, link.StateRunner.ActivePauseReason);

            link.Tick(5.0f);
            Assert.AreEqual(MatchPhase.Paused, link.StateRunner.Phase, "Should remain paused before 20s timeout.");

            link.SetPeerDisconnectedPaused(false);
            Assert.AreEqual(MatchPhase.BuildPhase, link.StateRunner.Phase, "Reconnecting should resume prior BuildPhase.");
        }

        [Test]
        public void LanRoomDiscovery_ParsesBeacon_AndDetectsLocalIPv4()
        {
            string localIp = LanRoomDiscovery.GetBestLocalIPv4();
            Assert.IsFalse(string.IsNullOrWhiteSpace(localIp));

            bool parsed = LanRoomDiscovery.TryParseBeacon("MCAR5|ARENA ROOM|192.168.1.88|7777|1|1|2", "192.168.1.99", 10f, out DiscoveredLanRoom room);
            Assert.IsTrue(parsed);
            Assert.AreEqual("ARENA ROOM", room.RoomName);
            Assert.AreEqual("192.168.1.88", room.HostIp);
            Assert.AreEqual((ushort)7777, room.GamePort);
            Assert.AreEqual((byte)1, room.Mode);
            Assert.IsTrue(room.IsArMode);
            Assert.AreEqual((byte)2, room.PlayerCount);
        }

        [Test]
        public void MainMenuAndLobbyUi_EnableLobbyAndDriveModeAndArenaOptions()
        {
            VisualTreeAsset menuAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/UI/Views/MainMenu.uxml");
            VisualTreeAsset lobbyAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/_Project/UI/Views/Lobby.uxml");
            Assert.IsNotNull(menuAsset);
            Assert.IsNotNull(lobbyAsset);

            VisualElement menuRoot = menuAsset.CloneTree();
            using var menuPresenter = new MainMenuPresenter(menuRoot, null);
            Button lobbyBtn = menuRoot.Q<Button>("btn-lobby");
            Assert.IsNotNull(lobbyBtn);
            Assert.IsTrue(lobbyBtn.enabledSelf, "M5 should enable btn-lobby on MainMenu.");

            VisualElement lobbyRoot = lobbyAsset.CloneTree();
            using var lobbyPresenter = new LobbyPresenter(lobbyRoot);
            Assert.AreEqual(GameMode.Duel, lobbyPresenter.SelectedMode);
            Assert.IsFalse(lobbyPresenter.SelectedArTabletop);

            lobbyPresenter.ApplyRoomState(
                inSession: true,
                isHost: true,
                guestConnected: true,
                hostReady: true,
                guestReady: true,
                mode: GameMode.SharedChaos,
                isArTabletop: true,
                hostIp: "192.168.1.10",
                port: 7777,
                statusText: "READY");
            Assert.AreEqual(GameMode.SharedChaos, lobbyPresenter.SelectedMode);
            Assert.IsTrue(lobbyPresenter.SelectedArTabletop);
            Assert.IsTrue(lobbyRoot.Q<Button>("btn-start").enabledSelf, "Host START MATCH should unlock once guest connects.");
        }

        private static GameObject CreateNetObject(string name, out NetworkManager nm)
        {
            var go = new GameObject(name);
            nm = go.AddComponent<NetworkManager>();
            var utp = go.AddComponent<UnityTransport>();
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = utp
            };
            return go;
        }

        private static IEnumerator WaitSeconds(float sec)
        {
            float end = Time.unscaledTime + sec;
            while (Time.unscaledTime < end)
            {
                yield return null;
            }
        }
    }
}
