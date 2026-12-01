using UnityEngine;
using UnityEngine.SceneManagement;

public class EnterStudyRoom : MonoBehaviour
{
    public void OpenRoomList()
    {
        SceneManager.LoadScene("RoomManagementTest");
    }
}