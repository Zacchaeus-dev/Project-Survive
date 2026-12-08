using UnityEngine;

/// Put this on the Main Camera. Follows the survivor smoothly.
public class CameraFollow : MonoBehaviour
{
    [Tooltip("Leave empty to find the survivor automatically.")]
    public Transform target;
    public float smoothTime = 0.25f;
    public float zOffset = -10f;

    Vector3 velocity;

    void Start()
    {
        if (target == null)
        {
            var brain = FindFirstObjectByType<SurvivorBrain>();
            if (brain != null) target = brain.transform;
        }
    }

    void LateUpdate()
    {
        if (target == null) return;
        Vector3 goal = new Vector3(target.position.x, target.position.y, zOffset);
        transform.position = Vector3.SmoothDamp(transform.position, goal, ref velocity, smoothTime);
    }
}