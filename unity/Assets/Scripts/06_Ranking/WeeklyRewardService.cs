using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Firebase.Firestore;

public static class WeeklyRewardService
{
    // 30시간 = 108,000초
    public const long RequiredSeconds = 108000;

    public const string RewardAvatarId = "avatar_3";

    // 보상 수령 결과
    public enum ClaimResult
    {
        Success,
        NotEnoughStudyTime,
        AlreadyClaimed,
        AlreadyOwned
    }

    // 현재 보상 상태
    public class RewardStatus
    {
        public string WeekKey;
        public long TotalSeconds;
        public bool IsClaimed;
        public bool IsOwned;

        public bool CanClaim
        {
            get
            {
                return TotalSeconds >= RequiredSeconds
                    && !IsClaimed
                    && !IsOwned;
            }
        }

        public long RemainingSeconds
        {
            get
            {
                return Math.Max(
                    0L, RequiredSeconds - TotalSeconds);
            }
        }

        public float Progress
        {
            get
            {
                return Math.Min(
                    1f,
                    (float)TotalSeconds / RequiredSeconds);
            }
        }
    }

    // 한국 시간 기준 이번 주 월요일
    public static DateTime GetWeekStart()
    {
        return RankingFirestoreService.GetWeekStart(
            RankingFirestoreService.Today);
    }

    // 날짜를 Firebase 문서 ID로 변환
    private static string GetDateKey(DateTime date)
    {
        return date.ToString(
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture);
    }

    public static string GetWeekKey()
    {
        return GetDateKey(GetWeekStart());
    }

    // 보상 아바타 보유 여부 확인
    public static async Task<bool> IsRewardAvatarOwnedAsync()
    {
        await FirebaseManager.InitializeAsync();

        string uid = RoomFirestoreService.RequireUser();

        DocumentSnapshot snapshot =
            await FirebaseManager.Firestore
                .Collection("users")
                .Document(uid)
                .Collection("ownedAvatars")
                .Document(RewardAvatarId)
                .GetSnapshotAsync(Source.Server);

        RoomFirestoreService.RequireUser(uid);

        return snapshot.Exists;
    }

    // 이번 주 보상 상태 조회
    public static async Task<RewardStatus> GetStatusAsync()
    {
        await FirebaseManager.InitializeAsync();

        string uid = RoomFirestoreService.RequireUser();

        DateTime weekStart = GetWeekStart();

        string weekKey = GetDateKey(weekStart);

        DocumentReference userRef =
            FirebaseManager.Firestore
                .Collection("users")
                .Document(uid);

        long totalSeconds = 0;

        // 월요일부터 일요일까지 학습 시간 합산
        for (int i = 0; i < 7; i++)
        {
            string dateKey =
                GetDateKey(weekStart.AddDays(i));

            DocumentSnapshot dailySnapshot =
                await userRef
                    .Collection("dailyStats")
                    .Document(dateKey)
                    .GetSnapshotAsync(Source.Server);

            totalSeconds += ReadSeconds(dailySnapshot);
        }

        // 이번 주 보상 수령 기록
        DocumentSnapshot rewardSnapshot =
            await userRef
                .Collection("weeklyRewards")
                .Document(weekKey)
                .GetSnapshotAsync(Source.Server);

        // 아바타 보유 기록
        DocumentSnapshot avatarSnapshot =
            await userRef
                .Collection("ownedAvatars")
                .Document(RewardAvatarId)
                .GetSnapshotAsync(Source.Server);

        RoomFirestoreService.RequireUser(uid);

        if (GetWeekKey() != weekKey)
        {
            throw new InvalidOperationException(
                "주간 기간이 변경되었습니다. 다시 시도해 주세요.");
        }

        return new RewardStatus
        {
            WeekKey = weekKey,
            TotalSeconds = totalSeconds,
            IsClaimed = rewardSnapshot.Exists,
            IsOwned = avatarSnapshot.Exists
        };
    }

    // 학습 기록에서 공부 시간 추출
    private static long ReadSeconds(
        DocumentSnapshot snapshot)
    {
        if (snapshot.Exists &&
            snapshot.TryGetValue<long>(
                "totalSeconds", out long seconds))
        {
            return Math.Max(0L, seconds);
        }

        return 0L;
    }

    // 주간 보상 수령
    public static async Task<ClaimResult> ClaimAsync()
    {
        await FirebaseManager.InitializeAsync();

        string uid = RoomFirestoreService.RequireUser();

        FirebaseFirestore db =
            FirebaseManager.Firestore;

        DateTime weekStart = GetWeekStart();

        string weekKey = GetDateKey(weekStart);

        DocumentReference userRef =
            db.Collection("users").Document(uid);

        DocumentReference rewardRef =
            userRef.Collection("weeklyRewards")
                .Document(weekKey);

        DocumentReference avatarRef =
            userRef.Collection("ownedAvatars")
                .Document(RewardAvatarId);

        // 트랜잭션을 통한 중복 지급 방지
        ClaimResult result =
            await db.RunTransactionAsync<ClaimResult>(
                async transaction =>
                {
                    RoomFirestoreService.RequireUser(uid);

                    if (GetWeekKey() != weekKey)
                    {
                        throw new InvalidOperationException(
                            "주간 기간이 변경되었습니다.");
                    }

                    // 이번 주 수령 여부 검사
                    DocumentSnapshot rewardSnapshot =
                        await transaction.GetSnapshotAsync(
                            rewardRef);

                    if (rewardSnapshot.Exists)
                        return ClaimResult.AlreadyClaimed;

                    // 기존 아바타 보유 여부 검사
                    DocumentSnapshot avatarSnapshot =
                        await transaction.GetSnapshotAsync(
                            avatarRef);

                    if (avatarSnapshot.Exists)
                        return ClaimResult.AlreadyOwned;

                    long totalSeconds = 0;

                    // 실제 Firestore 학습 기록 7일 합산
                    for (int i = 0; i < 7; i++)
                    {
                        string dateKey =
                            GetDateKey(weekStart.AddDays(i));

                        DocumentReference dailyRef =
                            userRef.Collection("dailyStats")
                                .Document(dateKey);

                        DocumentSnapshot dailySnapshot =
                            await transaction.GetSnapshotAsync(
                                dailyRef);

                        totalSeconds += ReadSeconds(dailySnapshot);
                    }

                    // 30시간 미달성
                    if (totalSeconds < RequiredSeconds)
                    {
                        return ClaimResult.NotEnoughStudyTime;
                    }

                    RoomFirestoreService.RequireUser(uid);

                    // 주간 보상 수령 기록
                    var rewardData =
                        new Dictionary<string, object>
                    {
                { "claimed", true },
                { "rewardAvatarId", RewardAvatarId },
                { "totalSeconds", totalSeconds },
                { "claimedAt", FieldValue.ServerTimestamp }
                    };

                    // 영구 아바타 보유 기록
                    var avatarData =
                        new Dictionary<string, object>
                    {
                { "obtainedAt", FieldValue.ServerTimestamp },
                { "source", "weekly_reward" },
                { "weekKey", weekKey }
                    };

                    // 두 문서를 동시에 저장
                    transaction.Set(rewardRef, rewardData);

                    transaction.Set(avatarRef, avatarData);

                    return ClaimResult.Success;
                });

        RoomFirestoreService.RequireUser(uid);

        return result;
    }
}
