using System;
using System.Collections.Generic;
using MarbleCraft.Core;
using MarbleCraft.Data;
using MarbleCraft.Physics;
using MarbleCraft.Sim;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace MarbleCraft.Net
{
    /// <summary>Synchronized M5 Lobby room configuration & player readiness state.</summary>
    public readonly struct LobbyRoomState
    {
        public readonly GameMode Mode;
        public readonly bool IsArTabletop;
        public readonly bool HostReady;
        public readonly bool GuestReady;
        public readonly bool GuestConnected;
        public readonly bool MatchStarted;
        public readonly string RoomName;
        public readonly string HostIp;
        public readonly ushort Port;

        public LobbyRoomState(
            GameMode mode,
            bool isArTabletop,
            bool hostReady,
            bool guestReady,
            bool guestConnected,
            bool matchStarted,
            string roomName,
            string hostIp,
            ushort port)
        {
            Mode = mode;
            IsArTabletop = isArTabletop;
            HostReady = hostReady;
            GuestReady = guestReady;
            GuestConnected = guestConnected;
            MatchStarted = matchStarted;
            RoomName = roomName;
            HostIp = hostIp;
            Port = port;
        }
    }

    /// <summary>Host-authoritative NGO 2 IMatchSession replicating GridWorld, MatchStateRunner, and 20 Hz MarbleSnapshots.</summary>
    public sealed class NetcodeMatchLink : IMatchSession
    {
        public const ushort DefaultPort = 7777;
        private const float SnapshotIntervalSec = 0.05f; // 20 Hz

        private const string MsgLobbyState = "MC_LobbyState";
        private const string MsgAssignSlot = "MC_AssignSlot";
        private const string MsgCmdPlace = "MC_CmdPlace";
        private const string MsgCmdRemove = "MC_CmdRemove";
        private const string MsgCmdRotate = "MC_CmdRotate";
        private const string MsgCmdReady = "MC_CmdReady";
        private const string MsgCmdAction = "MC_CmdAction";
        private const string MsgStateSync = "MC_StateSync";
        private const string MsgMatchEvent = "MC_MatchEvent";
        private const string MsgRaceSnap = "MC_RaceSnap";
        private const string MsgStartMatchScene = "MC_StartScene";
        private const string MsgPeerLeft = "MC_PeerLeft";

        private enum ActionCode : byte
        {
            ClearBoard = 0,
            Undo = 1,
            Redo = 2,
            Reset = 3,
            SetUnlimited = 4,
            ArOriginLocked = 5,
            TrackingPaused = 6,
            LobbyGuestReady = 7
        }

        private readonly NetworkManager _networkManager;
        private readonly PieceRegistrySO _registry;
        private readonly MatchConfigSO _config;
        private readonly PieceSpec[] _specs;
        private readonly MatchRulesConfig _rules;

        // Host authoritative simulation vs Client mirror
        private LocalMatchLink _hostAuthoritative;
        private readonly GridWorld _clientWorld;
        private readonly PlacementValidator _clientValidator;
        private readonly MatchStateRunner _clientRunner;
        private readonly HostPhysicsRunner _clientPeekPhysics;

        private readonly PlacedPieceRecord[] _recordScratch = new PlacedPieceRecord[SimConstants.MaxBoardPieces];
        private readonly MarbleSnapshot[] _snapshotBuffer = new MarbleSnapshot[4];
        private readonly Dictionary<ulong, byte> _clientToSlot = new Dictionary<ulong, byte>(4);

        private bool _isHost;
        private bool _isStarted;
        private bool _handlersRegistered;
        private byte _localOwnerSlot = 1;
        private float _snapshotSendAccum;
        private float _stateSyncAccum;

        private GameMode _lobbyMode = GameMode.Duel;
        private bool _lobbyIsAr;
        private bool _lobbyHostReady = true;
        private bool _lobbyGuestReady;
        private bool _lobbyGuestConnected;
        private bool _lobbyMatchStarted;
        private bool _peerLeftNoticeSent;
        private string _roomName = "MARBLE ARENA";
        private string _hostIp = "127.0.0.1";
        private ushort _port = DefaultPort;
        private bool _clientReadyA;
        private bool _clientReadyB;
        private bool _clientUnlimitedBudget = true;

        public GridWorld World => _isHost && _hostAuthoritative != null ? _hostAuthoritative.World : _clientWorld;
        public MatchStateRunner StateRunner => _isHost && _hostAuthoritative != null ? _hostAuthoritative.StateRunner : _clientRunner;
        public HostPhysicsRunner PhysicsRunner => _isHost && _hostAuthoritative != null ? _hostAuthoritative.PhysicsRunner : _clientPeekPhysics;
        public PlacementValidator Validator => _isHost && _hostAuthoritative != null ? _hostAuthoritative.Validator : _clientValidator;
        public PieceSpec[] Specs => _specs;
        public PieceRegistrySO Registry => _registry;
        public byte LocalOwnerSlot => _localOwnerSlot;
        public bool IsHostSession => _isHost;
        public bool IsConnected => _networkManager != null && (_networkManager.IsHost || _networkManager.IsConnectedClient);
        public LobbyRoomState RoomState => new LobbyRoomState(
            _lobbyMode, _lobbyIsAr, _lobbyHostReady, _lobbyGuestReady, _lobbyGuestConnected, _lobbyMatchStarted, _roomName, _hostIp, _port);

        public bool UnlimitedBudget => _isHost && _hostAuthoritative != null
            ? _hostAuthoritative.UnlimitedBudget
            : _clientUnlimitedBudget;
        public bool CanUndo => _isHost && _hostAuthoritative != null && _hostAuthoritative.CanUndo;
        public bool CanRedo => _isHost && _hostAuthoritative != null && _hostAuthoritative.CanRedo;

        public event Action<MatchEvent> EventReceived;
        public event Action<RaceSnapshotFrame> SnapshotReceived;
        public event Action<BuildStateSync> BuildStateReceived;
        public event Action<LobbyRoomState> LobbyStateChanged;
        public event Action<string, GameMode> MatchSceneLaunchRequested;
        public event Action<string> PeerDisconnectedNotice;

        public NetcodeMatchLink(NetworkManager networkManager, PieceRegistrySO registry, MatchConfigSO config = null)
        {
            _networkManager = networkManager ?? throw new ArgumentNullException(nameof(networkManager));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _config = config;
            _specs = DataBaker.BakePieces(registry);
            _rules = DataBaker.BakeMatchConfig(config);

            _clientWorld = new GridWorld(_rules.DefaultMode, _rules.StartingKp);
            _clientValidator = new PlacementValidator(_clientWorld, _specs);
            _clientValidator.SetUnlimitedBudget(true);
            _clientRunner = new MatchStateRunner(_rules.DefaultMode, _rules.BuildDurationSec, _rules.UpgradeBuildDurationSec, _rules.RaceTimeoutSec);
            _clientPeekPhysics = new HostPhysicsRunner(_rules.CanonicalGravity);
        }

        public bool StartHost(string hostIp, ushort port, GameMode mode, bool isArTabletop, string roomName)
        {
            Shutdown();
            _isHost = true;
            _localOwnerSlot = 1;
            _lobbyMode = mode;
            _lobbyIsAr = isArTabletop;
            _lobbyHostReady = true;
            _lobbyGuestReady = false;
            _lobbyGuestConnected = false;
            _lobbyMatchStarted = false;
            _peerLeftNoticeSent = false;
            _roomName = string.IsNullOrWhiteSpace(roomName) ? "MARBLE ARENA" : roomName.Trim();
            _hostIp = string.IsNullOrWhiteSpace(hostIp) ? LanRoomDiscovery.GetBestLocalIPv4() : hostIp.Trim();
            _port = port == 0 ? DefaultPort : port;

            ConfigureTransport(_hostIp, _port, isServer: true);
            EnsureHostAuthoritative();
            RegisterNetworkCallbacks();

            bool started = _networkManager.StartHost();
            if (!started)
            {
                UnregisterNetworkCallbacks();
                return false;
            }

            _isStarted = true;
            RegisterCustomMessageHandlers();
            LobbyStateChanged?.Invoke(RoomState);
            return true;
        }

        public bool StartClient(string serverIp, ushort port)
        {
            Shutdown();
            _isHost = false;
            _localOwnerSlot = 2;
            _lobbyMatchStarted = false;
            _hostIp = string.IsNullOrWhiteSpace(serverIp) ? "127.0.0.1" : serverIp.Trim();
            _port = port == 0 ? DefaultPort : port;

            ConfigureTransport(_hostIp, _port, isServer: false);
            RegisterNetworkCallbacks();

            bool started = _networkManager.StartClient();
            if (!started)
            {
                UnregisterNetworkCallbacks();
                return false;
            }

            _isStarted = true;
            RegisterCustomMessageHandlers();
            LobbyStateChanged?.Invoke(RoomState);
            return true;
        }

        public void SetLobbyOptions(GameMode mode, bool isArTabletop)
        {
            if (!_isHost)
            {
                return;
            }

            _lobbyMode = mode;
            _lobbyIsAr = isArTabletop;
            BroadcastLobbyState();
            LobbyStateChanged?.Invoke(RoomState);
        }

        public void SetLocalLobbyReady(bool ready)
        {
            if (_isHost)
            {
                _lobbyHostReady = ready;
                BroadcastLobbyState();
                LobbyStateChanged?.Invoke(RoomState);
            }
            else
            {
                _lobbyGuestReady = ready;
                SendActionCommand(ActionCode.LobbyGuestReady, ready ? (byte)1 : (byte)0);
                LobbyStateChanged?.Invoke(RoomState);
            }
        }

        /// <summary>Host launches the networked match across Lobby -> Match_Flat or Match_AR.</summary>
        public void HostLaunchMatchScene()
        {
            if (!_isHost || _lobbyMatchStarted)
            {
                return;
            }

            _lobbyMatchStarted = true;
            EnsureHostAuthoritative();
            if (_lobbyIsAr)
            {
                _hostAuthoritative.StartCalibrationMatch(_lobbyMode, loadStarterRamp: true);
            }
            else
            {
                _hostAuthoritative.StartLocalMatch(_lobbyMode, loadStarterRamp: true);
            }

            _hostAuthoritative.SetUnlimitedBudget(true);
            BroadcastLobbyState();
            BroadcastStateSync();

            string targetScene = _lobbyIsAr ? "Match_AR" : "Match_Flat";
            BroadcastStartScene(targetScene, _lobbyMode);
            MatchSceneLaunchRequested?.Invoke(targetScene, _lobbyMode);
        }

        public void Tick(float deltaTime)
        {
            if (_isHost && _hostAuthoritative != null)
            {
                MatchPhase before = _hostAuthoritative.StateRunner.Phase;
                _hostAuthoritative.Tick(deltaTime);

                if (_hostAuthoritative.StateRunner.Phase != before)
                {
                    BroadcastStateSync();
                }
                else if (_hostAuthoritative.StateRunner.Phase == MatchPhase.BuildPhase ||
                         _hostAuthoritative.StateRunner.Phase == MatchPhase.UpgradeBuildPhase ||
                         _hostAuthoritative.StateRunner.Phase == MatchPhase.Countdown)
                {
                    _stateSyncAccum += deltaTime;
                    if (_stateSyncAccum >= 0.50f)
                    {
                        _stateSyncAccum = 0f;
                        BroadcastStateSync();
                    }
                }

                if (_hostAuthoritative.StateRunner.Phase == MatchPhase.RacePhase)
                {
                    _snapshotSendAccum += deltaTime;
                    if (_snapshotSendAccum >= SnapshotIntervalSec)
                    {
                        _snapshotSendAccum = 0f;
                        BroadcastRaceSnapshot();
                    }
                }
            }
            else if (!_isHost)
            {
                _clientRunner.Step(deltaTime);
            }
        }

        public void StartLocalMatch(GameMode mode = GameMode.SoloPuzzle, bool loadStarterRamp = true)
        {
            if (_isHost && _hostAuthoritative != null)
            {
                _hostAuthoritative.StartLocalMatch(mode, loadStarterRamp);
                _hostAuthoritative.SetUnlimitedBudget(true);
                BroadcastStateSync();
            }
            else
            {
                SendActionCommand(ActionCode.Reset, 0);
            }
        }

        public void StartCalibrationMatch(GameMode mode = GameMode.SoloPuzzle, bool loadStarterRamp = true)
        {
            if (_isHost && _hostAuthoritative != null)
            {
                _hostAuthoritative.StartCalibrationMatch(mode, loadStarterRamp);
                _hostAuthoritative.SetUnlimitedBudget(true);
                BroadcastStateSync();
            }
        }

        public void ConfirmArOriginLocked()
        {
            if (_isHost && _hostAuthoritative != null)
            {
                _hostAuthoritative.ConfirmArOriginLocked();
                BroadcastStateSync();
            }
            else
            {
                SendActionCommand(ActionCode.ArOriginLocked, 1);
            }
        }

        public void ReturnToCalibration()
        {
            if (_isHost && _hostAuthoritative != null)
            {
                _hostAuthoritative.ReturnToCalibration();
                BroadcastStateSync();
            }
        }

        public void ReturnToBuildPreservingTrack()
        {
            if (_isHost && _hostAuthoritative != null)
            {
                _hostAuthoritative.ReturnToBuildPreservingTrack();
                BroadcastStateSync();
            }
        }

        public bool SetTrackingPaused(bool paused)
        {
            if (_isHost && _hostAuthoritative != null)
            {
                bool res = _hostAuthoritative.SetTrackingPaused(paused);
                if (res) BroadcastStateSync();
                return res;
            }

            SendActionCommand(ActionCode.TrackingPaused, paused ? (byte)1 : (byte)0);
            return true;
        }

        public void SetUnlimitedBudget(bool unlimited)
        {
            if (_isHost && _hostAuthoritative != null)
            {
                _hostAuthoritative.SetUnlimitedBudget(unlimited);
                BroadcastStateSync();
            }
            else
            {
                SendActionCommand(ActionCode.SetUnlimited, unlimited ? (byte)1 : (byte)0);
            }
        }

        public void SendPlacePiece(in PlacePieceCommand cmd)
        {
            var stamped = new PlacePieceCommand(cmd.PaletteIndex, cmd.X, cmd.Y, cmd.Z, cmd.RotStepsY, _localOwnerSlot, cmd.Flags);
            if (_isHost && _hostAuthoritative != null)
            {
                _hostAuthoritative.SendPlacePiece(stamped);
                BroadcastStateSync();
                return;
            }

            if (_networkManager == null || !_networkManager.IsConnectedClient) return;
            using var writer = new FastBufferWriter(16, Allocator.Temp);
            writer.WriteValueSafe(stamped.PaletteIndex);
            writer.WriteValueSafe(stamped.X);
            writer.WriteValueSafe(stamped.Y);
            writer.WriteValueSafe(stamped.Z);
            writer.WriteValueSafe(stamped.RotStepsY);
            writer.WriteValueSafe(stamped.Flags);
            _networkManager.CustomMessagingManager.SendNamedMessage(MsgCmdPlace, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
        }

        public void SendRemovePiece(byte x, byte y, byte z, byte ownerSlot)
        {
            if (_isHost && _hostAuthoritative != null)
            {
                _hostAuthoritative.SendRemovePiece(x, y, z, _localOwnerSlot);
                BroadcastStateSync();
                return;
            }

            if (_networkManager == null || !_networkManager.IsConnectedClient) return;
            using var writer = new FastBufferWriter(8, Allocator.Temp);
            writer.WriteValueSafe(x);
            writer.WriteValueSafe(y);
            writer.WriteValueSafe(z);
            _networkManager.CustomMessagingManager.SendNamedMessage(MsgCmdRemove, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
        }

        public void SendRotatePiece(byte x, byte y, byte z, byte newRotStepsY, byte ownerSlot)
        {
            if (_isHost && _hostAuthoritative != null)
            {
                _hostAuthoritative.SendRotatePiece(x, y, z, newRotStepsY, _localOwnerSlot);
                BroadcastStateSync();
                return;
            }

            if (_networkManager == null || !_networkManager.IsConnectedClient) return;
            using var writer = new FastBufferWriter(8, Allocator.Temp);
            writer.WriteValueSafe(x);
            writer.WriteValueSafe(y);
            writer.WriteValueSafe(z);
            writer.WriteValueSafe(newRotStepsY);
            _networkManager.CustomMessagingManager.SendNamedMessage(MsgCmdRotate, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
        }

        public void SendReadyToggle(byte ownerSlot, bool isReady)
        {
            if (_isHost && _hostAuthoritative != null)
            {
                _hostAuthoritative.SendReadyToggle(_localOwnerSlot, isReady);
                BroadcastStateSync();
                return;
            }

            if (_networkManager == null || !_networkManager.IsConnectedClient) return;
            using var writer = new FastBufferWriter(4, Allocator.Temp);
            writer.WriteValueSafe(isReady ? (byte)1 : (byte)0);
            _networkManager.CustomMessagingManager.SendNamedMessage(MsgCmdReady, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
        }

        public bool SendUndo()
        {
            if (_isHost && _hostAuthoritative != null)
            {
                bool ok = _hostAuthoritative.SendUndo();
                if (ok) BroadcastStateSync();
                return ok;
            }

            SendActionCommand(ActionCode.Undo, 0);
            return true;
        }

        public bool SendRedo()
        {
            if (_isHost && _hostAuthoritative != null)
            {
                bool ok = _hostAuthoritative.SendRedo();
                if (ok) BroadcastStateSync();
                return ok;
            }

            SendActionCommand(ActionCode.Redo, 0);
            return true;
        }

        public void SendClearBoard(ushort restoredKp = SimConstants.DefaultStartingKp)
        {
            if (_isHost && _hostAuthoritative != null)
            {
                _hostAuthoritative.SendClearBoard(restoredKp);
                BroadcastStateSync();
                return;
            }

            SendActionCommand(ActionCode.ClearBoard, 0);
        }

        public TrackData ExportTrackData(ushort budgetKp = SimConstants.DefaultStartingKp)
        {
            if (_isHost && _hostAuthoritative != null)
            {
                return _hostAuthoritative.ExportTrackData(budgetKp);
            }

            int count = _clientWorld.CopyActiveRecordsTo(_recordScratch);
            var copy = new PlacedPieceRecord[count];
            Array.Copy(_recordScratch, copy, count);
            return new TrackData(_clientRunner.Mode, budgetKp, copy);
        }

        public bool LoadTrackData(in TrackData data, out RejectReason firstError)
        {
            if (_isHost && _hostAuthoritative != null)
            {
                bool ok = _hostAuthoritative.LoadTrackData(data, out firstError);
                BroadcastStateSync();
                return ok;
            }

            firstError = RejectReason.WrongPhase;
            return false;
        }

        public int ComputePeekTrajectory(Vector3[] outSimPositions, int stepsPerSample = 4, int totalSteps = 100)
        {
            if (_isHost && _hostAuthoritative != null)
            {
                return _hostAuthoritative.ComputePeekTrajectory(outSimPositions, stepsPerSample, totalSteps);
            }

            int count = _clientWorld.CopyActiveRecordsTo(_recordScratch);
            return HostPhysicsRunner.SamplePeekTrajectory(_registry, _recordScratch, count, _clientRunner.Mode, outSimPositions, stepsPerSample, totalSteps);
        }

        public void Shutdown()
        {
            if (_isStarted)
            {
                SendPeerLeavingNotice();
            }

            UnregisterCustomMessageHandlers();
            UnregisterNetworkCallbacks();
            if (_isStarted && _networkManager != null && (_networkManager.IsListening || _networkManager.IsClient))
            {
                _networkManager.Shutdown();
            }

            _isStarted = false;
            _clientToSlot.Clear();
            _lobbyGuestConnected = false;
            _lobbyGuestReady = false;
            _lobbyMatchStarted = false;
            _peerLeftNoticeSent = false;

            if (_hostAuthoritative != null)
            {
                _hostAuthoritative.EventReceived -= HandleHostEvent;
                _hostAuthoritative.SnapshotReceived -= HandleHostSnapshot;
                _hostAuthoritative.BuildStateReceived -= HandleHostBuildState;
                _hostAuthoritative.Dispose();
                _hostAuthoritative = null;
            }
        }

        public void Dispose()
        {
            Shutdown();
            _clientPeekPhysics?.Dispose();
        }

        private void EnsureHostAuthoritative()
        {
            if (_hostAuthoritative != null)
            {
                return;
            }

            _hostAuthoritative = new LocalMatchLink(_registry, _config);
            _hostAuthoritative.EventReceived += HandleHostEvent;
            _hostAuthoritative.SnapshotReceived += HandleHostSnapshot;
            _hostAuthoritative.BuildStateReceived += HandleHostBuildState;
        }

        private void ConfigureTransport(string ip, ushort port, bool isServer)
        {
            if (_networkManager.NetworkConfig != null)
            {
                _networkManager.NetworkConfig.EnableSceneManagement = false;
            }

            if (_networkManager.NetworkConfig?.NetworkTransport is UnityTransport utp)
            {
                if (isServer)
                {
                    utp.SetConnectionData(ip, port, "0.0.0.0");
                }
                else
                {
                    utp.SetConnectionData(ip, port);
                }
            }
        }

        private void RegisterNetworkCallbacks()
        {
            if (_networkManager == null) return;
            _networkManager.OnClientConnectedCallback += OnClientConnected;
            _networkManager.OnClientDisconnectCallback += OnClientDisconnected;
        }

        private void UnregisterNetworkCallbacks()
        {
            if (_networkManager == null) return;
            _networkManager.OnClientConnectedCallback -= OnClientConnected;
            _networkManager.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        private void OnClientConnected(ulong clientId)
        {
            if (_isHost)
            {
                if (clientId == _networkManager.LocalClientId)
                {
                    _clientToSlot[clientId] = 1;
                    return;
                }

                byte assigned = 2;
                _clientToSlot[clientId] = assigned;
                _lobbyGuestConnected = true;
                _peerLeftNoticeSent = false;

                // Resume if a peer had disconnected mid-match
                _hostAuthoritative?.SetPeerDisconnectedPaused(false);

                using (var slotWriter = new FastBufferWriter(4, Allocator.Temp))
                {
                    slotWriter.WriteValueSafe(assigned);
                    _networkManager.CustomMessagingManager.SendNamedMessage(MsgAssignSlot, clientId, slotWriter, NetworkDelivery.ReliableSequenced);
                }

                BroadcastLobbyState();
                LobbyStateChanged?.Invoke(RoomState);

                if (_lobbyMatchStarted && _hostAuthoritative != null)
                {
                    BroadcastStateSync();
                    string scene = _lobbyIsAr ? "Match_AR" : "Match_Flat";
                    using var startWriter = new FastBufferWriter(64, Allocator.Temp);
                    startWriter.WriteValueSafe(scene);
                    startWriter.WriteValueSafe((byte)_lobbyMode);
                    _networkManager.CustomMessagingManager.SendNamedMessage(MsgStartMatchScene, clientId, startWriter, NetworkDelivery.ReliableSequenced);
                }
            }
            else
            {
                RegisterCustomMessageHandlers();
                LobbyStateChanged?.Invoke(RoomState);
            }
        }

        /// <summary>Sends an immediate reliable notice before shutting down so the peer sees the departure right away.</summary>
        public void SendPeerLeavingNotice()
        {
            if (!_isStarted || _networkManager == null || _networkManager.CustomMessagingManager == null)
            {
                return;
            }

            try
            {
                using var writer = new FastBufferWriter(4, Allocator.Temp);
                writer.WriteValueSafe(_localOwnerSlot);
                if (_isHost && _networkManager.IsListening && _networkManager.ConnectedClientsIds.Count > 1)
                {
                    _networkManager.CustomMessagingManager.SendNamedMessageToAll(MsgPeerLeft, writer, NetworkDelivery.ReliableSequenced);
                }
                else if (!_isHost && _networkManager.IsConnectedClient)
                {
                    _networkManager.CustomMessagingManager.SendNamedMessage(MsgPeerLeft, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
                }
            }
            catch
            {
                // Best-effort notification if transport already closing
            }
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (_isHost)
            {
                if (_clientToSlot.Remove(clientId))
                {
                    HandleRemotePeerLeft(leavingSlot: 2);
                }
            }
            else
            {
                HandleRemotePeerLeft(leavingSlot: 1);
            }
        }

        private void OnNetPeerLeft(ulong senderId, FastBufferReader reader)
        {
            reader.ReadValueSafe(out byte leavingSlot);
            if (_isHost && _clientToSlot.ContainsKey(senderId))
            {
                _clientToSlot.Remove(senderId);
            }

            HandleRemotePeerLeft(leavingSlot);
        }

        private void HandleRemotePeerLeft(byte leavingSlot)
        {
            if (_peerLeftNoticeSent)
            {
                return;
            }

            _peerLeftNoticeSent = true;
            if (_isHost)
            {
                _lobbyGuestConnected = _clientToSlot.Count > 1;
                _lobbyGuestReady = false;
                if (_lobbyMatchStarted && _hostAuthoritative != null)
                {
                    _hostAuthoritative.SetPeerDisconnectedPaused(true);
                    BroadcastStateSync();
                }

                BroadcastLobbyState();
                LobbyStateChanged?.Invoke(RoomState);
                PeerDisconnectedNotice?.Invoke(_lobbyMatchStarted
                    ? "PLAYER 2 LEFT THE MATCH (PAUSED)"
                    : "PLAYER 2 LEFT THE ROOM");
            }
            else
            {
                _lobbyGuestConnected = false;
                _lobbyHostReady = false;
                if (_lobbyMatchStarted)
                {
                    _clientRunner.Pause(PauseReason.PeerDisconnected);
                }

                LobbyStateChanged?.Invoke(RoomState);
                PeerDisconnectedNotice?.Invoke(_lobbyMatchStarted
                    ? "HOST LEFT THE MATCH"
                    : "HOST CLOSED THE ROOM");
            }
        }

        private void RegisterCustomMessageHandlers()
        {
            if (_handlersRegistered || _networkManager == null || _networkManager.CustomMessagingManager == null)
            {
                return;
            }

            CustomMessagingManager cm = _networkManager.CustomMessagingManager;
            cm.RegisterNamedMessageHandler(MsgLobbyState, OnNetLobbyState);
            cm.RegisterNamedMessageHandler(MsgAssignSlot, OnNetAssignSlot);
            cm.RegisterNamedMessageHandler(MsgCmdPlace, OnNetCmdPlace);
            cm.RegisterNamedMessageHandler(MsgCmdRemove, OnNetCmdRemove);
            cm.RegisterNamedMessageHandler(MsgCmdRotate, OnNetCmdRotate);
            cm.RegisterNamedMessageHandler(MsgCmdReady, OnNetCmdReady);
            cm.RegisterNamedMessageHandler(MsgCmdAction, OnNetCmdAction);
            cm.RegisterNamedMessageHandler(MsgStateSync, OnNetStateSync);
            cm.RegisterNamedMessageHandler(MsgMatchEvent, OnNetMatchEvent);
            cm.RegisterNamedMessageHandler(MsgRaceSnap, OnNetRaceSnap);
            cm.RegisterNamedMessageHandler(MsgStartMatchScene, OnNetStartMatchScene);
            cm.RegisterNamedMessageHandler(MsgPeerLeft, OnNetPeerLeft);
            _handlersRegistered = true;
        }

        private void UnregisterCustomMessageHandlers()
        {
            if (!_handlersRegistered || _networkManager == null || _networkManager.CustomMessagingManager == null)
            {
                return;
            }

            CustomMessagingManager cm = _networkManager.CustomMessagingManager;
            cm.UnregisterNamedMessageHandler(MsgLobbyState);
            cm.UnregisterNamedMessageHandler(MsgAssignSlot);
            cm.UnregisterNamedMessageHandler(MsgCmdPlace);
            cm.UnregisterNamedMessageHandler(MsgCmdRemove);
            cm.UnregisterNamedMessageHandler(MsgCmdRotate);
            cm.UnregisterNamedMessageHandler(MsgCmdReady);
            cm.UnregisterNamedMessageHandler(MsgCmdAction);
            cm.UnregisterNamedMessageHandler(MsgStateSync);
            cm.UnregisterNamedMessageHandler(MsgMatchEvent);
            cm.UnregisterNamedMessageHandler(MsgRaceSnap);
            cm.UnregisterNamedMessageHandler(MsgStartMatchScene);
            cm.UnregisterNamedMessageHandler(MsgPeerLeft);
            _handlersRegistered = false;
        }

        private void SendActionCommand(ActionCode code, byte flag)
        {
            if (_networkManager == null || !_networkManager.IsConnectedClient) return;
            using var writer = new FastBufferWriter(8, Allocator.Temp);
            writer.WriteValueSafe((byte)code);
            writer.WriteValueSafe(flag);
            _networkManager.CustomMessagingManager.SendNamedMessage(MsgCmdAction, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
        }

        private byte ResolveSenderSlot(ulong senderId)
            => _clientToSlot.TryGetValue(senderId, out byte slot) ? slot : (byte)2;

        private void OnNetAssignSlot(ulong senderId, FastBufferReader reader)
        {
            if (_isHost) return;
            reader.ReadValueSafe(out byte slot);
            _localOwnerSlot = slot;
        }

        private void OnNetLobbyState(ulong senderId, FastBufferReader reader)
        {
            if (_isHost) return;
            reader.ReadValueSafe(out byte mode);
            reader.ReadValueSafe(out byte isAr);
            reader.ReadValueSafe(out byte hostReady);
            reader.ReadValueSafe(out byte guestReady);
            reader.ReadValueSafe(out byte guestConn);
            reader.ReadValueSafe(out byte started);
            reader.ReadValueSafe(out ushort port);
            reader.ReadValueSafe(out string roomName);

            _lobbyMode = (GameMode)mode;
            _lobbyIsAr = isAr != 0;
            _lobbyHostReady = hostReady != 0;
            _lobbyGuestReady = guestReady != 0;
            _lobbyGuestConnected = guestConn != 0;
            _lobbyMatchStarted = started != 0;
            _port = port;
            _roomName = roomName;
            LobbyStateChanged?.Invoke(RoomState);
        }

        private void OnNetStartMatchScene(ulong senderId, FastBufferReader reader)
        {
            if (_isHost) return;
            reader.ReadValueSafe(out string sceneName);
            reader.ReadValueSafe(out byte modeByte);
            _lobbyMode = (GameMode)modeByte;
            _lobbyMatchStarted = true;
            MatchSceneLaunchRequested?.Invoke(sceneName, _lobbyMode);
        }

        private void OnNetCmdPlace(ulong senderId, FastBufferReader reader)
        {
            if (!_isHost || _hostAuthoritative == null) return;
            reader.ReadValueSafe(out ushort palette);
            reader.ReadValueSafe(out byte x);
            reader.ReadValueSafe(out byte y);
            reader.ReadValueSafe(out byte z);
            reader.ReadValueSafe(out byte rot);
            reader.ReadValueSafe(out byte flags);

            byte slot = ResolveSenderSlot(senderId);
            _hostAuthoritative.SendPlacePiece(new PlacePieceCommand(palette, x, y, z, rot, slot, flags));
            BroadcastStateSync();
        }

        private void OnNetCmdRemove(ulong senderId, FastBufferReader reader)
        {
            if (!_isHost || _hostAuthoritative == null) return;
            reader.ReadValueSafe(out byte x);
            reader.ReadValueSafe(out byte y);
            reader.ReadValueSafe(out byte z);

            _hostAuthoritative.SendRemovePiece(x, y, z, ResolveSenderSlot(senderId));
            BroadcastStateSync();
        }

        private void OnNetCmdRotate(ulong senderId, FastBufferReader reader)
        {
            if (!_isHost || _hostAuthoritative == null) return;
            reader.ReadValueSafe(out byte x);
            reader.ReadValueSafe(out byte y);
            reader.ReadValueSafe(out byte z);
            reader.ReadValueSafe(out byte newRot);

            _hostAuthoritative.SendRotatePiece(x, y, z, newRot, ResolveSenderSlot(senderId));
            BroadcastStateSync();
        }

        private void OnNetCmdReady(ulong senderId, FastBufferReader reader)
        {
            if (!_isHost || _hostAuthoritative == null) return;
            reader.ReadValueSafe(out byte ready);
            _hostAuthoritative.SendReadyToggle(ResolveSenderSlot(senderId), ready != 0);
            BroadcastStateSync();
        }

        private void OnNetCmdAction(ulong senderId, FastBufferReader reader)
        {
            if (!_isHost) return;
            reader.ReadValueSafe(out byte codeByte);
            reader.ReadValueSafe(out byte flag);
            var code = (ActionCode)codeByte;

            switch (code)
            {
                case ActionCode.LobbyGuestReady:
                    _lobbyGuestReady = flag != 0;
                    BroadcastLobbyState();
                    LobbyStateChanged?.Invoke(RoomState);
                    return;
                case ActionCode.ClearBoard:
                    _hostAuthoritative?.SendClearBoard();
                    break;
                case ActionCode.Undo:
                    _hostAuthoritative?.SendUndo();
                    break;
                case ActionCode.Redo:
                    _hostAuthoritative?.SendRedo();
                    break;
                case ActionCode.Reset:
                    _hostAuthoritative?.StartLocalMatch(_lobbyMode, loadStarterRamp: true);
                    _hostAuthoritative?.SetUnlimitedBudget(true);
                    break;
                case ActionCode.SetUnlimited:
                    _hostAuthoritative?.SetUnlimitedBudget(flag != 0);
                    break;
                case ActionCode.ArOriginLocked:
                    _hostAuthoritative?.ConfirmArOriginLocked();
                    break;
                case ActionCode.TrackingPaused:
                    _hostAuthoritative?.SetTrackingPaused(flag != 0);
                    break;
            }

            BroadcastStateSync();
        }

        private void BroadcastLobbyState()
        {
            if (!_isHost || _networkManager == null || !_networkManager.IsListening) return;
            using var writer = new FastBufferWriter(128, Allocator.Temp);
            writer.WriteValueSafe((byte)_lobbyMode);
            writer.WriteValueSafe(_lobbyIsAr ? (byte)1 : (byte)0);
            writer.WriteValueSafe(_lobbyHostReady ? (byte)1 : (byte)0);
            writer.WriteValueSafe(_lobbyGuestReady ? (byte)1 : (byte)0);
            writer.WriteValueSafe(_lobbyGuestConnected ? (byte)1 : (byte)0);
            writer.WriteValueSafe(_lobbyMatchStarted ? (byte)1 : (byte)0);
            writer.WriteValueSafe(_port);
            writer.WriteValueSafe(_roomName ?? "MARBLE ARENA");
            _networkManager.CustomMessagingManager.SendNamedMessageToAll(MsgLobbyState, writer, NetworkDelivery.ReliableSequenced);
        }

        private void BroadcastStartScene(string sceneName, GameMode mode)
        {
            if (!_isHost || _networkManager == null || !_networkManager.IsListening) return;
            using var writer = new FastBufferWriter(64, Allocator.Temp);
            writer.WriteValueSafe(sceneName ?? "Match_Flat");
            writer.WriteValueSafe((byte)mode);
            _networkManager.CustomMessagingManager.SendNamedMessageToAll(MsgStartMatchScene, writer, NetworkDelivery.ReliableSequenced);
        }

        private void BroadcastStateSync()
        {
            if (!_isHost || _hostAuthoritative == null || _networkManager == null || !_networkManager.IsListening) return;

            int count = _hostAuthoritative.World.CopyActiveRecordsTo(_recordScratch);
            MatchStateRunner sr = _hostAuthoritative.StateRunner;
            int kpA = _hostAuthoritative.World.GetOwnerKp(1);
            int kpB = _hostAuthoritative.World.GetOwnerKp(2);

            int byteBudget = 64 + count * 10;
            using var writer = new FastBufferWriter(byteBudget, Allocator.Temp);
            writer.WriteValueSafe((byte)sr.Mode);
            writer.WriteValueSafe((byte)sr.Phase);
            writer.WriteValueSafe(sr.PhaseTimeRemaining);
            writer.WriteValueSafe((byte)sr.RoundNumber);
            writer.WriteValueSafe((byte)sr.WinsA);
            writer.WriteValueSafe((byte)sr.WinsB);
            writer.WriteValueSafe(sr.MatchWinnerSlot);
            writer.WriteValueSafe(_hostAuthoritative.UnlimitedBudget ? (byte)1 : (byte)0);
            writer.WriteValueSafe(kpA);
            writer.WriteValueSafe(kpB);
            writer.WriteValueSafe((ushort)count);

            for (int i = 0; i < count; i++)
            {
                PlacedPieceRecord r = _recordScratch[i];
                writer.WriteValueSafe(r.PaletteIndex);
                writer.WriteValueSafe(r.X);
                writer.WriteValueSafe(r.Y);
                writer.WriteValueSafe(r.Z);
                writer.WriteValueSafe(r.RotStepsY);
                writer.WriteValueSafe(r.OwnerSlot);
                writer.WriteValueSafe(r.Flags);
            }

            _networkManager.CustomMessagingManager.SendNamedMessageToAll(MsgStateSync, writer, NetworkDelivery.ReliableSequenced);
        }

        private void OnNetStateSync(ulong senderId, FastBufferReader reader)
        {
            if (_isHost) return;

            reader.ReadValueSafe(out byte modeByte);
            reader.ReadValueSafe(out byte phaseByte);
            reader.ReadValueSafe(out float timeRem);
            reader.ReadValueSafe(out byte round);
            reader.ReadValueSafe(out byte winsA);
            reader.ReadValueSafe(out byte winsB);
            reader.ReadValueSafe(out byte winnerSlot);
            reader.ReadValueSafe(out byte unlim);
            reader.ReadValueSafe(out int kpA);
            reader.ReadValueSafe(out int kpB);
            reader.ReadValueSafe(out ushort count);

            int safeCount = Mathf.Min(count, _recordScratch.Length);
            for (int i = 0; i < safeCount; i++)
            {
                reader.ReadValueSafe(out ushort p);
                reader.ReadValueSafe(out byte x);
                reader.ReadValueSafe(out byte y);
                reader.ReadValueSafe(out byte z);
                reader.ReadValueSafe(out byte rot);
                reader.ReadValueSafe(out byte owner);
                reader.ReadValueSafe(out byte flags);
                _recordScratch[i] = new PlacedPieceRecord(p, x, y, z, rot, owner, flags);
            }

            _clientUnlimitedBudget = unlim != 0;
            _clientValidator.SetUnlimitedBudget(_clientUnlimitedBudget);
            _clientWorld.ApplyMirrorSnapshot((GameMode)modeByte, kpA, kpB, _recordScratch, safeCount, _specs);
            _clientRunner.ApplyMirrorState((GameMode)modeByte, (MatchPhase)phaseByte, timeRem, round, winsA, winsB, winnerSlot);

            EventReceived?.Invoke(new MatchEvent(MatchEventKind.BoardSynchronized, _clientRunner.Phase));
            BuildStateReceived?.Invoke(new BuildStateSync(kpA, kpB, _clientWorld.TotalPieceCount, _clientReadyA, _clientReadyB));
        }

        private void BroadcastRaceSnapshot()
        {
            if (!_isHost || _hostAuthoritative == null || _networkManager == null || !_networkManager.IsListening) return;
            int count = _hostAuthoritative.PhysicsRunner.CopySnapshotsTo(_snapshotBuffer);
            using var writer = new FastBufferWriter(16 + count * 48, Allocator.Temp);
            writer.WriteValueSafe(_hostAuthoritative.PhysicsRunner.ElapsedRaceTimeSec);
            writer.WriteValueSafe((byte)count);
            for (int i = 0; i < count; i++)
            {
                MarbleSnapshot s = _snapshotBuffer[i];
                writer.WriteValueSafe(s.MarbleId);
                writer.WriteValueSafe(s.OwnerSlot);
                writer.WriteValueSafe(s.Position);
                writer.WriteValueSafe(s.Rotation);
                writer.WriteValueSafe(s.Velocity);
                writer.WriteValueSafe(s.StateFlags);
                writer.WriteValueSafe(s.FinishTimeSec);
            }

            _networkManager.CustomMessagingManager.SendNamedMessageToAll(MsgRaceSnap, writer, NetworkDelivery.Unreliable);
        }

        private void OnNetRaceSnap(ulong senderId, FastBufferReader reader)
        {
            if (_isHost) return;
            reader.ReadValueSafe(out float elapsed);
            reader.ReadValueSafe(out byte count);
            int safeCount = Mathf.Min(count, _snapshotBuffer.Length);
            for (int i = 0; i < safeCount; i++)
            {
                reader.ReadValueSafe(out byte id);
                reader.ReadValueSafe(out byte owner);
                reader.ReadValueSafe(out Vector3 pos);
                reader.ReadValueSafe(out Quaternion rot);
                reader.ReadValueSafe(out Vector3 vel);
                reader.ReadValueSafe(out byte flags);
                reader.ReadValueSafe(out float finishTimeSec);
                _snapshotBuffer[i] = new MarbleSnapshot(id, owner, pos, rot, vel, flags, finishTimeSec);
            }

            SnapshotReceived?.Invoke(new RaceSnapshotFrame(elapsed, safeCount, _snapshotBuffer));
        }

        private void HandleHostEvent(MatchEvent evt)
        {
            EventReceived?.Invoke(evt);

            if (_networkManager != null && _networkManager.IsListening)
            {
                using var writer = new FastBufferWriter(24, Allocator.Temp);
                writer.WriteValueSafe((byte)evt.Kind);
                writer.WriteValueSafe((byte)evt.Phase);
                writer.WriteValueSafe((byte)evt.Reason);
                writer.WriteValueSafe(evt.OwnerSlot);
                writer.WriteValueSafe(evt.WinnerSlot);
                writer.WriteValueSafe(evt.IsPhotoFinishDraw ? (byte)1 : (byte)0);
                writer.WriteValueSafe(evt.ElapsedTimeSec);
                _networkManager.CustomMessagingManager.SendNamedMessageToAll(MsgMatchEvent, writer, NetworkDelivery.ReliableSequenced);
            }
        }

        private void OnNetMatchEvent(ulong senderId, FastBufferReader reader)
        {
            if (_isHost) return;
            reader.ReadValueSafe(out byte kind);
            reader.ReadValueSafe(out byte phase);
            reader.ReadValueSafe(out byte reason);
            reader.ReadValueSafe(out byte owner);
            reader.ReadValueSafe(out byte winner);
            reader.ReadValueSafe(out byte draw);
            reader.ReadValueSafe(out float elapsed);

            EventReceived?.Invoke(new MatchEvent(
                (MatchEventKind)kind,
                (MatchPhase)phase,
                (RejectReason)reason,
                owner,
                winner,
                draw != 0,
                elapsed));
        }

        private void HandleHostSnapshot(RaceSnapshotFrame frame) => SnapshotReceived?.Invoke(frame);
        private void HandleHostBuildState(BuildStateSync sync) => BuildStateReceived?.Invoke(sync);
    }
}
