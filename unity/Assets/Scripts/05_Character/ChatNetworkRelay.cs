using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
public class ChatNetworkRelay : NetworkBehaviour
{
    public static ChatNetworkRelay Instance { get; private set; }

    public override void OnNetworkSpawn()
    {
        if (Instance != null && Instance != this)
        {
            if (IsServer && NetworkObject != null && NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn();
            }
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void SendChatMessage(string sender, string message, string timestamp)
    {
        if (!IsSpawned || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
        {
            var localChat = FindFirstObjectByType<RoomChatManager>(FindObjectsInactive.Include);
            localChat?.ReceiveNetworkMessage(sender, message, timestamp);
            return;
        }

        SubmitChatServerRpc(sender, message, timestamp);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void SubmitChatServerRpc(string sender, string message, string timestamp)
    {
        BroadcastChatClientRpc(sender, message, timestamp);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void BroadcastChatClientRpc(string sender, string message, string timestamp)
    {
        var chatManager = FindFirstObjectByType<RoomChatManager>(FindObjectsInactive.Include);
        chatManager?.ReceiveNetworkMessage(sender, message, timestamp);
    }
}