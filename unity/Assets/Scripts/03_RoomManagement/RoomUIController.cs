using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Firestore;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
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
    public Button joinPasswordConfirmButton;
    private RoomRecord pendingPrivateRoom;
    public TMP_Text listStatusText;
    public Transform roomContent;
    public Button roomCardTemplate;

    [Header("2-1. 방장 전용 방 삭제 확인 팝업")]
    public GameObject deleteConfirmPanel;
    public TMP_Text deleteConfirmText;
    public Button deleteConfirmButton;
    public Button deleteCancelButton;
    private RoomRecord pendingDeleteRoom;
    private bool deletingRoom;

    bool DeleteUIReady => deleteConfirmPanel != null && deleteConfirmText != null
        && deleteConfirmButton != null && deleteCancelButton != null;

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

    // Firestore만 방 목록의 원본으로 사용합니다.
    readonly List<RoomRecord> rooms = new List<RoomRecord>();
    readonly List<GameObject> visibleCards = new List<GameObject>();
    string filter = "전체";
    string confirmedMap = "카페";
    string pendingMap = "카페";
    bool creatingRoom;
    bool selectingRoom;
    bool loadingRooms;
    bool serverReady;
    string listError = "";

    static string CategoryLabel(string id)
    {
        switch (id)
        {
            case "coding": return Coding;
            case "language": return Language;
            case "certificate": return Certificate;
            default: return id;
        }
    }

    static string MapLabel(string id)
    {
        switch (id)
        {
            case "cafe": return "카페";
            case "library": return "도서관";
            case "school": return "학교";
            default: return id;
        }
    }

    static string MapId(string label)
    {
        switch (label)
        {
            case "카페": return "cafe";
            case "도서관": return "library";
            case "학교": return "school";
            default: throw new ArgumentException("맵을 확인해 주세요.");
        }
    }

    void UpdateControls()
    {
        bool busy = creatingRoom || enteringRoom || selectingRoom;
        openCreateButton.interactable = serverReady && !busy && !loadingRooms;
        submitRoomButton.interactable = serverReady && !busy;
        if (searchInput != null) searchInput.interactable = !selectingRoom;
        if (joinPasswordConfirmButton != null)
            joinPasswordConfirmButton.interactable = serverReady && !busy && !loadingRooms && pendingPrivateRoom != null;
        if (joinPasswordInput != null)
            joinPasswordInput.interactable = !busy && !loadingRooms;
        confirmMapButton.interactable = !busy;
        mapBackButton.interactable = !busy;
        createBackButton.interactable = !busy;
        foreach (var card in visibleCards)
        {
            if (card == null) continue;
            bool canClick = serverReady && !busy && !loadingRooms;
            card.GetComponent<Button>().interactable = canClick;
            foreach (var child in card.GetComponentsInChildren<Button>(true))
                if (child != card.GetComponent<Button>() && child.name == "DeleteButton")
                    child.interactable = canClick;
        }
        if (deleteConfirmButton != null)
            deleteConfirmButton.interactable = pendingDeleteRoom != null && !deletingRoom;
        if (deleteCancelButton != null)
            deleteCancelButton.interactable = pendingDeleteRoom != null && !deletingRoom;
    }

    // 새로고침 버튼이 필요하면 이 public 함수를 OnClick에 연결합니다.
    public async void ReloadRooms()
    {
        if (loadingRooms || selectingRoom || this == null) return;
        loadingRooms = true;
        serverReady = false;
        listError = "";
        UpdateControls();
        RefreshList();
        try
        {
            await FirebaseManager.InitializeAsync();
            if (this == null) return;
            string uid = RoomFirestoreService.RequireUser();
            QuerySnapshot snapshot = await RoomFirestoreService.ActiveRooms()
                .GetSnapshotAsync(Source.Server);
            if (this == null) return;
            RoomFirestoreService.RequireUser(uid);
            var loaded = new List<RoomRecord>();
            foreach (DocumentSnapshot doc in snapshot.Documents)
            {
                if (doc.Metadata.HasPendingWrites) continue;
                try { loaded.Add(RoomRecord.FromSnapshot(doc)); }
                catch (Exception e) { Debug.LogWarning("[Firestore] 잘못된 방 데이터: " + doc.Id + " / " + e.Message); }
            }
            loaded.Sort((a, b) => b.CreatedAtUtc.CompareTo(a.CreatedAtUtc));
            rooms.Clear();
            rooms.AddRange(loaded);
            serverReady = true;
            Debug.Log("[Firestore] 방 목록 조회 완료: " + rooms.Count + "개");
        }
        catch (Exception e)
        {
            if (this == null) return;
            rooms.Clear();
            listError = "방 목록 조회 실패: " + e.Message;
            Debug.LogError("[Firestore] " + e);
        }
        finally
        {
            loadingRooms = false;
            if (this != null)
            {
                RefreshList();
                UpdateControls();
            }
        }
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
        if (privateToggle != null)
        {
            privateToggle.group = null;
            privateToggle.SetIsOnWithoutNotify(false);
            privateToggle.interactable = true;
            privateToggle.gameObject.SetActive(true);
            privateToggle.onValueChanged.AddListener(UpdatePasswordField);
        }
        UpdatePasswordField(false);

        openCreateButton.onClick.AddListener(OpenCreate);
        searchInput.onValueChanged.AddListener(_ => { if (!selectingRoom) RefreshList(); });
        allButton.onClick.AddListener(() => SetFilter("전체"));
        codingButton.onClick.AddListener(() => SetFilter(Coding));
        languageButton.onClick.AddListener(() => SetFilter(Language));
        certificateButton.onClick.AddListener(() => SetFilter(Certificate));

        createBackButton.onClick.AddListener(() => Show(roomListPanel));
        openMapButton.onClick.AddListener(OpenMaps);
        submitRoomButton.onClick.AddListener(CreateRoom);

        cafeCard.onClick.AddListener(() => SelectMap("카페"));
        libraryCard.onClick.AddListener(() => SelectMap("도서관"));
        schoolCard.onClick.AddListener(() => SelectMap("학교"));
        mapBackButton.onClick.AddListener(() => Show(createRoomPanel));
        confirmMapButton.onClick.AddListener(ConfirmMap);

        roomCardTemplate.gameObject.SetActive(false);
        if (joinPasswordConfirmButton != null)
            joinPasswordConfirmButton.onClick.AddListener(ConfirmPrivatePassword);
        HideJoinPassword();
        if (deleteConfirmPanel != null) deleteConfirmPanel.SetActive(false);
        if (DeleteUIReady)
        {
            deleteConfirmButton.onClick.AddListener(ConfirmDeleteRoom);
            deleteCancelButton.onClick.AddListener(CancelDeleteRoom);
        }
        else
            Debug.LogWarning("[RoomDelete] 삭제 확인 팝업의 4개 Inspector 참조를 연결해 주세요.");
        listStatusText.text = "";

        Show(roomListPanel);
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

    // Await Netcode's scene completion, then ensure exactly one local PlayerObject.
    private static async Task LoadMapAndEnsurePlayerAsync(
        NetworkManager nm, string sceneName, NetworkObject prefabToSpawn)
    {
        var netScenes = nm.SceneManager;
        if (netScenes == null)
            throw new InvalidOperationException("Enable Scene Management를 확인해 주세요.");

        var completion = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        void OnLoadCompleted(string loadedScene, LoadSceneMode mode,
            List<ulong> completed, List<ulong> timedOut)
        {
            if (loadedScene != sceneName) return;
            completion.TrySetResult(!timedOut.Contains(nm.LocalClientId));
        }

        netScenes.OnLoadEventCompleted += OnLoadCompleted;
        try
        {
            var status = netScenes.LoadScene(sceneName, LoadSceneMode.Single);
            if (status != SceneEventProgressStatus.Started)
                throw new InvalidOperationException("Netcode 맵 로드 실패: " + status);

            var finished = await Task.WhenAny(completion.Task, Task.Delay(60000));
            if (finished != completion.Task || !await completion.Task)
                throw new InvalidOperationException("맵 로딩 완료를 확인하지 못했습니다.");

            // Scene event processing must finish before manual spawning.
            await Task.Yield();
            if (nm == null || !nm.IsHost || !nm.IsListening)
                throw new InvalidOperationException("Host 연결이 종료되었습니다.");

            if (SceneManager.GetActiveScene().name != sceneName)
                throw new InvalidOperationException("선택한 맵 씬이 활성화되지 않았습니다.");

            var local = nm.LocalClient;
            if (local == null)
                throw new InvalidOperationException("로컬 네트워크 Client가 없습니다.");

            if (local.PlayerObject == null || !local.PlayerObject.IsSpawned)
            {
                NetworkObject player = Instantiate(prefabToSpawn);
                player.SpawnAsPlayerObject(nm.LocalClientId, destroyWithScene: true);
            }

            if (local.PlayerObject == null || !local.PlayerObject.IsSpawned)
                throw new InvalidOperationException("Player 스폰을 확인하지 못했습니다.");

            Debug.Log("[STEP 6-3] Player 스폰 확인: " + local.PlayerObject.name);
        }
        finally
        {
            netScenes.OnLoadEventCompleted -= OnLoadCompleted;
        }
    }

    public void OpenRoomList()
    {
        if (StudyRoomHostTestSession.HasMembership)
        {
            _ = StudyRoomHostTestSession.LeaveAndLoadAsync("RoomManagementTest");
            return;
        }
        if (roomListPanel == null || enteringRoom || creatingRoom || selectingRoom) return;
        RoomSelectionContext.Clear();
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
        HideJoinPassword();
        roomListPanel.SetActive(panel == roomListPanel);
        createRoomPanel.SetActive(panel == createRoomPanel);
        mapSelectPanel.SetActive(panel == mapSelectPanel);
        if (avatarSelectPanel != null)
            avatarSelectPanel.gameObject.SetActive(panel == avatarSelectPanel.gameObject);

        if (panel == roomListPanel && Application.isPlaying)
            ReloadRooms();
    }

    void OpenCreate()
    {
        if (!serverReady || enteringRoom || creatingRoom || selectingRoom) return;
        Show(createRoomPanel);
        roomNameInput.text = "";
        if (createPasswordInput != null) createPasswordInput.text = "";
        if (privateToggle != null) privateToggle.SetIsOnWithoutNotify(false);
        categoryDropdown.value = 0;
        maxPeopleDropdown.ClearOptions();
        maxPeopleDropdown.AddOptions(new List<string> { "2명", "4명", "6명", "8명" });
        maxPeopleDropdown.value = 1;
        textChatToggle.isOn = true;
        voiceChatToggle.isOn = false;
        confirmedMap = "카페";
        UpdateMapLabel();
        UpdatePasswordField(false);
        createStatusText.text = "";
    }

    void UpdatePasswordField(bool isPrivate)
    {
        if (passwordLabel != null) passwordLabel.SetActive(isPrivate);
        if (createPasswordInput != null)
        {
            if (!isPrivate) createPasswordInput.SetTextWithoutNotify("");
            createPasswordInput.gameObject.SetActive(isPrivate);
        }
    }

    // 2단계: 비공개 방 생성에 필요한 입력값 검증.
    bool CanSubmitRoom()
    {
        if (privateToggle == null || !privateToggle.isOn) return true;
        if (createPasswordInput == null)
        {
            createStatusText.text = "입장 비밀번호 입력창을 연결해 주세요.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(createPasswordInput.text))
        {
            createStatusText.text = "입장 비밀번호를 입력해 주세요.";
            createPasswordInput.ActivateInputField();
            return false;
        }
        if (createPasswordInput.text.Length < RoomFirestoreService.MinRoomPasswordLength ||
            createPasswordInput.text.Length > RoomFirestoreService.MaxRoomPasswordLength)
        {
            createStatusText.text = "입장 비밀번호는 4~64자로 입력해 주세요.";
            createPasswordInput.ActivateInputField();
            return false;
        }
        return true;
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
        if (creatingRoom || enteringRoom || selectingRoom) return;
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
        if (!serverReady || creatingRoom || enteringRoom || selectingRoom) return;
        string name = roomNameInput.text.Trim();
        if (name.Length == 0 || name.Length > 60)
        {
            createStatusText.text = "방 이름은 1~60자로 입력해 주세요.";
            roomNameInput.ActivateInputField();
            return;
        }
        if (!CanSubmitRoom()) return;
        createStatusText.text = "";
        creatingRoomAfterMap = true;
        Show(mapSelectPanel);
        SelectMap(confirmedMap);
    }

    async void FinishCreateRoom()
    {
        if (!serverReady || creatingRoom || enteringRoom || selectingRoom) return;
        creatingRoomAfterMap = false;
        if (!CanSubmitRoom())
        {
            Show(createRoomPanel);
            return;
        }
        string sceneName = GetMapSceneName(confirmedMap);
        if (!CanEnterMap(confirmedMap, sceneName, createStatusText))
        {
            Show(createRoomPanel);
            return;
        }
        creatingRoom = true;
        UpdateControls();
        string createdId = null;
        try
        {
            string uid = RoomFirestoreService.RequireUser();
            string[] categories = { "coding", "language", "certificate" };
            int[] capacities = { 2, 4, 6, 8 };
            bool isPrivate = privateToggle != null && privateToggle.isOn;
            string password = isPrivate ? createPasswordInput.text : null;
            createdId = await RoomFirestoreService.CreateAsync(uid,
                roomNameInput.text, categories[categoryDropdown.value],
                MapId(confirmedMap), capacities[maxPeopleDropdown.value],
                textChatToggle.isOn, voiceChatToggle.isOn, isPrivate, password);
            if (this == null) return;

            // 방장은 생성 직후 비밀번호 재입력 없이 아바타를 선택합니다.
            if (isPrivate && createPasswordInput != null)
                createPasswordInput.SetTextWithoutNotify("");

            RoomRecord room = await RoomFirestoreService.GetActiveAsync(uid, createdId);
            if (this == null) return;
            filter = "전체";
            searchInput.SetTextWithoutNotify("");
            ShowAvatar(room, uid);
        }
        catch (Exception e)
        {
            if (this == null) return;
            Debug.LogError("[Firestore] 방 생성/조회 실패: " + e);
            if (createdId != null)
            {
                Show(roomListPanel);
                Debug.LogWarning("방 생성은 완료되었습니다. 목록에서 다시 선택하세요: " + createdId);
            }
            else
            {
                Show(createRoomPanel);
                createStatusText.text = "방 생성 실패: " + e.Message;
            }
        }
        finally
        {
            creatingRoom = false;
            if (this != null) UpdateControls();
        }
    }

    void SetFilter(string value)
    {
        if (selectingRoom) return;
        filter = value;
        RefreshList();
    }

    void RefreshList()
    {
        HideJoinPassword();
        foreach (var card in visibleCards)
        {
            if (card == null) continue;
            card.SetActive(false);
            Destroy(card);
        }
        visibleCards.Clear();
        if (loadingRooms)
        {
            listStatusText.text = "방 목록 불러오는 중...";
            return;
        }
        if (!serverReady)
        {
            listStatusText.text = listError;
            return;
        }
        listStatusText.text = "";
        string keyword = searchInput.text.Trim();
        string currentUid = FirebaseManager.CurrentUserId;
        foreach (RoomRecord room in rooms)
        {
            string category = CategoryLabel(room.CategoryId);
            string map = MapLabel(room.MapId);
            if (filter != "전체" && category != filter) continue;
            if (room.Title.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) < 0) continue;
            Button card = Instantiate(roomCardTemplate, roomContent);
            card.name = "RoomCard_" + room.Id;
            foreach (var label in card.GetComponentsInChildren<TMP_Text>(true))
            {
                if (label.name == "RoomTitle") label.text = room.Title;
                if (label.name == "RoomInfo")
                    label.text = $"{category} · {map} · {room.CurrentMembers}/{room.MaxMembers}명 · {(room.IsPrivate ? "비공개" : "공개")}";
            }
            // STEP 4: RoomCardTemplate 하위 LockIcon에만 적용합니다.
            foreach (var img in card.GetComponentsInChildren<Image>(true))
                if (img.name == "LockIcon")
                {
                    img.raycastTarget = false;
                    img.gameObject.SetActive(room.IsPrivate);
                }
            Sprite photo = room.MapId == "school" ? schoolImage
                         : room.MapId == "library" ? libraryImage : cafeImage;
            if (photo != null)
                foreach (var img in card.GetComponentsInChildren<Image>(true))
                    if (img.name == "Thumbnail") img.sprite = photo;
            // 방 카드의 자식 Button만 사용합니다. 방장에게만 표시합니다.
            foreach (var child in card.GetComponentsInChildren<Button>(true))
            {
                if (child == card || child.name != "DeleteButton") continue;
                bool isOwner = !string.IsNullOrEmpty(currentUid) && room.IsOwner(currentUid);
                child.gameObject.SetActive(isOwner && DeleteUIReady);
                if (isOwner && DeleteUIReady)
                    child.onClick.AddListener(() => RequestDeleteRoom(room));
            }
            card.onClick.AddListener(() => SelectRoom(room));
            card.interactable = !enteringRoom && !creatingRoom && !selectingRoom;
            card.gameObject.SetActive(true);
            visibleCards.Add(card.gameObject);
        }
        if (visibleCards.Count == 0)
            listStatusText.text = "조건에 맞는 스터디룸이 없어요.";
    }

    void RequestDeleteRoom(RoomRecord room)
    {
        if (!serverReady || loadingRooms || creatingRoom || enteringRoom || selectingRoom
            || !DeleteUIReady || room == null) return;
        string uid = FirebaseManager.CurrentUserId;
        if (string.IsNullOrEmpty(uid) || !room.IsOwner(uid))
        {
            listStatusText.text = "방장만 방을 삭제할 수 있어요.";
            return;
        }
        HideJoinPassword();
        pendingDeleteRoom = room;
        // 기존 선택 잠금을 재사용하여 팝업 중 다른 방 선택/검색/생성을 막습니다.
        selectingRoom = true;
        deleteConfirmText.text = $"[{room.Title}] 방을 삭제할까요?\n참여자가 없는 방만 삭제할 수 있어요.";
        deleteConfirmPanel.transform.SetAsLastSibling();
        deleteConfirmPanel.SetActive(true);
        UpdateControls();
    }

    void ClearDeletePrompt()
    {
        pendingDeleteRoom = null;
        deletingRoom = false;
        selectingRoom = false;
        if (deleteConfirmPanel != null) deleteConfirmPanel.SetActive(false);
        UpdateControls();
    }

    void CancelDeleteRoom()
    {
        if (deletingRoom || pendingDeleteRoom == null) return;
        ClearDeletePrompt();
    }

    async void ConfirmDeleteRoom()
    {
        if (deletingRoom || pendingDeleteRoom == null || !DeleteUIReady) return;
        string roomId = pendingDeleteRoom.Id;
        deletingRoom = true;
        deleteConfirmText.text = "방 삭제 중...";
        UpdateControls();
        try
        {
            string uid = RoomFirestoreService.RequireUser();
            await RoomFirestoreService.CloseAsync(uid, roomId);
            if (this == null) return;
            rooms.RemoveAll(r => r.Id == roomId);
            Debug.Log("[RoomDelete] 방 삭제 완료: " + roomId);
            ClearDeletePrompt();
            // 서버에서 최신 활성 방 목록을 다시 조회합니다.
            ReloadRooms();
        }
        catch (Exception e)
        {
            if (this == null) return;
            Debug.LogWarning("[RoomDelete] 방 삭제 실패: " + e);
            ClearDeletePrompt();
            listStatusText.text = "방 삭제 실패: " + e.Message;
        }
    }

    async void SelectRoom(RoomRecord selectedRoom)
    {
        if (!serverReady || enteringRoom || creatingRoom || selectingRoom || loadingRooms) return;
        HideJoinPassword();
        selectingRoom = true;
        UpdateControls();
        try
        {
            string uid = RoomFirestoreService.RequireUser();
            RoomRecord room = await RoomFirestoreService.GetActiveAsync(uid, selectedRoom.Id);
            if (this == null) return;
            if (room.IsFull && !room.MemberUids.Contains(uid))
            {
                listStatusText.text = "이미 인원이 가득 찬 방이에요.";
                return;
            }
            if (room.IsPrivate && room.OwnerUid != uid)
            {
                if (joinPasswordInput == null || joinPasswordConfirmButton == null)
                {
                    listStatusText.text = "비밀번호 입력창과 확인 버튼을 Inspector에 연결해 주세요.";
                    return;
                }
                pendingPrivateRoom = room;
                joinPasswordInput.gameObject.SetActive(true);
                joinPasswordConfirmButton.gameObject.SetActive(true);
                listStatusText.text = $"[{room.Title}] 입장 비밀번호를 입력해 주세요.";
                return;
            }
            string map = MapLabel(room.MapId);
            if (!CanEnterMap(map, GetMapSceneName(map), listStatusText)) return;
            ShowAvatar(room, uid);
        }
        catch (Exception e)
        {
            if (this == null) return;
            listStatusText.text = "방 선택 실패: " + e.Message;
            Debug.LogError("[Firestore] " + e);
        }
        finally
        {
            selectingRoom = false;
            if (this != null) UpdateControls();
        }
    }

    void HideJoinPassword()
    {
        pendingPrivateRoom = null;
        if (joinPasswordInput != null)
        {
            joinPasswordInput.SetTextWithoutNotify("");
            joinPasswordInput.gameObject.SetActive(false);
        }
        if (joinPasswordConfirmButton != null)
            joinPasswordConfirmButton.gameObject.SetActive(false);
    }

    async void ConfirmPrivatePassword()
    {
        if (!serverReady || loadingRooms || creatingRoom || enteringRoom || selectingRoom
            || pendingPrivateRoom == null || joinPasswordInput == null) return;
        string password = joinPasswordInput.text;
        if (string.IsNullOrWhiteSpace(password) ||
            password.Length < RoomFirestoreService.MinRoomPasswordLength ||
            password.Length > RoomFirestoreService.MaxRoomPasswordLength)
        {
            listStatusText.text = "입장 비밀번호는 4~64자로 입력해 주세요.";
            return;
        }
        string roomId = pendingPrivateRoom.Id;
        selectingRoom = true;
        UpdateControls();
        listStatusText.text = "비밀번호 확인 중...";
        try
        {
            string uid = RoomFirestoreService.RequireUser();
            bool approved = await RoomFirestoreService.VerifyPrivatePasswordAsync(uid, roomId, password);
            if (this == null) return;
            if (approved)
            {
                RoomRecord room = await RoomFirestoreService.GetActiveAsync(uid, roomId);
                if (this == null) return;
                if (room.IsFull && !room.MemberUids.Contains(uid))
                {
                    HideJoinPassword();
                    listStatusText.text = "이미 인원이 가득 찬 방이에요.";
                    return;
                }
                string map = MapLabel(room.MapId);
                if (!CanEnterMap(map, GetMapSceneName(map), listStatusText))
                {
                    HideJoinPassword();
                    return;
                }
                HideJoinPassword();
                Debug.Log("[PRIVATE STEP 6] 비공개 방 승인 완료: " + roomId);
                ShowAvatar(room, uid);
            }
            else
            {
                joinPasswordInput.SetTextWithoutNotify("");
                listStatusText.text = "비밀번호가 일치하지 않거나 방 상태가 변경됐어요. 10초 후 다시 시도해 주세요.";
            }
        }
        catch (Exception e)
        {
            if (this == null) return;
            joinPasswordInput.SetTextWithoutNotify("");
            listStatusText.text = "비밀번호 확인 실패: " + e.Message;
        }
        finally
        {
            selectingRoom = false;
            if (this != null) UpdateControls();
        }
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

    void ShowAvatar(RoomRecord room, string uid)
    {
        if (avatarSelectPanel == null)
            throw new InvalidOperationException("아바타 선택 프리팹이 연결되지 않았습니다.");
        RoomSelectionContext.Select(room, uid);
        avatarSelectPanel.Configure(
            () => EnterRoomAsync(room.Id, uid),
            () =>
            {
                RoomSelectionContext.Clear();
                Show(roomListPanel);
            });
        avatarSelectPanel.transform.SetAsLastSibling();
        Show(avatarSelectPanel.gameObject);
    }

    // Client는 서버가 로드한 씬과 Player가 동기화될 때까지 기다립니다.
    private static async Task WaitForClientAsync(NetworkManager nm, string sceneName)
    {
        float deadline = Time.realtimeSinceStartup + 120f;
        while (true)
        {
            if (nm == null || !nm.IsListening || nm.ShutdownInProgress)
                throw new InvalidOperationException("Host와 연결되지 않았거나 연결이 종료됐어요.");
            if (nm.IsConnectedClient && SceneManager.GetActiveScene().name == sceneName &&
                nm.LocalClient != null && nm.LocalClient.PlayerObject != null &&
                nm.LocalClient.PlayerObject.IsSpawned)
                return;
            if (Time.realtimeSinceStartup >= deadline)
                throw new TimeoutException("Client 접속 또는 맵 동기화 시간이 초과됐어요.");
            await Task.Yield();
        }
    }

    // STEP 6-3: Firestore roomId마다 독립된 Relay allocation을 연결합니다.
    async void EnterRoomAsync(string roomId, string uid)
    {
        if (enteringRoom || StudyRoomHostTestSession.IsBusy) return;
        enteringRoom = true;
        StudyRoomHostTestSession.IsBusy = true;
        UpdateControls();
        string lobbyScene = SceneManager.GetActiveScene().name;
        bool joined = false;
        bool startAttempted = false;
        bool completed = false;
        NetworkManager nm = null;
        string error = "";
        try
        {
            RoomFirestoreService.RequireUser(uid);
            if (StudyRoomHostTestSession.HasMembership)
                throw new InvalidOperationException("이전 방 참여 정보부터 정리해 주세요.");

            RoomRecord room = await RoomFirestoreService.GetActiveAsync(uid, roomId);
            if (this == null) return;
            bool isHost = room.OwnerUid == uid;
            if (isHost && room.MemberUids.Exists(x => x != uid))
                throw new InvalidOperationException("이전 세션의 참여자가 남아 있어요. 빈 방에서 Host를 시작해 주세요.");
            if (room.IsFull && !room.MemberUids.Contains(uid))
                throw new InvalidOperationException("방이 가득 찼어요.");

            string sceneName = GetMapSceneName(MapLabel(room.MapId));
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
                throw new InvalidOperationException("Scene List에서 맵 이름을 확인해 주세요: " + sceneName);
            NetworkObject prefabToSpawn = playerPrefab;
            if (prefabToSpawn == null)
                throw new InvalidOperationException("Player Prefab 연결 누락");
            if (NetworkManager.Singleton != null &&
                (NetworkManager.Singleton.IsListening || NetworkManager.Singleton.ShutdownInProgress))
                throw new InvalidOperationException("기존 네트워크가 실행 중입니다. 자동 Host 시작 컴포넌트를 확인해 주세요.");

            int avatarIndex = PlayerPrefs.GetInt(AvatarSelectManager.AVATAR_KEY, -1);
            if (avatarIndex < 0 || avatarIndex >= 4)
                throw new InvalidOperationException("아바타 선택 정보가 올바르지 않습니다.");

            await RoomFirestoreService.JoinRoomAsync(uid, roomId, avatarIndex);
            joined = true;
            StudyRoomHostTestSession.Track(uid, roomId);
            RoomRecord after = await RoomFirestoreService.GetActiveAsync(uid, roomId);
            if (this == null) throw new InvalidOperationException("방 목록 씬이 변경되었습니다.");
            if (!after.MemberUids.Contains(uid))
                throw new InvalidOperationException("참여 정보가 변경되었어요.");

            RoomSelectionContext.Select(after, uid);
            ActiveRoomContext.SetRoom(after.Title, CategoryLabel(after.CategoryId),
                MapLabel(after.MapId), after.CurrentMembers, after.MaxMembers,
                after.IsPrivate, after.TextChat, after.VoiceChat);
            RoomHeadcountDisplay.SetRoomInfo(after.Title, after.CurrentMembers, after.MaxMembers);
            Debug.Log($"[STEP 6-3] DB 입장 확인: {after.CurrentMembers}/{after.MaxMembers}명, avatar_{avatarIndex}");

            EnsureNetworkManager();
            nm = NetworkManager.Singleton;
            if (nm == null || nm.IsListening || nm.ShutdownInProgress)
                throw new InvalidOperationException("NetworkManager 준비 실패 또는 기존 세션 실행 중");
            if (!nm.NetworkConfig.EnableSceneManagement)
                throw new InvalidOperationException("Enable Scene Management를 켜 주세요.");
            if (nm.NetworkConfig.PlayerPrefab != prefabToSpawn.gameObject)
                throw new InvalidOperationException("Default Player Prefab을 동일한 Player로 설정해 주세요.");
            var transport = nm.NetworkConfig.NetworkTransport as UnityTransport;
            if (transport == null)
                throw new InvalidOperationException("Unity Transport 연결을 확인해 주세요.");

            if (isHost)
            {
                string joinCode = await RoomRelayService.PrepareHostAsync(uid, after.MaxMembers, transport);
                if (this == null) throw new InvalidOperationException("방 목록 씬이 변경되었습니다.");
                StudyRoomHostTestSession.RestoreHiddenObjects();
                startAttempted = true;
                if (!nm.StartHost()) throw new InvalidOperationException("Relay Host 시작 실패");
                nm.SceneManager.SetClientSynchronizationMode(LoadSceneMode.Single);
                Debug.Log("[STEP 6-3] Relay Host 시작 성공");
                EnsureChatRelaySpawned();
                await LoadMapAndEnsurePlayerAsync(nm, sceneName, prefabToSpawn);
                RoomFirestoreService.RequireUser(uid);
                // 맵이 준비되기 전에는 Relay 접속 코드를 게시하지 않습니다.
                string sessionId = Guid.NewGuid().ToString("N");
                StudyRoomHostTestSession.SetHostSession(sessionId);
                await RoomRelayService.PublishAsync(uid, roomId, joinCode, sessionId);
                if (nm == null || !nm.IsListening || nm.ShutdownInProgress)
                    throw new InvalidOperationException("Host 연결이 종료됐어요.");
                Debug.Log("[STEP 6-3] 방 연결 정보 게시 완료");
            }
            else
            {
                await RoomRelayService.PrepareClientAsync(uid, roomId, after.OwnerUid, transport);
                if (this == null) throw new InvalidOperationException("방 목록 씬이 변경되었습니다.");
                StudyRoomHostTestSession.RestoreHiddenObjects();
                startAttempted = true;
                if (!nm.StartClient()) throw new InvalidOperationException("Relay Client 시작 실패");
                Debug.Log("[STEP 6-3] Relay Client 연결 요청");
                // Client가 별도로 LoadScene/Spawn을 호출하지 않습니다.
                await WaitForClientAsync(nm, sceneName);
                Debug.Log("[STEP 6-3] Client 맵 및 Player 동기화 완료");
            }
            RoomFirestoreService.RequireUser(uid);
            StudyRoomHostTestSession.WatchConnection(nm, lobbyScene);
            StudyRoomHostTestSession.WatchMemberCount(roomId);
            completed = true;
            Debug.Log("[STEP 6-3] 맵 입장 성공: " + sceneName + " / roomId=" + roomId);
        }
        catch (Exception e)
        {
            error = "방 입장 실패: " + e.Message;
            Debug.LogError("[STEP 6-3] " + e);
        }
        finally
        {
            if (!completed)
            {
                StudyRoomHostTestSession.StopWatching();
                if (startAttempted && nm != null)
                {
                    try { await StudyRoomHostTestSession.StopNetworkAsync(nm); }
                    catch (Exception e) { Debug.LogError("[STEP 6-3] 네트워크 정리 실패: " + e); }
                }
                if (startAttempted)
                    StudyRoomHostTestSession.HideRoomUI();
                if (joined)
                {
                    try
                    {
                        await StudyRoomHostTestSession.RemoveHostSessionAsync();
                        await RoomFirestoreService.LeaveRoomAsync(uid, roomId);
                        StudyRoomHostTestSession.ClearMembership();
                        Debug.Log("[STEP 6-3] 실패 후 DB 참여 정보 정리 완료");
                    }
                    catch (Exception e)
                    {
                        Debug.LogError("[STEP 6-3] DB 정리 실패: " + e);
                        error += " / DB 참여 정보 확인 필요";
                    }
                }
                ActiveRoomContext.Clear();
                RoomSelectionContext.Clear();
            }
            enteringRoom = false;
            StudyRoomHostTestSession.IsBusy = false;
            if (!completed && Application.isPlaying)
            {
                if (this != null && SceneManager.GetActiveScene().name == lobbyScene)
                {
                    Show(roomListPanel);
                    UpdateControls();
                    listStatusText.text = error;
                }
                else if (Application.CanStreamedLevelBeLoaded(lobbyScene))
                {
                    SceneManager.LoadSceneAsync(lobbyScene, LoadSceneMode.Single);
                }
            }
        }
    }
}

// 기존 RoomOptionButtonHandler에서 참조하는 클래스명 유지.
public static class StudyRoomHostTestSession
{
    private static string uid;
    private static string roomId;
    private static string hostSessionId;
    private static NetworkManager watchedManager;
    private static ulong localClientId;
    private static string lobbySceneName;
    private static ListenerRegistration memberListener;
    private static readonly List<GameObject> hiddenObjects = new List<GameObject>();
    public static bool IsBusy { get; set; }
    public static bool HasMembership => !string.IsNullOrEmpty(roomId);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        StopWatching();
        ClearMembership();
        IsBusy = false;
        hiddenObjects.Clear();
    }

    public static void Track(string userId, string id)
    {
        uid = userId;
        roomId = id;
        hostSessionId = null;
    }

    public static bool Matches(string userId, string id) => uid == userId && roomId == id;
    public static void SetHostSession(string id) => hostSessionId = id;

    public static async Task RemoveHostSessionAsync()
    {
        if (string.IsNullOrEmpty(hostSessionId)) return;
        await RoomRelayService.RemoveSessionAsync(uid, roomId, hostSessionId);
        hostSessionId = null;
    }

    public static void ClearMembership()
    {
        uid = null;
        roomId = null;
        hostSessionId = null;
    }

    public static void RestoreHiddenObjects()
    {
        hiddenObjects.RemoveAll(obj => obj == null);
        foreach (var obj in hiddenObjects) obj.SetActive(true);
    }

    public static void HideRestoredObjects()
    {
        hiddenObjects.RemoveAll(obj => obj == null);
        foreach (var obj in hiddenObjects) obj.SetActive(false);
    }

    public static void HideRoomUI(GameObject[] objectsToHide = null)
    {
        if (objectsToHide == null)
        {
            var handler = UnityEngine.Object.FindFirstObjectByType<RoomOptionButtonHandler>(FindObjectsInactive.Include);
            if (handler != null) objectsToHide = handler.LobbyHiddenObjects;
        }
        if (objectsToHide == null) { HideRestoredObjects(); return; }
        hiddenObjects.Clear();
        foreach (var obj in objectsToHide)
        {
            if (obj == null || !obj.activeSelf) continue;
            hiddenObjects.Add(obj);
            obj.SetActive(false);
        }
    }

    public static void WatchConnection(NetworkManager nm, string lobbyScene)
    {
        StopWatching();
        watchedManager = nm;
        localClientId = nm.LocalClientId;
        lobbySceneName = lobbyScene;
        nm.OnClientDisconnectCallback += OnDisconnected;
    }

    public static void WatchMemberCount(string id)
    {
        memberListener?.Stop();
        memberListener = FirebaseManager.Firestore.Collection("rooms").Document(id)
            .Listen(snapshot =>
            {
                if (!HasMembership || roomId != id || !snapshot.Exists ||
                    snapshot.Metadata.HasPendingWrites) return;
                try
                {
                    var room = RoomRecord.FromSnapshot(snapshot);
                    RoomHeadcountDisplay.SetRoomInfo(room.Title, room.CurrentMembers, room.MaxMembers);
                    if (ActiveRoomContext.CurrentRoom != null)
                        ActiveRoomContext.CurrentRoom.currentCount = room.CurrentMembers;
                }
                catch (Exception e) { Debug.LogWarning("[STEP 6-3] 인원 UI 갱신 실패: " + e.Message); }
            });
    }

    public static void StopWatching()
    {
        if (watchedManager != null)
            watchedManager.OnClientDisconnectCallback -= OnDisconnected;
        watchedManager = null;
        memberListener?.Stop();
        memberListener = null;
    }

    private static async void OnDisconnected(ulong clientId)
    {
        // Host에서 다른 Client가 나갔을 때는 Host를 종료하지 않습니다.
        if (clientId != localClientId || IsBusy || !HasMembership || !Application.isPlaying) return;
        Debug.LogWarning("[STEP 6-3] 내 네트워크 연결 종료. 방 참여 정보를 정리합니다.");
        await Task.Yield();
        if (!Application.isPlaying || IsBusy || !HasMembership) return;
        await LeaveAndLoadAsync(lobbySceneName);
    }

    public static async Task StopNetworkAsync(NetworkManager nm)
    {
        if (nm == null) return;
        if (nm.IsListening && !nm.ShutdownInProgress) nm.Shutdown();
        float deadline = Time.realtimeSinceStartup + 10f;
        while (nm != null && (nm.IsListening || nm.ShutdownInProgress))
        {
            if (Time.realtimeSinceStartup >= deadline)
                throw new InvalidOperationException("NetworkManager 종료 확인 실패");
            await Task.Yield();
        }
    }

    public static async Task LeaveAndLoadAsync(string lobbyScene, GameObject[] objectsToHide = null)
    {
        if (IsBusy || !HasMembership) return;
        if (!Application.CanStreamedLevelBeLoaded(lobbyScene))
        {
            Debug.LogError("[STEP 6-3] 방 목록 Scene List 확인: " + lobbyScene);
            return;
        }
        IsBusy = true;
        try
        {
            // Host만 자신이 게시한 연결 정보를 삭제. Client는 자신의 참여 정보만 삭제.
            await RemoveHostSessionAsync();
            await RoomFirestoreService.LeaveRoomAsync(uid, roomId);
            StopWatching();
            await StopNetworkAsync(NetworkManager.Singleton);
            HideRoomUI(objectsToHide);
            ClearMembership();
            RoomSelectionContext.Clear();
            ActiveRoomContext.Clear();
            Debug.Log("[STEP 6-3] 정상 퇴장 및 DB 정리 완료");
            SceneManager.LoadSceneAsync(lobbyScene, LoadSceneMode.Single);
        }
        catch (Exception e)
        {
            Debug.LogError("[STEP 6-3] 퇴장 실패: " + e);
        }
        finally { IsBusy = false; }
    }
}
