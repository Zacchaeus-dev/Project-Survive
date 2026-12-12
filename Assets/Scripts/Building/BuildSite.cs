using System;
using System.Collections.Generic;
using UnityEngine;

/// The house. Put this on the ROOT of your house prefab (the box, the door, and any art go in as children).
/// The player drags it onto the map with BuildPlaceButton, then he hauls wood to it, builds it,
/// and shelters inside at night.
public class BuildSite : MonoBehaviour
{
    public static readonly List<BuildSite> All = new List<BuildSite>();

    [Header("Cost and footprint")]
    public int woodRequired = 10;
    [Tooltip("Width and height of the walls on the ground, in world units. Match it to your box. A yellow outline shows it in the Scene view.")]
    public Vector2 footprint = new Vector2(3f, 3f);
    [Tooltip("In-game hours of work once all the wood is delivered (before he is practiced at it).")]
    public float buildHours = 0.25f;

    [Header("Door (optional)")]
    [Tooltip("An empty child object placed at the door. At night he walks to it first, then steps inside.")]
    public Transform door;

    [Header("Progress (read-only while playing)")]
    public int woodDelivered;
    [Range(0f, 1f)] public float progress;

    /// True while the player is still dragging it around. A ghost is invisible to the AI.
    public bool IsGhost { get; set; }
    public bool IsBuilt { get; private set; }

    public int WoodStillNeeded => Mathf.Max(0, woodRequired - woodDelivered);
    public bool NeedsWood => !IsBuilt && WoodStillNeeded > 0;
    public bool ReadyToBuild => !IsBuilt && WoodStillNeeded == 0;
    /// How close he stands to the middle when handing over wood: just outside the walls.
    public float ApproachDistance => Mathf.Max(footprint.x, footprint.y) * 0.5f + 0.3f;

    SpriteRenderer[] renderers;
    Color[] baseColors;
    static Sprite squareSprite;

    void Awake()
    {
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        if (renderers.Length == 0) renderers = new[] { MakeFallbackVisual() };   // an empty prefab still shows something

        baseColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) baseColors[i] = renderers[i].color;
        ApplyLook();
    }

    void Start() { if (!IsGhost) Register(); }
    void OnDisable() => All.Remove(this);

    void Register()
    {
        if (!All.Contains(this)) All.Add(this);
        ApplyLook();
    }

    /// Called when the player lets go of the drag in a valid spot.
    public void PlaceAt(Vector2 position)
    {
        transform.position = position;
        IsGhost = false;
        Register();
    }

    // ---------- Look ----------
    SpriteRenderer MakeFallbackVisual()
    {
        var go = new GameObject("Placeholder");
        go.transform.SetParent(transform, false);
        go.transform.localScale = new Vector3(footprint.x, footprint.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetSquare();
        sr.color = new Color(0.55f, 0.37f, 0.18f);
        return sr;
    }

    static Sprite GetSquare()
    {
        if (squareSprite != null) return squareSprite;
        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        squareSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        return squareSprite;
    }

    /// Green when the spot is fine, red when it is blocked. Only used while dragging.
    public void SetGhostLook(bool valid)
    {
        Color tint = valid ? new Color(0.45f, 1f, 0.45f, 0.6f) : new Color(1f, 0.4f, 0.4f, 0.6f);
        foreach (var r in renderers) r.color = tint;
    }

    // Your prefab's own colors are kept. A plan is see-through and fills in as he builds.
    void ApplyLook()
    {
        if (IsGhost || renderers == null) return;
        float a = IsBuilt ? 1f : Mathf.Lerp(0.3f, 0.85f, progress);
        for (int i = 0; i < renderers.Length; i++)
        {
            Color c = baseColors[i];
            c.a = baseColors[i].a * a;
            renderers[i].color = c;
        }
    }

    // ---------- Building ----------
    /// Adds delivered wood. Returns how much was actually accepted.
    public int AddWood(int n)
    {
        int accepted = Mathf.Min(n, WoodStillNeeded);
        woodDelivered += accepted;
        ApplyLook();
        return accepted;
    }

    /// Does some building work, measured in in-game hours.
    public void Work(float gameHours)
    {
        if (!ReadyToBuild) return;
        progress = Mathf.Clamp01(progress + gameHours / Mathf.Max(0.0001f, buildHours));
        if (progress >= 1f) IsBuilt = true;
        ApplyLook();
    }

    /// Is this point inside the walls?
    public bool Contains(Vector2 p)
    {
        Vector2 c = transform.position;
        Vector2 half = footprint * 0.5f - new Vector2(0.1f, 0.1f);
        return Mathf.Abs(p.x - c.x) <= half.x && Mathf.Abs(p.y - c.y) <= half.y;
    }

    // ---------- Queries ----------
    public static bool InsideBuiltHouse(Vector2 p)
    {
        foreach (var s in All)
            if (s != null && s.IsBuilt && s.Contains(p)) return true;
        return false;
    }

    public static BuildSite Nearest(Vector2 from, Func<BuildSite, bool> filter)
    {
        BuildSite best = null;
        float bestDist = float.MaxValue;
        foreach (var s in All)
        {
            if (s == null || !filter(s)) continue;
            float d = Vector2.Distance(from, s.transform.position);
            if (d < bestDist) { bestDist = d; best = s; }
        }
        return best;
    }

    /// Can a house with this footprint go here? Not on another house, a tree, or the camp.
    public static bool IsValidPlacement(Vector2 pos, Vector2 footprint)
    {
        foreach (var s in All)
        {
            if (s == null) continue;
            Vector2 c = s.transform.position;
            if (Mathf.Abs(pos.x - c.x) < (footprint.x + s.footprint.x) * 0.5f + 0.3f &&
                Mathf.Abs(pos.y - c.y) < (footprint.y + s.footprint.y) * 0.5f + 0.3f) return false;
        }
        foreach (var t in TreeNode.All)
            if (t != null && NearRect(pos, footprint, t.transform.position, 0.6f)) return false;
        foreach (var c in Stockpile.All)
            if (c != null && NearRect(pos, footprint, c.transform.position, 0.8f)) return false;
        return true;
    }

    static bool NearRect(Vector2 center, Vector2 footprint, Vector2 point, float margin) =>
        Mathf.Abs(point.x - center.x) <= footprint.x * 0.5f + margin &&
        Mathf.Abs(point.y - center.y) <= footprint.y * 0.5f + margin;

    public static string StatusLine
    {
        get
        {
            if (All.Count == 0) return "no plan yet";
            var s = All[0];
            return s.IsBuilt ? "built" : $"wood {s.woodDelivered}/{s.woodRequired}, {s.progress * 100f:0}%";
        }
    }

    // ---------- Debug helpers ----------
    void OnGUI()
    {
        if (IsGhost) return;
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 sp = cam.WorldToScreenPoint(transform.position + Vector3.up * (footprint.y * 0.5f + 0.4f));
        if (sp.z < 0f) return;
        float s = Mathf.Max(1f, Screen.height / 540f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        string text = IsBuilt ? "House" : $"House plan: wood {woodDelivered}/{woodRequired}  {progress * 100f:0}%";
        GUI.Label(new Rect(sp.x / s - 90f, (Screen.height - sp.y) / s - 10f, 240f, 24f), text);
        GUI.matrix = Matrix4x4.identity;
    }

    // Yellow outline in the Scene view so you can match your art to the footprint while designing.
    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.92f, 0.2f, 0.9f);
        Gizmos.DrawWireCube(transform.position, new Vector3(footprint.x, footprint.y, 0.1f));
        if (door != null)
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.9f);
            Gizmos.DrawWireSphere(door.position, 0.25f);
        }
    }
}