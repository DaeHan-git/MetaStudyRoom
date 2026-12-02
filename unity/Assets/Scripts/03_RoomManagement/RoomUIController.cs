using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Serializable]
public class ActiveRoomData
{
    public string roomName;
    public string category;
    public string map;
    public int currentCount;
    public int capacity;
    public bool isPrivate;
    public bool textChat;
    public bool voiceChat;
}

public static class ActiveRoomContext
{
    public static ActiveRoomData CurrentRoom { get; private set; }

    public static void SetRoom(
        string roomName,
        string category,
        string map,
        int currentCount,
        int capacity,
        bool isPrivate,
        bool textChat,
        bool voiceChat)
    {
        CurrentRoom = new ActiveRoomData
        {
            roomName = roomName,
            category = category,
            map = map,
            currentCount = currentCount,
            capacity = capacity,
            isPrivate = isPrivate,
            textChat = textChat,
            voiceChat = voiceChat
        };
    }

    public static void Clear()
    {
        CurrentRoom = null;
    }
}

public class RoomUIController : MonoBehaviour
{
    [Header("1. 화면 패널")]
    public GameObject roomListPanel;
    public GameObject createRoomPanel;
    public GameObject mapSelectPanel;
    public AvatarSelectManager avatarSelectPrefab;

    [Header("2. 방 목록 화면")]
    public TMP_InputField searchInput;
    public Button allButton;
    public Button codingButton;
    public Button languageButton;
    public Button certificateButton;
    public Button openCreateButton;
    public TMP_InputField joinPasswordInput;
    public TMP_Text listStatusText;
    public Transform roomContent;
    public Button roomCardTemplate;

    [Header("3. 방 만들기 화면")]
    public Button createBackButton;
    public TMP_InputField roomNameInput;
    public TMP_Dropdown categoryDropdown;
    public TMP_Dropdown maxPeopleDropdown;
    public Toggle privateToggle;
    public GameObject passwordLabel;
    public TMP_InputField createPasswordInput;
    public Toggle textChatToggle;
    public Toggle voiceChatToggle;
    public Button openMapButton;
    public TMP_Text mapButtonText;
    public Button submitRoomButton;
    public TMP_Text createStatusText;

    [Header("4. 맵 선택 화면")]
    public Button mapBackButton;
    public Button cafeCard;
    public Button libraryCard;
    public Button schoolCard;
    public Button confirmMapButton;

    [Header("5. 방 카드 사진 (선택 사항)")]
    public Sprite cafeImage;
    public Sprite libraryImage;
    public Sprite schoolImage;

    [Header("6. NetworkManager & Player & Chat 프리팹")]
    [SerializeField] private NetworkManager networkManagerPrefab;
    [SerializeField] private NetworkObject playerPrefab;
    [SerializeField] private ChatNetworkRelay chatRelayPrefab;

    [Header("7번 패널: 맵별 씬 이름 (.unity 제외)")]
    [SerializeField] string cafeSceneName = "StudyRoom_Cafe";
    [SerializeField] string librarySceneName = "StudyRoom_Library";
    [SerializeField] string schoolSceneName = "StudyRoom_School";

    const string Coding = "코딩", Language = "어학", Certificate = "자격증";
    bool enteringRoom;
    bool creatingRoomAfterMap;
    AvatarSelectManager avatarSelectPanel;

    static string NormalizeCategory(string category)
    {
        string label = (category ?? "").Trim();
        return label.Replace(" ", "") == "IT/프로그래밍" ? Coding : label;
    }

    [Serializable]
    class Room
    {
        public string name, category, map;
        public int current, capacity;
        public bool isPrivate, textChat, voiceChat;

        public string passwordSalt;
        public string passwordHash;

        public string password
        {
            set
            {
                if (string.IsNullOrEmpty(value))
                {
                    passwordSalt = "";
                    passwordHash = "";
                    return;
                }

                byte[] salt = new byte[16];
                using (var rng = RandomNumberGenerator.Create())
                    rng.GetBytes(salt);

                passwordSalt = Convert.ToBase64String(salt);
                passwordHash = MakeHash(value, salt);
            }
        }

        public bool MatchesPassword(string input)
        {
            if (string.IsNullOrEmpty(passwordSalt) ||
                string.IsNullOrEmpty(passwordHash))
                return false;

            byte[] salt = Convert.FromBase64String(passwordSalt);
            return MakeHash(input, salt) == passwordHash;
        }

        static string MakeHash(string input, byte[] salt)
        {
            using (var key = new Rfc2898DeriveBytes(
                input, salt, 100000, HashAlgorithmName.SHA256))
            {
                return Convert.ToBase64String(key.GetBytes(32));
            }
        }
    }

    [Serializable]
    class RoomSaveData
    {
        public List<Room> rooms;
    }

    readonly List<Room> rooms = new List<Room>();
    readonly List<GameObject> visibleCards = new List<GameObject>();

    string filter = "전체";
    string confirmedMap = "카페";
    string pendingMap = "카페";
    Room passwordTarget;

    string RoomSavePath =>
        Path.Combine(Application.persistentDataPath, "study_rooms.json");

    bool roomLoadFailed;

    bool SaveRooms()
    {
        try
        {
            var data = new RoomSaveData { rooms = rooms };
            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(RoomSavePath, json);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"방 목록 저장 실패: {e.Message}");
            return false;
        }
    }

    void LoadRooms()
    {
        rooms.Clear();
        roomLoadFailed = false;

        if (!File.Exists(RoomSavePath))
        {
            AddExampleRooms();
            return;
        }

        try
        {
            string json = File.ReadAllText(RoomSavePath);
            var data = JsonUtility.FromJson<RoomSaveData>(json);

            if (data == null || data.rooms == null)
                throw new InvalidDataException("방 목록 형식이 올바르지 않습니다.");

            rooms.AddRange(data.rooms);
        }
        catch (Exception e)
        {
            roomLoadFailed = true;
            Debug.LogError($"방 목록 불러오기 실패: {RoomSavePath}\n{e.Message}");
        }
    }

    void AddExampleRooms()
    {
        rooms.Add(new Room
        {
            name = "코딩 집중방",
            category = "코딩",
            map = "카페",
            current = 3,
            capacity = 6,
            textChat = true,
            voiceChat = false
        });

        rooms.Add(new Room
        {
            name = "조용한 도서관",
            category = "자격증",
            map = "도서관",
            current = 5,
            capacity = 8,
            textChat = true,
            voiceChat = false
        });

        rooms.Add(new Room
        {
            name = "우리끼리 스터디",
            category = "어학",
            map = "학교",
            current = 1,
            capacity = 4,
            isPrivate = true,
            password = "1234",
            textChat = true,
            voiceChat = true
        });
    }

    void Start()
    {
        if (avatarSelectPrefab == null)
        {
            Debug.LogError("RoomUIController: 아바타 선택 프리팹이 연결되지 않았습니다.");
            enabled = false;
            return;
        }
        var canvas = roomListPanel.GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("RoomUIController: 방 목록의 Canvas를 찾을 수 없습니다.");
            enabled = false;
            return;
        }
        avatarSelectPanel = Instantiate(avatarSelectPrefab, canvas.transform, false);
        avatarSelectPanel.gameObject.SetActive(false);

        categoryDropdown.ClearOptions();
        categoryDropdown.AddOptions(new List<string> { Coding, Language, Certificate });
        privateToggle.group = null;

        openCreateButton.onClick.AddListener(OpenCreate);
        searchInput.onValueChanged.AddListener(_ => RefreshList());
        allButton.onClick.AddListener(() => SetFilter("전체"));
        codingButton.onClick.AddListener(() => SetFilter(Coding));
        languageButton.onClick.AddListener(() => SetFilter(Language));
        certificateButton.onClick.AddListener(() => SetFilter(Certificate));

        createBackButton.onClick.AddListener(() => Show(roomListPanel));
        privateToggle.onValueChanged.AddListener(UpdatePasswordField);
        openMapButton.onClick.AddListener(OpenMaps);
        submitRoomButton.onClick.AddListener(CreateRoom);

        cafeCard.onClick.AddListener(() => SelectMap("카페"));
        libraryCard.onClick.AddListener(() => SelectMap("도서관"));
        schoolCard.onClick.AddListener(() => SelectMap("학교"));
        mapBackButton.onClick.AddListener(() => Show(createRoomPanel));
        confirmMapButton.onClick.AddListener(ConfirmMap);

        roomCardTemplate.gameObject.SetActive(false);
        joinPasswordInput.gameObject.SetActive(false);
        listStatusText.text = "";

        LoadRooms();
        if (roomLoadFailed) openCreateButton.interactable = false;

        Show(roomListPanel);
        RefreshList();
    }

    private void EnsureNetworkManager()
    {
        if (NetworkManager.Singleton != null)
        {
            var managers = FindObjectsByType<NetworkManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < managers.Length; i++)
            {
                if (managers[i] != null && managers[i] != NetworkManager.Singleton)
                {
                    Destroy(managers[i].gameObject);
                }
            }
            return;
        }

        if (networkManagerPrefab != null)
        {
            NetworkManager spawned = Instantiate(networkManagerPrefab);
            DontDestroyOnLoad(spawned.gameObject);
        }
        else
        {
            Debug.LogError("RoomUIController: Network Manager Prefab이 연결되지 않았습니다.");
        }
    }

    private void EnsureChatRelaySpawned()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening || !nm.IsServer) return;
        if (chatRelayPrefab == null) return;
        if (ChatNetworkRelay.Instance != null && ChatNetworkRelay.Instance.IsSpawned) return;

        ChatNetworkRelay relay = Instantiate(chatRelayPrefab);
        relay.NetworkObject.Spawn(destroyWithScene: false);
    }

    private void CleanupChatRelays()
    {
        var relays = FindObjectsByType<ChatNetworkRelay>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < relays.Length; i++)
        {
            ChatNetworkRelay relay = relays[i];
            if (relay == null) continue;

            if (relay.IsSpawned && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer && relay.NetworkObject != null)
            {
                relay.NetworkObject.Despawn(destroy: true);
            }
            else if (relay.gameObject != null)
            {
                Destroy(relay.gameObject);
            }
        }
    }

    private void CleanupNetworkManagers()
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            NetworkManager.Singleton.Shutdown();
        }

        var managers = FindObjectsByType<NetworkManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        NetworkManager keep = NetworkManager.Singleton;
        for (int i = 0; i < managers.Length; i++)
        {
            NetworkManager nm = managers[i];
            if (nm == null) continue;

            if (keep == null)
            {
                keep = nm;
                continue;
            }

            if (nm != keep)
            {
                Destroy(nm.gameObject);
            }
        }
    }

    private void EnsureLocalPlayerSpawnedAfterSceneLoad(string sceneName)
    {
        NetworkObject prefabToSpawn = playerPrefab;
        if (prefabToSpawn == null) return;

        void OnLoadEventCompleted(
            string loadedSceneName,
            LoadSceneMode mode,
            List<ulong> clientsCompleted,
            List<ulong> clientsTimedOut)
        {
            if (loadedSceneName != sceneName) return;

            var nm = NetworkManager.Singleton;
            if (nm != null && nm.SceneManager != null)
            {
                nm.SceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;
            }

            if (nm == null || !nm.IsListening || !nm.IsServer) return;

            var localClient = nm.LocalClient;
            if (localClient != null && localClient.PlayerObject != null && localClient.PlayerObject.IsSpawned)
                return;

            NetworkObject spawnedPlayer = Instantiate(prefabToSpawn);
            spawnedPlayer.SpawnAsPlayerObject(nm.LocalClientId, destroyWithScene: true);
        }

        var netManager = NetworkManager.Singleton;
        if (netManager != null && netManager.SceneManager != null && netManager.IsServer)
        {
            netManager.SceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;
            netManager.SceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
        }
    }

    public void OpenRoomList()
    {
        if (roomListPanel == null) return;
        enteringRoom = false;
        filter = "전체";
        ActiveRoomContext.Clear();

        FindFirstObjectByType<RoomChatManager>(FindObjectsInactive.Include)?.ClearChat();

        CleanupChatRelays();
        CleanupNetworkManagers();

        if (searchInput != null)
            searchInput.SetTextWithoutNotify("");
        Show(roomListPanel);
    }

    void Show(GameObject panel)
    {
        roomListPanel.SetActive(panel == roomListPanel);
        createRoomPanel.SetActive(panel == createRoomPanel);
        mapSelectPanel.SetActive(panel == mapSelectPanel);
        avatarSelectPanel.gameObject.SetActive(panel == avatarSelectPanel.gameObject);

        if (panel == roomListPanel && Application.isPlaying)
        {
            RefreshList();
        }
    }

    void OpenCreate()
    {
        Show(createRoomPanel);
        roomNameInput.text = "";
        createPasswordInput.text = "";
        privateToggle.SetIsOnWithoutNotify(false);
        categoryDropdown.value = 0;
        maxPeopleDropdown.value = 2;
        textChatToggle.isOn = true;
        voiceChatToggle.isOn = false;
        confirmedMap = "카페";
        UpdateMapLabel();
        UpdatePasswordField(privateToggle.isOn);
        createStatusText.text = "";
    }

    void UpdatePasswordField(bool isPrivate)
    {
        passwordLabel.SetActive(isPrivate);
        createPasswordInput.gameObject.SetActive(isPrivate);
        if (!isPrivate) createPasswordInput.text = "";
    }

    void OpenMaps()
    {
        creatingRoomAfterMap = false;
        Show(mapSelectPanel);
        SelectMap(confirmedMap);
    }

    void SelectMap(string map)
    {
        pendingMap = map;
        SetOutline(cafeCard, map == "카페");
        SetOutline(libraryCard, map == "도서관");
        SetOutline(schoolCard, map == "학교");
    }

    void SetOutline(Button card, bool selected)
    {
        var outline = card.GetComponent<UnityEngine.UI.Outline>();
        if (outline == null) return;

        outline.effectColor = selected
            ? new Color32(50, 122, 85, 255)
            : new Color32(215, 220, 216, 255);
        outline.effectDistance = selected
            ? new Vector2(4, -4) : new Vector2(1, -1);
    }

    void ConfirmMap()
    {
        confirmedMap = pendingMap;
        UpdateMapLabel();
        if (creatingRoomAfterMap)
            FinishCreateRoom();
        else
            Show(createRoomPanel);
    }

    void UpdateMapLabel()
    {
        mapButtonText.text = $"맵 선택     {confirmedMap}   ›";
    }

    void CreateRoom()
    {
        string name = roomNameInput.text.Trim();
        if (name.Length == 0)
        {
            createStatusText.text = "방 이름을 입력해 주세요.";
            roomNameInput.ActivateInputField();
            return;
        }

        if (privateToggle.isOn &&
            string.IsNullOrWhiteSpace(createPasswordInput.text))
        {
            createStatusText.text = "비공개 방의 비밀번호를 입력해 주세요.";
            createPasswordInput.ActivateInputField();
            return;
        }

        creatingRoomAfterMap = true;
        Show(mapSelectPanel);
        SelectMap(confirmedMap);
    }

    void FinishCreateRoom()
    {
        string sceneName = GetMapSceneName(confirmedMap);
        if (!CanEnterMap(confirmedMap, sceneName, createStatusText))
        {
            Show(createRoomPanel);
            return;
        }

        string name = roomNameInput.text.Trim();
        int[] capacities = { 2, 4, 6, 8 };
        int selectedIndex = maxPeopleDropdown.value;
        int capacity = capacities[selectedIndex];
        string category = categoryDropdown.options[categoryDropdown.value].text;
        bool isPrivate = privateToggle.isOn;
        bool textChat = textChatToggle.isOn;
        bool voiceChat = voiceChatToggle.isOn;

        rooms.Insert(0, new Room
        {
            name = name,
            category = category,
            map = confirmedMap,
            current = 1,
            capacity = capacity,
            isPrivate = isPrivate,
            password = isPrivate ? createPasswordInput.text : "",
            textChat = textChat,
            voiceChat = voiceChat
        });

        if (!SaveRooms())
        {
            rooms.RemoveAt(0);
            createStatusText.text = "방을 저장하지 못했어요. 다시 시도해 주세요.";
            Show(createRoomPanel);
            return;
        }

        filter = "전체";
        searchInput.SetTextWithoutNotify("");
        ClearPasswordTarget();
        RefreshList();
        listStatusText.text = $"'{name}' 방을 만들었어요.";

        ActiveRoomContext.SetRoom(
            name,
            category,
            confirmedMap,
            1,
            capacity,
            isPrivate,
            textChat,
            voiceChat);

        RoomHeadcountDisplay.SetRoomInfo(name, 1, capacity);
        ShowAvatar(sceneName);
    }

    void SetFilter(string value)
    {
        filter = value;
        RefreshList();
    }

    void RefreshList()
    {
        ClearPasswordTarget();
        listStatusText.text = "";

        foreach (var card in visibleCards)
        {
            card.SetActive(false);
            Destroy(card);
        }
        visibleCards.Clear();

        if (Application.isPlaying)
        {
            LoadRooms();
        }

        if (roomLoadFailed)
        {
            listStatusText.text = "방 목록을 불러오지 못했어요. Console을 확인해 주세요.";
            return;
        }

        string keyword = searchInput.text.Trim();

        foreach (Room room in rooms)
        {
            string category = NormalizeCategory(room.category);
            if (filter != "전체" && category != filter) continue;
            if (room.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            Button card = Instantiate(roomCardTemplate, roomContent);
            card.name = "RoomCard_" + room.name;

            foreach (var label in card.GetComponentsInChildren<TMP_Text>(true))
            {
                if (label.name == "RoomTitle") label.text = room.name;
                if (label.name == "RoomInfo")
                    label.text = $"{category} · {room.current}/{room.capacity}명"
                        + (room.isPrivate ? " · 비공개" : " · 공개");
            }

            Sprite photo = room.map == "학교" ? schoolImage
                         : room.map == "도서관" ? libraryImage : cafeImage;
            if (photo != null)
            {
                foreach (var img in card.GetComponentsInChildren<Image>(true))
                    if (img.name == "Thumbnail") img.sprite = photo;
            }

            card.onClick.AddListener(() => SelectRoom(room));
            card.gameObject.SetActive(true);
            visibleCards.Add(card.gameObject);
        }

        if (visibleCards.Count == 0)
            listStatusText.text = "조건에 맞는 스터디룸이 없어요.";
    }

    void ClearPasswordTarget()
    {
        passwordTarget = null;
        joinPasswordInput.SetTextWithoutNotify("");
        joinPasswordInput.gameObject.SetActive(false);
    }

    void SelectRoom(Room room)
    {
        if (enteringRoom) return;

        if (room.current >= room.capacity)
        {
            ClearPasswordTarget();
            listStatusText.text = "이미 인원이 가득 찬 방이에요.";
            return;
        }

        if (room.isPrivate && passwordTarget != room)
        {
            passwordTarget = room;
            joinPasswordInput.SetTextWithoutNotify("");
            joinPasswordInput.gameObject.SetActive(true);
            joinPasswordInput.ActivateInputField();
            listStatusText.text = "비밀번호를 입력한 뒤 같은 방을 다시 눌러 주세요.";
            return;
        }

        if (room.isPrivate && !room.MatchesPassword(joinPasswordInput.text))
        {
            listStatusText.text = "비밀번호가 일치하지 않아요.";
            joinPasswordInput.ActivateInputField();
            return;
        }

        ClearPasswordTarget();

        string sceneName = GetMapSceneName(room.map);
        if (!CanEnterMap(room.map, sceneName, listStatusText)) return;

        int enteredCount = Mathf.Min(room.current + 1, room.capacity);
        string normalizedCategory = NormalizeCategory(room.category);

        ActiveRoomContext.SetRoom(
            room.name,
            normalizedCategory,
            room.map,
            enteredCount,
            room.capacity,
            room.isPrivate,
            room.textChat,
            room.voiceChat);

        RoomHeadcountDisplay.SetRoomInfo(room.name, enteredCount, room.capacity);
        ShowAvatar(sceneName);
    }

    string GetMapSceneName(string map)
    {
        switch (map)
        {
            case "카페": return (cafeSceneName ?? "").Trim();
            case "도서관": return (librarySceneName ?? "").Trim();
            case "학교": return (schoolSceneName ?? "").Trim();
            default: return "";
        }
    }

    bool CanEnterMap(string map, string sceneName, TMP_Text status)
    {
        if (sceneName.Length != 0 && Application.CanStreamedLevelBeLoaded(sceneName))
            return true;
        status.text = $"{map} 씬 이름과 Scene List 등록을 확인해 주세요: {sceneName}";
        Debug.LogError(status.text);
        return false;
    }

    void ShowAvatar(string sceneName)
    {
        avatarSelectPanel.Configure(
            () =>
            {
                if (enteringRoom) return;

                if (!Application.CanStreamedLevelBeLoaded(sceneName))
                {
                    Debug.LogError($"RoomUIController: 맵 씬을 열 수 없습니다: {sceneName}");
                    Show(roomListPanel);
                    listStatusText.text = "맵 씬을 열 수 없습니다. Scene List를 확인해 주세요.";
                    return;
                }

                enteringRoom = true;
                EnsureNetworkManager();

                var nm = NetworkManager.Singleton;
                if (nm != null && !nm.IsListening)
                {
                    bool startedAsHost = nm.StartHost();
                    if (!startedAsHost)
                    {
                        Debug.LogWarning("RoomUIController: 7777 포트 점유 또는 호스트 시작 실패 -> StartClient로 접속을 시도합니다.");
                        nm.StartClient();
                    }
                }

                if (nm != null &&
                    nm.IsListening &&
                    nm.IsServer)
                {
                    EnsureChatRelaySpawned();
                }

                if (nm != null &&
                    nm.IsListening &&
                    nm.IsServer &&
                    nm.SceneManager != null)
                {
                    EnsureLocalPlayerSpawnedAfterSceneLoad(sceneName);
                    var status = nm.SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
                    if (status != SceneEventProgressStatus.Started)
                    {
                        SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
                    }
                }
                else
                {
                    SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
                }
            },
            () => Show(roomListPanel));
        Show(avatarSelectPanel.gameObject);
    }
}