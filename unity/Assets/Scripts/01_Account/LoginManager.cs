
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Firebase;
using Firebase.Auth;
using TMPro;

public class LoginManager : MonoBehaviour
{
    [Header("로그인 입력창")]
    [SerializeField] private TMP_InputField emailInput;
    [SerializeField] private TMP_InputField passwordInput;

    [Header("안내 메시지")]
    [SerializeField] private TMP_Text messageText;

    [Header("이동할 씬")]
    [SerializeField] private string homeSceneName = "Home";

    private bool isLoggingIn = false;

    public async void Login()
    {
        if (isLoggingIn)
            return;

        string email = emailInput.text.Trim();
        string password = passwordInput.text;

        if (string.IsNullOrEmpty(email) ||
            string.IsNullOrEmpty(password))
        {
            ShowMessage("이메일과 비밀번호를 입력해주세요.");
            return;
        }

        isLoggingIn = true;

        try
        {
            ShowMessage("로그인 중...");
            Debug.Log("[로그인 시도] " + email);

            // AuthManager를 이용하여 로그인
            FirebaseUser user =
                await AuthManager.SignInAsync(email, password);

            Debug.Log("[인증 성공] " + user.UserId);

            // Firestore에서 닉네임 조회
            string nickname =
                await AuthManager.GetNicknameAsync(user.UserId);

            Debug.Log("[로그인 성공] 닉네임: " + nickname);

            // 홈 화면으로 이동
            if (Application.CanStreamedLevelBeLoaded(homeSceneName))
            {
                SceneManager.LoadScene(homeSceneName);
            }
            else
            {
                ShowMessage("홈 화면이 등록되지 않았습니다.");
                Debug.LogError("Scene 등록 필요: " + homeSceneName);
            }
        }
        catch (AuthManager.ProfileMissingException)
        {
            AuthManager.SignOut();
            ShowMessage("사용자 정보가 존재하지 않습니다.");
            Debug.LogError("[닉네임 조회 실패]");
        }
        catch (FirebaseException e)
        {
            Debug.LogError("[Firebase 오류] " + e.Message);
            Debug.LogError("[오류 코드] " + e.ErrorCode);

            ShowMessage("로그인 또는 사용자 정보 조회에 실패했습니다.");
        }
        catch (Exception e)
        {
            Debug.LogError("[오류] " + e);
            ShowMessage("오류가 발생했습니다.");
        }
        finally
        {
            isLoggingIn = false;
        }
    }

    private void ShowMessage(string message)
    {
        if (messageText != null)
            messageText.text = message;
    }
}
