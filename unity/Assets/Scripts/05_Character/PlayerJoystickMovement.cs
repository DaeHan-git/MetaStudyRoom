using System;
using System.Threading.Tasks;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PlayerJoystickMovement : NetworkBehaviour
{
    public static PlayerJoystickMovement LocalInstance { get; private set; }

    [Header("Movement Settings")]
    public float moveSpeed = 5f;
    public float rotationSpeed = 10f;

    [Header("Joystick Reference")]
    public GameObject joystickObj;
    [HideInInspector] public Vector2 joystickInput;

    [Header("Camera Reference")]
    public Transform cameraTransform;
    public CameraFollow cameraFollow;

    [Header("Sit Timer UI")]
    public GameObject sitTimerTextObj;
    private TextMeshProUGUI sitTimerText;
    private float sittingTime = 0f;
    private StudyTimerService studyTimer;
    private bool timerReady;
    private bool timerLoading;
    private bool timerClosing;
    private AwayModeController subscribedAway;

    private async void InitializeStudyTimer()
    {
        if (!IsLocalControl || timerLoading || timerClosing || timerReady) return;
        string roomId = RoomSelectionContext.RoomId;
        if (string.IsNullOrEmpty(roomId)) return;
        timerLoading = true;
        try
        {
            studyTimer = StudyTimerService.GetOrCreate();
            await studyTimer.InitializeRoomAsync(roomId);
            if (timerClosing || !IsLocalControl)
            {
                await studyTimer.EndRoomAsync();
                return;
            }
            timerReady = true;
            UpdateTimerUI();
        }
        catch (Exception e)
        {
            Debug.LogError("[StudyTimer] 초기화 실패: " + e.Message);
        }
        finally { timerLoading = false; }
    }

    private void BindAwayTimer()
    {
        if (subscribedAway == awayModeController) return;
        if (subscribedAway != null)
            subscribedAway.OnAwayStateChanged -= HandleAwayChanged;
        subscribedAway = awayModeController;
        if (subscribedAway != null)
            subscribedAway.OnAwayStateChanged += HandleAwayChanged;
    }

    private void HandleAwayChanged(bool away)
    {
        if (!IsLocalControl || !isSitting || !timerReady || timerClosing) return;
        if (away) PauseTimer();
        else studyTimer.ResumeStudy();
        UpdateTimerUI();
    }

    private async void PauseTimer()
    {
        if (studyTimer == null || !timerReady) return;
        try { await studyTimer.PauseStudyAsync(); }
        catch (Exception e) { Debug.LogWarning("[StudyTimer] 저장 실패: " + e.Message); }
    }

    private async void CloseTimerOnDespawn()
    {
        timerClosing = true;
        timerReady = false;
        if (studyTimer == null || timerLoading) return;
        try { await studyTimer.EndRoomAsync(); }
        catch (Exception e) { Debug.LogWarning("[StudyTimer] 종료 저장 실패: " + e.Message); }
    }

    [Header("Away Mode Reference")]
    [Tooltip("자리비움(true)일 때 앉기 타이머를 일시정지하고, 공부중(false)일 때 재개합니다.")]
    public AwayModeController awayModeController;

    [Header("Sitting Action Buttons UI")]
    [Tooltip("앉아있을 때 화면에 표시할 UI들(TimerBG, StandUpBT, IsChangeBT 등)")]
    public List<GameObject> sitActionButtonObjs = new List<GameObject>();

    [Header("Hide On Sit UI")]
    [Tooltip("앉아있을 때 숨기고, 일어날 때 다시 표시할 UI 목록(Joystick_Walk_Jelly, RoomOptionBT, IsWhereTXT 등)")]
    public List<GameObject> hideOnSitUIObjs = new List<GameObject>();
    public float uiFadeDuration = 0.35f;

    private readonly Dictionary<GameObject, Coroutine> uiFadeCoroutines = new Dictionary<GameObject, Coroutine>();

    private CharacterController characterController;
    private Rigidbody rb;
    private Animator animator;
    private bool isUsingCharacterController;
    private bool isUsingRigidbody;

    private bool lastIsMoving = false;
    private bool isSitting = false;
    private bool componentsInitialized = false;

    public bool IsSitting => isSitting;
    public bool IsLocalControl => IsSpawned && IsOwner;

    void Awake()
    {
        InitializeComponents();
    }

    void Start()
    {
        if (IsLocalControl)
        {
            RefreshLocalBindings();
            ApplyInitialSitUIState();
        }
    }

    private void InitializeComponents()
    {
        characterController = GetComponent<CharacterController>();
        rb = GetComponent<Rigidbody>();
        animator = GetComponentInChildren<Animator>(true);

        isUsingCharacterController = (characterController != null);
        isUsingRigidbody = (rb != null);

        if (isUsingRigidbody)
        {
            rb.freezeRotation = true;
        }

        if (sitTimerTextObj != null)
        {
            sitTimerText = sitTimerTextObj.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        componentsInitialized = true;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        InitializeComponents();

        if (IsOwner)
        {
            LocalInstance = this;
            timerClosing = false;
            InitializeStudyTimer();
            RefreshLocalBindings();
            ApplyInitialSitUIState();

            SceneManager.sceneLoaded += OnSceneLoaded;
            MoveToSceneSpawnPoint();
            StartCoroutine(RebindAfterFrameRoutine());
        }
        else
        {
            if (joystickObj != null) joystickObj.SetActive(false);
            if (sitTimerTextObj != null) sitTimerTextObj.SetActive(false);

            for (int i = 0; i < sitActionButtonObjs.Count; i++)
            {
                if (sitActionButtonObjs[i] != null)
                {
                    sitActionButtonObjs[i].SetActive(false);
                }
            }
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsOwner)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (subscribedAway != null)
                subscribedAway.OnAwayStateChanged -= HandleAwayChanged;
            subscribedAway = null;
            CloseTimerOnDespawn();
            if (LocalInstance == this)
            {
                LocalInstance = null;
            }
        }

        base.OnNetworkDespawn();
    }

    private IEnumerator RebindAfterFrameRoutine()
    {
        yield return null;
        if (!IsLocalControl) yield break;

        InitializeComponents();
        RefreshLocalBindings();
        ApplyInitialSitUIState();
    }

    private void RefreshLocalBindings()
    {
        if (!IsLocalControl) return;

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>(true);
        }

        RefreshCameraReferences();
        AutoBindUIReferences();
    }

    private void ApplyInitialSitUIState()
    {
        if (!IsLocalControl) return;

        if (sitTimerTextObj != null)
        {
            SetUIImmediate(sitTimerTextObj, isSitting);
        }

        SetSitActionButtonsImmediate(isSitting);
        SetHideOnSitUIImmediate(!isSitting);

        if (joystickObj != null)
        {
            joystickObj.SetActive(!isSitting);
        }
    }

    public void RefreshCameraReferences()
    {
        if (!IsLocalControl) return;

        if (cameraFollow == null)
        {
            cameraFollow = FindFirstObjectByType<CameraFollow>(FindObjectsInactive.Include);
        }

        if (cameraFollow != null)
        {
            cameraFollow.SetTarget(transform);
            cameraTransform = cameraFollow.transform;
            return;
        }

        if (Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
            cameraFollow = cameraTransform.GetComponent<CameraFollow>();
            if (cameraFollow != null)
            {
                cameraFollow.SetTarget(transform);
            }
        }
    }

    private void AutoBindUIReferences()
    {
        if (!IsLocalControl) return;

        sitActionButtonObjs.RemoveAll(obj => obj == null);
        hideOnSitUIObjs.RemoveAll(obj => obj == null);

        if (awayModeController == null)
        {
            awayModeController = FindFirstObjectByType<AwayModeController>(FindObjectsInactive.Include);
        }

        BindAwayTimer();

        if (joystickObj == null)
        {
            joystickObj = FindGameObjectByNames("Joystick_Walk_Jelly", "Joystick", "VirtualJoystick", "JoystickArea");
            if (joystickObj == null)
            {
                var joystick = FindFirstObjectByType<VirtualJoystick>(FindObjectsInactive.Include);
                if (joystick != null)
                {
                    joystickObj = joystick.gameObject;
                }
            }
        }

        if (sitTimerTextObj == null)
        {
            sitTimerTextObj = FindGameObjectByNames("TimerBG", "SitTimerText", "SitTimer", "TimerText", "Timer");
        }

        if (sitTimerTextObj != null && sitTimerText == null)
        {
            sitTimerText = sitTimerTextObj.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        GameObject standUpBtnObj = FindGameObjectByNames("StandUpBT", "StandUpButton", "StandUpBt", "GetUpButton");
        GameObject isChangeBtnObj = FindGameObjectByNames("IsChangeBT", "ischangingbt", "IsChangingBt", "IsChangingButton");

        if (standUpBtnObj != null)
        {
            Button btn = standUpBtnObj.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveListener(StandUp);
                btn.onClick.AddListener(StandUp);
            }
        }

        AddUniqueObject(sitActionButtonObjs, sitTimerTextObj);
        AddUniqueObject(sitActionButtonObjs, standUpBtnObj);
        AddUniqueObject(sitActionButtonObjs, isChangeBtnObj);

        GameObject roomOptionBtnObj = FindGameObjectByNames("RoomOptionBT", "roomoptionbt", "RoomOptionBt", "RoomOptionButton");
        GameObject isWhereTxtObj = FindGameObjectByNames("IsWhereTXT", "iswherebt", "IsWhereBt", "IsWhereButton");

        AddUniqueObject(hideOnSitUIObjs, joystickObj);
        AddUniqueObject(hideOnSitUIObjs, roomOptionBtnObj);
        AddUniqueObject(hideOnSitUIObjs, isWhereTxtObj);
    }

    private void AddUniqueObject(List<GameObject> targetList, GameObject obj)
    {
        if (targetList == null || obj == null) return;
        if (!targetList.Contains(obj))
        {
            targetList.Add(obj);
        }
    }

    private GameObject FindGameObjectByNames(params string[] candidateNames)
    {
        if (candidateNames == null || candidateNames.Length == 0) return null;

        var allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
        foreach (string candidate in candidateNames)
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            string targetLower = candidate.Trim().ToLowerInvariant();

            foreach (var tr in allTransforms)
            {
                if (tr == null || !tr.gameObject.scene.IsValid()) continue;
                if (tr.name.Trim().ToLowerInvariant() == targetLower)
                {
                    return tr.gameObject;
                }
            }
        }

        return null;
    }

    void Update()
    {
        if (!IsLocalControl) return;

        if (cameraTransform == null || cameraFollow == null)
        {
            RefreshCameraReferences();
        }

        if (isSitting)
        {
            bool isAway = (awayModeController != null && awayModeController.IsAway);
            if (!isAway)
            {
                sittingTime += Time.deltaTime;
            }
            UpdateTimerUI();
            return;
        }

        Vector3 rawInput = new Vector3(joystickInput.x, 0f, joystickInput.y);
        bool isMoving = rawInput.magnitude > 0.1f;

        if (animator != null && isMoving != lastIsMoving)
        {
            animator.SetBool("IsMoving", isMoving);
            lastIsMoving = isMoving;
        }

        if (isMoving && cameraTransform != null)
        {
            Vector3 camForward = cameraTransform.forward;
            Vector3 camRight = cameraTransform.right;

            camForward.y = 0f;
            camRight.y = 0f;
            camForward.Normalize();
            camRight.Normalize();

            Vector3 moveDir = (camForward * rawInput.z + camRight * rawInput.x).normalized;

            Quaternion targetRotation = Quaternion.LookRotation(moveDir);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);

            if (!isUsingCharacterController && !isUsingRigidbody)
            {
                transform.Translate(moveDir * moveSpeed * Time.deltaTime, Space.World);
            }
        }
    }

    void UpdateTimerUI()
    {
        if (sitTimerText != null)
        {
            sitTimerText.text = timerReady && studyTimer != null
                ? studyTimer.FormattedTime : "--:--:--";
        }
    }

    void FixedUpdate()
    {
        if (!IsLocalControl) return;
        if (isSitting || cameraTransform == null) return;

        Vector3 rawInput = new Vector3(joystickInput.x, 0f, joystickInput.y);
        if (rawInput.magnitude > 0.1f)
        {
            Vector3 camForward = cameraTransform.forward;
            Vector3 camRight = cameraTransform.right;

            camForward.y = 0f;
            camRight.y = 0f;
            camForward.Normalize();
            camRight.Normalize();

            Vector3 moveDir = (camForward * rawInput.z + camRight * rawInput.x).normalized;

            if (isUsingRigidbody)
            {
                Vector3 targetVelocity = moveDir * moveSpeed;
                targetVelocity.y = rb.linearVelocity.y;
                rb.linearVelocity = targetVelocity;
            }
            else if (isUsingCharacterController)
            {
                Vector3 targetVelocity = moveDir * moveSpeed;
                if (!characterController.isGrounded)
                {
                    targetVelocity.y += Physics.gravity.y * Time.fixedDeltaTime;
                }
                characterController.Move(targetVelocity * Time.fixedDeltaTime);
            }
        }
        else
        {
            if (isUsingRigidbody)
            {
                rb.linearVelocity = new Vector3(0, rb.linearVelocity.y, 0);
            }
        }
    }

    public void SetJoystickInput(Vector2 input)
    {
        if (!IsLocalControl || isSitting) return;
        joystickInput = input;
    }

    public void SitOnChair(Transform chairSitPos)
    {
        if (!IsLocalControl) return;
        if (isSitting) return;
        if (chairSitPos == null) return;

        if (!componentsInitialized) InitializeComponents();
        AutoBindUIReferences();

        if (!timerReady || timerClosing)
        {
            InitializeStudyTimer();
            Debug.LogWarning("[StudyTimer] 학습 기록을 불러온 후 다시 착석해 주세요.");
            return;
        }

        isSitting = true;
        sittingTime = 0f;
        if (awayModeController != null)
            awayModeController.SetAwayState(false);
        studyTimer.StartStudy();
        joystickInput = Vector2.zero;

        UpdateTimerUI();

        if (joystickObj != null)
        {
            joystickObj.SetActive(false);
        }

        if (sitTimerTextObj != null)
        {
            StartFadeUI(sitTimerTextObj, true);
        }

        FadeSitActionButtons(true);
        FadeHideOnSitUI(false);

        if (rb != null)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = true;
        }

        if (characterController != null)
        {
            characterController.enabled = false;
        }

        transform.position = chairSitPos.position;
        transform.rotation = chairSitPos.rotation;

        if (animator != null)
        {
            animator.SetBool("IsSit", true);
            animator.SetBool("IsMoving", false);
            lastIsMoving = false;
        }

        if (cameraFollow == null)
        {
            RefreshCameraReferences();
        }

        if (cameraFollow != null)
        {
            cameraFollow.SetTarget(transform);
            cameraFollow.SetSittingState(true, chairSitPos);
        }
    }

    public void StandUp()
    {
        if (!IsLocalControl) return;
        if (!isSitting) return;

        if (!componentsInitialized) InitializeComponents();
        AutoBindUIReferences();

        float totalStudyDuration = sittingTime;
        isSitting = false;
        PauseTimer();
        joystickInput = Vector2.zero;

        if (joystickObj != null)
        {
            joystickObj.SetActive(true);
        }

        if (rb != null) rb.isKinematic = false;
        if (characterController != null) characterController.enabled = true;

        if (sitTimerTextObj != null)
        {
            StartFadeUI(sitTimerTextObj, false);
        }

        FadeSitActionButtons(false);
        FadeHideOnSitUI(true);

        if (animator != null)
        {
            animator.SetBool("IsSit", false);

            if (totalStudyDuration >= 30f)
            {
                animator.SetTrigger("LevelUp");
                Debug.Log($"실제 공부 시간 30초 이상 달성 후 기립! 누적 시간: {totalStudyDuration:F1}초 -> 레벨업 트리거 발동");
            }
        }

        if (cameraFollow == null)
        {
            RefreshCameraReferences();
        }

        if (cameraFollow != null)
        {
            cameraFollow.SetTarget(transform);
            cameraFollow.SetSittingState(false);
        }
    }

    private void SetSitActionButtonsImmediate(bool visible)
    {
        for (int i = 0; i < sitActionButtonObjs.Count; i++)
        {
            if (sitActionButtonObjs[i] != null)
            {
                SetUIImmediate(sitActionButtonObjs[i], visible);
            }
        }
    }

    private void FadeSitActionButtons(bool fadeIn)
    {
        for (int i = 0; i < sitActionButtonObjs.Count; i++)
        {
            if (sitActionButtonObjs[i] != null)
            {
                StartFadeUI(sitActionButtonObjs[i], fadeIn);
            }
        }
    }

    private void SetHideOnSitUIImmediate(bool visible)
    {
        for (int i = 0; i < hideOnSitUIObjs.Count; i++)
        {
            if (hideOnSitUIObjs[i] != null)
            {
                SetUIImmediate(hideOnSitUIObjs[i], visible);
            }
        }
    }

    private void FadeHideOnSitUI(bool fadeIn)
    {
        for (int i = 0; i < hideOnSitUIObjs.Count; i++)
        {
            if (hideOnSitUIObjs[i] != null)
            {
                StartFadeUI(hideOnSitUIObjs[i], fadeIn);
            }
        }
    }

    private void SetUIImmediate(GameObject obj, bool visible)
    {
        if (obj == null) return;

        CanvasGroup cg = obj.GetComponent<CanvasGroup>();
        if (cg == null) cg = obj.AddComponent<CanvasGroup>();

        cg.alpha = visible ? 1f : 0f;
        cg.blocksRaycasts = visible;
        obj.SetActive(visible);
    }

    private void StartFadeUI(GameObject obj, bool fadeIn)
    {
        if (obj == null) return;

        if (uiFadeCoroutines.TryGetValue(obj, out Coroutine running) && running != null)
        {
            StopCoroutine(running);
        }

        uiFadeCoroutines[obj] = StartCoroutine(FadeUICoroutine(obj, fadeIn));
    }

    private IEnumerator FadeUICoroutine(GameObject obj, bool fadeIn)
    {
        CanvasGroup cg = obj.GetComponent<CanvasGroup>();
        if (cg == null) cg = obj.AddComponent<CanvasGroup>();

        if (fadeIn)
        {
            if (!obj.activeSelf)
            {
                cg.alpha = 0f;
            }
            obj.SetActive(true);
        }

        float startAlpha = cg.alpha;
        float targetAlpha = fadeIn ? 1f : 0f;
        float elapsed = 0f;

        cg.blocksRaycasts = fadeIn;

        while (elapsed < uiFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / uiFadeDuration);
            cg.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }

        cg.alpha = targetAlpha;

        if (!fadeIn)
        {
            obj.SetActive(false);
        }

        uiFadeCoroutines.Remove(obj);
    }

    public void OnSitExtraAction1()
    {
        if (!IsLocalControl || !isSitting) return;
        Debug.Log("앉은 상태 추가 버튼 1 클릭");
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!IsLocalControl) return;
        RefreshLocalBindings();
        InitializeStudyTimer();
        MoveToSceneSpawnPoint();
        StartCoroutine(RebindAfterFrameRoutine());
    }

    private void TeleportTo(Vector3 position, Quaternion rotation)
    {
        bool hadCC = (characterController != null && characterController.enabled);
        if (hadCC) characterController.enabled = false;

        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        transform.position = position;
        transform.rotation = rotation;

        if (hadCC) characterController.enabled = true;
    }

    public void MoveToSceneSpawnPoint()
    {
        if (!IsLocalControl) return;

        SceneSpawnPoint spawnPoint = FindFirstObjectByType<SceneSpawnPoint>();
        if (spawnPoint == null)
        {
            Debug.LogWarning($"[PlayerJoystickMovement] 현재 씬('{SceneManager.GetActiveScene().name}')에 SceneSpawnPoint가 없습니다.");
            return;
        }

        if (isSitting)
        {
            StandUp();
        }

        TeleportTo(spawnPoint.transform.position, spawnPoint.transform.rotation);
        Debug.Log($"[PlayerJoystickMovement] 스폰 위치('{spawnPoint.name}')로 이동 완료: {spawnPoint.transform.position}");
    }
}