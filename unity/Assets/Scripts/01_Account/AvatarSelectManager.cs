using System;
using UnityEngine;
using UnityEngine.UI;

public class AvatarSelectManager : MonoBehaviour
{
    [Header("UI 연결")]
    [SerializeField] private ToggleGroup avatarToggleGroup;
    [SerializeField] private Toggle[] avatarToggles;
    [SerializeField] private Button saveButton;

    [Header("보상 아바타")]
    [SerializeField] private GameObject rewardLockIcon;

    public const string AVATAR_KEY = "SelectedAvatarIndex";

    private Action onConfirmCallback;
    private Action onBackCallback;

    private bool isSaving;
    private bool isLoading;
    private bool rewardOwned;

    private string openedUid;

    // 비동기 조회 버전 관리
    private int loadVersion;

    private void Awake()
    {
        // 저장 버튼 이벤트 연결
        if (saveButton != null)
        {
            saveButton.onClick.RemoveAllListeners();
            saveButton.onClick.AddListener(OnClickSave);
        }

        // ToggleGroup 연결
        if (avatarToggles != null)
        {
            foreach (Toggle toggle in avatarToggles)
            {
                if (toggle != null)
                    toggle.group = avatarToggleGroup;
            }
        }
    }

    private async void OnEnable()
    {
        // 비동기 조회 버전 생성
        int version = ++loadVersion;

        isLoading = true;
        openedUid = null;

        // 조회가 완료되기 전까지 보상 아바타 잠금
        SetRewardAccess(false);

        // 저장 버튼 연결 확인
        if (saveButton == null)
        {
            Debug.LogError(
                "[AvatarSelectManager] SaveButton 연결 누락",
                this);

            return;
        }

        saveButton.interactable = false;

        // 토글 배열 확인
        if (avatarToggles == null ||
            avatarToggles.Length != 4)
        {
            Debug.LogError(
                "[AvatarSelectManager] Toggle 배열 연결 확인",
                this);

            return;
        }

        for (int i = 0; i < avatarToggles.Length; i++)
        {
            if (avatarToggles[i] == null)
            {
                Debug.LogError(
                    $"[AvatarSelectManager] Toggle {i} 연결 누락",
                    this);

                return;
            }

            avatarToggles[i].interactable = false;
        }

        try
        {
            await FirebaseManager.InitializeAsync();

            if (this == null ||
                !isActiveAndEnabled ||
                version != loadVersion)
            {
                return;
            }

            openedUid = FirebaseManager.CurrentUserId;

            // 로그인 여부 확인
            if (string.IsNullOrEmpty(openedUid))
            {
                Debug.LogError("로그인이 필요합니다.");
                return;
            }

            string uid = openedUid;

            // 보상 아바타 보유 여부 확인
            bool owned =
                await FirebaseAvatarService.CanUseAvatarAsync(3);

            if (this == null ||
                !isActiveAndEnabled ||
                version != loadVersion ||
                uid != FirebaseManager.CurrentUserId)
            {
                return;
            }

            // Firebase에서 기존 아바타 번호 불러오기
            int index = await FirebaseAvatarService
                .LoadAvatarIndexAsync();

            if (this == null ||
                !isActiveAndEnabled ||
                version != loadVersion ||
                uid != FirebaseManager.CurrentUserId)
            {
                return;
            }

            index = Mathf.Clamp(index, 0, 3);

            // 보상 아바타 미보유 시 기본 아바타 선택
            if (index == 3 && !owned)
            {
                index = 0;
            }

            // 저장된 아바타 선택 상태 적용
            avatarToggles[index].isOn = true;

            for (int i = 0; i < avatarToggles.Length; i++)
            {
                avatarToggles[i].isOn = (i == index);
            }

            isLoading = false;

            // 기본 아바타 3종 활성화
            for (int i = 0; i < 3; i++)
            {
                avatarToggles[i].interactable = !isSaving;
            }

            // 보유 여부에 따라 네 번째 아바타 잠금 해제
            SetRewardAccess(owned);

            saveButton.interactable = !isSaving;

            Debug.Log(
                "[AvatarSelectManager] 보상 아바타 보유 여부: "
                + owned);
        }
        catch (Exception e)
        {
            if (this == null ||
                version != loadVersion)
            {
                return;
            }

            // 조회 실패 시 잠금 상태 유지
            isLoading = true;

            SetRewardAccess(false);

            saveButton.interactable = false;

            Debug.LogError("[아바타 로드 실패] " + e);
        }
    }

    // 보상 아바타 사용 권한 적용
    private void SetRewardAccess(bool owned)
    {
        rewardOwned = owned;

        if (avatarToggles != null &&
            avatarToggles.Length == 4 &&
            avatarToggles[3] != null)
        {
            avatarToggles[3].interactable =
                owned && !isLoading && !isSaving;
        }

        // 잠금 아이콘이 연결된 경우에만 표시
        if (rewardLockIcon != null)
        {
            rewardLockIcon.SetActive(!owned);
        }
    }

    // 화면 비활성화 시 이전 조회 무효화
    private void OnDisable()
    {
        loadVersion++;

        openedUid = null;
        isLoading = true;

        SetRewardAccess(false);

        if (saveButton != null)
        {
            saveButton.interactable = false;
        }
    }

    // RoomUIController에서 콜백 연결
    public void Configure(Action onConfirm, Action onBack)
    {
        onConfirmCallback = onConfirm;
        onBackCallback = onBack;
    }

    // 저장 버튼 클릭
    public async void OnClickSave()
    {
        if (isSaving ||
            isLoading ||
            onConfirmCallback == null)
        {
            return;
        }

        int selectedIndex = -1;

        // 현재 선택된 아바타 찾기
        for (int i = 0; i < avatarToggles.Length; i++)
        {
            if (avatarToggles[i] != null &&
                avatarToggles[i].isOn)
            {
                selectedIndex = i;
                break;
            }
        }

        if (selectedIndex < 0)
        {
            Debug.LogWarning("아바타를 선택해 주세요.");
            return;
        }

        // 보상 아바타 미보유 시 저장 차단
        if (selectedIndex == 3 && !rewardOwned)
        {
            Debug.LogWarning(
                "주간 30시간 보상을 먼저 수령해 주세요.");

            return;
        }

        // 계정 변경 여부 확인
        string uid = openedUid;

        if (string.IsNullOrEmpty(uid) ||
            uid != FirebaseManager.CurrentUserId)
        {
            return;
        }

        int version = loadVersion;

        isSaving = true;

        saveButton.interactable = false;

        // 저장 중 아바타 변경 방지
        foreach (Toggle toggle in avatarToggles)
        {
            if (toggle != null)
            {
                toggle.interactable = false;
            }
        }

        try
        {
            // Firebase에 사용자별 캐릭터 저장
            await FirebaseAvatarService
                .SaveAvatarAsync(selectedIndex);

            if (this == null ||
                !isActiveAndEnabled ||
                version != loadVersion ||
                uid != FirebaseManager.CurrentUserId)
            {
                return;
            }

            // 기존 스폰 코드와 호환하기 위한 로컬 저장
            PlayerPrefs.SetInt(AVATAR_KEY, selectedIndex);
            PlayerPrefs.Save();

            Debug.Log(
                "[아바타 저장 완료] " + selectedIndex);

            // 기존 방 입장 콜백 가져오기
            Action callback = onConfirmCallback;

            onConfirmCallback = null;
            onBackCallback = null;

            // 기존 방 입장 기능 실행
            callback?.Invoke();
        }
        catch (Exception e)
        {
            Debug.LogError("[아바타 저장 실패] " + e);
        }
        finally
        {
            isSaving = false;

            if (this != null &&
                isActiveAndEnabled &&
                !isLoading &&
                !string.IsNullOrEmpty(openedUid) &&
                openedUid == FirebaseManager.CurrentUserId)
            {
                // 기본 아바타 활성화
                for (int i = 0; i < 3; i++)
                {
                    if (avatarToggles[i] != null)
                    {
                        avatarToggles[i].interactable = true;
                    }
                }

                // 보상 아바타 권한 다시 적용
                SetRewardAccess(rewardOwned);

                if (saveButton != null)
                {
                    saveButton.interactable =
                        onConfirmCallback != null;
                }
            }
        }
    }

    // 뒤로가기 버튼 클릭
    public void OnClickBack()
    {
        // Firebase 저장 중에는 뒤로가기 방지
        if (isSaving)
        {
            return;
        }

        Debug.Log("[아바타 선택] 뒤로가기");

        Action callback = onBackCallback;

        onConfirmCallback = null;
        onBackCallback = null;

        // 기존 방 목록으로 돌아가기
        callback?.Invoke();
    }
}
