using Unity.Netcode;
using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("Target & Normal Offset")]
    public Transform target;
    public Vector3 offset = new Vector3(0f, 2.5f, -4f);
    public float smoothSpeed = 10f;
    public float lookAtHeight = 1.5f;

    [Header("Sitting Face Framing")]
    public Vector3 sittingOffset = new Vector3(0.82f, 0.65f, 3.1f);
    public float sittingFaceHeight = 0.43f;
    public float faceForwardSign = 0.51f;
    public float sittingSmoothSpeed = 8f;
    public bool snapWhenSitting = true;
    public bool ignoreObstacleWhenSitting = true;

    [Header("Obstacle Avoidance")]
    public LayerMask collisionMask = ~0;
    public float minDistance = 0.5f;
    public float sphereRadius = 0.25f;
    public float collisionBuffer = 0.2f;

    [Header("Debug")]
    public bool logStateChanges = true;

    private bool isSitting = false;
    private Vector3 lockedChairPos;
    private Quaternion lockedChairRot;
    private bool hasLockedChair = false;

    public void SetTarget(Transform newTarget)
    {
        if (newTarget == null) return;

        var netObj = newTarget.GetComponentInParent<NetworkObject>();
        if (netObj != null && (!netObj.IsSpawned || !netObj.IsOwner))
        {
            return;
        }

        target = newTarget;
    }

    public void SetSittingState(bool sitting, Transform chairTransform = null)
    {
        bool prevSitting = isSitting;
        bool prevHasLocked = hasLockedChair;

        isSitting = sitting;

        if (sitting && chairTransform != null)
        {
            lockedChairPos = chairTransform.position;
            lockedChairRot = chairTransform.rotation;
            hasLockedChair = true;
        }
        else if (!sitting)
        {
            hasLockedChair = false;
        }

        if (logStateChanges && (prevSitting != isSitting || prevHasLocked != hasLockedChair))
        {
            Debug.Log($"[CameraFollow] SetSittingState -> isSitting: {isSitting}, hasLockedChair: {hasLockedChair}, chair: {(chairTransform != null ? chairTransform.name : "null")}");
        }
    }

    void LateUpdate()
    {
        if (!IsValidOwnerTarget(target))
        {
            target = null;
            TryBindLocalPlayerTarget();
            if (target == null) return;
        }

        Vector3 refPos;
        Quaternion refRot;

        if (isSitting && hasLockedChair)
        {
            refPos = lockedChairPos;
            refRot = lockedChairRot;
        }
        else
        {
            refPos = target.position;
            refRot = target.rotation;
        }

        float activeLookHeight = isSitting ? sittingFaceHeight : lookAtHeight;
        Vector3 pivot = refPos + Vector3.up * activeLookHeight;

        Vector3 desiredPosition;
        if (isSitting)
        {
            Vector3 localFaceOffset = new Vector3(
                sittingOffset.x,
                sittingOffset.y,
                Mathf.Abs(sittingOffset.z) * faceForwardSign
            );
            desiredPosition = refPos + (refRot * localFaceOffset);
        }
        else
        {
            desiredPosition = refPos + (refRot * offset);
        }

        Vector3 finalTargetPosition = desiredPosition;

        bool shouldCheckCollision = !(isSitting && ignoreObstacleWhenSitting);
        if (shouldCheckCollision)
        {
            Vector3 toDesired = desiredPosition - pivot;
            float desiredDistance = toDesired.magnitude;

            if (desiredDistance > 0.001f)
            {
                Vector3 direction = toDesired / desiredDistance;

                if (Physics.SphereCast(
                    pivot,
                    sphereRadius,
                    direction,
                    out RaycastHit hit,
                    desiredDistance,
                    collisionMask,
                    QueryTriggerInteraction.Ignore))
                {
                    if (!IsTargetOrChild(hit.transform))
                    {
                        float safeDistance = Mathf.Clamp(hit.distance - collisionBuffer, minDistance, desiredDistance);
                        finalTargetPosition = pivot + direction * safeDistance;
                    }
                }
            }
        }

        if (isSitting && snapWhenSitting)
        {
            transform.position = finalTargetPosition;
            transform.LookAt(pivot);
            return;
        }

        float activeSpeed = isSitting ? sittingSmoothSpeed : smoothSpeed;
        float lerpFactor = 1f - Mathf.Exp(-activeSpeed * Time.deltaTime);

        float snapThreshold = isSitting ? 0.01f : 0.002f;
        if (Vector3.Distance(transform.position, finalTargetPosition) <= snapThreshold)
        {
            transform.position = finalTargetPosition;
        }
        else
        {
            transform.position = Vector3.Lerp(transform.position, finalTargetPosition, lerpFactor);
        }

        transform.LookAt(pivot);
    }

    private bool IsValidOwnerTarget(Transform candidate)
    {
        if (candidate == null) return false;
        var netObj = candidate.GetComponentInParent<NetworkObject>();
        if (netObj == null) return true;
        return netObj.IsSpawned && netObj.IsOwner;
    }

    private void TryBindLocalPlayerTarget()
    {
        foreach (var netObj in FindObjectsByType<NetworkObject>(FindObjectsSortMode.None))
        {
            if (netObj.IsSpawned && netObj.IsOwner)
            {
                target = netObj.transform;
                return;
            }
        }
    }

    private bool IsTargetOrChild(Transform hitTransform)
    {
        return hitTransform == target || hitTransform.IsChildOf(target);
    }
}