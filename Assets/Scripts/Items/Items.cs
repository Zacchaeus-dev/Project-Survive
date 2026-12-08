using System.Collections.Generic;

public enum ItemType { Club }

/// Describes a kind of item. To add a new item: add it to ItemType and to the table below.
public class ItemDef
{
    public string name;
    public bool pocketable;          // small enough for a pocket? (otherwise it has to be carried in a hand)
    public bool isWeapon;
    [System.NonSerialized] public float desire;   // how much he wants it when he sees it (0-1, compare with other action scores)

    // Weapon stats. "2h" = gripped with both hands, "1h" = other hand is busy.
    public float damage2h, cooldown2h, knockback2h;
    public float damage1h, cooldown1h, knockback1h;
}

public static class ItemDefs
{
    static readonly Dictionary<ItemType, ItemDef> defs = new Dictionary<ItemType, ItemDef>
    {
        { ItemType.Club, new ItemDef {
            name = "Club", pocketable = false, isWeapon = true, desire = 0.4f,
            damage2h = 12f,  cooldown2h = 1.1f, knockback2h = 1.8f,
            damage1h = 7.5f, cooldown1h = 1.5f, knockback1h = 1.2f } },
    };

    public static ItemDef Get(ItemType t) => defs[t];
}