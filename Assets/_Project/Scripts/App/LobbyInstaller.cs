using System.Collections.Generic;
using MarbleCraft.Core;
using MarbleCraft.Data;
using MarbleCraft.Net;
using MarbleCraft.Sim;
using MarbleCraft.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace MarbleCraft.App
{
    /// <summary>Composition root for the M5 Lobby scene (NGO 2 Host/Client + LAN discovery).</summary>
    public sealed class LobbyInstaller : MonoBehaviour
    {
        [SerializeField] private UIDocument _uiDocument;
        [SerializeField] private PieceRegistrySO _registry;
        [SerializeField] private MatchConfigSO _matchConfig;
        [SerializeField] private string _mainMenuSceneName = "MainMenu";

        private readonly List<LobbyPresenter.LanRoomItem> _uiRoomItems = new List<LobbyPresenter.LanRoomItem>(8);
        private LobbyPresenter _presenter;
        private LanRoomDiscovery _lanDiscovery;
        private NetcodeMatchLink _session;
        private float _beaconAccum;
        private bool _launchingMatch;
        private bool _isLoadingScene;
        private string _stickyNotice;

        private void OnEnable()
        {
            if (_uiDocument == null || _uiDocument.rootVisualElement == null || _registry == null)
            {
                Log.Error("Lobby", "LobbyInstaller references (_uiDocument / _registry) are missing.");
                return;
            }

            _launchingMatch = false;
            _isLoadingScene = false;
            MultiplayerSessionContext.ClearAndDispose();

            _lanDiscovery = new LanRoomDiscovery();
            _lanDiscovery.StartListening();

            _presenter = new LobbyPresenter(_uiDocument.rootVisualElement);
            _presenter.SetDefaultIp(LanRoomDiscovery.GetBestLocalIPv4());
            _presenter.MenuRequested += HandleMenuRequested;
            _presenter.HostRequested += HandleHostRequested;
            _presenter.JoinIpRequested += HandleJoinRequested;
            _presenter.LanRoomJoinRequested += HandleJoinRequested;
            _presenter.ModeChanged += HandleModeChanged;
            _presenter.ArenaChanged += HandleArenaChanged;
            _presenter.ReadyToggled += HandleReadyToggled;
            _presenter.StartMatchRequested += HandleStartMatchRequested;
            _presenter.LeaveRequested += HandleLeaveRequested;
        }

        private void OnDisable()
        {
            if (_presenter != null)
            {
                _presenter.MenuRequested -= HandleMenuRequested;
                _presenter.HostRequested -= HandleHostRequested;
                _presenter.JoinIpRequested -= HandleJoinRequested;
                _presenter.LanRoomJoinRequested -= HandleJoinRequested;
                _presenter.ModeChanged -= HandleModeChanged;
                _presenter.ArenaChanged -= HandleArenaChanged;
                _presenter.ReadyToggled -= HandleReadyToggled;
                _presenter.StartMatchRequested -= HandleStartMatchRequested;
                _presenter.LeaveRequested -= HandleLeaveRequested;
                _presenter.Dispose();
                _presenter = null;
            }

            if (_session != null)
            {
                _session.LobbyStateChanged -= HandleLobbyStateChanged;
                _session.MatchSceneLaunchRequested -= HandleMatchSceneLaunchRequested;
                _session.PeerDisconnectedNotice -= HandlePeerDisconnectedNotice;
            }

            _lanDiscovery?.Dispose();
            _lanDiscovery = null;

            if (!_launchingMatch)
            {
                MultiplayerSessionContext.ClearAndDispose();
                _session = null;
            }
        }

        private void Update()
        {
            if (_lanDiscovery != null)
            {
                if (_lanDiscovery.PollDiscovery(Time.unscaledTime))
                {
                    RefreshLanRoomList();
                }

                if (_session != null && _session.IsHostSession)
                {
                    _beaconAccum += Time.unscaledDeltaTime;
                    if (_beaconAccum >= 0.75f)
                    {
                        _beaconAccum = 0f;
                        LobbyRoomState state = _session.RoomState;
                        _lanDiscovery.SendHostBeacon(
                            state.RoomName,
                            state.HostIp,
                            state.Port,
                            (byte)state.Mode,
                            state.IsArTabletop,
                            (byte)(state.GuestConnected ? 2 : 1));
                    }
                }
            }
        }

        private void HandleHostRequested(string roomName, GameMode mode, bool isArTabletop, ushort port)
        {
            _stickyNotice = null;
            _session = MultiplayerSessionContext.CreateOrAttachPersistentSession(_registry, _matchConfig);
            _session.LobbyStateChanged += HandleLobbyStateChanged;
            _session.MatchSceneLaunchRequested += HandleMatchSceneLaunchRequested;
            _session.PeerDisconnectedNotice += HandlePeerDisconnectedNotice;

            string localIp = LanRoomDiscovery.GetBestLocalIPv4();
            bool ok = _session.StartHost(localIp, port, mode, isArTabletop, roomName);
            if (!ok)
            {
                _presenter?.ApplyRoomState(
                    inSession: false,
                    isHost: false,
                    guestConnected: false,
                    hostReady: false,
                    guestReady: false,
                    mode: mode,
                    isArTabletop: isArTabletop,
                    hostIp: localIp,
                    port: port,
                    statusText: "FAILED TO BIND HOST PORT");
                MultiplayerSessionContext.ClearAndDispose();
                _session = null;
                return;
            }

            _lanDiscovery?.StartBroadcasting();
            _lanDiscovery?.SetHostedRoomInfo(
                roomName,
                localIp,
                port,
                (byte)mode,
                isArTabletop,
                1);
            _beaconAccum = 1.0f; // Send immediate LAN beacon on next Update
            HandleLobbyStateChanged(_session.RoomState);
        }

        private void HandleJoinRequested(string ip, ushort port)
        {
            _stickyNotice = null;
            _session = MultiplayerSessionContext.CreateOrAttachPersistentSession(_registry, _matchConfig);
            _session.LobbyStateChanged += HandleLobbyStateChanged;
            _session.MatchSceneLaunchRequested += HandleMatchSceneLaunchRequested;
            _session.PeerDisconnectedNotice += HandlePeerDisconnectedNotice;

            bool ok = _session.StartClient(ip, port);
            if (!ok)
            {
                _presenter?.ApplyRoomState(
                    inSession: false,
                    isHost: false,
                    guestConnected: false,
                    hostReady: false,
                    guestReady: false,
                    mode: _presenter.SelectedMode,
                    isArTabletop: _presenter.SelectedArTabletop,
                    hostIp: ip,
                    port: port,
                    statusText: $"FAILED TO CONNECT TO {ip}:{port}");
                MultiplayerSessionContext.ClearAndDispose();
                _session = null;
                return;
            }

            _presenter?.ApplyRoomState(
                inSession: true,
                isHost: false,
                guestConnected: false,
                hostReady: false,
                guestReady: false,
                mode: _presenter.SelectedMode,
                isArTabletop: _presenter.SelectedArTabletop,
                hostIp: ip,
                port: port,
                statusText: $"CONNECTING TO {ip}:{port}...");
        }

        private void HandleModeChanged(GameMode mode)
        {
            if (_session != null && _session.IsHostSession)
            {
                _session.SetLobbyOptions(mode, _session.RoomState.IsArTabletop);
            }
            else if (_presenter != null)
            {
                _presenter.ApplyRoomState(
                    inSession: false,
                    isHost: false,
                    guestConnected: false,
                    hostReady: false,
                    guestReady: false,
                    mode: mode,
                    isArTabletop: _presenter.SelectedArTabletop,
                    hostIp: LanRoomDiscovery.GetBestLocalIPv4(),
                    port: NetcodeMatchLink.DefaultPort,
                    statusText: $"MODE: {mode}");
            }
        }

        private void HandleArenaChanged(bool isArTabletop)
        {
            if (_session != null && _session.IsHostSession)
            {
                _session.SetLobbyOptions(_session.RoomState.Mode, isArTabletop);
            }
            else if (_presenter != null)
            {
                _presenter.ApplyRoomState(
                    inSession: false,
                    isHost: false,
                    guestConnected: false,
                    hostReady: false,
                    guestReady: false,
                    mode: _presenter.SelectedMode,
                    isArTabletop: isArTabletop,
                    hostIp: LanRoomDiscovery.GetBestLocalIPv4(),
                    port: NetcodeMatchLink.DefaultPort,
                    statusText: isArTabletop ? "ARENA: AR TABLETOP" : "ARENA: VIRTUAL DESK");
            }
        }

        private void HandleReadyToggled()
        {
            if (_session == null)
            {
                return;
            }

            LobbyRoomState state = _session.RoomState;
            bool localReady = _session.IsHostSession ? state.HostReady : state.GuestReady;
            _session.SetLocalLobbyReady(!localReady);
        }

        private void HandleStartMatchRequested()
        {
            if (_session != null && _session.IsHostSession)
            {
                _session.HostLaunchMatchScene();
            }
        }

        private void HandleLeaveRequested()
        {
            _stickyNotice = null;
            _launchingMatch = false;
            if (_session != null)
            {
                _session.LobbyStateChanged -= HandleLobbyStateChanged;
                _session.MatchSceneLaunchRequested -= HandleMatchSceneLaunchRequested;
                _session.PeerDisconnectedNotice -= HandlePeerDisconnectedNotice;
            }

            MultiplayerSessionContext.ClearAndDispose();
            _session = null;

            _lanDiscovery?.StopBroadcasting();
            _lanDiscovery?.StartListening();

            if (_presenter != null)
            {
                _presenter.ApplyRoomState(
                    inSession: false,
                    isHost: false,
                    guestConnected: false,
                    hostReady: false,
                    guestReady: false,
                    mode: _presenter.SelectedMode,
                    isArTabletop: _presenter.SelectedArTabletop,
                    hostIp: LanRoomDiscovery.GetBestLocalIPv4(),
                    port: NetcodeMatchLink.DefaultPort,
                    statusText: "LEFT ROOM");
            }
        }

        private void HandleLobbyStateChanged(LobbyRoomState state)
        {
            if (_presenter == null || _session == null)
            {
                return;
            }

            bool isHost = _session.IsHostSession;
            if (isHost)
            {
                if (state.GuestConnected)
                {
                    _stickyNotice = null;
                }

                _lanDiscovery?.SetHostedRoomInfo(
                    state.RoomName,
                    state.HostIp,
                    state.Port,
                    (byte)state.Mode,
                    state.IsArTabletop,
                    (byte)(state.GuestConnected ? 2 : 1));
            }

            string status = !string.IsNullOrEmpty(_stickyNotice)
                ? _stickyNotice
                : (isHost
                    ? (state.GuestConnected ? "GUEST JOINED · PRESS START MATCH" : $"HOSTING ON {state.HostIp}:{state.Port}")
                    : (_session.IsConnected ? "CONNECTED TO HOST · PRESS READY" : "CONNECTING..."));

            _presenter.ApplyRoomState(
                inSession: true,
                isHost: isHost,
                guestConnected: state.GuestConnected,
                hostReady: state.HostReady,
                guestReady: state.GuestReady,
                mode: state.Mode,
                isArTabletop: state.IsArTabletop,
                hostIp: state.HostIp,
                port: state.Port,
                statusText: status);
        }

        private void HandlePeerDisconnectedNotice(string message)
        {
            if (_session == null)
            {
                return;
            }

            if (_session.IsHostSession)
            {
                _stickyNotice = message;
                HandleLobbyStateChanged(_session.RoomState);
                return;
            }

            _session.LobbyStateChanged -= HandleLobbyStateChanged;
            _session.MatchSceneLaunchRequested -= HandleMatchSceneLaunchRequested;
            _session.PeerDisconnectedNotice -= HandlePeerDisconnectedNotice;
            MultiplayerSessionContext.ClearAndDispose();
            _session = null;

            _lanDiscovery?.StopBroadcasting();
            _lanDiscovery?.StartListening();

            _presenter?.ApplyRoomState(
                inSession: false,
                isHost: false,
                guestConnected: false,
                hostReady: false,
                guestReady: false,
                mode: _presenter != null ? _presenter.SelectedMode : GameMode.Duel,
                isArTabletop: _presenter != null && _presenter.SelectedArTabletop,
                hostIp: LanRoomDiscovery.GetBestLocalIPv4(),
                port: NetcodeMatchLink.DefaultPort,
                statusText: message);
        }

        private void RefreshLanRoomList()
        {
            if (_presenter == null || _lanDiscovery == null)
            {
                return;
            }

            _uiRoomItems.Clear();
            IReadOnlyList<DiscoveredLanRoom> discovered = _lanDiscovery.Rooms;
            for (int i = 0; i < discovered.Count; i++)
            {
                DiscoveredLanRoom d = discovered[i];
                _uiRoomItems.Add(new LobbyPresenter.LanRoomItem(
                    d.RoomName, d.HostIp, d.GamePort, d.Mode, d.IsArMode, d.PlayerCount));
            }

            _presenter.SetLanRooms(_uiRoomItems);
        }

        private async void HandleMatchSceneLaunchRequested(string sceneName, GameMode mode)
        {
            if (_isLoadingScene)
            {
                return;
            }

            _isLoadingScene = true;
            _launchingMatch = true;
            _lanDiscovery?.StopBroadcasting();
            _lanDiscovery?.StopListening();
            await SceneManager.LoadSceneAsync(sceneName);
        }

        private async void HandleMenuRequested()
        {
            if (_isLoadingScene)
            {
                return;
            }

            _isLoadingScene = true;
            _launchingMatch = false;
            _lanDiscovery?.StopBroadcasting();
            _lanDiscovery?.StopListening();
            MultiplayerSessionContext.ClearAndDispose();
            await SceneManager.LoadSceneAsync(_mainMenuSceneName);
        }
    }
}
