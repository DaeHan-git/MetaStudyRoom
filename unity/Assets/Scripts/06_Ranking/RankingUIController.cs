using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;

public class RankingUIController : MonoBehaviour
{
    public static RankingUIController Instance
    {
        get;
        private set;
    }

    private Transform page;

    private readonly TMP_Text[] rankNames =
        new TMP_Text[3];

    private readonly TMP_Text[] rankTimes =
        new TMP_Text[3];

    private RankingFirestoreService.RankingPeriod
        currentPeriod =
        RankingFirestoreService.RankingPeriod.Weekly;

    private int requestVersion = 0;

    private Task initializationTask;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        page = GameObject.Find("Canvas/Page")?.transform;

        if (page == null)
        {
            Debug.LogError("[Ranking] Canvas/Page를 찾을 수 없습니다.");
            return;
        }

        BindUI();

        // 전체 사용자 랭킹이므로 그룹 선택 제거
        Transform groupDropdown =
            page.Find("GroupDropdown");

        if (groupDropdown != null)
            groupDropdown.gameObject.SetActive(false);

        // 화면 진입 시 주간 랭킹 자동 선택
        ShowWeek();
    }

    private void BindUI()
    {
        for (int i = 0; i < 3; i++)
        {
            Transform rank =
                page.Find("Rank" + (i + 1));

            if (rank == null)
                continue;

            rankNames[i] =
                rank.Find("Name")?.GetComponent<TMP_Text>();

            rankTimes[i] =
                rank.Find("Time")?.GetComponent<TMP_Text>();
        }
    }

    public void ShowWeek()
    {
        currentPeriod =
            RankingFirestoreService.RankingPeriod.Weekly;

        RefreshRanking();
    }

    public void ShowMonth()
    {
        currentPeriod =
            RankingFirestoreService.RankingPeriod.Monthly;

        RefreshRanking();
    }

    private async void RefreshRanking()
    {
        if (page == null)
            return;

        int version = ++requestVersion;

        var selectedPeriod = currentPeriod;

        SetLoading();

        try
        {
            // 화면 진입 시 자신의 랭킹 기록 갱신
            if (initializationTask == null)
            {
                initializationTask =
                    RankingFirestoreService.UpdateMyRankingAsync();
            }

            await initializationTask;

            if (this == null || version != requestVersion)
                return;

            List<RankingFirestoreService.RankingEntry> rankings =
                await RankingFirestoreService.GetRankingAsync(
                    selectedPeriod, 3);

            // 조회 도중 다른 탭을 선택했는지 확인
            if (this == null || version != requestVersion)
                return;

            ApplyRanking(rankings);

            Debug.Log("[Ranking] 랭킹 조회 완료: "
                + selectedPeriod);
        }
        catch (Exception e)
        {
            if (this == null || version != requestVersion)
                return;

            initializationTask = null;

            ClearRanking("조회 실패");

            Debug.LogError("[Ranking] " + e.Message);
        }
    }

    private void ApplyRanking(
        List<RankingFirestoreService.RankingEntry> rankings)
    {
        for (int i = 0; i < 3; i++)
        {
            if (i < rankings.Count)
            {
                var entry = rankings[i];

                if (rankNames[i] != null)
                    rankNames[i].text = entry.Nickname;

                if (rankTimes[i] != null)
                {
                    rankTimes[i].text =
                        RankingFirestoreService
                            .FormatStudyTime(entry.TotalSeconds);
                }
            }
            else
            {
                if (rankNames[i] != null)
                    rankNames[i].text = "-";

                if (rankTimes[i] != null)
                    rankTimes[i].text = "-";
            }
        }
    }

    private void SetLoading()
    {
        ClearRanking("불러오는 중...");
    }

    private void ClearRanking(string message)
    {
        for (int i = 0; i < 3; i++)
        {
            if (rankNames[i] != null)
                rankNames[i].text = message;

            if (rankTimes[i] != null)
                rankTimes[i].text = "-";
        }
    }

    private void OnDestroy()
    {
        requestVersion++;

        if (Instance == this)
            Instance = null;
    }
}
