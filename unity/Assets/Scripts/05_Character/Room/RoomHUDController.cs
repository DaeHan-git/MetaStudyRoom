using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RoomHUDController : MonoBehaviour
{
    [Header("Room Info UI")]
    public TMP_Text roomNameText;
    public TMP_Text categoryText;
    public TMP_Text mapText;
    public TMP_Text headcountText;
    public TMP_Text visibilityText;
    public TMP_Text chatOptionsText;

    [Header("Status & Optional References")]
    public TMP_Text studyStatusText;
    public AwayModeController awayModeController;
    public Button leaveRoomButton;
    public RoomUIController roomUIController;

    private string lastRenderedSignature = "";
    private bool? lastAwayState = null;

    void Awake()
    {
        if (awayModeController == null)
        {
            awayModeController = FindFirstObjectByType<AwayModeController>(FindObjectsInactive.Include);
        }

        if (roomUIController == null)
        {
            roomUIController = FindFirstObjectByType<RoomUIController>(FindObjectsInactive.Include);
        }

        if (leaveRoomButton != null)
        {
            leaveRoomButton.onClick.RemoveListener(HandleLeaveRoom);
            leaveRoomButton.onClick.AddListener(HandleLeaveRoom);
        }
    }

    void OnEnable()
    {
        lastRenderedSignature = "";
        lastAwayState = null;
        RefreshHUD(force: true);
    }

    void Update()
    {
        RefreshHUD(force: false);
    }

    public void RefreshHUD(bool force = false)
    {
        ActiveRoomData room = ActiveRoomContext.CurrentRoom;

        string roomName = room != null && !string.IsNullOrWhiteSpace(room.roomName)
            ? room.roomName
            : RoomHeadcountDisplay.CurrentRoomName;

        string category = room != null && !string.IsNullOrWhiteSpace(room.category)
            ? room.category
            : "-";

        string map = room != null && !string.IsNullOrWhiteSpace(room.map)
            ? room.map
            : "-";

        int current = room != null ? room.currentCount : RoomHeadcountDisplay.CurrentCount;
        int capacity = room != null ? room.capacity : RoomHeadcountDisplay.MaxCapacity;
        bool isPrivate = room != null && room.isPrivate;
        bool textChat = room == null || room.textChat;
        bool voiceChat = room != null && room.voiceChat;

        string signature = $"{roomName}|{category}|{map}|{current}/{capacity}|{isPrivate}|{textChat}|{voiceChat}";
        if (force || signature != lastRenderedSignature)
        {
            lastRenderedSignature = signature;

            if (roomNameText != null)
                roomNameText.text = string.IsNullOrWhiteSpace(roomName) ? "스터디룸" : roomName;

            if (categoryText != null)
                categoryText.text = category;

            if (mapText != null)
                mapText.text = map;

            if (headcountText != null)
                headcountText.text = capacity > 0 ? $"{current}/{capacity}명" : $"{current}명";

            if (visibilityText != null)
                visibilityText.text = isPrivate ? "비공개" : "공개";

            if (chatOptionsText != null)
            {
                string textLabel = textChat ? "채팅 ON" : "채팅 OFF";
                string voiceLabel = voiceChat ? "음성 ON" : "음성 OFF";
                chatOptionsText.text = $"{textLabel} · {voiceLabel}";
            }
        }

        if (studyStatusText != null)
        {
            bool isAway = awayModeController != null && awayModeController.IsAway;
            if (force || lastAwayState != isAway)
            {
                lastAwayState = isAway;
                studyStatusText.text = isAway ? "자리비움" : "공부중";
            }
        }
    }

    private void HandleLeaveRoom()
    {
        RoomChatManager chatManager = FindFirstObjectByType<RoomChatManager>(FindObjectsInactive.Include);
        if (chatManager != null)
        {
            chatManager.ClearChat();
        }

        if (roomUIController == null)
        {
            roomUIController = FindFirstObjectByType<RoomUIController>(FindObjectsInactive.Include);
        }

        if (roomUIController != null)
        {
            roomUIController.OpenRoomList();
        }
    }
}