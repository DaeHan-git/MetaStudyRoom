
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Firebase.Firestore;
using UnityEngine;

// Firestore 방 관리 서비스
public static class RoomFirestoreService
{
    public const string CollectionName = "rooms";
    public const int MinRoomPasswordLength = 4;
    public const int MaxRoomPasswordLength = 64;
    private const int PasswordIterations = 600000;

    // 비밀번호 원문은 Firestore에 저장하지 않습니다.
    private static Dictionary<string, object> BuildRoomSecret(string password)
    {
        byte[] salt = new byte[16];
        using (var rng = RandomNumberGenerator.Create())
            rng.GetBytes(salt);
        byte[] hash;
        using (var kdf = new Rfc2898DeriveBytes(password, salt, PasswordIterations,
                   HashAlgorithmName.SHA256))
            hash = kdf.GetBytes(32);

        return new Dictionary<string, object>
        {
            { "passwordHash", Convert.ToBase64String(hash) },
            { "salt", Convert.ToBase64String(salt) },
            { "algorithm", "pbkdf2-sha256" },
            { "iterations", PasswordIterations }
        };
    }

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

    // STEP 3: 공개/비공개 여부와 관계없이 활성 방 목록만 조회합니다.
    public static Query ActiveRooms()
    {
        RequireUser();
        return Rooms.WhereEqualTo("status", "active");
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
        bool voiceChat,
        bool isPrivate = false,
        string password = null)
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

        Dictionary<string, object> secret = null;
        if (isPrivate)
        {
            if (string.IsNullOrWhiteSpace(password) ||
                password.Length < MinRoomPasswordLength ||
                password.Length > MaxRoomPasswordLength)
                throw new ArgumentException("입장 비밀번호는 4~64자로 입력해 주세요.");

            // 비용이 큰 해시 계산은 UI 스레드 밖에서 수행합니다.
            secret = await Task.Run(() => BuildRoomSecret(password));
            RequireUser(uid);
            secret["createdAt"] = FieldValue.ServerTimestamp;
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

            { "isPrivate", isPrivate },
            { "status", "active" },
            { "textChat", textChat },
            { "voiceChat", voiceChat },
            { "createdAt", FieldValue.ServerTimestamp },
            { "updatedAt", FieldValue.ServerTimestamp }
        };

        if (isPrivate)
        {
            var db = FirebaseManager.Firestore;
            DocumentReference secretRef = db.Collection("roomSecrets").Document(doc.Id);
            WriteBatch batch = db.StartBatch();
            batch.Set(doc, data);
            batch.Set(secretRef, secret);
            // Salt만 공개합니다. 실제 비밀번호 해시는 계속 비공개입니다.
            batch.Set(db.Collection("roomPasswordParams").Document(doc.Id),
                new Dictionary<string, object> { { "salt", secret["salt"] } });
            await batch.CommitAsync();
        }
        else
        {
            await doc.SetAsync(data);
        }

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

        if (room.Status != "active")
        {
            throw new InvalidOperationException(
                "현재 입장할 수 없는 방이에요.");
        }

        return room;
    }

    // STEP 5: Firestore 규칙으로 비밀번호 검증 및 승인 시각 기록.
    // STEP 6: 실제 입장 시 승인 문서를 트랜잭션에서 1회 사용 처리합니다.
    public static async Task<bool> VerifyPrivatePasswordAsync(
        string uid, string roomId, string password)
    {
        await FirebaseManager.InitializeAsync();
        RequireUser(uid);
        if (string.IsNullOrWhiteSpace(password) ||
            password.Length < MinRoomPasswordLength ||
            password.Length > MaxRoomPasswordLength)
            throw new ArgumentException("입장 비밀번호는 4~64자로 입력해 주세요.");

        RoomRecord room = await GetActiveAsync(uid, roomId);
        if (!room.IsPrivate) throw new InvalidOperationException("비공개 방이 아니에요.");
        if (room.IsFull && !room.MemberUids.Contains(uid))
            throw new InvalidOperationException("방이 가득 찼어요.");

        var db = FirebaseManager.Firestore;
        var parameters = await db.Collection("roomPasswordParams").Document(roomId)
            .GetSnapshotAsync(Source.Server);
        RequireUser(uid);
        if (!parameters.Exists)
            throw new InvalidOperationException("이전 버전에서 생성한 방이에요. 방을 새로 만들어 주세요.");
        byte[] salt = Convert.FromBase64String(parameters.GetValue<string>("salt"));
        string proof = await Task.Run(() =>
        {
            using (var kdf = new Rfc2898DeriveBytes(password, salt, PasswordIterations,
                       HashAlgorithmName.SHA256))
                return Convert.ToBase64String(kdf.GetBytes(32));
        });
        RequireUser(uid);
        string attemptId = Guid.NewGuid().ToString("N");
        var roomRef = Rooms.Document(roomId);
        // 틀린 입력도 먼저 기록하므로 규칙에서 재시도 간격을 제한할 수 있습니다.
        try
        {
            await roomRef.Collection("passwordAttempts").Document(uid).SetAsync(
                new Dictionary<string, object>
                {
                    { "proof", proof },
                    { "attemptId", attemptId },
                    { "attemptedAt", FieldValue.ServerTimestamp }
                });
        }
        catch (FirestoreException e) when (e.ErrorCode == FirestoreError.PermissionDenied)
        {
            throw new InvalidOperationException("10초 후 다시 시도해 주세요. 방 상태와 보안 규칙도 확인해 주세요.");
        }
        RequireUser(uid);
        try
        {
            await roomRef.Collection("joinApprovals").Document(uid).SetAsync(
                new Dictionary<string, object>
                {
                    { "attemptId", attemptId },
                    { "approvedAt", FieldValue.ServerTimestamp }
                });
        }
        catch (FirestoreException e) when (e.ErrorCode == FirestoreError.PermissionDenied)
        {
            return false; // 비밀번호 불일치, 방 종료 또는 검증 조건 불충족
        }
        RequireUser(uid);
        return true;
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
        try
        {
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

                    // 비공개 방의 신규 일반 참여자만 승인을 소비합니다.
                    // 서버 시각 기준 120초/최신 시도 여부는 Firestore Rules에서 검증합니다.
                    if (room.IsPrivate && room.OwnerUid != uid)
                    {
                        DocumentReference approvalRef = roomRef
                            .Collection("joinApprovals").Document(uid);
                        DocumentSnapshot approval = await transaction.GetSnapshotAsync(approvalRef);
                        RequireUser(uid);
                        if (!approval.Exists || approval.ContainsField("consumedAt"))
                            throw new InvalidOperationException(
                                "입장 승인이 없거나 이미 사용됐어요. 비밀번호를 다시 입력해 주세요.");

                        transaction.Update(approvalRef, new Dictionary<string, object>
                        {
                            { "consumedAt", FieldValue.ServerTimestamp }
                        });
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
        }
        catch (FirestoreException e) when (e.ErrorCode == FirestoreError.PermissionDenied)
        {
            throw new InvalidOperationException(
                "입장 권한을 확인하지 못했어요. 비공개 방은 비밀번호를 다시 입력하고, 아바타 권한 및 보안 규칙도 확인해 주세요.", e);
        }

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

        // 입장과 삭제가 동시에 발생해도 같은 방 문서를 기준으로 충돌을 처리합니다.
        DocumentReference roomRef = Rooms.Document(roomId);
        await FirebaseManager.Firestore.RunTransactionAsync(async transaction =>
        {
            RequireUser(uid);
            DocumentSnapshot snapshot = await transaction.GetSnapshotAsync(roomRef);
            RequireUser(uid);
            if (!snapshot.Exists)
                throw new InvalidOperationException("방이 존재하지 않아요.");

            RoomRecord room = RoomRecord.FromSnapshot(snapshot);
            if (!room.IsOwner(uid))
                throw new InvalidOperationException("방장만 방을 삭제할 수 있어요.");
            if (room.Status != "active")
                throw new InvalidOperationException("이미 종료된 방이에요.");
            if (room.CurrentMembers > 0)
                throw new InvalidOperationException("참여자가 있는 방은 삭제할 수 없어요. 모두 퇴장한 후 삭제해 주세요.");

            transaction.Update(roomRef, new Dictionary<string, object>
            {
                { "status", "closed" },
                { "updatedAt", FieldValue.ServerTimestamp }
            });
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
