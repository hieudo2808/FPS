using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>Leaves on purpose: a host tells its clients first, whether it disconnects or quits the game.</summary>
    public sealed class SessionExit
    {
        internal const string HostEndedMessage = "FPS/HostEndedSession";
        // QA D6-03: a host quitting with clients tells them first; the menu explains a disconnect the player did not choose.
        internal bool applicationQuitting;
        private bool quitAccepted;
        private bool hostQuitPending;
        private bool hostQuitReady;
        internal string pendingMenuNotice;

        private readonly NetworkGameManager game;

        public SessionExit(NetworkGameManager game) => this.game = game;

        public async Task DisconnectAsync()
        {
            if (game.State == SessionState.ShuttingDown)
                return;

            game.intentionalShutdown = true;
            pendingMenuNotice = null;
            game.LoadingOverlay.BeginMenuLoading();
            game.sessionCoordinator.CancelActive(SessionState.ShuttingDown);
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && manager.IsListening && manager.IsServer)
            {
                if (NotifySessionEnding(manager))
                    await Task.Delay(TimeSpan.FromSeconds(HostQuitPolicy.NotifySeconds));

                if (manager != null && manager.IsListening && manager.IsServer)
                {
                    // Keep a reason for peers which missed the notice.
                    foreach (ulong clientId in new List<ulong>(manager.ConnectedClientsIds))
                        if (clientId != manager.LocalClientId)
                            manager.DisconnectClient(clientId, SessionDisconnectReason.HostEndedSession.ToString());
                }
            }

            game.LastDisconnectMessage = SessionDisconnectReason.UserLeft.ToString();
            await game.Teardown.CleanupAndReturnToMenuAsync();
        }

        internal bool IsAppExiting => applicationQuitting || quitAccepted
#if UNITY_EDITOR
            || !UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode
#endif
            ;

        /// <summary>The menu line for the last disconnect the player did not choose, once; null when there is none.</summary>
        public string ConsumeMenuNotice()
        {
            string notice = DisconnectNoticeCopy.For(pendingMenuNotice);
            pendingMenuNotice = null;
            return notice;
        }

        internal bool OnWantsToQuit()
        {
            NetworkManager manager = NetworkManager.Singleton;
            bool server = manager != null && manager.IsListening && manager.IsServer;
            int peers = server ? manager.ConnectedClientsIds.Count - (manager.IsHost ? 1 : 0) : 0;
            if (!game.isActiveAndEnabled || !HostQuitPolicy.ShouldDefer(server, peers, hostQuitPending, hostQuitReady))
            {
                quitAccepted = true;
                return true;
            }

            if (!hostQuitPending)
            {
                hostQuitPending = true;
                Application.runInBackground = true;
                game.StartCoroutine(NotifyClientsThenQuit(manager));
            }

            return false;
        }

        private static bool NotifySessionEnding(NetworkManager manager)
        {
            var clients = new List<ulong>(manager.ConnectedClientsIds);
            clients.Remove(NetworkManager.ServerClientId);
            if (clients.Count == 0 || manager.CustomMessagingManager == null) return false;
            using (var writer = new FastBufferWriter(1, Allocator.Temp))
            {
                // Let NGO and the transport send the notice while the peers are still connected.
                manager.CustomMessagingManager.SendNamedMessage(HostEndedMessage, clients, writer);
            }

            return true;
        }

        private IEnumerator NotifyClientsThenQuit(NetworkManager manager)
        {
            game.intentionalShutdown = true;
            if (NotifySessionEnding(manager))
                yield return new WaitForSecondsRealtime(HostQuitPolicy.NotifySeconds);
            if (manager != null && manager.IsListening)
            {
                // Keep the disconnect reason for peers that did not handle the notice.
                var clients = new List<ulong>(manager.ConnectedClientsIds);
                foreach (ulong clientId in clients)
                    if (clientId != NetworkManager.ServerClientId)
                        manager.DisconnectClient(clientId, SessionDisconnectReason.HostEndedSession.ToString());
                yield return null;
            }

            hostQuitReady = true;
            Application.Quit();
        }
    }
}
