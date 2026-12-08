using System.Collections.Generic;
using UnityEngine;

public enum ResourceType { Water, Food }

/// Anything the survivor can use: a pond, a berry bush, etc.
public class ResourceNode : MonoBehaviour
{
    public static readonly List<ResourceNode> All = new List<ResourceNode>();

    public ResourceType type;
    [Tooltip("How much of the need this restores (0-100 scale)")]
    public float restoreAmount = 40f;
    [Tooltip("-1 = infinite (a pond). Otherwise it disappears when used up.")]
    public int uses = -1;

    public bool Depleted => uses == 0;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public void Take()
    {
        if (uses > 0) uses--;
        if (uses == 0) gameObject.SetActive(false);
    }
}