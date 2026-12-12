using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Put this on a normal UI Button. Press the button and drag out onto the map: the house prefab follows
/// your finger (green = fine, red = blocked). Release to place it. Release back over the button to cancel.
[RequireComponent(typeof(Button))]
public class BuildPlaceButton : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Tooltip("Your house prefab. It needs a BuildSite component on its root.")]
    public BuildSite prefab;
    [Tooltip("Leave empty to use the Main Camera.")]
    public Camera worldCamera;
    [Tooltip("Snaps the position to a grid of this size. 0 = off.")]
    public float snap = 0.5f;
    [Tooltip("Only one house for now.")]
    public int maxHouses = 1;

    Button button;
    BuildSite ghost;
    bool valid;

    void Awake() => button = GetComponent<Button>();

    void Update()
    {
        // Grey out once the limit is reached or if no prefab is assigned.
        button.interactable = prefab != null && BuildSite.All.Count < maxHouses;
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (!button.interactable) return;
        ghost = Instantiate(prefab);
        ghost.IsGhost = true;          // invisible to the AI until placed
        Follow(e.position);
    }

    public void OnDrag(PointerEventData e)
    {
        if (ghost != null) Follow(e.position);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (ghost == null) return;

        // Letting go back on the button cancels.
        bool overButton = RectTransformUtility.RectangleContainsScreenPoint(
            (RectTransform)transform, e.position, e.pressEventCamera);

        if (valid && !overButton) ghost.PlaceAt(ghost.transform.position);
        else Destroy(ghost.gameObject);
        ghost = null;
    }

    void Follow(Vector2 screenPos)
    {
        Vector2 pos = ScreenToGround(screenPos);
        if (snap > 0f) pos = new Vector2(Mathf.Round(pos.x / snap) * snap, Mathf.Round(pos.y / snap) * snap);
        ghost.transform.position = pos;
        valid = BuildSite.IsValidPlacement(pos, ghost.footprint);
        ghost.SetGhostLook(valid);
    }

    /// Fires a ray from the camera through the touch point and finds where it meets the ground plane (z = 0).
    Vector2 ScreenToGround(Vector2 screenPos)
    {
        var cam = worldCamera != null ? worldCamera : Camera.main;
        Ray ray = cam.ScreenPointToRay(screenPos);
        var ground = new Plane(Vector3.forward, Vector3.zero);
        if (ground.Raycast(ray, out float distance)) return ray.GetPoint(distance);
        return cam.ScreenToWorldPoint(screenPos);
    }
}