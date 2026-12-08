using System.Collections.Generic;
using UnityEngine;

/// An item lying on the ground. Put this on any sprite and pick the type.
public class WorldItem : MonoBehaviour
{
    public static readonly List<WorldItem> All = new List<WorldItem>();

    public ItemType type = ItemType.Club;
    public ItemDef Def => ItemDefs.Get(type);

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public void Take() => Destroy(gameObject);
}