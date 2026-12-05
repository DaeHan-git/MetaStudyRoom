
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Firebase.Firestore;
using UnityEngine;

public static class StudyRecordStore
{
    private static readonly Dictionary<string, int> records =
        new Dictionary<string, int>();

    private static string loadedUid;

    private static int loadVersion;

    public static bool IsLoaded { get; private set; }

    // 한국 시간 기준 오늘 날짜
    public static DateTime Today =>
        DateTime.UtcNow.AddHours(9).Date;

    // Firebase 학습 기록 불러오기
    public static async Task LoadAsync()
    {
        int version = ++loadVersion;

        await FirebaseManager.InitializeAsync();

        string uid = RoomFirestoreService.RequireUser();

        if (loadedUid != uid)
        {
            records.Clear();
            IsLoaded = false;
            loadedUid = uid;
        }

        QuerySnapshot snapshot =
            await FirebaseManager.Firestore
                .Collection("users")
                .Document(uid)
                .Collection("dailyStats")
                .GetSnapshotAsync(Source.Server);

        RoomFirestoreService.RequireUser(uid);

        // 이전 요청의 결과가 최신 데이터를 덮어쓰지 않도록 처리
        if (version != loadVersion)
            return;

        var newRecords = new Dictionary<string, int>();

        foreach (DocumentSnapshot doc in snapshot.Documents)
        {
            if (doc.TryGetValue<long>(
                "totalSeconds", out long seconds))
            {
                newRecords[doc.Id] = (int)Math.Max(
                    0L, Math.Min(int.MaxValue, seconds));
            }
        }

        records.Clear();

        foreach (var record in newRecords)
        {
            records[record.Key] = record.Value;
        }

        IsLoaded = true;

        Debug.Log(
            "[StudyRecordStore] 학습 기록 조회 완료: "
            + records.Count + "일");
    }

    // 현재 로그인 계정의 데이터인지 확인
    private static bool CanRead()
    {
        return IsLoaded &&
               !string.IsNullOrEmpty(loadedUid) &&
               FirebaseManager.CurrentUserId == loadedUid;
    }

    // 특정 날짜의 공부 시간
    public static int SecondsOn(DateTime date)
    {
        if (!CanRead())
            return 0;

        string key = date.ToString(
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture);

        return records.TryGetValue(key, out int seconds)
            ? seconds : 0;
    }

    // 특정 기간의 누적 공부 시간
    public static int SecondsBetween(
        DateTime firstInclusive,
        DateTime lastInclusive)
    {
        long sum = 0;

        for (DateTime day = firstInclusive.Date;
             day <= lastInclusive.Date;
             day = day.AddDays(1))
        {
            sum += SecondsOn(day);
        }

        return (int)Math.Min(int.MaxValue, sum);
    }

    // 기존 테스트 코드와의 호환성 유지
    public static void SeedDemoIfEmpty()
    {
        // 실제 Firebase 데이터 사용으로 비활성화
    }

    public static void AddStudySeconds(
        DateTime localDate, int seconds)
    {
        Debug.LogWarning(
            "학습 기록은 StudyFirestoreService에서 저장해야 합니다.");
    }

    // 메모리에 보관된 기록만 초기화
    // Firebase의 실제 학습 기록은 삭제하지 않음
    public static void ClearAll()
    {
        loadVersion++;

        records.Clear();
        loadedUid = null;
        IsLoaded = false;
    }
}
