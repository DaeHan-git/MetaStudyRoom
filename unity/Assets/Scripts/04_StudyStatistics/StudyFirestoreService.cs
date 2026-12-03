
using System;
using System.Globalization;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Firestore;
using UnityEngine;

public static class StudyFirestoreService
{
    // 한국 시간 기준 날짜 반환
    public static string GetDateKey()
    {
        return GetDateKey(DateTime.UtcNow);
    }

    public static string GetDateKey(DateTime utcTime)
    {
        return utcTime.ToUniversalTime()
            .AddHours(9)
            .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    // 사용자 문서 참조
    private static DocumentReference GetUserDocument(string uid)
    {
        return FirebaseManager.Firestore
            .Collection("users")
            .Document(uid);
    }

    // 오늘의 누적 공부 시간 조회
    public static async Task<long> GetTodaySecondsAsync()
    {
        return await GetDailySecondsAsync(GetDateKey());
    }

    // 특정 날짜의 공부 시간 조회
    public static async Task<long> GetDailySecondsAsync(
        string dateKey)
    {
        await FirebaseManager.InitializeAsync();

        string uid = RoomFirestoreService.RequireUser();

        DocumentReference doc = GetUserDocument(uid)
            .Collection("dailyStats")
            .Document(dateKey);

        DocumentSnapshot snapshot =
            await doc.GetSnapshotAsync(Source.Server);

        RoomFirestoreService.RequireUser(uid);

        if (!snapshot.Exists)
            return 0;

        return snapshot.TryGetValue<long>(
            "totalSeconds", out long seconds)
            ? seconds : 0;
    }

    // 학습 기록 저장
    // 동일한 sessionId로 재시도하면 중복 저장되지 않음
    public static async Task SaveStudySessionAsync(
        string uid,
        string sessionId,
        string roomId,
        DateTime startedAtUtc,
        DateTime endedAtUtc,
        int durationSeconds)
    {
        if (durationSeconds <= 0)
            return;

        if (string.IsNullOrWhiteSpace(sessionId))
            throw new ArgumentException("세션 ID가 없습니다.");

        if (string.IsNullOrWhiteSpace(roomId))
            throw new ArgumentException("방 ID가 없습니다.");

        startedAtUtc = startedAtUtc.ToUniversalTime();
        endedAtUtc = endedAtUtc.ToUniversalTime();

        if (endedAtUtc <= startedAtUtc)
            throw new ArgumentException("학습 시간이 잘못되었습니다.");

        if (durationSeconds >
            (endedAtUtc - startedAtUtc).TotalSeconds)
            throw new ArgumentException("학습 시간 범위를 초과했습니다.");

        string dateKey = GetDateKey(startedAtUtc);

        // 자정을 넘는 기록은 타이머에서 날짜별로 분리
        if (dateKey != GetDateKey(endedAtUtc.AddTicks(-1)))
            throw new ArgumentException("날짜별 기록 분리가 필요합니다.");

        await FirebaseManager.InitializeAsync();

        RoomFirestoreService.RequireUser(uid);

        DocumentReference userRef = GetUserDocument(uid);

        DocumentReference sessionRef = userRef
            .Collection("studySessions")
            .Document(sessionId);

        DocumentReference dailyRef = userRef
            .Collection("dailyStats")
            .Document(dateKey);

        // 세션 기록과 일일 통계를 하나의 트랜잭션으로 저장
        await FirebaseManager.Firestore
            .RunTransactionAsync(async transaction =>
            {
                RoomFirestoreService.RequireUser(uid);

                DocumentSnapshot sessionSnapshot =
                    await transaction.GetSnapshotAsync(sessionRef);

                // 이미 저장된 기록이면 중복 저장 방지
                if (sessionSnapshot.Exists)
                    return;

                DocumentSnapshot dailySnapshot =
                    await transaction.GetSnapshotAsync(dailyRef);

                RoomFirestoreService.RequireUser(uid);

                long totalSeconds = 0;
                long sessionCount = 0;

                if (dailySnapshot.Exists)
                {
                    dailySnapshot.TryGetValue<long>(
                        "totalSeconds", out totalSeconds);

                    dailySnapshot.TryGetValue<long>(
                        "sessionCount", out sessionCount);
                }

                // 개별 학습 기록
                var sessionData =
                    new Dictionary<string, object>
                {
                    { "roomId", roomId },
                    {
                        "startedAt",
                        Timestamp.FromDateTime(startedAtUtc)
                    },
                    {
                        "endedAt",
                        Timestamp.FromDateTime(endedAtUtc)
                    },
                    { "durationSeconds", durationSeconds },
                    { "dateKey", dateKey }
                };

                // 날짜별 누적 학습 기록
                var dailyData =
                    new Dictionary<string, object>
                {
                    {
                        "totalSeconds",
                        totalSeconds + durationSeconds
                    },
                    {
                        "sessionCount",
                        sessionCount + 1
                    },
                    {
                        "updatedAt",
                        FieldValue.ServerTimestamp
                    }
                };

                transaction.Set(sessionRef, sessionData);
                transaction.Set(dailyRef, dailyData);
            });

        Debug.Log(
            $"[StudyFirestore] {dateKey} " +
            $"학습 기록 처리 완료: {sessionId}");
    }

    // 초 단위 시간을 HH:mm:ss 형식으로 변환
    public static string FormatStudyTime(long totalSeconds)
    {
        totalSeconds = Math.Max(0, totalSeconds);

        long hours = totalSeconds / 3600;
        long minutes = (totalSeconds % 3600) / 60;
        long seconds = totalSeconds % 60;

        return $"{hours:00}:{minutes:00}:{seconds:00}";
    }
}
