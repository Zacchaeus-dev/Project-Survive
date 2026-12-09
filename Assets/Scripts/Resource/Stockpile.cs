using System.Collections.Generic;
using UnityEngine;

/// The camp's storage: where he drops the materials he collects.
/// Later this is the spot where the house gets built. Put it on any sprite (a gray square works).
public class Stockpile : MonoBehaviour
{
    public static readonly List<Stockpile> All = new List<Stockpile>();

    [Tooltip("He stops gathering wood once the camp has this much.")]
    public int woodTarget = 10;

    readonly Dictionary<ItemType, int> stored = new Dictionary<ItemType, int>();

    public int Count(ItemType t) => stored.TryGetValue(t, out int n) ? n : 0;
    public void Add(ItemType t, int amount) { stored[t] = Count(t) + amount; }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    // Debug label above the pile so you can see what is stored. No art needed.
    void OnGUI()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 sp = cam.WorldToScreenPoint(transform.position + Vector3.up * 0.9f);
        if (sp.z < 0f) return;
        float s = Mathf.Max(1f, Screen.height / 540f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        GUI.Label(new Rect(sp.x / s - 40f, (Screen.height - sp.y) / s - 10f, 140f, 24f),
                  $"Wood {Count(ItemType.Wood)}/{woodTarget}");
        GUI.matrix = Matrix4x4.identity;
    }
}