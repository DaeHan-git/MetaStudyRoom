using System;
using UnityEngine;
using UnityEngine.UI;

public class AvatarSelectManager : MonoBehaviour
{
    [Header("UI 연결")]
    [SerializeField] private ToggleGroup avatarToggleGroup; // AvatarGridGroup 연결
    [SerializeField] private Toggle[] avatarToggles;         // AvatarItem 1~4 토글 배열
    [SerializeField] private Button saveButton;              // 확인/저장 버튼 연결
    [SerializeField] private Button backButton;              // 뒤로가기 버튼 연결

    private const string AVATAR_KEY = "SelectedAvatarIndex"; // 저장할 데이터 키 값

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
    }

    private void Start()
    {
        // 이전 선택 데이터 불러오기 (기본값: 0번 아바타)
        int savedIndex = PlayerPrefs.GetInt(AVATAR_KEY, 0);

        // 이전 선택 데이터에 맞춰 토글 IsOn 설정
        for (int i = 0; i < avatarToggles.Length; i++)
        {
            if (avatarToggles[i] != null)
            {
                avatarToggles[i].isOn = (i == savedIndex);
            }
        }
    }

    // RoomUIController에서 호출하는 콜백 설정 메서드
    public void Configure(Action onConfirm, Action onBack)
    {
        onConfirmCallback = onConfirm;
        onBackCallback = onBack;
    }

    // 저장 버튼 클릭 시 호출되는 함수
    public void OnClickSave()
    {
        int selectedIndex = -1;

        // 토글 중 현재 체크(isOn)된 토글 찾기
        for (int i = 0; i < avatarToggles.Length; i++)
        {
            if (avatarToggles[i] != null && avatarToggles[i].isOn)
            {
                selectedIndex = i;
                break;
            }
        }

        if (selectedIndex != -1)
        {
            // 선택된 인덱스 저장 (0: 첫번째, 1: 두번째 ...)
            PlayerPrefs.SetInt(AVATAR_KEY, selectedIndex);
            PlayerPrefs.Save();

            Debug.Log($"[아바타 저장 완료] 선택된 아바타 인덱스: {selectedIndex}");

            // 방 입장/씬 이동 콜백 실행
            onConfirmCallback?.Invoke();
        }
        else
        {
            Debug.LogWarning("선택된 아바타가 없습니다.");
        }

    }

    // 뒤로가기 버튼 클릭 시 호출되는 함수
    public void OnClickBack()
    {
        Debug.Log("뒤로가기 버튼 클릭됨");
        onBackCallback?.Invoke();
    }
}