
using UnityEngine;
using Unity.Netcode;

public class NetworkAvatarSync : NetworkBehaviour
{
    [Header("아바타 외형 변경")]
    [SerializeField]
    private PlayerAvatarLoader avatarLoader;

    // 멀티플레이에서 아바타 번호 공유
    private NetworkVariable<int> avatarIndex =
        new NetworkVariable<int>(
            -1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner
        );

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (avatarLoader == null)
        {
            avatarLoader =
                GetComponent<PlayerAvatarLoader>();
        }

        if (avatarLoader == null)
        {
            Debug.LogError(
                "[NetworkAvatarSync] Loader 연결 누락",
                this);
            return;
        }

        // 아바타 번호가 변경되면 외형 변경
        avatarIndex.OnValueChanged += OnAvatarChanged;

        // 자신의 캐릭터인 경우
        if (IsOwner)
        {
            int selectedIndex = Mathf.Clamp(
                PlayerPrefs.GetInt(
                    "SelectedAvatarIndex", 0),
                0, 3
            );

            avatarIndex.Value = selectedIndex;
        }

        // 현재 아바타 외형 적용
        ApplyAvatar(avatarIndex.Value);
    }

    private void OnAvatarChanged(
        int previousIndex,
        int newIndex)
    {
        ApplyAvatar(newIndex);
    }

    private void ApplyAvatar(int index)
    {
        if (index < 0 || index >= 4)
            return;

        if (avatarLoader == null)
            return;

        if (avatarLoader.TryApplySelectedAvatar(index))
        {
            Debug.Log(
                $"[NetworkAvatarSync] " +
                $"Client: {OwnerClientId}, " +
                $"Avatar: avatar_{index}");
        }
    }

    public override void OnNetworkDespawn()
    {
        avatarIndex.OnValueChanged -= OnAvatarChanged;

        base.OnNetworkDespawn();
    }
}
