using TankGame.Terrain;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace TankGame.Multiplayer
{
    /// <summary>Optional appearance channel v1. Geometry and damage remain on the existing host stream.</summary>
    public sealed class LanTerrainThemeStream : MonoBehaviour
    {
        private const string MessageName = "TankGame.TerrainAppearance.v1";
        private const int WireSize = 21; // version, session, sequence, theme index
        private TerrainThemeController controller;
        private LanGameplaySession session;
        private NetworkManager manager;
        private ulong token, sequence, received;
        private float nextSend;

        public void Initialize(TerrainThemeController value) => controller = value;

        private void Start()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (session == null) session = root.GetComponentInChildren<LanGameplaySession>();
        }

        private void Update()
        {
            if (session == null || controller == null) return;
            var service = session.Service;
            bool running = service.IsConnected && !session.Adapter.SessionAborted;
            controller.CanSelect = running && service.IsHost;
            var current = running ? service.NetworkManager : null;
            if (current != manager)
            {
                Unbind(); manager = current;
                if (manager != null && manager.CustomMessagingManager != null)
                    manager.CustomMessagingManager.RegisterNamedMessageHandler(MessageName, Receive);
            }
            if (token != session.Adapter.SessionToken)
            { token = session.Adapter.SessionToken; sequence = received = 0; nextSend = 0; }
            if (manager == null || !manager.IsHost || token == 0 || Time.unscaledTime < nextSend) return;
            // Repeated absolute appearance state also covers late joins and a client's handler binding delay.
            nextSend = Time.unscaledTime + 0.25f;
            using (var writer = new FastBufferWriter(WireSize, Allocator.Temp))
            {
                writer.WriteValueSafe((byte)1); writer.WriteValueSafe(token);
                writer.WriteValueSafe(++sequence); writer.WriteValueSafe(controller.SelectedTheme);
                foreach (ulong id in manager.ConnectedClientsIds)
                    if (id != manager.LocalClientId)
                        manager.CustomMessagingManager.SendNamedMessage(MessageName, id, writer, NetworkDelivery.ReliableSequenced);
            }
        }

        private void Receive(ulong sender, FastBufferReader reader)
        {
            if (manager == null || manager.IsServer || !session.Service.IsConnected || session.Adapter.SessionAborted
                || sender != NetworkManager.ServerClientId || reader.Length - reader.Position != WireSize) return;
            reader.ReadValueSafe(out byte version); reader.ReadValueSafe(out ulong incomingToken);
            reader.ReadValueSafe(out ulong frame); reader.ReadValueSafe(out int index);
            if (version != 1 || incomingToken == 0 || incomingToken != session.Adapter.SessionToken
                || frame == 0 || index < 0 || index >= 3) return;
            if (token != incomingToken) { token = incomingToken; received = 0; }
            if (frame <= received) return;
            received = frame;
            if (controller.SelectedTheme != index) controller.ApplyTheme(index);
        }

        private void Unbind()
        {
            if (manager != null && manager.CustomMessagingManager != null)
                manager.CustomMessagingManager.UnregisterNamedMessageHandler(MessageName);
            manager = null;
        }

        private void OnDisable()
        {
            Unbind(); token = sequence = received = 0;
            if (controller != null) controller.CanSelect = false;
        }
    }
}
