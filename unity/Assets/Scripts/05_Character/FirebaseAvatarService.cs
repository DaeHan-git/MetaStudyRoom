using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Firestore;

public static class FirebaseAvatarService
{
    public const int RewardAvatarIndex = 3;

    // 아바타 사용 권한 확인
    public static async Task<bool> CanUseAvatarAsync(int index)
    {
        if (index < 0 || index > 3)
            return false;

        await FirebaseManager.InitializeAsync();

        string uid = RoomFirestoreService.RequireUser();

        // 기본 아바타 3종
        if (index < RewardAvatarIndex)
            return true;

        // 보상 아바타 보유 여부 확인
        bool owned =
            await WeeklyRewardService
                .IsRewardAvatarOwnedAsync();

        RoomFirestoreService.RequireUser(uid);

        return owned;
    }

    // 기존 선택 아바타 불러오기
    public static async Task<int> LoadAvatarIndexAsync()
    {
        await FirebaseManager.InitializeAsync();

        string uid = RoomFirestoreService.RequireUser();

        DocumentSnapshot snapshot =
            await FirebaseManager.Firestore
                .Collection("userAvatars")
                .Document(uid)
                .GetSnapshotAsync(Source.Server);

        RoomFirestoreService.RequireUser(uid);

        if (snapshot.Exists &&
            snapshot.TryGetValue<string>(
                "avatarId", out string avatarId))
        {
            for (int i = 0; i < 4; i++)
            {
                if (avatarId != "avatar_" + i)
                    continue;

                bool canUse = await CanUseAvatarAsync(i);

                RoomFirestoreService.RequireUser(uid);

                if (canUse)
                    return i;

                // 보유하지 않은 아바타라면 기본 아바타 사용
                return 0;
            }
        }

        return 0;
    }

    // 선택한 아바타 저장
    public static async Task SaveAvatarAsync(int index)
    {
        if (index < 0 || index > 3)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index));
        }

        await FirebaseManager.InitializeAsync();

        string uid = RoomFirestoreService.RequireUser();

        // 저장하기 전에 사용 권한 재확인
        bool canUse = await CanUseAvatarAsync(index);

        RoomFirestoreService.RequireUser(uid);

        if (!canUse)
        {
            throw new InvalidOperationException(
                "아직 획득하지 않은 아바타입니다.");
        }

        var data = new Dictionary<string, object>
        {
            { "avatarId", "avatar_" + index },
            { "updatedAt", FieldValue.ServerTimestamp }
        };

        await FirebaseManager.Firestore
            .Collection("userAvatars")
            .Document(uid)
            .SetAsync(data);

        RoomFirestoreService.RequireUser(uid);
    }
}
