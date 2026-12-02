
using System;
using UnityEngine;
using UnityEngine.UI;

public class AvatarSelectManager : MonoBehaviour
{
    [Header("UI 연결")]
    [SerializeField] private ToggleGroup avatarToggleGroup;
    [SerializeField] private Toggle[] avatarToggles;
    [SerializeField] private Button saveButton;
    [SerializeField] private Button backButton;

    public const string AVATAR_KEY = "SelectedAvatarIndex";

    private Action onConfirmCallback;
    private Action onBackCallback;

    private void Awake()
    {
        if (saveButton != null)
        {
            saveButton.onClick.RemoveAllListeners();
            saveButton.onClick.AddListener(OnClickSave);
        }

        if (backButton != null)
        {
            backButton.onClick.RemoveAllListeners();
            backButton.onClick.AddListener(OnClickBack);
        }

        foreach (Toggle toggle in avatarToggles)
        {
            if (toggle != null)
                toggle.group = avatarToggleGroup;
        }
    }

    private void OnEnable()
    {
        int savedIndex = PlayerPrefs.GetInt(AVATAR_KEY, 0);

        if (avatarToggles == null || avatarToggles.Length == 0)
            return;

        if (savedIndex < 0 ||
            savedIndex >= avatarToggles.Length)
        {
            savedIndex = 0;
        }

        if (avatarToggles[savedIndex] != null)
            avatarToggles[savedIndex].isOn = true;

        for (int i = 0; i < avatarToggles.Length; i++)
        {
            if (avatarToggles[i] != null)
            {
                avatarToggles[i].isOn = (i == savedIndex);
            }
        }
    }

    // RoomUIController에서 호출
    public void Configure(Action onConfirm, Action onBack)
    {
        onConfirmCallback = onConfirm;
        onBackCallback = onBack;
    }

    // 저장 버튼
    public void OnClickSave()
    {
        if (onConfirmCallback == null)
            return;

        int selectedIndex = -1;

        for (int i = 0; i < avatarToggles.Length; i++)
        {
            if (avatarToggles[i] != null &&
                avatarToggles[i].isOn)
            {
                selectedIndex = i;
                break;
            }
        }

        if (selectedIndex == -1)
        {
            Debug.LogWarning("아바타를 선택해 주세요.");
            return;
        }

        // 선택한 캐릭터 번호 저장
        PlayerPrefs.SetInt(AVATAR_KEY, selectedIndex);
        PlayerPrefs.Save();

        Debug.Log("[아바타 선택 완료] " + selectedIndex);

        // 기존 방 입장 함수 실행
        Action callback = onConfirmCallback;

        onConfirmCallback = null;
        onBackCallback = null;

        callback.Invoke();
    }

    // 뒤로가기 버튼
    public void OnClickBack()
    {
        Action callback = onBackCallback;

        onConfirmCallback = null;
        onBackCallback = null;

        callback?.Invoke();
    }
}
