using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;

public class ChairInteraction : MonoBehaviour
{
    [Header("Sitting Settings")]
    public Transform sitPosition; // 앉을 자리 (비워두면 의자 위치)
    public float interactionDistance = 5f; // 상호작용 가능한 거리
    public LayerMask raycastLayerMask = ~0; // 레이캐스트 대상 레이어

    private static int lastProcessedFrame = -1;
    private static ChairInteraction lastHitChair = null;

    private static readonly List<RaycastResult> raycastResultsCache = new List<RaycastResult>();
    private static VirtualJoystick cachedJoystick;

    private PlayerJoystickMovement localPlayerMovement;
    private Camera cam;

    void Start()
    {
        if (sitPosition == null)
        {
            sitPosition = transform;
        }

        RefreshReferences();
    }

    void RefreshReferences()
    {
        if (cam == null || !cam.isActiveAndEnabled)
        {
            cam = Camera.main != null && Camera.main.isActiveAndEnabled
                ? Camera.main
                : FindFirstObjectByType<Camera>();
        }

        if (cachedJoystick == null || !cachedJoystick.isActiveAndEnabled)
        {
            cachedJoystick = FindFirstObjectByType<VirtualJoystick>();
        }

        if (localPlayerMovement == null || !localPlayerMovement.IsLocalControl)
        {
            localPlayerMovement = PlayerJoystickMovement.LocalInstance;

            if (localPlayerMovement == null)
            {
                foreach (var movement in FindObjectsByType<PlayerJoystickMovement>(FindObjectsSortMode.None))
                {
                    if (movement != null && movement.IsLocalControl)
                    {
                        localPlayerMovement = movement;
                        break;
                    }
                }
            }
        }
    }

    void Update()
    {
        if (!TryGetPointerDownPosition(out Vector2 pointerPos))
            return;

        if (Time.frameCount != lastProcessedFrame)
        {
            lastProcessedFrame = Time.frameCount;
            lastHitChair = null;

            Debug.Log("[착석 테스트] 입력 감지");

            if (IsPointerBlockedByNonJoystickUI(pointerPos))
            {
                return;
            }

            RefreshReferences();
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(pointerPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 200f, raycastLayerMask, QueryTriggerInteraction.Ignore))
            {
                lastHitChair = hit.collider.GetComponentInParent<ChairInteraction>();
            }
        }

        if (lastHitChair == this)
        {
            TrySit();
        }
    }

    bool TryGetPointerDownPosition(out Vector2 pos)
    {
        if (Input.touchCount > 0)
        {
            Touch touch = Input.GetTouch(0);
            if (touch.phase == TouchPhase.Began)
            {
                pos = touch.position;
                return true;
            }
        }

        if (Input.GetMouseButtonDown(0))
        {
            pos = Input.mousePosition;
            return true;
        }

        pos = Vector2.zero;
        return false;
    }

    bool IsPointerBlockedByNonJoystickUI(Vector2 screenPos)
    {
        if (EventSystem.current == null)
            return false;

        RefreshReferences();

        PointerEventData eventData = new PointerEventData(EventSystem.current)
        {
            position = screenPos
        };

        raycastResultsCache.Clear();
        EventSystem.current.RaycastAll(eventData, raycastResultsCache);

        foreach (RaycastResult result in raycastResultsCache)
        {
            if (!(result.module is UnityEngine.UI.GraphicRaycaster))
                continue;

            // 조이스틱 터치 영역/배경/핸들은 3D 의자 클릭을 막지 않도록 예외 처리
            if (cachedJoystick != null && cachedJoystick.IsJoystickAreaObject(result.gameObject))
                continue;

            Debug.LogWarning("[클릭 차단 UI] " + result.gameObject.name);
            return true;
        }

        return false;
    }

    void TrySit()
    {
        RefreshReferences();

        if (localPlayerMovement == null || !localPlayerMovement.IsLocalControl)
        {
            Debug.LogWarning("[ChairInteraction] 로컬 플레이어(IsOwner)의 PlayerJoystickMovement를 찾지 못했습니다.");
            return;
        }

        if (localPlayerMovement.IsSitting)
        {
            return;
        }

        Transform targetSitPos = sitPosition != null ? sitPosition : transform;
        float distance = Vector3.Distance(localPlayerMovement.transform.position, targetSitPos.position);

        if (distance <= interactionDistance)
        {
            localPlayerMovement.SitOnChair(targetSitPos);
            Debug.Log($"[ChairInteraction] '{name}' 의자에 앉았습니다. (거리: {distance:F2})");
        }
        else
        {
            Debug.Log($"[ChairInteraction] 의자가 너무 멀리 있습니다. (현재 거리: {distance:F2}, 허용 거리: {interactionDistance})");
        }
    }
}