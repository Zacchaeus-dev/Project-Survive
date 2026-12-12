using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(SurvivorNeeds))]
[RequireComponent(typeof(SurvivorKnowledge))]
[RequireComponent(typeof(SurvivorFists))]
[RequireComponent(typeof(SurvivorInventory))]
public class SurvivorBrain : MonoBehaviour
{
    [Header("Movement / senses")]
    public float moveSpeed = 2f;
    public float visionRadius = 5f;
    public float exploreRadius = 8f;
    [Tooltip("How quickly he speeds up and slows down (units per second, per second). Lower = more gradual.")]
    public float acceleration = 10f;
    [Tooltip("He starts easing off this far from his destination.")]
    public float slowRadius = 1f;

    [Header("Knockback (when a zombie hits him)")]
    public float knockbackSpeed = 3f;
    public float knockbackDecay = 24f;

    [Header("Decision making")]
    public float thinkInterval = 0.5f;
    [Tooltip("A new action must beat the current one by this much to interrupt it.")]
    public float switchMargin = 0.1f;
    public float restartDelay = 3f;
    [Range(0f, 0.5f), Tooltip("How erratic his choices are with zero experience. Falls to 0.05 as he learns. Was 0.35.")]
    public float startNoise = 0.2f;

    public SurvivorNeeds Needs { get; private set; }
    public SurvivorKnowledge Knowledge { get; private set; }
    public SurvivorFists Fists { get; private set; }
    public SurvivorInventory Inventory { get; private set; }
    public readonly List<WorldItem> KnownItems = new List<WorldItem>();
    public readonly List<TreeNode> KnownTrees = new List<TreeNode>();
    public readonly List<Stockpile> KnownStockpiles = new List<Stockpile>();
    public readonly List<ResourceNode> Known = new List<ResourceNode>();   // memory of what he has SEEN
    public float Experience => Knowledge.Experience;
    public bool IsNight => GameClock.IsNight;
    public string CurrentActionName => current != null ? current.Name : "Idle";

    List<UtilityAction> actions;
    UtilityAction current;
    float nextThink;
    string lastScores = "";
    [NonSerialized] public bool idleWanted;
    Vector2 knock;
    Vector2 velocity, desiredVelocity;

    void Awake()
    {
        Needs = GetComponent<SurvivorNeeds>();
        Knowledge = GetComponent<SurvivorKnowledge>();
        Fists = GetComponent<SurvivorFists>();
        Inventory = GetComponent<SurvivorInventory>();
        actions = new List<UtilityAction>
        {
            new ConsumeAction(this, ResourceType.Water),
            new ConsumeAction(this, ResourceType.Food),
            new RestAction(this),
            new ExploreAction(this),
            new IdleAction(this),
            new FightAction(this),
            new FleeAction(this),
            new PickUpAction(this),
            new GatherWoodAction(this),
            new DepositAction(this),
            new BuildAction(this),
            new ShelterAction(this),
        };
        Needs.Died += OnDied;
    }

    void OnDied()
    {
        current = null;
        enabled = false;
        Debug.Log("The survivor died. Starting a new life...");
        Invoke(nameof(Restart), restartDelay);
    }

    // Scene must be in File > Build Profiles > Scene List for this to work.
    void Restart() => SceneManager.LoadScene(SceneManager.GetActiveScene().name);

    void Update()
    {
        if (knock.sqrMagnitude > 0.0001f)
        {
            transform.position += (Vector3)(knock * Time.deltaTime);
            knock = Vector2.MoveTowards(knock, Vector2.zero, knockbackDecay * Time.deltaTime);
        }

        desiredVelocity = Vector2.zero;   // actions ask for movement during this frame
        Needs.sheltered = BuildSite.InsideBuiltHouse(transform.position);
        Perceive();

        if (Time.time >= nextThink)
        {
            nextThink = Time.time + thinkInterval;
            Think();
        }

        if (current != null && current.Tick(Time.deltaTime))
        {
            current.Exit();
            current = null;
        }

        // Smooth movement: speed up and slow down instead of starting and stopping instantly.
        velocity = Vector2.MoveTowards(velocity, desiredVelocity, acceleration * Time.deltaTime);
        if (velocity.sqrMagnitude > 0.0001f)
            transform.position += (Vector3)(velocity * Time.deltaTime);
    }

    void Think()
    {
        // Inexperienced = inconsistent judgment. Veterans are steady.
        float noise = Mathf.Lerp(startNoise, 0.05f, Experience);

        UtilityAction best = null;
        float bestScore = float.MinValue;
        float currentScore = float.MinValue;
        var sb = new System.Text.StringBuilder();

        foreach (var a in actions)
        {
            float raw = a.Score();
            if (raw > 0f) raw += Knowledge.HabitBonus(a.Name);   // routine nudges him, never makes the impossible possible
            float s = raw * (1f + UnityEngine.Random.Range(-noise, noise));
            sb.Append(a.Name).Append(' ').Append(s.ToString("F2")).Append("   ");
            if (a == current) currentScore = s;
            if (s > bestScore) { bestScore = s; best = a; }
        }

        lastScores = sb.ToString();
        if (best == current) return;
        // Wandering is easy to interrupt; real tasks need a margin so he doesn't flip-flop.
        if (current != null && !current.Interruptible && bestScore < currentScore + switchMargin) return;

        current?.Exit();
        current = best;
        current?.Enter();
    }

    void Perceive()
    {
        Known.RemoveAll(n => n == null || n.Depleted);
        foreach (var n in ResourceNode.All)
            if (!Known.Contains(n) &&
                Vector2.Distance(transform.position, n.transform.position) <= visionRadius)
                Known.Add(n);

        KnownItems.RemoveAll(it => it == null);
        foreach (var it in WorldItem.All)
            if (!KnownItems.Contains(it) &&
                Vector2.Distance(transform.position, it.transform.position) <= visionRadius)
                KnownItems.Add(it);

        KnownTrees.RemoveAll(t => t == null || t.Depleted);
        foreach (var t in TreeNode.All)
            if (!KnownTrees.Contains(t) &&
                Vector2.Distance(transform.position, t.transform.position) <= visionRadius)
                KnownTrees.Add(t);

        KnownStockpiles.RemoveAll(c => c == null);
        foreach (var c in Stockpile.All)
            if (!KnownStockpiles.Contains(c) &&
                Vector2.Distance(transform.position, c.transform.position) <= visionRadius)
                KnownStockpiles.Add(c);
    }

    public ResourceNode NearestKnown(ResourceType type)
    {
        ResourceNode best = null;
        float bestDist = float.MaxValue;
        foreach (var n in Known)
        {
            if (n == null || n.type != type) continue;
            float d = Vector2.Distance(transform.position, n.transform.position);
            if (d < bestDist) { bestDist = d; best = n; }
        }
        return best;
    }

    /// Placeholder movement. Swap for A* pathfinding later.
    public bool MoveToward(Vector2 target, float stopDistance, float speedMultiplier = 1f)
    {
        Vector2 pos = transform.position;
        Vector2 to = target - pos;
        float dist = to.magnitude;
        if (dist <= stopDistance) return true;

        Fists.FaceToward(to);
        // Ease off near the destination so he glides to a stop instead of halting abruptly.
        float arrive = Mathf.Clamp((dist - stopDistance) / slowRadius, 0.25f, 1f);
        desiredVelocity = to / dist * moveSpeed * speedMultiplier * arrive;
        return false;
    }

    public TreeNode NearestTree()
    {
        TreeNode best = null;
        float bestDist = float.MaxValue;
        foreach (var t in KnownTrees)
        {
            if (t == null || t.Depleted) continue;
            float d = Vector2.Distance(transform.position, t.transform.position);
            if (d < bestDist) { bestDist = d; best = t; }
        }
        return best;
    }

    public Stockpile NearestStockpile()
    {
        Stockpile best = null;
        float bestDist = float.MaxValue;
        foreach (var c in KnownStockpiles)
        {
            if (c == null) continue;
            float d = Vector2.Distance(transform.position, c.transform.position);
            if (d < bestDist) { bestDist = d; best = c; }
        }
        return best;
    }

    string CampSummary
    {
        get
        {
            var camp = NearestStockpile();
            return camp == null ? "none seen" : $"Wood {camp.Count(ItemType.Wood)}/{camp.woodTarget}";
        }
    }

    /// Can he run? Not if he is exhausted or more than one zombie is close.
    public bool CanFlee
    {
        get
        {
            if (Needs.energy < 15f) return false;
            int near = 0;
            foreach (var z in Zombie.All)
                if (z != null && Vector2.Distance(transform.position, z.transform.position) <= 3f) near++;
            return near <= 1;
        }
    }

    /// Small push away from whatever hit him.
    public void Knockback(Vector2 direction)
    {
        knock = direction.normalized * knockbackSpeed;
    }

    /// Nearest zombie he can currently see, or null.
    public Zombie NearestThreat()
    {
        Zombie best = null;
        float bestDist = visionRadius;
        foreach (var z in Zombie.All)
        {
            if (z == null) continue;
            float d = Vector2.Distance(transform.position, z.transform.position);
            if (d <= bestDist) { bestDist = d; best = z; }
        }
        return best;
    }

    // Debug HUD, scaled so it's readable on a phone.
    void OnGUI()
    {
        float s = Mathf.Max(1f, Screen.height / 540f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        GUI.Label(new Rect(10, 10, 620, 320),
            $"Time: {GameClock.TimeString}  (x{GameClock.Scale:0})\n" +
            $"Action: {CurrentActionName}\n" +
            $"Health: {Needs.health:F0}   Hunger: {Needs.hunger:F0}\n" +
            $"Thirst: {Needs.thirst:F0}   Energy: {Needs.energy:F0}\n" +
            $"Night: {IsNight}   Seen: {Known.Count}\n" +
            $"Stubborn: {Knowledge.stubbornness:F2}   Curious: {Knowledge.curiosity:F2}   Mood: {Knowledge.mood:F2}\n" +
            $"Experience: {Experience:F2}\n" +
            $"Understands: {Knowledge.Summary}\n" +
            $"Hands: {Inventory.Summary}\n" +
            $"Attack: {Inventory.GetAttackProfile().label}\n" +
            $"Camp: {CampSummary}\n" +
            $"House: {BuildSite.StatusLine}   Indoors: {Needs.sheltered}\n" +
            $"Scores: {lastScores}");
    }
}