
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Firestore;
using UnityEngine;

// Firestore 방 관리 서비스
public static class RoomFirestoreService
{
    public const string CollectionName = "rooms";

    private static CollectionReference Rooms =>
        FirebaseManager.Firestore.Collection(CollectionName);

    // ========================================
    // 1. 로그인 사용자 확인
    // ========================================
    public static string RequireUser(string expectedUid = null)
    {
        string uid = FirebaseManager.CurrentUserId;

        if (string.IsNullOrEmpty(uid))
            throw new InvalidOperationException(
                "로그인 후 이용해 주세요.");

        if (expectedUid != null && uid != expectedUid)
            throw new InvalidOperationException(
                "로그인 계정이 변경됐어요. 다시 시도해 주세요.");

        return uid;
    }

    // ========================================
    // 2. 활성화된 공개 방 조회
    // ========================================
    public static Query ActivePublicRooms()
    {
        RequireUser();

        return Rooms
            .WhereEqualTo("isPrivate", false)
            .WhereEqualTo("status", "active");
    }

    // ========================================
    // 3. 새로운 스터디룸 생성
    // ========================================
    public static async Task<string> CreateAsync(
        string uid,
        string title,
        string categoryId,
        string mapId,
        int maxMembers,
        bool textChat,
        bool voiceChat)
    {
        await FirebaseManager.InitializeAsync();

        uid = RequireUser(uid);

        title = (title ?? "").Trim();

        if (title.Length == 0 || title.Length > 60)
            throw new ArgumentException(
                "방 제목은 1~60자로 입력해 주세요.");

        if (categoryId != "coding" &&
            categoryId != "language" &&
            categoryId != "certificate")
        {
            throw new ArgumentException(
                "카테고리를 확인해 주세요.");
        }

        if (mapId != "cafe" &&
            mapId != "library" &&
            mapId != "school")
        {
            throw new ArgumentException(
                "맵을 확인해 주세요.");
        }

        if (maxMembers != 2 &&
            maxMembers != 4 &&
            maxMembers != 6 &&
            maxMembers != 8)
        {
            throw new ArgumentException(
                "정원은 2, 4, 6, 8명 중 선택해 주세요.");
        }

        DocumentReference doc = Rooms.Document();

        var data = new Dictionary<string, object>
        {
            { "title", title },
            { "categoryId", categoryId },
            { "mapId", mapId },
            { "ownerUid", uid },
            { "maxMembers", maxMembers },

            // 실제 참여자 UID 목록
            { "memberUids", new List<string>() },

            { "isPrivate", false },
            { "status", "active" },
            { "textChat", textChat },
            { "voiceChat", voiceChat },
            { "createdAt", FieldValue.ServerTimestamp },
            { "updatedAt", FieldValue.ServerTimestamp }
        };

        await doc.SetAsync(data);

        RequireUser(uid);

        Debug.Log("[Firestore] 방 생성 완료: " + doc.Id);

        return doc.Id;
    }

    // ========================================
    // 4. 특정 방 정보 조회
    // ========================================
    public static async Task<RoomRecord> GetActiveAsync(
        string uid,
        string roomId)
    {
        await FirebaseManager.InitializeAsync();

        RequireUser(uid);

        DocumentSnapshot snapshot = await Rooms
            .Document(roomId)
            .GetSnapshotAsync(Source.Server);

        RequireUser(uid);

        if (!snapshot.Exists ||
            snapshot.Metadata.HasPendingWrites)
        {
            throw new InvalidOperationException(
                "방 정보를 서버에서 확인하지 못했어요.");
        }

        RoomRecord room = RoomRecord.FromSnapshot(snapshot);

        if (room.IsPrivate || room.Status != "active")
        {
            throw new InvalidOperationException(
                "현재 입장할 수 없는 방이에요.");
        }

        return room;
    }

    // ========================================
    // 5. 스터디룸 입장
    // ========================================
    public static async Task JoinRoomAsync(
        string uid,
        string roomId,
        int avatarIndex)
    {
        await FirebaseManager.InitializeAsync();

        uid = RequireUser(uid);

        if (avatarIndex < 0 || avatarIndex >= 4)
            throw new ArgumentException(
                "잘못된 아바타 번호입니다.");

        string nickname =
            await AuthManager.GetNicknameAsync(uid);

        RequireUser(uid);

        DocumentReference roomRef =
            Rooms.Document(roomId);

        DocumentReference memberRef = roomRef
            .Collection("members")
            .Document(uid);

        string avatarId = "avatar_" + avatarIndex;

        // 동시에 여러 사용자가 입장해도
        // 최대 인원을 초과하지 않도록 Transaction 사용
        await FirebaseManager.Firestore
            .RunTransactionAsync(async transaction =>
            {
                RequireUser(uid);

                DocumentSnapshot roomSnapshot =
                    await transaction.GetSnapshotAsync(roomRef);

                DocumentSnapshot memberSnapshot =
                    await transaction.GetSnapshotAsync(memberRef);

                RequireUser(uid);

                if (!roomSnapshot.Exists)
                {
                    throw new InvalidOperationException(
                        "방이 존재하지 않습니다.");
                }

                RoomRecord room =
                    RoomRecord.FromSnapshot(roomSnapshot);

                if (room.Status != "active")
                {
                    throw new InvalidOperationException(
                        "이미 종료된 방입니다.");
                }

                if (room.IsPrivate)
                {
                    throw new InvalidOperationException(
                        "비공개 방에는 입장할 수 없습니다.");
                }

                List<string> members =
                    new List<string>(room.MemberUids);

                // 이미 참여 중인 사용자
                if (members.Contains(uid))
                {
                    if (!memberSnapshot.Exists)
                    {
                        throw new InvalidOperationException(
                            "방 참여 정보가 일치하지 않습니다.");
                    }

                    transaction.Update(
                        memberRef,
                        new Dictionary<string, object>
                        {
                            { "avatarId", avatarId },
                            {
                                "updatedAt",
                                FieldValue.ServerTimestamp
                            }
                        });

                    return;
                }

                // 참여 정보 불일치 검사
                if (memberSnapshot.Exists)
                {
                    throw new InvalidOperationException(
                        "기존 참여 정보 확인이 필요합니다.");
                }

                // 최대 인원 확인
                if (members.Count >= room.MaxMembers)
                {
                    throw new InvalidOperationException(
                        "방이 가득 찼습니다.");
                }

                members.Add(uid);

                // 방 참여자 UID 목록 갱신
                transaction.Update(
                    roomRef,
                    new Dictionary<string, object>
                    {
                        { "memberUids", members },
                        {
                            "updatedAt",
                            FieldValue.ServerTimestamp
                        }
                    });

                // 참여자 상세 정보 생성
                transaction.Set(
                    memberRef,
                    new Dictionary<string, object>
                    {
                        { "nickname", nickname },
                        { "avatarId", avatarId },
                        { "seatId", "" },
                        { "studyStatus", "idle" },
                        {
                            "joinedAt",
                            FieldValue.ServerTimestamp
                        },
                        {
                            "updatedAt",
                            FieldValue.ServerTimestamp
                        }
                    });
            });

        RequireUser(uid);

        Debug.Log("[Firestore] 방 입장 완료: " + roomId);
        Debug.Log("[Firestore] 아바타: " + avatarId);
    }

    // ========================================
    // 6. 스터디룸 퇴장
    // ========================================
    public static async Task LeaveRoomAsync(
        string uid,
        string roomId)
    {
        await FirebaseManager.InitializeAsync();

        uid = RequireUser(uid);

        DocumentReference roomRef =
            Rooms.Document(roomId);

        DocumentReference memberRef = roomRef
            .Collection("members")
            .Document(uid);

        await FirebaseManager.Firestore
            .RunTransactionAsync(async transaction =>
            {
                RequireUser(uid);

                DocumentSnapshot roomSnapshot =
                    await transaction.GetSnapshotAsync(roomRef);

                DocumentSnapshot memberSnapshot =
                    await transaction.GetSnapshotAsync(memberRef);

                RequireUser(uid);

                if (!roomSnapshot.Exists)
                    return;

                RoomRecord room =
                    RoomRecord.FromSnapshot(roomSnapshot);

                List<string> members =
                    new List<string>(room.MemberUids);

                if (!members.Contains(uid))
                {
                    if (memberSnapshot.Exists)
                    {
                        throw new InvalidOperationException(
                            "방 참여 정보가 일치하지 않습니다.");
                    }

                    return;
                }

                if (!memberSnapshot.Exists)
                {
                    throw new InvalidOperationException(
                        "참여자 문서가 존재하지 않습니다.");
                }

                members.Remove(uid);

                // 참여자 UID 제거
                transaction.Update(
                    roomRef,
                    new Dictionary<string, object>
                    {
                        { "memberUids", members },
                        {
                            "updatedAt",
                            FieldValue.ServerTimestamp
                        }
                    });

                // 참여자 상세 문서 삭제
                transaction.Delete(memberRef);
            });

        RequireUser(uid);

        Debug.Log("[Firestore] 방 퇴장 완료: " + roomId);
    }

    // ========================================
    // 7. 방 종료 (방장 전용)
    // ========================================
    public static async Task CloseAsync(
        string uid,
        string roomId)
    {
        await FirebaseManager.InitializeAsync();

        RequireUser(uid);

        // 방장 권한은 Firestore 보안 규칙에서도 검사
        await Rooms.Document(roomId)
            .UpdateAsync(
                new Dictionary<string, object>
                {
                    { "status", "closed" },
                    {
                        "updatedAt",
                        FieldValue.ServerTimestamp
                    }
                });

        RequireUser(uid);

        Debug.Log("[Firestore] 방 종료 완료: " + roomId);
    }

    // ========================================
    // 8. 방 참여자 목록 조회
    // ========================================
    public static async Task<QuerySnapshot> GetMembersAsync(
        string uid,
        string roomId)
    {
        await FirebaseManager.InitializeAsync();

        RequireUser(uid);

        QuerySnapshot snapshot = await Rooms
            .Document(roomId)
            .Collection("members")
            .GetSnapshotAsync(Source.Server);

        RequireUser(uid);

        return snapshot;
    }
}


// ========================================
// 스터디룸 데이터 클래스
// ========================================
public sealed class RoomRecord
{
    public string Id;
    public string Title;
    public string CategoryId;
    public string MapId;
    public string OwnerUid;
    public string Status;

    public int MaxMembers;

    public bool IsPrivate;
    public bool TextChat;
    public bool VoiceChat;

    public DateTime CreatedAtUtc;

    // 현재 참여자 UID 목록
    public List<string> MemberUids = new List<string>();

    // 현재 참여 인원
    public int CurrentMembers => MemberUids.Count;

    // 정원 초과 여부
    public bool IsFull => CurrentMembers >= MaxMembers;

    // 방장 여부 확인
    public bool IsOwner(string uid)
    {
        return OwnerUid == uid;
    }

    // Firestore 데이터를 RoomRecord로 변환
    public static RoomRecord FromSnapshot(
        DocumentSnapshot doc)
    {
        // 기존 방에는 memberUids가 없을 수도 있음
        List<string> members = new List<string>();

        if (doc.TryGetValue(
            "memberUids",
            out List<string> savedMembers))
        {
            if (savedMembers != null)
                members = savedMembers;
        }

        return new RoomRecord
        {
            Id = doc.Id,

            Title = doc.GetValue<string>("title"),

            CategoryId =
                doc.GetValue<string>("categoryId"),

            MapId =
                doc.GetValue<string>("mapId"),

            OwnerUid =
                doc.GetValue<string>("ownerUid"),

            Status =
                doc.GetValue<string>("status"),

            MaxMembers = checked(
                (int)doc.GetValue<long>("maxMembers")),

            IsPrivate =
                doc.GetValue<bool>("isPrivate"),

            TextChat =
                doc.GetValue<bool>("textChat"),

            VoiceChat =
                doc.GetValue<bool>("voiceChat"),

            CreatedAtUtc =
                doc.GetValue<Timestamp>("createdAt")
                    .ToDateTime(),

            MemberUids = members
        };
    }
}


// ========================================
// 씬 이동 시 선택한 방 정보 유지
// ========================================
public static class RoomSelectionContext
{
    private static RoomRecord selected;
    private static string selectedByUid;

    public static RoomRecord SelectedRoom =>
        FirebaseManager.IsSignedIn &&
        FirebaseManager.CurrentUserId == selectedByUid
            ? selected
            : null;

    public static string RoomId => SelectedRoom?.Id;

    public static void Select(
        RoomRecord room,
        string uid)
    {
        RoomFirestoreService.RequireUser(uid);

        selected = room;
        selectedByUid = uid;
    }

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Clear()
    {
        selected = null;
        selectedByUid = null;
    }
}
