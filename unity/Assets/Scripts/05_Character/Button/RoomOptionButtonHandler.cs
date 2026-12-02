using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class RoomOptionButtonHandler : MonoBehaviour
{
    [Tooltip("방 리스트 패널(RoomUIController)이 있는 씬 이름")]
    [SerializeField] private string roomListSceneName = "RoomManagementTest";

    [Tooltip("룸 선택창으로 이동할 때 숨길 KeepRout 내 UI/카메라 오브젝트 (Canvas, Main Camera 등)")]
    [SerializeField] private GameObject[] objectsToHideInLobby;

    // 연결이 끊겼을 때도 기존 KeepRout UI/카메라를 정리할 수 있게 노출.
    public GameObject[] LobbyHiddenObjects => objectsToHideInLobby;

    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
        button.onClick.AddListener(OnClickRoomOption);
    }

    private async void OnClickRoomOption()
    {
        if (StudyRoomHostTestSession.IsBusy) return;
        if (StudyRoomHostTestSession.HasMembership)
        {
            await StudyRoomHostTestSession.LeaveAndLoadAsync(
                roomListSceneName, objectsToHideInLobby);
            return;
        }

        // 같은 씬에 이미 RoomUIController가 있으면 바로 패널 열기
        RoomUIController roomUI = FindFirstObjectByType<RoomUIController>(FindObjectsInactive.Include);
        if (roomUI != null)
        {
            roomUI.OpenRoomList();
            return;
        }

        if (string.IsNullOrEmpty(roomListSceneName) || !Application.CanStreamedLevelBeLoaded(roomListSceneName))
        {
            Debug.LogError($"RoomOptionButtonHandler: '{roomListSceneName}' 씬을 열 수 없습니다. Build Settings의 Scene List를 확인하세요.");
            return;
        }

        StartCoroutine(ReturnToRoomListRoutine());
    }

    private IEnumerator ReturnToRoomListRoutine()
    {
        // 룸 선택창 UI와 겹치지 않도록 KeepRout의 HUD Canvas / Main Camera 비활성화
        SetObjectsActive(false);

        AsyncOperation op = SceneManager.LoadSceneAsync(roomListSceneName);
        if (op == null)
        {
            SetObjectsActive(true);
            yield break;
        }

        while (!op.isDone)
        {
            yield return null;
        }

        RoomUIController roomUI = FindFirstObjectByType<RoomUIController>(FindObjectsInactive.Include);
        if (roomUI != null)
        {
            roomUI.OpenRoomList();
        }
    }

    public void SetObjectsActive(bool active)
    {
        if (objectsToHideInLobby == null) return;
        for (int i = 0; i < objectsToHideInLobby.Length; i++)
        {
            if (objectsToHideInLobby[i] != null)
            {
                objectsToHideInLobby[i].SetActive(active);
            }
        }
    }
}