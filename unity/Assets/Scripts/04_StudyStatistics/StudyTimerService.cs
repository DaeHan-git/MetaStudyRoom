
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class StudyTimerService : MonoBehaviour
{
    public static StudyTimerService Instance { get; private set; }

    private const int AutoSaveSeconds = 30;

    private string uid;
    private string roomId;
    private string currentDateKey;

    // Firebase에서 불러온 시간
    private long loadedSeconds;

    // 방 입장 이후 측정한 날짜별 시간
    private readonly Dictionary<string, double> measuredSeconds =
        new Dictionary<string, double>();

    // 아직 저장 구간으로 변환되지 않은 시간
    private double unsavedSeconds;

    private DateTime segmentStartedAtUtc;
    private DateTime lastTickUtc;
    private double lastRealtime;

    private bool isInitialized;
    private bool isStudying;
    private bool isInitializing;
    private bool isSaving;
    private bool isSuspended;
    private bool resumeAfterPause;

    private Task activeSaveTask = Task.CompletedTask;

    // 저장 실패 시 같은 ID로 재시도할 기록
    private sealed class PendingSession
    {
        public string Uid;
        public string Id;
        public string RoomId;
        public DateTime StartedAt;
        public DateTime EndedAt;
        public int Duration;
    }

    private readonly Queue<PendingSession> pendingSessions =
        new Queue<PendingSession>();

    public bool IsInitialized => isInitialized;
    public bool IsStudying => isStudying;

    public event Action<long> OnTimeChanged;

    // 오늘의 총 누적 공부 시간
    public long TotalStudySeconds
    {
        get
        {
            measuredSeconds.TryGetValue(
                currentDateKey ?? "", out double measured);

            return loadedSeconds + (long)measured;
        }
    }

    public string FormattedTime =>
        StudyFirestoreService.FormatStudyTime(TotalStudySeconds);

    // ========================================
    // 1. 싱글톤 생성
    // ========================================

    public static StudyTimerService GetOrCreate()
    {
        if (Instance != null)
            return Instance;

        GameObject obj = new GameObject("StudyTimerService");

        return obj.AddComponent<StudyTimerService>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // 씬이 변경되어도 유지
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // ========================================
    // 2. 방 입장 시 초기화
    // ========================================

    public async Task InitializeRoomAsync(string newRoomId)
    {
        if (isInitializing)
            throw new InvalidOperationException(
                "타이머 초기화가 진행 중입니다.");

        if (string.IsNullOrWhiteSpace(newRoomId))
            throw new ArgumentException("방 ID가 없습니다.");

        isInitializing = true;

        try
        {
            // 이전 방의 남은 기록 저장
            if (isInitialized)
                await EndRoomAsync();

            await FirebaseManager.InitializeAsync();

            uid = RoomFirestoreService.RequireUser();
            roomId = newRoomId;

            currentDateKey =
                StudyFirestoreService.GetDateKey();

            loadedSeconds =
                await StudyFirestoreService
                    .GetDailySecondsAsync(currentDateKey);

            RoomFirestoreService.RequireUser(uid);

            measuredSeconds.Clear();
            unsavedSeconds = 0;

            isStudying = false;
            isSuspended = false;
            resumeAfterPause = false;
            isInitialized = true;

            NotifyTimeChanged();

            Debug.Log(
                "[StudyTimer] 초기화 완료: " + FormattedTime);
        }
        finally
        {
            isInitializing = false;
        }
    }

    // ========================================
    // 3. 공부 시작 및 재개
    // ========================================

    public void StartStudy()
    {
        if (!isInitialized || isStudying || isSuspended)
            return;

        RoomFirestoreService.RequireUser(uid);

        RefreshDate();

        isStudying = true;

        segmentStartedAtUtc = DateTime.UtcNow;
        lastTickUtc = segmentStartedAtUtc;

        lastRealtime = Time.realtimeSinceStartupAsDouble;

        NotifyTimeChanged();

        Debug.Log("[StudyTimer] 공부 시작");
    }

    // ========================================
    // 4. 실시간 공부 시간 측정
    // ========================================

    private void Update()
    {
        if (!isInitialized)
            return;

        // 로그인 계정 변경 시 측정 중단
        if (FirebaseManager.CurrentUserId != uid)
        {
            isStudying = false;
            return;
        }

        if (isStudying)
            Tick();

        RefreshDate();

        if (pendingSessions.Count > 0 && !isSaving)
            RequestSave();
    }

    private void Tick()
    {
        DateTime now = DateTime.UtcNow;

        double realtime =
            Time.realtimeSinceStartupAsDouble;

        double elapsed =
            Math.Max(0, realtime - lastRealtime);

        double wallElapsed =
            (now - lastTickUtc).TotalSeconds;

        // 시스템 시간 변경 감지
        if (wallElapsed <= 0 ||
            Math.Abs(wallElapsed - elapsed) > 5)
        {
            QueueCurrentSegment(lastTickUtc);

            segmentStartedAtUtc = now;
            lastTickUtc = now;
            lastRealtime = realtime;

            return;
        }

        // 한국 시간 기준 다음 자정
        DateTime midnightUtc = lastTickUtc
            .AddHours(9)
            .Date
            .AddDays(1)
            .AddHours(-9);

        // 자정을 넘으면 이전 날짜와 새 날짜로 분리
        if (now >= midnightUtc)
        {
            double ratio = Math.Max(0,
                Math.Min(1,
                    (midnightUtc - lastTickUtc).TotalSeconds
                    / wallElapsed));

            double beforeMidnight = elapsed * ratio;

            AddMeasuredTime(
                StudyFirestoreService.GetDateKey(lastTickUtc),
                beforeMidnight);

            QueueCurrentSegment(midnightUtc);

            segmentStartedAtUtc = midnightUtc;

            AddMeasuredTime(
                StudyFirestoreService.GetDateKey(now),
                elapsed - beforeMidnight);
        }
        else
        {
            AddMeasuredTime(
                StudyFirestoreService.GetDateKey(now),
                elapsed);
        }

        lastTickUtc = now;
        lastRealtime = realtime;

        // 30초마다 저장 구간 생성
        if (unsavedSeconds >= AutoSaveSeconds)
        {
            QueueCurrentSegment(now);
            segmentStartedAtUtc = now;
        }

        NotifyTimeChanged();
    }

    private void AddMeasuredTime(
        string dateKey, double seconds)
    {
        if (seconds <= 0)
            return;

        measuredSeconds.TryGetValue(
            dateKey, out double previous);

        measuredSeconds[dateKey] = previous + seconds;

        unsavedSeconds += seconds;
    }

    // ========================================
    // 5. 공부 중지 및 자리비움
    // ========================================

    public async Task PauseStudyAsync()
    {
        if (!isInitialized)
            return;

        if (isStudying)
        {
            Tick();

            isStudying = false;

            QueueCurrentSegment(lastTickUtc);
        }

        RefreshDate();

        NotifyTimeChanged();

        await FlushPendingAsync();

        Debug.Log("[StudyTimer] 공부 일시정지");
    }

    public void ResumeStudy()
    {
        StartStudy();
    }

    // ========================================
    // 6. 저장할 학습 기록 생성
    // ========================================

    private void QueueCurrentSegment(DateTime endedAtUtc)
    {
        double availableSeconds =
            Math.Max(0,
                (endedAtUtc - segmentStartedAtUtc)
                .TotalSeconds);

        int duration = (int)Math.Floor(
            Math.Min(unsavedSeconds, availableSeconds));

        if (duration > 0)
        {
            pendingSessions.Enqueue(new PendingSession
            {
                Uid = uid,
                Id = Guid.NewGuid().ToString("N"),
                RoomId = roomId,
                StartedAt = segmentStartedAtUtc,
                EndedAt = endedAtUtc,
                Duration = duration
            });
        }

        // 저장 단위가 정수 초이므로 소수점 이하는 절삭
        unsavedSeconds = 0;
    }

    // ========================================
    // 7. Firebase 저장
    // ========================================

    private float nextRetryTime;

    private async void RequestSave()
    {
        if (Time.realtimeSinceStartup < nextRetryTime)
            return;

        try
        {
            await FlushPendingAsync();
        }
        catch (Exception e)
        {
            nextRetryTime =
                Time.realtimeSinceStartup + 5f;

            Debug.LogWarning(
                "[StudyTimer] 저장 재시도 예정: " + e.Message);
        }
    }

    public Task FlushPendingAsync()
    {
        if (isSaving)
            return activeSaveTask;

        if (pendingSessions.Count == 0)
            return Task.CompletedTask;

        isSaving = true;
        activeSaveTask = SaveQueueAsync();

        return activeSaveTask;
    }

    private async Task SaveQueueAsync()
    {
        try
        {
            while (pendingSessions.Count > 0)
            {
                PendingSession session =
                    pendingSessions.Peek();

                await StudyFirestoreService
                    .SaveStudySessionAsync(
                        session.Uid,
                        session.Id,
                        session.RoomId,
                        session.StartedAt,
                        session.EndedAt,
                        session.Duration);

                // 성공한 기록만 큐에서 제거
                pendingSessions.Dequeue();
            }
        }
        finally
        {
            isSaving = false;
        }
    }

    // ========================================
    // 8. 날짜 변경 처리
    // ========================================

    private void RefreshDate()
    {
        string today =
            StudyFirestoreService.GetDateKey();

        if (today == currentDateKey)
            return;

        currentDateKey = today;

        // 새로운 날짜의 누적 시간은 0부터 시작
        loadedSeconds = 0;

        NotifyTimeChanged();

        Debug.Log(
            "[StudyTimer] 날짜 변경: " + today);
    }

    // ========================================
    // 9. 방 퇴장
    // ========================================

    public async Task EndRoomAsync()
    {
        if (!isInitialized)
            return;

        // 저장이 완료된 후 방 정보 초기화
        await PauseStudyAsync();

        isInitialized = false;
        isStudying = false;

        roomId = null;
        loadedSeconds = 0;
        unsavedSeconds = 0;

        measuredSeconds.Clear();

        NotifyTimeChanged();

        Debug.Log("[StudyTimer] 방 학습 종료");
    }

    // ========================================
    // 10. 앱 백그라운드 처리
    // ========================================

    private async void OnApplicationPause(bool paused)
    {
        if (!isInitialized)
            return;

        try
        {
            if (paused)
            {
                resumeAfterPause = isStudying;
                isSuspended = true;

                await PauseStudyAsync();
            }
            else
            {
                isSuspended = false;

                RefreshDate();

                if (resumeAfterPause)
                {
                    resumeAfterPause = false;
                    StartStudy();
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning(
                "[StudyTimer] 앱 상태 처리 실패: " + e.Message);
        }
    }

    // ========================================
    // 11. UI 갱신 이벤트
    // ========================================

    private void NotifyTimeChanged()
    {
        OnTimeChanged?.Invoke(TotalStudySeconds);
    }
}
