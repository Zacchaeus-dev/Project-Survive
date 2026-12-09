using System.Collections.Generic;
using UnityEngine;

/// A tree he can chop for wood. Put this on any sprite (a green circle works).
public class TreeNode : MonoBehaviour
{
    public static readonly List<TreeNode> All = new List<TreeNode>();

    [Tooltip("How many pieces of wood this tree gives before it is gone.")]
    public int woodLeft = 3;
    [Tooltip("Seconds to chop one piece of wood with bare hands, before he gets practiced.")]
    public float chopTime = 5f;

    public bool Depleted => woodLeft <= 0;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public void TakeWood()
    {
        woodLeft--;
        if (woodLeft <= 0) Destroy(gameObject);
    }
}