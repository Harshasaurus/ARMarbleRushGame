using System;
using System.Collections.Generic;
using MarbleCraft.Sim;
using UnityEngine.UIElements;

namespace MarbleCraft.UI
{
    /// <summary>MVP presenter driving the M5 3-pedestal Multiplayer Lobby view.</summary>
    public sealed class LobbyPresenter : IDisposable
    {
        public readonly struct LanRoomItem
        {
            public readonly string RoomName;
            public readonly string HostIp;
            public readonly ushort Port;
            public readonly byte Mode;
            public readonly bool IsArMode;
            public readonly byte PlayerCount;

            public LanRoomItem(string roomName, string hostIp, ushort port, byte mode, bool isArMode, byte playerCount)
            {
                RoomName = roomName;
                HostIp = hostIp;
                Port = port;
                Mode = mode;
                IsArMode = isArMode;
                PlayerCount = playerCount;
            }
        }

        private readonly VisualElement _root;
        private readonly Button _menuButton;
        private readonly Label _statusLabel;
        private readonly Label _roomInfoLabel;
        private readonly Label _p1StatusLabel;
        private readonly Label _p2StatusLabel;

        private readonly Button _modeDuelButton;
        private readonly Button _modeChaosButton;
        private readonly Button _modeBo3Button;
        private readonly Button _arenaFlatButton;
        private readonly Button _arenaArButton;

        private readonly TextField _ipField;
        private readonly TextField _portField;

        private readonly Button _hostButton;
        private readonly Button _joinButton;
        private readonly Button _readyButton;
        private readonly Button _startButton;
        private readonly Button _leaveButton;
        private readonly ScrollView _lanRoomsList;
        private readonly Label _lanEmptyLabel;

        private GameMode _selectedMode = GameMode.Duel;
        private bool _selectedArTabletop;

        public GameMode SelectedMode => _selectedMode;
        public bool SelectedArTabletop => _selectedArTabletop;

        public event Action MenuRequested;
        public event Action<string, GameMode, bool, ushort> HostRequested;
        public event Action<string, ushort> JoinIpRequested;
        public event Action<string, ushort> LanRoomJoinRequested;
        public event Action<GameMode> ModeChanged;
        public event Action<bool> ArenaChanged;
        public event Action ReadyToggled;
        public event Action StartMatchRequested;
        public event Action LeaveRequested;

        public LobbyPresenter(VisualElement root)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _menuButton = _root.Q<Button>("btn-menu");
            _statusLabel = _root.Q<Label>("lbl-status");
            _roomInfoLabel = _root.Q<Label>("lbl-room-info");
            _p1StatusLabel = _root.Q<Label>("lbl-p1-status");
            _p2StatusLabel = _root.Q<Label>("lbl-p2-status");

            _modeDuelButton = _root.Q<Button>("btn-mode-duel");
            _modeChaosButton = _root.Q<Button>("btn-mode-chaos");
            _modeBo3Button = _root.Q<Button>("btn-mode-bo3");
            _arenaFlatButton = _root.Q<Button>("btn-arena-flat");
            _arenaArButton = _root.Q<Button>("btn-arena-ar");

            _ipField = _root.Q<TextField>("txt-ip");
            _portField = _root.Q<TextField>("txt-port");

            _hostButton = _root.Q<Button>("btn-host");
            _joinButton = _root.Q<Button>("btn-join");
            _readyButton = _root.Q<Button>("btn-ready");
            _startButton = _root.Q<Button>("btn-start");
            _leaveButton = _root.Q<Button>("btn-leave");
            _lanRoomsList = _root.Q<ScrollView>("lan-rooms-list");
            _lanEmptyLabel = _root.Q<Label>("lbl-lan-empty");

            if (_menuButton != null) _menuButton.clicked += OnMenuClicked;
            if (_modeDuelButton != null) _modeDuelButton.clicked += OnDuelClicked;
            if (_modeChaosButton != null) _modeChaosButton.clicked += OnChaosClicked;
            if (_modeBo3Button != null) _modeBo3Button.clicked += OnBo3Clicked;
            if (_arenaFlatButton != null) _arenaFlatButton.clicked += OnFlatClicked;
            if (_arenaArButton != null) _arenaArButton.clicked += OnArClicked;

            if (_hostButton != null) _hostButton.clicked += OnHostClicked;
            if (_joinButton != null) _joinButton.clicked += OnJoinClicked;
            if (_readyButton != null) _readyButton.clicked += OnReadyClicked;
            if (_startButton != null) _startButton.clicked += OnStartClicked;
            if (_leaveButton != null) _leaveButton.clicked += OnLeaveClicked;

            ApplyRoomState(
                inSession: false,
                isHost: false,
                guestConnected: false,
                hostReady: false,
                guestReady: false,
                mode: GameMode.Duel,
                isArTabletop: false,
                hostIp: "127.0.0.1",
                port: 7777,
                statusText: "HOST A ROOM OR JOIN VIA LAN / IP");
        }

        public void SetDefaultIp(string ip)
        {
            if (_ipField != null && !string.IsNullOrWhiteSpace(ip))
            {
                _ipField.SetValueWithoutNotify(ip);
            }
        }

        public void ApplyRoomState(
            bool inSession,
            bool isHost,
            bool guestConnected,
            bool hostReady,
            bool guestReady,
            GameMode mode,
            bool isArTabletop,
            string hostIp,
            ushort port,
            string statusText)
        {
            _selectedMode = mode;
            _selectedArTabletop = isArTabletop;

            if (_statusLabel != null)
            {
                _statusLabel.text = string.IsNullOrEmpty(statusText) ? "READY" : statusText;
            }

            if (_roomInfoLabel != null)
            {
                string safeIp = string.IsNullOrWhiteSpace(hostIp) ? "127.0.0.1" : hostIp;
                _roomInfoLabel.text = inSession ? $"ROOM {safeIp}:{port}" : $"TARGET {safeIp}:{port}";
            }

            if (_p1StatusLabel != null)
            {
                _p1StatusLabel.text = !inSession
                    ? "IDLE"
                    : (hostReady ? "HOST READY" : "HOSTING");
            }

            if (_p2StatusLabel != null)
            {
                if (!inSession || !guestConnected)
                {
                    _p2StatusLabel.text = "OPEN SLOT";
                }
                else
                {
                    _p2StatusLabel.text = guestReady ? "GUEST READY" : "GUEST JOINED";
                }
            }

            bool canEditOptions = !inSession || isHost;
            _modeDuelButton?.SetEnabled(canEditOptions);
            _modeChaosButton?.SetEnabled(canEditOptions);
            _modeBo3Button?.SetEnabled(canEditOptions);
            _arenaFlatButton?.SetEnabled(canEditOptions);
            _arenaArButton?.SetEnabled(canEditOptions);

            _modeDuelButton?.EnableInClassList("opt-btn--selected", mode == GameMode.Duel);
            _modeChaosButton?.EnableInClassList("opt-btn--selected", mode == GameMode.SharedChaos);
            _modeBo3Button?.EnableInClassList("opt-btn--selected", mode == GameMode.BestOf3);
            _arenaFlatButton?.EnableInClassList("opt-btn--selected", !isArTabletop);
            _arenaArButton?.EnableInClassList("opt-btn--selected", isArTabletop);

            _hostButton?.SetEnabled(!inSession);
            _joinButton?.SetEnabled(!inSession);
            _readyButton?.SetEnabled(inSession);
            _leaveButton?.SetEnabled(inSession);
            _startButton?.SetEnabled(inSession && isHost && guestConnected);

            bool localReady = isHost ? hostReady : guestReady;
            _readyButton?.EnableInClassList("act-btn--ready-on", inSession && localReady);
            if (_readyButton != null)
            {
                _readyButton.text = inSession && localReady ? "READY (ON)" : "READY";
            }
        }

        public void SetLanRooms(IReadOnlyList<LanRoomItem> rooms)
        {
            if (_lanRoomsList == null)
            {
                return;
            }

            _lanRoomsList.Clear();
            if (rooms == null || rooms.Count == 0)
            {
                if (_lanEmptyLabel != null)
                {
                    _lanRoomsList.Add(_lanEmptyLabel);
                }

                return;
            }

            for (int i = 0; i < rooms.Count; i++)
            {
                LanRoomItem room = rooms[i];
                var row = new VisualElement();
                row.AddToClassList("lan-room-row");

                string modeTag = ((GameMode)room.Mode) switch
                {
                    GameMode.SharedChaos => "CHAOS",
                    GameMode.BestOf3 => "BO3",
                    _ => "DUEL"
                };
                string arenaTag = room.IsArMode ? "AR" : "DESK";

                var lbl = new Label($"{room.RoomName} · {room.HostIp}:{room.Port} · {modeTag} · {arenaTag}");
                lbl.AddToClassList("lan-room-lbl");
                row.Add(lbl);

                string capturedIp = room.HostIp;
                ushort capturedPort = room.Port;
                var joinBtn = new Button(() => LanRoomJoinRequested?.Invoke(capturedIp, capturedPort))
                {
                    text = "JOIN"
                };
                joinBtn.AddToClassList("mc-btn-amber");
                joinBtn.AddToClassList("lan-join-btn");
                row.Add(joinBtn);

                _lanRoomsList.Add(row);
            }
        }

        public void Dispose()
        {
            if (_menuButton != null) _menuButton.clicked -= OnMenuClicked;
            if (_modeDuelButton != null) _modeDuelButton.clicked -= OnDuelClicked;
            if (_modeChaosButton != null) _modeChaosButton.clicked -= OnChaosClicked;
            if (_modeBo3Button != null) _modeBo3Button.clicked -= OnBo3Clicked;
            if (_arenaFlatButton != null) _arenaFlatButton.clicked -= OnFlatClicked;
            if (_arenaArButton != null) _arenaArButton.clicked -= OnArClicked;

            if (_hostButton != null) _hostButton.clicked -= OnHostClicked;
            if (_joinButton != null) _joinButton.clicked -= OnJoinClicked;
            if (_readyButton != null) _readyButton.clicked -= OnReadyClicked;
            if (_startButton != null) _startButton.clicked -= OnStartClicked;
            if (_leaveButton != null) _leaveButton.clicked -= OnLeaveClicked;
        }

        private ushort ParsePort()
        {
            if (_portField != null && ushort.TryParse(_portField.value, out ushort parsed) && parsed != 0)
            {
                return parsed;
            }

            return 7777;
        }

        private string ReadIp()
        {
            return _ipField != null && !string.IsNullOrWhiteSpace(_ipField.value)
                ? _ipField.value.Trim()
                : "127.0.0.1";
        }

        private void OnMenuClicked() => MenuRequested?.Invoke();
        private void OnDuelClicked() => SelectMode(GameMode.Duel);
        private void OnChaosClicked() => SelectMode(GameMode.SharedChaos);
        private void OnBo3Clicked() => SelectMode(GameMode.BestOf3);

        private void SelectMode(GameMode mode)
        {
            _selectedMode = mode;
            ModeChanged?.Invoke(mode);
        }

        private void OnFlatClicked() => SelectArena(false);
        private void OnArClicked() => SelectArena(true);

        private void SelectArena(bool isAr)
        {
            _selectedArTabletop = isAr;
            ArenaChanged?.Invoke(isAr);
        }

        private void OnHostClicked() => HostRequested?.Invoke("MARBLE ARENA", _selectedMode, _selectedArTabletop, ParsePort());
        private void OnJoinClicked() => JoinIpRequested?.Invoke(ReadIp(), ParsePort());
        private void OnReadyClicked() => ReadyToggled?.Invoke();
        private void OnStartClicked() => StartMatchRequested?.Invoke();
        private void OnLeaveClicked() => LeaveRequested?.Invoke();
    }
}
