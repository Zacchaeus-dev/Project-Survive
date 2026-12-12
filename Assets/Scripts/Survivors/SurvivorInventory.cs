using UnityEngine;

/// What an attack looks like right now, given what is in his hands.
public struct AttackProfile
{
    public string label;
    public bool canFight;
    public int hand;           // which hand attacks. -1 = alternate between both
    public float damage, cooldown, knockback, range;
    public float confidence;   // multiplies how willing he is to fight
}

/// Two hands (one item each) and two pockets (small items stack). Hand 0 = left, hand 1 = right.
public class SurvivorInventory : MonoBehaviour
{
    public const int HandCount = 2;
    public const int PocketCount = 2;

    public readonly ItemDef[] hands = new ItemDef[HandCount];
    public readonly ItemDef[] pockets = new ItemDef[PocketCount];
    public readonly int[] pocketCounts = new int[PocketCount];

    [Header("Testing")]
    [Tooltip("Pretends his left hand is carrying something, so you can see one-handed fighting.")]
    public bool debugLeftHandBusy;

    public bool IsHandFree(int i) => hands[i] == null && !(debugLeftHandBusy && i == 0);

    /// True if the hand holds something that isn't a weapon (or the debug flag is on).
    public bool IsHandCarrying(int i) =>
        (hands[i] != null && !hands[i].isWeapon) || (debugLeftHandBusy && i == 0 && hands[0] == null);

    public int FreeHandCount
    {
        get { int n = 0; for (int i = 0; i < HandCount; i++) if (IsHandFree(i)) n++; return n; }
    }

    public int CarryingCount
    {
        get { int n = 0; for (int i = 0; i < HandCount; i++) if (IsHandCarrying(i)) n++; return n; }
    }

    public int WeaponHand
    {
        get { for (int i = 0; i < HandCount; i++) if (hands[i] != null && hands[i].isWeapon) return i; return -1; }
    }

    public bool HasWeapon => WeaponHand >= 0;

    int FreeHandIndex() { if (IsHandFree(1)) return 1; if (IsHandFree(0)) return 0; return -1; }

    /// A pocket that already holds this item with room to spare, otherwise an empty pocket, otherwise -1.
    int PocketIndexFor(ItemDef d)
    {
        for (int i = 0; i < PocketCount; i++)
            if (pockets[i] == d && pocketCounts[i] < d.pocketStack) return i;
        for (int i = 0; i < PocketCount; i++)
            if (pockets[i] == null) return i;
        return -1;
    }

    public bool CanCarry(ItemDef d) => (d.pocketable && PocketIndexFor(d) >= 0) || FreeHandIndex() >= 0;

    public bool TryAdd(ItemDef d)
    {
        if (d.pocketable)
        {
            int p = PocketIndexFor(d);
            if (p >= 0)
            {
                if (pockets[p] == null) { pockets[p] = d; pocketCounts[p] = 0; }
                pocketCounts[p]++;
                return true;
            }
        }
        int h = FreeHandIndex();
        if (h >= 0) { hands[h] = d; return true; }
        return false;
    }

    /// How many of this item he is carrying in total (hands and pockets).
    public int CountOf(ItemDef d)
    {
        int n = 0;
        for (int i = 0; i < HandCount; i++) if (hands[i] == d) n++;
        for (int i = 0; i < PocketCount; i++) if (pockets[i] == d) n += pocketCounts[i];
        return n;
    }

    /// Takes every one of this item out of his hands and pockets. Returns how many.
    public int RemoveAll(ItemDef d)
    {
        int n = 0;
        for (int i = 0; i < HandCount; i++) if (hands[i] == d) { hands[i] = null; n++; }
        for (int i = 0; i < PocketCount; i++) if (pockets[i] == d) { n += pocketCounts[i]; pockets[i] = null; pocketCounts[i] = 0; }
        return n;
    }

    /// Takes up to max of this item out of his hands (then pockets). Returns how many were removed.
    public int RemoveUpTo(ItemDef d, int max)
    {
        int n = 0;
        for (int i = 0; i < HandCount && n < max; i++)
            if (hands[i] == d) { hands[i] = null; n++; }
        for (int i = 0; i < PocketCount && n < max; i++)
            if (pockets[i] == d)
            {
                int take = Mathf.Min(pocketCounts[i], max - n);
                pocketCounts[i] -= take;
                n += take;
                if (pocketCounts[i] == 0) pockets[i] = null;
            }
        return n;
    }

    public AttackProfile GetAttackProfile()
    {
        int wh = WeaponHand;
        if (wh >= 0)
        {
            var w = hands[wh];
            bool bothHands = IsHandFree(1 - wh);
            return bothHands
                ? new AttackProfile
                {
                    label = w.name + " (both hands)",
                    canFight = true,
                    hand = wh,
                    damage = w.damage2h,
                    cooldown = w.cooldown2h,
                    knockback = w.knockback2h,
                    range = 1.7f,
                    confidence = 1.2f
                }
                : new AttackProfile
                {
                    label = w.name + " (one hand)",
                    canFight = true,
                    hand = wh,
                    damage = w.damage1h,
                    cooldown = w.cooldown1h,
                    knockback = w.knockback1h,
                    range = 1.6f,
                    confidence = 0.5f
                };
        }

        int free = FreeHandCount;
        if (free >= 2)
            return new AttackProfile
            {
                label = "Fists (both hands)",
                canFight = true,
                hand = -1,
                damage = 5f,
                cooldown = 1.0f,
                knockback = 1.0f,
                range = 1.3f,
                confidence = 1.0f
            };
        if (free == 1)
            return new AttackProfile
            {
                label = "Fist (one hand)",
                canFight = true,
                hand = IsHandFree(0) ? 0 : 1,
                damage = 4.25f,
                cooldown = 1.4f,
                knockback = 0.9f,
                range = 1.3f,
                confidence = 0.35f
            };
        return new AttackProfile { label = "No free hands", canFight = false, hand = -1 };
    }

    string HandLabel(int i)
    {
        if (hands[i] != null) return hands[i].name;
        if (debugLeftHandBusy && i == 0) return "(busy)";
        int wh = WeaponHand;
        if (wh >= 0 && wh != i) return "(gripping " + hands[wh].name + ")";   // free hand joins the grip
        return "-";
    }

    string PocketLabel(int i)
    {
        if (pockets[i] == null) return "-";
        return pocketCounts[i] > 1 ? $"{pockets[i].name} x{pocketCounts[i]}" : pockets[i].name;
    }

    public string Summary => $"L:{HandLabel(0)}  R:{HandLabel(1)}  Pockets: {PocketLabel(0)}, {PocketLabel(1)}";
}