using System;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(NetworkObject))]
public class NetworkNicknameSync : NetworkBehaviour
{
    [SerializeField] private PlayerNameTag nameTag;

    private NetworkVariable<FixedString128Bytes> networkNickname =
        new NetworkVariable<FixedString128Bytes>(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner);

    private int spawnVersion;

    public override void OnNetworkSpawn()
    {
        int version = ++spawnVersion;

        if (nameTag == null)
            nameTag = GetComponentInChildren<PlayerNameTag>(true);

        networkNickname.OnValueChanged += OnNicknameChanged;
        ApplyNickname(networkNickname.Value);

        // Only the owner of this Player may read its own Firebase profile.
        if (IsOwner)
            _ = LoadNicknameAsync(version);
    }

    private async Task LoadNicknameAsync(int version)
    {
        try
        {
            await FirebaseManager.InitializeAsync();
            if (!IsCurrentSpawn(version)) return;

            string uid = FirebaseManager.CurrentUserId;
            if (string.IsNullOrEmpty(uid))
                throw new InvalidOperationException("로그인한 사용자가 없습니다.");

            string nickname = await AuthManager.GetNicknameAsync(uid);

            // Ignore old requests after despawn or account changes.
            if (!IsCurrentSpawn(version) || FirebaseManager.CurrentUserId != uid)
                return;

            string displayName = FitNickname(nickname.Trim());
            networkNickname.Value = new FixedString128Bytes(displayName);
            ApplyNickname(networkNickname.Value);
            Debug.Log($"[Nickname] 내 닉네임 등록: {displayName}");
        }
        catch (Exception e)
        {
            if (IsCurrentSpawn(version))
                Debug.LogError("[Nickname] 닉네임 조회 실패: " + e);
        }
    }

    private bool IsCurrentSpawn(int version)
    {
        return this != null && IsSpawned && IsOwner && spawnVersion == version;
    }

    private void OnNicknameChanged(FixedString128Bytes previous,
                                   FixedString128Bytes current)
    {
        ApplyNickname(current);
    }

    private void ApplyNickname(FixedString128Bytes value)
    {
        if (nameTag == null)
        {
            Debug.LogWarning("[Nickname] PlayerNameTag 연결 필요", this);
            return;
        }

        string displayName = value.Length == 0 ? "사용자" : value.ToString();
        nameTag.SetName(displayName);
    }

    // 125 UTF-8 bytes; do not split a Unicode text element.
    private static string FitNickname(string nickname)
    {
        const int maxBytes = 125;
        var builder = new StringBuilder();
        var elements = StringInfo.GetTextElementEnumerator(nickname);
        int bytes = 0;
        while (elements.MoveNext())
        {
            string element = elements.GetTextElement();
            int length = Encoding.UTF8.GetByteCount(element);
            if (bytes + length > maxBytes) break;
            builder.Append(element);
            bytes += length;
        }
        return builder.Length == 0 ? "사용자" : builder.ToString();
    }

    public override void OnNetworkDespawn()
    {
        ++spawnVersion;
        networkNickname.OnValueChanged -= OnNicknameChanged;
    }
}
