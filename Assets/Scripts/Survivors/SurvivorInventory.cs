using System.Text;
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

/// Two hands and two pockets. Hand 0 = left, hand 1 = right.
public class SurvivorInventory : MonoBehaviour
{
    public const int HandCount = 2;
    public const int PocketCount = 2;

    public readonly ItemDef[] hands = new ItemDef[HandCount];
    public readonly ItemDef[] pockets = new ItemDef[PocketCount];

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
    int FreePocketIndex() { for (int i = 0; i < PocketCount; i++) if (pockets[i] == null) return i; return -1; }

    public bool CanCarry(ItemDef d) => (d.pocketable && FreePocketIndex() >= 0) || FreeHandIndex() >= 0;

    public bool TryAdd(ItemDef d)
    {
        if (d.pocketable)
        {
            int p = FreePocketIndex();
            if (p >= 0) { pockets[p] = d; return true; }
        }
        int h = FreeHandIndex();
        if (h >= 0) { hands[h] = d; return true; }
        return false;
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

    static string Label(ItemDef d) => d == null ? "-" : d.name;

    string HandLabel(int i)
    {
        if (hands[i] != null) return hands[i].name;
        if (debugLeftHandBusy && i == 0) return "(busy)";
        int wh = WeaponHand;
        if (wh >= 0 && wh != i) return "(gripping " + hands[wh].name + ")";   // free hand joins the grip
        return "-";
    }

    public string Summary
    {
        get
        {
            return $"L:{HandLabel(0)}  R:{HandLabel(1)}  Pockets: {Label(pockets[0])}, {Label(pockets[1])}";
        }
    }
}