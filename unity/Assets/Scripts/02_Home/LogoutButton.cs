using UnityEngine;
using UnityEngine.SceneManagement;

public class LogoutButton : MonoBehaviour
{
    public void Logout()
    {
        Debug.Log("[로그아웃 버튼 클릭]");

        if (FirebaseManager.IsSignedIn)
        {
            AuthManager.SignOut();
        }

        SceneManager.LoadScene("Test_AccountScene");
    }
}