using TMPro;
using UnityEngine;

public class RoomHeadcountDisplay : MonoBehaviour
{
    public static RoomHeadcountDisplay Instance { get; private set; }

    [Header("UI 연결")]
    [SerializeField] private TextMeshProUGUI headcountText;
    [SerializeField] private string format = "인원 {0}/{1}명";

    public static string CurrentRoomName { get; private set; } = "";
    public static int CurrentCount { get; private set; } = 1;
    public static int MaxCapacity { get; private set; } = 1;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
    }

    private void OnEnable()
    {
        RefreshUI();
    }

    /// <summary>
    /// RoomUIController에서 방 생성/입장 시 호출하여 현재 방 인원 정보를 세팅합니다.
    /// </summary>
    public static void SetRoomInfo(string roomName, int current, int capacity)
    {
        CurrentRoomName = roomName ?? "";
        CurrentCount = Mathf.Max(1, current);
        MaxCapacity = Mathf.Max(CurrentCount, capacity);

        if (Instance != null)
        {
            Instance.RefreshUI();
        }
    }

    public void RefreshUI()
    {
        if (headcountText == null) return;
        headcountText.text = string.Format(format, CurrentCount, MaxCapacity);
    }
}