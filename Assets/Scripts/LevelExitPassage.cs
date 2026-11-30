using System;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class LevelExitPassage : MonoBehaviour
{
    private Action entered;
    private bool mustLeaveFirst;

    public void Open(PlayerMovement player, Action onEntered)
    {
        entered = onEntered;
        if (player.TryGetComponent(out Collider playerCollider))
        {
            BoxCollider entrance = GetComponent<BoxCollider>();
            Vector3 center = transform.TransformPoint(entrance.center);
            mustLeaveFirst = new Bounds(center, entrance.size).Intersects(playerCollider.bounds);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (entered == null || mustLeaveFirst || !other.CompareTag("Player")) return;

        Action proceed = entered;
        entered = null;
        proceed();
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player")) mustLeaveFirst = false;
    }
}
