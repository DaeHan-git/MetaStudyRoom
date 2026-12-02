using System;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class RoomChatManager : MonoBehaviour
{
    [Serializable]
    public class ChatMessageEntry
    {
        public string sender;
        public string message;
        public string timestamp;
    }

    [Header("Chat Toggle & Panel References")]
    public GameObject chatPanel;
    public Button toggleChatButton;
    public Button closeChatButton;
    public bool startHidden = true;
    public bool hideToggleButtonWhenDisabled = false;

    [Header("Chat UI References")]
    public TMP_InputField messageInput;
    public Button sendButton;
    public Transform messageContent;
    public TMP_Text messageItemTemplate;
    public ScrollRect scrollRect;
    public TMP_Text chatStatusText;

    [Header("Chat Settings")]
    public string defaultSenderName = "나";
    public int maxMessages = 100;
    public bool sendOnSubmit = true;

    private readonly List<ChatMessageEntry> messages = new List<ChatMessageEntry>();
    private readonly List<GameObject> spawnedItems = new List<GameObject>();
    private bool isChatAllowed = true;

    void Awake()
    {
        if (chatPanel == null)
        {
            chatPanel = gameObject;
        }

        if (messageItemTemplate != null)
        {
            messageItemTemplate.gameObject.SetActive(false);
        }

        if (toggleChatButton != null)
        {
            toggleChatButton.onClick.RemoveListener(ToggleChatPanel);
            toggleChatButton.onClick.AddListener(ToggleChatPanel);
        }

        if (closeChatButton != null)
        {
            closeChatButton.onClick.RemoveListener(CloseChatPanel);
            closeChatButton.onClick.AddListener(CloseChatPanel);
        }

        if (sendButton != null)
        {
            sendButton.onClick.RemoveListener(SendCurrentInput);
            sendButton.onClick.AddListener(SendCurrentInput);
        }

        if (messageInput != null && sendOnSubmit)
        {
            messageInput.onSubmit.RemoveListener(HandleInputSubmit);
            messageInput.onSubmit.AddListener(HandleInputSubmit);
        }

        if (startHidden && chatPanel != null && chatPanel != gameObject)
        {
            chatPanel.SetActive(false);
        }

        bool isVisible = chatPanel != null && chatPanel.activeSelf;
        UpdateToggleButtonVisibility(isVisible);
    }

    void OnEnable()
    {
        ApplyRoomChatPermission();
    }

    public void ToggleChatPanel()
    {
        if (chatPanel == null) return;
        SetChatPanelVisible(!chatPanel.activeSelf);
    }

    public void OpenChatPanel()
    {
        SetChatPanelVisible(true);
    }

    public void CloseChatPanel()
    {
        SetChatPanelVisible(false);
    }

    public void SetChatPanelVisible(bool visible)
    {
        if (chatPanel == null) return;

        if (visible && !isChatAllowed)
        {
            ApplyRoomChatPermission();
            if (!isChatAllowed)
            {
                visible = false;
            }
        }

        chatPanel.SetActive(visible);
        UpdateToggleButtonVisibility(visible);

        if (visible)
        {
            ApplyRoomChatPermission();
            ScrollToBottom();

            if (isChatAllowed && messageInput != null)
            {
                messageInput.ActivateInputField();
            }
        }
    }

    private void UpdateToggleButtonVisibility(bool isPanelVisible)
    {
        if (toggleChatButton == null) return;

        if (!isChatAllowed && hideToggleButtonWhenDisabled)
        {
            toggleChatButton.gameObject.SetActive(false);
            return;
        }

        toggleChatButton.gameObject.SetActive(!isPanelVisible);
    }

    public void ApplyRoomChatPermission()
    {
        ActiveRoomData currentRoom = ActiveRoomContext.CurrentRoom;
        isChatAllowed = currentRoom == null || currentRoom.textChat;

        if (toggleChatButton != null)
        {
            if (!isChatAllowed && hideToggleButtonWhenDisabled)
            {
                toggleChatButton.gameObject.SetActive(false);
            }
            else
            {
                toggleChatButton.interactable = isChatAllowed;
                bool isPanelVisible = chatPanel != null && chatPanel.activeSelf;
                toggleChatButton.gameObject.SetActive(!isPanelVisible);
            }
        }

        if (!isChatAllowed && chatPanel != null && chatPanel != gameObject && chatPanel.activeSelf)
        {
            chatPanel.SetActive(false);
            UpdateToggleButtonVisibility(false);
        }

        if (messageInput != null)
        {
            messageInput.interactable = isChatAllowed;
            if (!isChatAllowed)
            {
                messageInput.SetTextWithoutNotify("");
            }
        }

        if (sendButton != null)
        {
            sendButton.interactable = isChatAllowed;
        }

        if (chatStatusText != null)
        {
            if (currentRoom != null && !currentRoom.textChat)
            {
                chatStatusText.text = $"'{currentRoom.roomName}' 방은 텍스트 채팅이 꺼져 있습니다.";
            }
            else if (currentRoom != null)
            {
                chatStatusText.text = $"{currentRoom.roomName} 채팅";
            }
            else
            {
                chatStatusText.text = "";
            }
        }
    }

    private void HandleInputSubmit(string _)
    {
        SendCurrentInput();
    }

    public void SendCurrentInput()
    {
        if (!isChatAllowed || messageInput == null) return;

        string text = messageInput.text.Trim();
        if (string.IsNullOrEmpty(text)) return;

        string sender = GetCurrentSenderName();
        string timestamp = DateTime.Now.ToString("HH:mm");

        messageInput.SetTextWithoutNotify("");
        messageInput.ActivateInputField();

        ChatNetworkRelay relay = ChatNetworkRelay.Instance;
        if (relay == null)
        {
            relay = FindFirstObjectByType<ChatNetworkRelay>(FindObjectsInactive.Include);
        }

        if (relay != null && relay.IsSpawned)
        {
            relay.SendChatMessage(sender, text, timestamp);
        }
        else
        {
            PublishLocalMessage(sender, text, timestamp);
        }
    }

    public void ReceiveNetworkMessage(string sender, string text, string timestamp)
    {
        PublishLocalMessage(sender, text, timestamp);
    }

    public void PublishMessage(string sender, string text)
    {
        if (!isChatAllowed || string.IsNullOrWhiteSpace(text)) return;
        PublishLocalMessage(sender, text, DateTime.Now.ToString("HH:mm"));
    }

    private void PublishLocalMessage(string sender, string text, string timestamp)
    {
        if (!isChatAllowed || string.IsNullOrWhiteSpace(text)) return;

        var entry = new ChatMessageEntry
        {
            sender = string.IsNullOrWhiteSpace(sender) ? defaultSenderName : sender.Trim(),
            message = text.Trim(),
            timestamp = string.IsNullOrWhiteSpace(timestamp) ? DateTime.Now.ToString("HH:mm") : timestamp
        };

        messages.Add(entry);
        if (messages.Count > maxMessages)
        {
            messages.RemoveAt(0);
            if (spawnedItems.Count > 0)
            {
                GameObject oldest = spawnedItems[0];
                spawnedItems.RemoveAt(0);
                Destroy(oldest);
            }
        }

        AppendMessageUI(entry);
        ScrollToBottom();
    }

    public void ClearChat()
    {
        messages.Clear();

        for (int i = 0; i < spawnedItems.Count; i++)
        {
            if (spawnedItems[i] != null)
            {
                Destroy(spawnedItems[i]);
            }
        }
        spawnedItems.Clear();

        if (chatStatusText != null)
        {
            chatStatusText.text = "";
        }

        if (startHidden && chatPanel != null && chatPanel != gameObject)
        {
            chatPanel.SetActive(false);
        }

        bool isVisible = chatPanel != null && chatPanel.activeSelf;
        UpdateToggleButtonVisibility(isVisible);
    }

    private void AppendMessageUI(ChatMessageEntry entry)
    {
        if (messageContent == null || messageItemTemplate == null) return;

        TMP_Text item = Instantiate(messageItemTemplate, messageContent);
        item.gameObject.SetActive(true);
        item.text = $"[{entry.timestamp}] <b>{entry.sender}</b>: {entry.message}";
        spawnedItems.Add(item.gameObject);
    }

    private void ScrollToBottom()
    {
        if (scrollRect == null) return;
        Canvas.ForceUpdateCanvases();
        scrollRect.verticalNormalizedPosition = 0f;
    }

    private string GetCurrentSenderName()
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsClient)
        {
            return $"Player {NetworkManager.Singleton.LocalClientId}";
        }
        return defaultSenderName;
    }
}