using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using System;
using Firebase;
using Firebase.Auth;

public class AccountManager : MonoBehaviour
{
    [Header("Panel References")]
    public GameObject loginPanel;
    public GameObject signUpPanel;

    [Header("SignUp Input Fields")]
    public TMP_InputField nicknameInput;
    public TMP_InputField emailInput;
    public TMP_InputField passwordInput;
    public TMP_InputField passwordConfirmInput;

    [Header("Agree Tag UI")]
    public Button agreeTagButton;
    public Image agreeTagImage;       // AgreeTag 버튼의 배경 Image Component
    public TextMeshProUGUI agreeTagText; // AgreeTag 버튼 내부 Text Component
    private bool isAgreed = false;
    private bool isSigningUp = false;

    // 색상 세팅 (동의 전 / 동의 후)
    private Color unagreedBgColor = new Color(0.91f, 0.95f, 0.92f);   // 연한 민트
    private Color agreedBgColor = new Color(0.27f, 0.45f, 0.32f);     // 진한 녹색
    private Color unagreedTextColor = new Color(0.18f, 0.42f, 0.28f); // 진한 녹색 글자
    private Color agreedTextColor = Color.white;                       // 흰색 글자

    private EventSystem eventSystem;

    private void Start()
    {
        eventSystem = EventSystem.current;
        ShowLoginPanel();
        UpdateAgreeTagUI();
    }

    private void Update()
    {
        // 회원가입 화면이 활성화되어 있을 때 Tab 키 입력 처리
        if (Input.GetKeyDown(KeyCode.Tab) && signUpPanel != null && signUpPanel.activeSelf)
        {
            HandleTabKey();
        }
    }

    // Tab 키를 이용한 입력창 포커스 순차 이동
    private void HandleTabKey()
    {
        if (eventSystem == null) eventSystem = EventSystem.current;
        if (eventSystem == null) return;

        GameObject current = eventSystem.currentSelectedGameObject;
        TMP_InputField[] fields = new TMP_InputField[] { nicknameInput, emailInput, passwordInput, passwordConfirmInput };

        int currentIndex = -1;

        if (current != null)
        {
            TMP_InputField currentInput = current.GetComponent<TMP_InputField>();
            if (currentInput != null)
            {
                for (int i = 0; i < fields.Length; i++)
                {
                    if (fields[i] == currentInput)
                    {
                        currentIndex = i;
                        break;
                    }
                }
            }
        }

        // 포커스가 없거나(Scale 영역 등으로 튄 경우) 마지막 필드이면 첫 번째 필드(닉네임)로 지정
        int nextIndex = (currentIndex == -1) ? 0 : (currentIndex + 1) % fields.Length;

        if (fields[nextIndex] != null)
        {
            fields[nextIndex].Select();
            fields[nextIndex].ActivateInputField(); // 텍스트 입력 커서 강제 활성화
        }
    }

    // 1. 로그인 화면 띄우기
    public void ShowLoginPanel()
    {
        if (loginPanel != null) loginPanel.SetActive(true);
        if (signUpPanel != null) signUpPanel.SetActive(false);
    }

    // 2. 회원가입 화면 띄우기
    public void ShowSignUpPanel()
    {
        if (loginPanel != null) loginPanel.SetActive(false);
        if (signUpPanel != null) signUpPanel.SetActive(true);
        ResetSignUpFields();
    }

    // 3. 이용약관 동의 버튼 클릭 토글
    public void OnClickAgreeTag()
    {
        isAgreed = !isAgreed; // 토글 (켜기/끄기)
        UpdateAgreeTagUI();
    }

    private void UpdateAgreeTagUI()
    {
        if (agreeTagImage != null)
        {
            agreeTagImage.color = isAgreed ? agreedBgColor : unagreedBgColor;
        }
        if (agreeTagText != null)
        {
            agreeTagText.color = isAgreed ? agreedTextColor : unagreedTextColor;
            agreeTagText.text = isAgreed ? "✓ 동의함" : "✓ 동의";
        }
    }

    // 4. 가입하기 버튼 클릭 시 처리

    public async void OnClickSignUpSubmit()
    {
        // 회원가입 중복 실행 방지
        if (isSigningUp)
            return;

        // 이용약관 동의 확인
        if (!isAgreed)
        {
            Debug.LogWarning("[경고] 이용약관에 동의해야 회원가입이 가능합니다.");
            return;
        }

        string nickname = nicknameInput.text.Trim();
        string email = emailInput.text.Trim();
        string password = passwordInput.text;
        string passwordConfirm = passwordConfirmInput.text;

        // 입력값 확인
        if (string.IsNullOrEmpty(nickname) ||
            string.IsNullOrEmpty(email) ||
            string.IsNullOrEmpty(password) ||
            string.IsNullOrEmpty(passwordConfirm))
        {
            Debug.LogWarning("[경고] 모든 항목을 입력해 주세요.");
            return;
        }

        // 비밀번호 길이 확인
        if (password.Length < 6)
        {
            Debug.LogWarning("[경고] 비밀번호는 6자리 이상이어야 합니다.");
            return;
        }

        // 비밀번호 일치 확인
        if (password != passwordConfirm)
        {
            Debug.LogWarning("[경고] 비밀번호가 일치하지 않습니다.");
            return;
        }

        isSigningUp = true;
        bool accountCreated = false;

        try
        {
            Debug.Log("[회원가입 요청 시작]");

            // 1. Firebase Authentication 계정 생성
            FirebaseUser user =
                await AuthManager.CreateAccountAsync(email, password);

            accountCreated = true;

            Debug.Log("[인증 계정 생성 성공]");
            Debug.Log("[UID] " + user.UserId);

            // 2. Firestore에 닉네임 저장
            await AuthManager.SaveNicknameAsync(
                user.UserId, nickname);

            Debug.Log("[Firestore 저장 성공]");

            // 3. 회원가입 후 로그아웃
            AuthManager.SignOut();

            // 4. 회원가입 성공
            Debug.Log($"[회원가입 성공] DB 저장 완료 - Nickname: {nickname}, Email: {email}");

            // 5. 입력창 초기화 및 로그인 화면 전환
            ResetSignUpFields();
            ShowLoginPanel();
        }
        catch (FirebaseException e)
        {
            Debug.LogError("[회원가입 실패] " + e.Message);
            Debug.LogError("[오류 코드] " + e.ErrorCode);
        }
        catch (Exception e)
        {
            Debug.LogError("[회원가입 오류] " + e);
        }
        finally
        {
            if (accountCreated && FirebaseManager.IsSignedIn)
            {
                AuthManager.SignOut();
            }

            isSigningUp = false;
        }
    }


    // 입력 필드 초기화
    private void ResetSignUpFields()
    {
        if (nicknameInput) nicknameInput.text = "";
        if (emailInput) emailInput.text = "";
        if (passwordInput) passwordInput.text = "";
        if (passwordConfirmInput) passwordConfirmInput.text = "";
        isAgreed = false;
        UpdateAgreeTagUI();
    }
}