using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections.Generic;

public class ChairInteraction : MonoBehaviour
{
    [Header("Sitting Settings")]
    public Transform sitPosition; // 앉을 자리 (비워두면 의자 위치)
    public float interactionDistance = 5f; // 상호작용 가능한 거리
    public LayerMask raycastLayerMask = ~0; // 레이캐스트 대상 레이어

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

        Debug.Log("[착석 테스트] 입력 감지");

        if (IsPointerOverUI(pointerPos))
        {
            Debug.LogWarning("[착석 테스트] UI가 클릭을 차단함");
            return;
        }

        RefreshReferences();
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(pointerPos);
        if (Physics.Raycast(ray, out RaycastHit hit, 200f, raycastLayerMask, QueryTriggerInteraction.Ignore))
        {
            ChairInteraction hitChair = hit.collider.GetComponentInParent<ChairInteraction>();
            if (hitChair == this)
            {
                TrySit();
            }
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


    bool IsPointerOverUI(Vector2 screenPos)
    {
        if (EventSystem.current == null)
            return false;

        PointerEventData eventData =
            new PointerEventData(EventSystem.current);

        eventData.position = screenPos;

        List<RaycastResult> results =
            new List<RaycastResult>();

        EventSystem.current.RaycastAll(eventData, results);

        foreach (RaycastResult result in results)
        {
            if (result.module is UnityEngine.UI.GraphicRaycaster)
            {
                Debug.LogWarning(
                    "[클릭 차단 UI] " + result.gameObject.name
                );

                return true;
            }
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