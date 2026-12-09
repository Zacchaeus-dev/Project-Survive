using UnityEngine;

public class ConsumeAction : UtilityAction
{
    readonly ResourceType type;
    ResourceNode target;
    float useTimer;
    bool firstTry;
    const float BaseUseTime = 2f;

    public ConsumeAction(SurvivorBrain b, ResourceType t) : base(b) { type = t; }
    public override string Name => type == ResourceType.Water ? "Drinking" : "Eating";

    public override float Score()
    {
        if (brain.NearestKnown(type) == null) return 0f;           // hasn't seen any
        float urgency = SurvivorNeeds.Urgency(brain.Needs.Value(type));
        var k = brain.Knowledge;
        if (k.Understands(type)) return urgency;                   // knows it works
        return k.TryWillingness(urgency, brain.Needs.health);      // unsure: personality decides
    }

    public override void Enter()
    {
        target = brain.NearestKnown(type);
        useTimer = 0f;
        firstTry = !brain.Knowledge.Understands(type);
    }

    public override bool Tick(float dt)
    {
        if (target == null || target.Depleted) return true;
        if (!brain.MoveToward(target.transform.position, 0.6f)) return false;

        var k = brain.Knowledge;
        // Clumsy at first, smoother with practice. The very first try is slow and hesitant.
        float useTime = BaseUseTime * Mathf.Lerp(1.5f, 0.7f, k.Skill(Name)) * (firstTry ? 1.8f : 1f);

        useTimer += dt;
        if (useTimer < useTime) return false;

        brain.Needs.Restore(type, target.restoreAmount);
        target.Take();
        k.Learn(type);
        k.Practice(Name);
        return true;
    }
}

public class RestAction : UtilityAction
{
    public RestAction(SurvivorBrain b) : base(b) { }
    public override string Name => "Resting";

    public override float Score()
    {
        float e = brain.Needs.energy;
        if (e >= 90f) return 0f;
        float nightBonus = brain.IsNight ? 0.3f : 0f;
        return SurvivorNeeds.Urgency(e) + nightBonus;
    }

    public override bool Tick(float dt)
    {
        const float EnergyRegenPerHour = 20f;
        float efficiency = 1f + 0.5f * brain.Knowledge.Skill(Name);   // gets better at sleeping
        brain.Needs.energy = Mathf.Min(100f,
            brain.Needs.energy + EnergyRegenPerHour * efficiency * dt * brain.Needs.timeScale / 3600f);

        if (brain.Needs.energy < 95f) return false;
        brain.Knowledge.Practice(Name);
        return true;
    }
}

/// Wanders to find things he hasn't seen yet.
public class ExploreAction : UtilityAction
{
    Vector2 destination;
    public ExploreAction(SurvivorBrain b) : base(b) { }
    public override string Name => "Exploring";
    public override bool Interruptible => true;

    public override float Score()
    {
        float unmet = 0f;
        foreach (ResourceType t in System.Enum.GetValues(typeof(ResourceType)))
            if (brain.NearestKnown(t) == null)
                unmet = Mathf.Max(unmet, SurvivorNeeds.Urgency(brain.Needs.Value(t)));
        return 0.15f + 0.7f * unmet;
    }

    public override void Enter()
    {
        destination = (Vector2)brain.transform.position + Random.insideUnitCircle * brain.exploreRadius;
    }

    public override bool Tick(float dt)
    {
        if (!brain.MoveToward(destination, 0.2f)) return false;
        brain.Knowledge.Practice(Name);
        if (Random.value < 0.6f) brain.idleWanted = true;   // often stops to look around after arriving
        return true;
    }
}

/// Stands still for a few seconds, like a person catching their breath or looking around.
public class IdleAction : UtilityAction
{
    float timer, duration;
    public IdleAction(SurvivorBrain b) : base(b) { }
    public override string Name => "Idling";
    public override bool Interruptible => true;

    // Only wanted right after wandering. Any real need scores higher and takes over.
    public override float Score() => brain.idleWanted ? 0.2f : 0f;

    public override void Enter()
    {
        brain.idleWanted = false;
        timer = 0f;
        duration = Random.Range(2f, 6f);
    }

    public override bool Tick(float dt)
    {
        timer += dt;
        return timer >= duration;
    }
}

/// Fights the nearest zombie with whatever he has: a club in both hands, a club in one hand, or bare fists.
public class FightAction : UtilityAction
{
    Zombie target;
    float cooldown;
    int nextHand;

    public FightAction(SurvivorBrain b) : base(b) { }
    public override string Name => "Fighting";

    public override float Score()
    {
        var z = brain.NearestThreat();
        if (z == null) return 0f;
        var p = brain.Inventory.GetAttackProfile();
        if (!p.canFight) return 0f;                                  // no free hands: can only run

        float healthFrac = brain.Needs.health / 100f;
        float closeness = 1f - Vector2.Distance(brain.transform.position, z.transform.position) / brain.visionRadius;
        float presence = Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(closeness));
        float bold = 1f + 0.3f * brain.Knowledge.stubbornness;       // stubborn = fights more
        return presence * (0.25f + 0.6f * healthFrac) * bold * p.confidence;
    }

    public override void Enter()
    {
        target = brain.NearestThreat();
        cooldown = 0.3f;
    }

    public override bool Tick(float dt)
    {
        if (target == null) return true;                             // it died (or vanished)
        var p = brain.Inventory.GetAttackProfile();
        if (!p.canFight) return true;

        Vector2 pos = brain.transform.position;
        Vector2 tp = target.transform.position;
        float d = Vector2.Distance(pos, tp);
        if (d > brain.visionRadius * 1.5f) return true;              // lost it

        cooldown -= dt;
        if (d > p.range)
        {
            brain.MoveToward(tp, p.range * 0.85f);
            return false;
        }

        Vector2 dir = tp - pos;
        brain.Fists.FaceToward(dir);
        if (cooldown > 0f) return false;
        if (!brain.Fists.IsFacing(dir, 30f)) return false;           // turn to face it before swinging

        float skill = brain.Knowledge.Skill(Name);
        float damage = p.damage * (1f + 0.6f * skill);
        float knockback = p.knockback;
        int hand = p.hand >= 0 ? p.hand : nextHand;
        var t = target;
        bool started = brain.Fists.TryPunch(dir, () =>
        {
            if (t == null) return;
            t.TakeDamage(damage, brain.transform.position, knockback);
            brain.Knowledge.GainSkill(Name);
        }, hand);

        if (started)
        {
            cooldown = Mathf.Lerp(p.cooldown, p.cooldown * 0.55f, skill);
            if (p.hand < 0) nextHand = 1 - nextHand;                 // alternate fists
        }
        return false;
    }
}

/// Runs away from the nearest zombie. Preferred when hurt, or when his hands are full.
public class FleeAction : UtilityAction
{
    Zombie threat;

    public FleeAction(SurvivorBrain b) : base(b) { }
    public override string Name => "Fleeing";

    public override float Score()
    {
        var z = brain.NearestThreat();
        if (z == null) return 0f;
        var inv = brain.Inventory;

        // Cornered or exhausted: running is pointless, so he fights (if he can).
        if (inv.GetAttackProfile().canFight && !brain.CanFlee) return 0f;

        float healthFrac = brain.Needs.health / 100f;
        float closeness = 1f - Vector2.Distance(brain.transform.position, z.transform.position) / brain.visionRadius;
        float presence = Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(closeness));
        float timid = 1f - 0.5f * brain.Knowledge.stubbornness;      // stubborn = flees less
        float carryFear = 0.9f * inv.CarryingCount;                  // carrying something: would rather not fight
        return presence * ((1f - healthFrac) * 0.9f + carryFear) * timid;
    }

    public override void Enter() { threat = brain.NearestThreat(); }

    public override bool Tick(float dt)
    {
        if (threat == null) return true;
        Vector2 pos = brain.transform.position;
        Vector2 away = pos - (Vector2)threat.transform.position;
        if (away.magnitude > brain.visionRadius * 1.2f) return true;  // far enough
        away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.up;
        brain.MoveToward(pos + away * 3f, 0.1f, 1.15f);
        return false;
    }
}

/// Walks to an item he has seen and picks it up, if he wants it and has room.
public class PickUpAction : UtilityAction
{
    WorldItem target;
    float timer;
    const float PickUpTime = 0.6f;

    public PickUpAction(SurvivorBrain b) : base(b) { }
    public override string Name => "Picking up";

    float Want(WorldItem it)
    {
        var inv = brain.Inventory;
        var def = it.Def;
        if (!inv.CanCarry(def)) return 0f;
        if (def.isWeapon && inv.HasWeapon) return 0f;                // one weapon is enough for now
        return def.desire;
    }

    WorldItem Best(out float want)
    {
        WorldItem best = null;
        float bestDist = float.MaxValue;
        want = 0f;
        foreach (var it in brain.KnownItems)
        {
            if (it == null) continue;
            float w = Want(it);
            if (w <= 0f) continue;
            float d = Vector2.Distance(brain.transform.position, it.transform.position);
            if (d < bestDist) { bestDist = d; best = it; want = w; }
        }
        return best;
    }

    public override float Score()
    {
        Best(out float want);
        return want;
    }

    public override void Enter() { target = Best(out _); timer = 0f; }

    public override bool Tick(float dt)
    {
        if (target == null) return true;
        if (!brain.MoveToward(target.transform.position, 0.5f)) return false;

        timer += dt;
        if (timer < PickUpTime) return false;

        if (brain.Inventory.TryAdd(target.Def)) target.Take();
        return true;
    }
}

/// Chops trees for wood while the camp still needs it and he has a free hand.
public class GatherWoodAction : UtilityAction
{
    TreeNode target;
    float timer;

    public GatherWoodAction(SurvivorBrain b) : base(b) { }
    public override string Name => "Chopping";

    bool Wanted()
    {
        var camp = brain.NearestStockpile();
        if (camp == null) return false;                                           // no camp, no reason to collect
        var inv = brain.Inventory;
        if (inv.FreeHandCount == 0) return false;                                 // hands full
        int onTheWay = camp.Count(ItemType.Wood) + inv.CountOf(ItemDefs.Wood);
        return onTheWay < camp.woodTarget;                                        // camp still needs wood
    }

    public override float Score() => Wanted() && brain.NearestTree() != null ? 0.3f : 0f;

    public override void Enter() { target = brain.NearestTree(); timer = 0f; }

    public override bool Tick(float dt)
    {
        if (target == null || target.Depleted) return true;
        var inv = brain.Inventory;
        if (inv.FreeHandCount == 0) return true;
        if (!brain.MoveToward(target.transform.position, 0.8f)) return false;

        // Bare-handed chopping is slow, and gets faster with practice.
        float skill = brain.Knowledge.Skill(Name);
        float chopTime = target.chopTime * Mathf.Lerp(1.3f, 0.6f, skill);
        timer += dt;
        if (timer < chopTime) return false;
        timer = 0f;

        if (!inv.TryAdd(ItemDefs.Wood)) return true;
        target.TakeWood();
        brain.Knowledge.Practice(Name);

        // Keep chopping while there is wood left and a hand free.
        return target == null || target.Depleted || inv.FreeHandCount == 0;
    }
}

/// Carries the wood he is holding back to the camp and drops it.
public class DepositAction : UtilityAction
{
    Stockpile camp;
    float timer;

    public DepositAction(SurvivorBrain b) : base(b) { }
    public override string Name => "Hauling";

    public override float Score()
    {
        if (brain.Inventory.CountOf(ItemDefs.Wood) == 0) return 0f;
        return brain.NearestStockpile() != null ? 0.45f : 0f;
    }

    public override void Enter() { camp = brain.NearestStockpile(); timer = 0f; }

    public override bool Tick(float dt)
    {
        if (camp == null) return true;
        if (!brain.MoveToward(camp.transform.position, 1.0f)) return false;

        timer += dt;
        if (timer < 0.5f) return false;

        int n = brain.Inventory.RemoveAll(ItemDefs.Wood);
        camp.Add(ItemType.Wood, n);
        brain.Knowledge.Practice(Name);
        return true;
    }
}