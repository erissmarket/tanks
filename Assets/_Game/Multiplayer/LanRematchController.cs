using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using TankGame.Core;

namespace TankGame.Multiplayer
{
    /// <summary>Consent belongs to one completed match generation; only the host starts its replacement.</summary>
    public sealed class LanRematchController : MonoBehaviour
    {
        public const string RequestMessage = "TankGame.RematchRequest.v6";
        public const string StatusMessage = "TankGame.RematchStatus.v6";
        private LanGameplaySession session;
        private NetworkManager manager;
        private ulong generation, revision, lastRevision;
        private bool hostReady, clientReady, starting, pending, announced;
        public bool HostReady => hostReady;
        public bool ClientReady => clientReady;
        public bool IsStarting => starting;
        public bool LocalReady => session != null && (session.Adapter.LocalPlayerIndex == 0 ? hostReady : clientReady);
        public bool RequestPending => pending;
        public bool CanRequest => session != null && manager != null && session.Service.IsConnected
            && !session.Adapter.SessionAborted && session.Adapter.LocalPlayerIndex >= 0 && !starting
            && session.Adapter.ObservedState == MatchState.MatchEnded
            && session.Stream.Latest != null && session.Stream.Latest.Session == session.Adapter.SessionToken
            && session.Stream.Latest.State == MatchState.MatchEnded
            && (!manager.IsHost || session.Adapter.HasPlayingPeers);

        public void Initialize(LanGameplaySession owner)
        {
            if (session != null) throw new InvalidOperationException("Initialize rematch coordination once.");
            session = owner != null ? owner : throw new ArgumentNullException(nameof(owner));
            session.Adapter.SessionEnded += ClearReadiness;
        }

        public bool RequestRematch()
        {
            RefreshGeneration();
            if (!CanRequest || LocalReady || pending) return false;
            if (manager.IsHost) { hostReady = true; Publish(); TryStart(); }
            else
            {
                using (var writer = new FastBufferWriter(9, Allocator.Temp))
                {
                    writer.WriteValueSafe(GameplayNetworkCommand.ProtocolVersion);
                    writer.WriteValueSafe(session.Adapter.SessionToken);
                    manager.CustomMessagingManager.SendNamedMessage(RequestMessage, NetworkManager.ServerClientId,
                        writer, NetworkDelivery.ReliableSequenced);
                }
                pending = true;
            }
            return true; // A client has requested consent, not started a match.
        }

        private void Update()
        {
            if (session == null) return;
            var current = session.Service.IsRunning && session.Service.State != MultiplayerState.Stopping
                ? session.Service.NetworkManager : null;
            if (current != manager)
            {
                Unbind(); manager = current;
                if (manager != null && manager.CustomMessagingManager != null)
                {
                    manager.CustomMessagingManager.RegisterNamedMessageHandler(RequestMessage, ReceiveRequest);
                    manager.CustomMessagingManager.RegisterNamedMessageHandler(StatusMessage, ReceiveStatus);
                }
            }
            RefreshGeneration();
            if (manager == null || !session.Service.IsConnected || session.Adapter.SessionAborted)
            { ClearReadiness(); return; }
            if (manager.IsHost && CanRequest && !announced) { announced = true; Publish(); }
        }

        private void RefreshGeneration()
        {
            if (session == null || generation == session.Adapter.SessionToken) return;
            generation = session.Adapter.SessionToken; revision = lastRevision = 0;
            ClearReadiness();
        }

        private void ReceiveRequest(ulong sender, FastBufferReader reader)
        {
            if (manager == null || !manager.IsHost || reader.Length - reader.Position != 9) return;
            reader.ReadValueSafe(out byte version); reader.ReadValueSafe(out ulong token);
            RefreshGeneration();
            if (version != GameplayNetworkCommand.ProtocolVersion || token != generation || !CanRequest
                || session.Adapter.PlayerForSender(sender) != 1 || clientReady) return;
            clientReady = true;
            Publish(); TryStart();
        }

        private void TryStart()
        {
            if (!CanRequest || !hostReady || !clientReady || !session.Adapter.HasPlayingPeers) return;
            starting = true; // Consume this consent before any lifecycle callbacks can re-enter.
            try
            {
                if (!session.StartAgreedRematch()) { ClearReadiness(); Publish(); }
                // Starting/context/snapshots communicate the new generation through the existing reliable flow.
            }
            catch
            {
                ClearReadiness(); session.Disconnect();
                throw;
            }
        }

        private void Publish()
        {
            if (manager == null || !manager.IsHost || !session.Service.IsConnected) return;
            using (var writer = new FastBufferWriter(18, Allocator.Temp))
            {
                writer.WriteValueSafe(GameplayNetworkCommand.ProtocolVersion); writer.WriteValueSafe(generation);
                writer.WriteValueSafe(++revision); writer.WriteValueSafe((byte)((hostReady ? 1 : 0) | (clientReady ? 2 : 0)));
                foreach (ulong peer in manager.ConnectedClientsIds) if (peer != manager.LocalClientId)
                    manager.CustomMessagingManager.SendNamedMessage(StatusMessage, peer, writer, NetworkDelivery.ReliableSequenced);
            }
        }

        private void ReceiveStatus(ulong sender, FastBufferReader reader)
        {
            if (manager == null || manager.IsHost || !session.Service.IsConnected || session.Adapter.SessionAborted
                || sender != NetworkManager.ServerClientId || reader.Length - reader.Position != 18) return;
            reader.ReadValueSafe(out byte version); reader.ReadValueSafe(out ulong token);
            reader.ReadValueSafe(out ulong sequence); reader.ReadValueSafe(out byte flags);
            RefreshGeneration();
            if (version != GameplayNetworkCommand.ProtocolVersion || token != generation || generation == 0
                || sequence <= lastRevision || flags > 3 || session.Adapter.ObservedState != MatchState.MatchEnded) return;
            lastRevision = sequence; hostReady = (flags & 1) != 0; clientReady = (flags & 2) != 0;
            pending = false;
        }

        private void ClearReadiness() { hostReady = clientReady = starting = pending = announced = false; }
        private void Unbind()
        {
            if (manager != null && manager.CustomMessagingManager != null)
            {
                manager.CustomMessagingManager.UnregisterNamedMessageHandler(RequestMessage);
                manager.CustomMessagingManager.UnregisterNamedMessageHandler(StatusMessage);
            }
            manager = null; generation = revision = lastRevision = 0; ClearReadiness();
        }
        private void OnEnable() { if (session != null) session.Adapter.SessionEnded += ClearReadiness; }
        private void OnDisable()
        {
            if (session != null) session.Adapter.SessionEnded -= ClearReadiness;
            Unbind();
        }
    }
}
