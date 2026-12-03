using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Firebase.Firestore;

public static class RankingFirestoreService
{
    public enum RankingPeriod
    {
        Weekly,
        Monthly
    }

    public class RankingEntry
    {
        public int Rank;
        public string UserId;
        public string Nickname;
        public string AvatarId;
        public long TotalSeconds;
    }

    // 한국 시간 기준 오늘 날짜
    public static DateTime Today
    {
        get { return DateTime.UtcNow.AddHours(9).Date; }
    }

    // 이번 주 월요일
    public static DateTime GetWeekStart(DateTime date)
    {
        int offset = ((int)date.DayOfWeek + 6) % 7;
        return date.Date.AddDays(-offset);
    }

    // 이번 달 1일
    public static DateTime GetMonthStart(DateTime date)
    {
        return new DateTime(date.Year, date.Month, 1);
    }

    // Firebase 랭킹 문서 ID
    public static string GetPeriodId(
        RankingPeriod period, DateTime date)
    {
        if (period == RankingPeriod.Weekly)
        {
            return "weekly_" + GetWeekStart(date)
                .ToString("yyyy-MM-dd",
                    CultureInfo.InvariantCulture);
        }

        return "monthly_" + GetMonthStart(date)
            .ToString("yyyy-MM",
                CultureInfo.InvariantCulture);
    }

    // 날짜별 학습 시간 합산
    public static async Task<long> GetStudySecondsAsync(
        RankingPeriod period)
    {
        await FirebaseManager.InitializeAsync();

        string uid = RoomFirestoreService.RequireUser();

        return await SumStudySecondsAsync(
            uid, period, Today);
    }

    private static async Task<long> SumStudySecondsAsync(
        string uid,
        RankingPeriod period,
        DateTime today)
    {
        DateTime start =
            period == RankingPeriod.Weekly
                ? GetWeekStart(today)
                : GetMonthStart(today);

        string firstKey = start.ToString(
            "yyyy-MM-dd", CultureInfo.InvariantCulture);

        string lastKey = today.ToString(
            "yyyy-MM-dd", CultureInfo.InvariantCulture);

        QuerySnapshot snapshot =
            await FirebaseManager.Firestore
                .Collection("users")
                .Document(uid)
                .Collection("dailyStats")
                .OrderBy(FieldPath.DocumentId)
                .StartAt(firstKey)
                .EndAt(lastKey)
                .GetSnapshotAsync(Source.Server);

        RoomFirestoreService.RequireUser(uid);

        long totalSeconds = 0;

        foreach (DocumentSnapshot doc in snapshot.Documents)
        {
            if (doc.TryGetValue<long>(
                "totalSeconds", out long seconds))
            {
                totalSeconds += Math.Max(0L, seconds);
            }
        }

        return totalSeconds;
    }

    // 자신의 주간 및 월간 랭킹 갱신
    public static async Task UpdateMyRankingAsync()
    {
        await FirebaseManager.InitializeAsync();

        string uid = RoomFirestoreService.RequireUser();

        FirebaseFirestore db = FirebaseManager.Firestore;

        DateTime today = Today;

        // 닉네임 조회
        DocumentSnapshot userSnapshot =
            await db.Collection("users")
                .Document(uid)
                .GetSnapshotAsync(Source.Server);

        if (!userSnapshot.TryGetValue<string>(
            "nickname", out string nickname)
            || string.IsNullOrWhiteSpace(nickname))
        {
            throw new InvalidOperationException(
                "사용자 닉네임을 찾을 수 없습니다.");
        }

        RoomFirestoreService.RequireUser(uid);

        // 기존 아바타 서비스 활용
        int avatarIndex =
            await FirebaseAvatarService.LoadAvatarIndexAsync();

        RoomFirestoreService.RequireUser(uid);

        string avatarId = "avatar_" + avatarIndex;

        // 보상 아바타 보유 여부 검사
        if (avatarIndex == 3)
        {
            DocumentSnapshot owned =
                await db.Collection("users")
                    .Document(uid)
                    .Collection("ownedAvatars")
                    .Document("avatar_3")
                    .GetSnapshotAsync(Source.Server);

            RoomFirestoreService.RequireUser(uid);

            if (!owned.Exists)
                avatarId = "avatar_0";
        }
        else if (avatarIndex < 0 || avatarIndex > 3)
        {
            avatarId = "avatar_0";
        }

        // 주간 학습 시간
        long weeklySeconds =
            await SumStudySecondsAsync(
                uid, RankingPeriod.Weekly, today);

        // 월간 학습 시간
        long monthlySeconds =
            await SumStudySecondsAsync(
                uid, RankingPeriod.Monthly, today);

        RoomFirestoreService.RequireUser(uid);

        // 집계 도중 날짜가 변경되면 재시도 필요
        if (Today != today)
        {
            throw new InvalidOperationException(
                "날짜가 변경되었습니다. 다시 시도해 주세요.");
        }

        // 주간 및 월간 랭킹을 동시에 저장
        WriteBatch batch = db.StartBatch();

        AddRankingWrite(
            batch, db, uid, nickname, avatarId,
            RankingPeriod.Weekly, today, weeklySeconds);

        AddRankingWrite(
            batch, db, uid, nickname, avatarId,
            RankingPeriod.Monthly, today, monthlySeconds);

        await batch.CommitAsync();

        RoomFirestoreService.RequireUser(uid);
    }

    private static void AddRankingWrite(
        WriteBatch batch,
        FirebaseFirestore db,
        string uid,
        string nickname,
        string avatarId,
        RankingPeriod period,
        DateTime today,
        long totalSeconds)
    {
        string periodId = GetPeriodId(period, today);

        DocumentReference doc =
            db.Collection("rankings")
                .Document(periodId)
                .Collection("entries")
                .Document(uid);

        var data = new Dictionary<string, object>
        {
            { "nickname", nickname },
            { "avatarId", avatarId },
            { "totalSeconds", totalSeconds },
            { "updatedAt", FieldValue.ServerTimestamp }
        };

        batch.Set(doc, data);
    }

    // 전체 사용자 랭킹 조회
    public static async Task<List<RankingEntry>>
        GetRankingAsync(
            RankingPeriod period,
            int limit = 100)
    {
        await FirebaseManager.InitializeAsync();

        string uid = RoomFirestoreService.RequireUser();

        limit = Math.Max(1, Math.Min(limit, 100));

        string periodId = GetPeriodId(period, Today);

        QuerySnapshot snapshot =
            await FirebaseManager.Firestore
                .Collection("rankings")
                .Document(periodId)
                .Collection("entries")
                .OrderByDescending("totalSeconds")
                .Limit(limit)
                .GetSnapshotAsync(Source.Server);

        RoomFirestoreService.RequireUser(uid);

        var rankings = new List<RankingEntry>();

        int rank = 1;

        foreach (DocumentSnapshot doc in snapshot.Documents)
        {
            if (!doc.TryGetValue<long>(
                "totalSeconds", out long seconds))
                continue;

            doc.TryGetValue<string>(
                "nickname", out string nickname);

            doc.TryGetValue<string>(
                "avatarId", out string avatarId);

            rankings.Add(new RankingEntry
            {
                Rank = rank++,
                UserId = doc.Id,
                Nickname = nickname ?? "사용자",
                AvatarId = avatarId ?? "avatar_0",
                TotalSeconds = seconds
            });
        }

        return rankings;
    }

    // 공부 시간 표시
    public static string FormatStudyTime(long seconds)
    {
        seconds = Math.Max(0L, seconds);

        long hours = seconds / 3600;
        long minutes = (seconds % 3600) / 60;

        return $"{hours}시간 {minutes}분";
    }
}
