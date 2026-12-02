
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Firestore;

public static class FirebaseAvatarService
{
    // 사용자별 아바타 불러오기
    public static async Task<int> LoadAvatarIndexAsync()
    {
        await FirebaseManager.InitializeAsync();

        string uid = FirebaseManager.CurrentUserId;

        if (string.IsNullOrEmpty(uid))
            throw new Exception("로그인이 필요합니다.");

        var snapshot = await FirebaseManager.Firestore
            .Collection("userAvatars")
            .Document(uid)
            .GetSnapshotAsync(Source.Server);

        if (FirebaseManager.CurrentUserId != uid)
            throw new Exception("사용자가 변경되었습니다.");

        if (snapshot.Exists &&
            snapshot.TryGetValue("avatarId", out string id))
        {
            for (int i = 0; i < 4; i++)
            {
                if (id == "avatar_" + i)
                    return i;
            }
        }

        return 0;
    }

    // 사용자별 아바타 저장
    public static async Task SaveAvatarAsync(int index)
    {
        if (index < 0 || index >= 4)
            throw new ArgumentOutOfRangeException(nameof(index));

        await FirebaseManager.InitializeAsync();

        string uid = FirebaseManager.CurrentUserId;

        if (string.IsNullOrEmpty(uid))
            throw new Exception("로그인이 필요합니다.");

        var data = new Dictionary<string, object>
        {
            { "avatarId", "avatar_" + index },
            { "updatedAt", FieldValue.ServerTimestamp }
        };

        await FirebaseManager.Firestore
            .Collection("userAvatars")
            .Document(uid)
            .SetAsync(data);

        if (FirebaseManager.CurrentUserId != uid)
            throw new Exception("사용자가 변경되었습니다.");
    }
}
