using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// What the survivor has learned: what's safe, how skilled he is, his daily habits, and his personality.
[RequireComponent(typeof(SurvivorNeeds))]
public class SurvivorKnowledge : MonoBehaviour
{
    [Header("Personality (rolled once per life)")]
    public bool randomizePersonality = true;
    [Range(0f, 1f), Tooltip("0 = tries anything, 1 = refuses unknown things until it's too late.")]
    public float stubbornness = 0.5f;
    [Range(-1f, 1f), Tooltip("Current mood. Re-rolled every few in-game hours.")]
    public float mood;
    public float moodIntervalHours = 3f;
    [Range(0f, 1f), Tooltip("0 = incurious, 1 = has to check everything out. Rolled once per life, independent of stubbornness. If curiosity beats stubbornness he goes to check unfamiliar things out.")]
    public float curiosity = 0.5f;
    [Tooltip("Score of 'go check it out' the moment curiosity just beats stubbornness. Wandering scores 0.15, so keep this a bit above that.")]
    public float investigateBase = 0.18f;
    [Tooltip("How much today's mood can tip the balance between curiosity and stubbornness.")]
    public float moodInfluence = 0.15f;
    [Tooltip("Below this health, a non-stubborn survivor panics and tries anything.")]
    public float panicHealth = 20f;
    [Tooltip("Need urgency (0-1) above which he panics and tries anything. 0.8 is roughly 'under 10% left'.")]
    public float panicUrgency = 0.8f;
    [Range(0f, 1f), Tooltip("Above this stubbornness he never tries anything new and can die next to water. Rare. 0 = off.")]
    public float hopelessStubbornness = 0.9f;

    [Header("Learning speed")]
    [Range(0.001f, 0.3f), Tooltip("Fraction of the remaining gap closed per use. 0.03 = slow.")]
    public float skillGainPerUse = 0.03f;
    public float habitGainPerUse = 0.01f;
    public float habitDecayPerHour = 0.002f;
    public float habitScoreWeight = 0.15f;

    [Header("Saving")]
    public float autosaveSeconds = 30f;

    // Everyday survival skills that count toward his overall experience. Fighting and chopping are tracked separately.
    static readonly string[] EverydaySkills = { "Drinking", "Eating", "Resting", "Exploring" };
    const int ExpectedSkills = 4;

    readonly HashSet<ResourceType> understood = new HashSet<ResourceType>();
    readonly Dictionary<string, float> skills = new Dictionary<string, float>();
    readonly Dictionary<string, float[]> habits = new Dictionary<string, float[]>();   // 24 hourly values per action
    SurvivorNeeds needs;
    float moodTimer, saveTimer;
    bool saveDisabled;

    [Serializable]
    class SaveData
    {
        public float stubbornness;
        public float curiosity;
        public bool hasCuriosity;
        public List<int> understood = new List<int>();
        public List<string> skillKeys = new List<string>();
        public List<float> skillValues = new List<float>();
        public List<string> habitKeys = new List<string>();
        public List<float> habitValues = new List<float>();   // 24 per key, flattened
    }

    static string SavePath => Path.Combine(Application.persistentDataPath, "survivor.json");

    void Awake()
    {
        needs = GetComponent<SurvivorNeeds>();
        needs.Died += DeleteSaveOnDeath;

        bool loaded = Load();
        if (!loaded && randomizePersonality)
        {
            stubbornness = RollTrait();
            curiosity = RollTrait();
        }
        RollMood();

        Debug.Log(loaded
            ? $"[Survivor] Loaded save: understands {Summary}, experience {Experience:F2}, stubbornness {stubbornness:F2}, curiosity {curiosity:F2}  ({SavePath})"
            : $"[Survivor] No save found. New life: stubbornness {stubbornness:F2}, curiosity {curiosity:F2}  ({SavePath})");
    }

    void Update()
    {
        if (needs.IsDead) return;
        float hours = Time.deltaTime * needs.timeScale / 3600f;

        moodTimer += hours;
        if (moodTimer >= moodIntervalHours) { moodTimer = 0f; RollMood(); }

        foreach (var arr in habits.Values)
            for (int i = 0; i < arr.Length; i++)
                arr[i] = Mathf.Max(0f, arr[i] - habitDecayPerHour * hours);

        saveTimer += Time.deltaTime;
        if (saveTimer >= autosaveSeconds) { saveTimer = 0f; Save(); }
    }

    void RollMood() => mood = UnityEngine.Random.Range(-1f, 1f);

    // Two random numbers averaged: most lives land near the middle, extremes are rare.
    static float RollTrait() => (UnityEngine.Random.value + UnityEngine.Random.value) * 0.5f;

    // ---------- Knowledge ----------
    public bool Understands(ResourceType t) => understood.Contains(t);
    public void Learn(ResourceType t) { if (understood.Add(t)) Save(); }
    public string Summary => understood.Count == 0 ? "nothing yet" : string.Join(", ", understood);

    /// How much he WANTS to try something he doesn't understand yet. Compare against other actions' scores.
    public float TryWillingness(float urgency, float health)
    {
        // The rare hopelessly stubborn survivor never tries anything new, and can die next to water.
        if (hopelessStubbornness > 0f && stubbornness >= hopelessStubbornness) return 0.1f;

        // Having learned that something works makes him less wary of the next unknown thing.
        float stub = understood.Count > 0 ? stubbornness * 0.5f : stubbornness;

        // Curiosity vs stubbornness decides whether he goes to check it out when he isn't desperate.
        float drive = curiosity - stub + mood * moodInfluence;
        float w = urgency * (1f - 0.6f * stub);          // need still pushes him, a bit less if stubborn
        if (drive > 0f) w += investigateBase + drive * 0.5f;   // curious beats stubborn: checks it out
        if (urgency > panicUrgency || health < panicHealth) w += 0.5f;   // panic: try anything
        return Mathf.Max(0f, w);
    }

    // ---------- Skill & habit ----------
    public float Skill(string action) => skills.TryGetValue(action, out float s) ? s : 0f;

    public float Experience
    {
        get
        {
            float sum = 0f;
            foreach (var n in EverydaySkills) sum += Skill(n);
            return Mathf.Clamp01(sum / ExpectedSkills);
        }
    }

    public void GainSkill(string action)
    {
        float s = Skill(action);
        skills[action] = s + (1f - s) * skillGainPerUse;
    }

    public void Practice(string action)
    {
        GainSkill(action);

        if (!habits.TryGetValue(action, out var h)) { h = new float[24]; habits[action] = h; }
        int hour = GameClock.HourInt;
        h[hour] = Mathf.Min(1f, h[hour] + habitGainPerUse);
    }

    public float HabitBonus(string action) =>
        habits.TryGetValue(action, out var h) ? h[GameClock.HourInt] * habitScoreWeight : 0f;

    // ---------- Saving ----------
    public void Save()
    {
        if (saveDisabled) return;
        var d = new SaveData { stubbornness = stubbornness, curiosity = curiosity, hasCuriosity = true };
        foreach (var t in understood) d.understood.Add((int)t);
        foreach (var kv in skills) { d.skillKeys.Add(kv.Key); d.skillValues.Add(kv.Value); }
        foreach (var kv in habits) { d.habitKeys.Add(kv.Key); d.habitValues.AddRange(kv.Value); }
        try { File.WriteAllText(SavePath, JsonUtility.ToJson(d)); }
        catch (Exception e) { Debug.LogWarning("Save failed: " + e.Message); }
    }

    bool Load()
    {
        if (!File.Exists(SavePath)) return false;
        try
        {
            var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
            stubbornness = d.stubbornness;
            curiosity = d.hasCuriosity ? d.curiosity : RollTrait();
            foreach (int t in d.understood) understood.Add((ResourceType)t);
            for (int i = 0; i < d.skillKeys.Count; i++) skills[d.skillKeys[i]] = d.skillValues[i];
            for (int i = 0; i < d.habitKeys.Count; i++)
            {
                var arr = new float[24];
                d.habitValues.CopyTo(i * 24, arr, 0, 24);
                habits[d.habitKeys[i]] = arr;
            }
            return true;
        }
        catch (Exception e) { Debug.LogWarning("Load failed: " + e.Message); return false; }
    }

    void DeleteSaveOnDeath()
    {
        Debug.Log("[Survivor] Died. Save deleted, so the next life starts from scratch.");
        saveDisabled = true;
        if (File.Exists(SavePath)) File.Delete(SavePath);
    }

    [ContextMenu("Delete save file (for testing)")]
    void DeleteSaveFile() { if (File.Exists(SavePath)) File.Delete(SavePath); }

    void OnApplicationPause(bool paused) { if (paused) Save(); }
    void OnApplicationQuit() => Save();
}