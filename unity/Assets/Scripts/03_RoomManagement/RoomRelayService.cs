using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Firebase.Firestore;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;

// Firebase 로그인은 유지하고 UGS 인증은 Relay 용도로만 사용합니다.
public static class RoomRelayService
{
    private const string ConnectionType = "dtls";

    private static async Task EnsureRelayAuthAsync(string uid)
    {
        RoomFirestoreService.RequireUser(uid);
        // 같은 기기에서 Firebase 계정을 바꿔 테스트할 때도 UGS 프로필 분리.
        string profile;
        using (var sha = SHA256.Create())
        {
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(uid));
            profile = "ms_" + BitConverter.ToString(hash, 0, 12)
                .Replace("-", "").ToLowerInvariant();
        }

        await UnityServices.InitializeAsync();
        var auth = AuthenticationService.Instance;
        if (auth.Profile != profile)
        {
            if (auth.IsSignedIn) auth.SignOut();
            auth.SwitchProfile(profile);
        }
        if (!auth.IsSignedIn) await auth.SignInAnonymouslyAsync();
        RoomFirestoreService.RequireUser(uid);
    }

    private static DocumentReference Session(string roomId) =>
        FirebaseManager.Firestore.Collection("rooms").Document(roomId)
            .Collection("network").Document("session");

    public static async Task<string> PrepareHostAsync(
        string uid, int maxMembers, UnityTransport transport)
    {
        await EnsureRelayAuthAsync(uid);
        // Relay의 maxConnections는 Host를 제외한 참여자 수입니다.
        var allocation = await RelayService.Instance.CreateAllocationAsync(maxMembers - 1);
        string code = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
        RoomFirestoreService.RequireUser(uid);
        transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, ConnectionType));
        return code;
    }

    public static async Task PrepareClientAsync(
        string uid, string roomId, string ownerUid, UnityTransport transport)
    {
        RoomFirestoreService.RequireUser(uid);
        var doc = await Session(roomId).GetSnapshotAsync(Source.Server);
        RoomFirestoreService.RequireUser(uid);
        if (!doc.Exists || doc.GetValue<string>("hostUid") != ownerUid)
            throw new InvalidOperationException("방장이 아직 입장하지 않았거나 방 연결이 종료됐어요.");
        string code = doc.GetValue<string>("joinCode");
        await EnsureRelayAuthAsync(uid);
        var allocation = await RelayService.Instance.JoinAllocationAsync(code);
        RoomFirestoreService.RequireUser(uid);
        transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, ConnectionType));
    }

    // Host 맵 로딩 완료 후에만 참여자가 접속 코드를 조회할 수 있게 게시합니다.
    public static async Task PublishAsync(string uid, string roomId, string code, string sessionId)
    {
        RoomFirestoreService.RequireUser(uid);
        await Session(roomId).SetAsync(new Dictionary<string, object>
        {
            { "hostUid", uid },
            { "joinCode", code },
            { "sessionId", sessionId },
            { "updatedAt", FieldValue.ServerTimestamp }
        });
        RoomFirestoreService.RequireUser(uid);
    }

    // 다른 Host 실행이 덮어쓴 세션을 실수로 삭제하지 않도록 ID 확인.
    public static async Task RemoveSessionAsync(string uid, string roomId, string sessionId)
    {
        if (string.IsNullOrEmpty(sessionId)) return;
        RoomFirestoreService.RequireUser(uid);
        var doc = Session(roomId);
        await FirebaseManager.Firestore.RunTransactionAsync(async tx =>
        {
            var snapshot = await tx.GetSnapshotAsync(doc);
            RoomFirestoreService.RequireUser(uid);
            if (snapshot.Exists &&
                snapshot.TryGetValue("sessionId", out string existingId) &&
                existingId == sessionId && snapshot.GetValue<string>("hostUid") == uid)
                tx.Delete(doc);
        });
    }
}
