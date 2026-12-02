
using System;
using UnityEngine;
using UnityEngine.UI;

public class AvatarSelectManager : MonoBehaviour
{
    [Header("UI 연결")]
    [SerializeField] private ToggleGroup avatarToggleGroup;
    [SerializeField] private Toggle[] avatarToggles;
    [SerializeField] private Button saveButton;

    public const string AVATAR_KEY = "SelectedAvatarIndex";

    private Action onConfirmCallback;
    private Action onBackCallback;

    private bool isSaving;
    private bool isLoading;
    private string openedUid;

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
        isLoading = true;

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
        }

        try
        {
            await FirebaseManager.InitializeAsync();

            if (this == null || !isActiveAndEnabled)
                return;

            openedUid = FirebaseManager.CurrentUserId;

            // 로그인 여부 확인
            if (string.IsNullOrEmpty(openedUid))
            {
                Debug.LogError("로그인이 필요합니다.");
                return;
            }

            // Firebase에서 기존 아바타 번호 불러오기
            int index = await FirebaseAvatarService
                .LoadAvatarIndexAsync();

            if (this == null || !isActiveAndEnabled ||
                openedUid != FirebaseManager.CurrentUserId)
                return;

            index = Mathf.Clamp(index, 0, 3);

            // 저장된 아바타 선택 상태 적용
            avatarToggles[index].isOn = true;

            for (int i = 0; i < avatarToggles.Length; i++)
            {
                avatarToggles[i].isOn = (i == index);
            }

            isLoading = false;
            saveButton.interactable = true;
        }
        catch (Exception e)
        {
            Debug.LogError("[아바타 로드 실패] " + e);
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
        if (isSaving || isLoading ||
            onConfirmCallback == null)
            return;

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

        if (openedUid != FirebaseManager.CurrentUserId)
            return;

        isSaving = true;
        saveButton.interactable = false;

        try
        {
            // Firebase에 사용자별 캐릭터 저장
            await FirebaseAvatarService
                .SaveAvatarAsync(selectedIndex);

            if (this == null || !isActiveAndEnabled ||
                openedUid != FirebaseManager.CurrentUserId)
                return;

            // 기존 스폰 코드와 호환하기 위한 로컬 저장
            PlayerPrefs.SetInt(AVATAR_KEY, selectedIndex);
            PlayerPrefs.Save();

            Debug.Log(
                "[아바타 저장 완료] " + selectedIndex);

            // 방 입장 콜백 가져오기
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

            if (this != null && saveButton != null)
            {
                saveButton.interactable =
                    !isLoading &&
                    onConfirmCallback != null &&
                    openedUid == FirebaseManager.CurrentUserId;
            }
        }
    }

    // 뒤로가기 버튼 클릭
    public void OnClickBack()
    {
        // Firebase 저장 중에는 뒤로가기 방지
        if (isSaving)
            return;

        Debug.Log("[아바타 선택] 뒤로가기");

        Action callback = onBackCallback;

        onConfirmCallback = null;
        onBackCallback = null;

        // 기존 방 목록으로 돌아가기
        callback?.Invoke();
    }
}
