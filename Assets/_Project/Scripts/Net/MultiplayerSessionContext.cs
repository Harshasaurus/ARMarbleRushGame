using MarbleCraft.Data;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace MarbleCraft.Net
{
    /// <summary>Holds an active multiplayer NetcodeMatchLink across Lobby -> Match_Flat / Match_AR scene transitions.</summary>
    public static class MultiplayerSessionContext
    {
        public static NetcodeMatchLink ActiveSession { get; private set; }

        public static bool HasActiveSession => ActiveSession != null && ActiveSession.IsConnected;

        public static NetcodeMatchLink CreateOrAttachPersistentSession(PieceRegistrySO registry, MatchConfigSO config = null)
        {
            ClearAndDispose();
            NetworkManager nm = Object.FindFirstObjectByType<NetworkManager>();
            if (nm == null)
            {
                var go = new GameObject("MarbleCraftNetworkManager");
                nm = go.AddComponent<NetworkManager>();
                var utp = go.AddComponent<UnityTransport>();
                nm.NetworkConfig = new NetworkConfig
                {
                    NetworkTransport = utp,
                    EnableSceneManagement = false
                };
            }
            else if (nm.GetComponent<UnityTransport>() == null)
            {
                var utp = nm.gameObject.AddComponent<UnityTransport>();
                nm.NetworkConfig ??= new NetworkConfig();
                nm.NetworkConfig.NetworkTransport = utp;
                nm.NetworkConfig.EnableSceneManagement = false;
            }
            else if (nm.NetworkConfig == null || nm.NetworkConfig.NetworkTransport == null)
            {
                nm.NetworkConfig ??= new NetworkConfig();
                nm.NetworkConfig.NetworkTransport = nm.GetComponent<UnityTransport>();
                nm.NetworkConfig.EnableSceneManagement = false;
            }

            if (Application.isPlaying)
            {
                Object.DontDestroyOnLoad(nm.gameObject);
            }

            ActiveSession = new NetcodeMatchLink(nm, registry, config);
            return ActiveSession;
        }

        public static void SetActiveSession(NetcodeMatchLink session)
        {
            if (ActiveSession != null && ActiveSession != session)
            {
                ActiveSession.Dispose();
            }

            ActiveSession = session;
        }

        public static void ClearAndDispose()
        {
            if (ActiveSession != null)
            {
                ActiveSession.SendPeerLeavingNotice();
                ActiveSession.Dispose();
                ActiveSession = null;
            }

            if (NetworkManager.Singleton != null)
            {
                GameObject nmObj = NetworkManager.Singleton.gameObject;
                if (Application.isPlaying)
                {
                    Object.Destroy(nmObj);
                }
                else
                {
                    Object.DestroyImmediate(nmObj);
                }
            }
        }
    }
}
