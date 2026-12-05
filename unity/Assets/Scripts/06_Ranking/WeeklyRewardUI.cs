using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WeeklyRewardUI : MonoBehaviour
{
    public static WeeklyRewardUI Instance
    {
        get;
        private set;
    }

    [Header("Popup")]
    [SerializeField] private GameObject rewardPopup;
    [SerializeField] private Button closeButton;

    [Header("Study Progress")]
    [SerializeField] private TMP_Text studyTimeText;
    [SerializeField] private Slider progressSlider;
    [SerializeField] private TMP_Text progressText;
    [SerializeField] private TMP_Text statusText;

    [Header("Reward Button")]
    [SerializeField] private Button claimButton;
    [SerializeField] private TMP_Text claimButtonText;

    private bool isLoading;
    private bool isClaiming;
    private int requestVersion;

    private WeeklyRewardService.RewardStatus currentStatus;

    private void Awake()
    {
        Instance = this;

        if (closeButton != null)
            closeButton.onClick.AddListener(ClosePopup);

        if (claimButton != null)
            claimButton.onClick.AddListener(ClaimReward);

        if (progressSlider != null)
        {
            progressSlider.minValue = 0f;
            progressSlider.maxValue = 1f;
            progressSlider.interactable = false;
        }

        if (rewardPopup != null)
            rewardPopup.SetActive(false);
    }

    // 보상 팝업 열기
    public void OpenPopup()
    {
        if (rewardPopup == null)
        {
            Debug.LogError(
                "[WeeklyRewardUI] RewardPopup 연결 필요");

            return;
        }

        rewardPopup.SetActive(true);

        if (!isClaiming)
            RefreshStatus();
    }

    // 보상 팝업 닫기
    public void ClosePopup()
    {
        if (isClaiming)
            return;

        requestVersion++;
        isLoading = false;

        if (rewardPopup != null)
            rewardPopup.SetActive(false);
    }

    // Firebase 보상 상태 조회
    private async void RefreshStatus()
    {
        int version = ++requestVersion;

        isLoading = true;
        currentStatus = null;

        SetClaimButton(false, "불러오는 중...");

        SetText(studyTimeText, "- / 30시간");
        SetText(progressText, "-");
        SetText(statusText, "학습 기록을 확인하고 있습니다.");

        if (progressSlider != null)
            progressSlider.value = 0f;

        try
        {
            await FirebaseManager.InitializeAsync();

            string uid = RoomFirestoreService.RequireUser();

            var status =
                await WeeklyRewardService.GetStatusAsync();

            if (this == null || version != requestVersion)
                return;

            RoomFirestoreService.RequireUser(uid);

            currentStatus = status;

            ApplyStatus(status);
        }
        catch (Exception e)
        {
            if (this == null || version != requestVersion)
                return;

            SetText(statusText,
                "보상 정보를 불러오지 못했습니다.");

            SetClaimButton(false, "조회 실패");

            Debug.LogError(
                "[WeeklyRewardUI] " + e.Message);
        }
        finally
        {
            if (this != null && version == requestVersion)
                isLoading = false;
        }
    }

    // 공부 시간 및 보상 상태 표시
    private void ApplyStatus(
        WeeklyRewardService.RewardStatus status)
    {
        string studyTime =
            RankingFirestoreService.FormatStudyTime(
                status.TotalSeconds);

        SetText(studyTimeText,
            studyTime + " / 30시간");

        if (progressSlider != null)
            progressSlider.value = status.Progress;

        SetText(progressText,
            Mathf.FloorToInt(status.Progress * 100f) + "%");

        if (status.IsOwned)
        {
            SetText(statusText,
                "이미 획득한 아바타입니다.");

            SetClaimButton(false, "획득 완료");
        }
        else if (status.IsClaimed)
        {
            SetText(statusText,
                "이번 주 보상을 이미 수령했습니다.");

            SetClaimButton(false, "수령 완료");
        }
        else if (status.CanClaim)
        {
            SetText(statusText,
                "주간 목표를 달성했습니다!");

            SetClaimButton(true, "보상 수령하기");
        }
        else
        {
            long remainingMinutes =
                (status.RemainingSeconds + 59) / 60;

            long hours = remainingMinutes / 60;
            long minutes = remainingMinutes % 60;

            SetText(statusText,
                $"목표까지 {hours}시간 {minutes}분 남았습니다.");

            SetClaimButton(false, "목표 미달성");
        }
    }

    // 보상 수령 버튼
    public async void ClaimReward()
    {
        if (isLoading || isClaiming)
            return;

        if (currentStatus == null ||
            !currentStatus.CanClaim)
            return;

        isClaiming = true;

        SetClaimButton(false, "수령 중...");

        if (closeButton != null)
            closeButton.interactable = false;

        try
        {
            string uid = RoomFirestoreService.RequireUser();

            var result =
                await WeeklyRewardService.ClaimAsync();

            if (this == null)
                return;

            RoomFirestoreService.RequireUser(uid);

            // 보상 지급 결과에 따른 안내
            switch (result)
            {
                case WeeklyRewardService.ClaimResult.Success:

                    currentStatus.IsOwned = true;
                    currentStatus.IsClaimed = true;

                    ApplyStatus(currentStatus);

                    SetText(statusText,
                        "축하합니다! 보상 아바타를 획득했습니다.");

                    Debug.Log(
                        "[WeeklyRewardUI] avatar_3 획득 완료");

                    break;

                case WeeklyRewardService.ClaimResult.NotEnoughStudyTime:

                    RefreshStatus();
                    break;

                case WeeklyRewardService.ClaimResult.AlreadyClaimed:

                    RefreshStatus();
                    break;

                case WeeklyRewardService.ClaimResult.AlreadyOwned:

                    RefreshStatus();
                    break;
            }
        }
        catch (Exception e)
        {
            if (this == null)
                return;

            currentStatus = null;

            SetText(statusText,
                "수령 결과를 확인하지 못했습니다. 팝업을 다시 열어 주세요.");

            SetClaimButton(false, "다시 확인 필요");

            Debug.LogError(
                "[WeeklyRewardUI] 보상 수령 실패: "
                + e.Message);
        }
        finally
        {
            if (this != null)
            {
                isClaiming = false;

                if (closeButton != null)
                    closeButton.interactable = true;
            }
        }
    }

    private void SetClaimButton(
        bool interactable, string label)
    {
        if (claimButton != null)
            claimButton.interactable = interactable;

        SetText(claimButtonText, label);
    }

    private void SetText(TMP_Text target, string value)
    {
        if (target != null)
            target.text = value;
    }

    private void OnDestroy()
    {
        requestVersion++;

        if (closeButton != null)
            closeButton.onClick.RemoveListener(ClosePopup);

        if (claimButton != null)
            claimButton.onClick.RemoveListener(ClaimReward);

        if (Instance == this)
            Instance = null;
    }
}
