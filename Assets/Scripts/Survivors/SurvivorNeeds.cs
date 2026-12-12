using System;
using UnityEngine;

/// All values: 100 = fine, 0 = critical. Drains in REAL time.
public class SurvivorNeeds : MonoBehaviour
{
    [Header("Current values (0-100)")]
    public float hunger = 100f;
    public float thirst = 100f;
    public float energy = 100f;
    public float health = 100f;

    [Header("Drain per real hour")]
    public float hungerPerHour = 8f;   // ~12h from full to empty
    public float thirstPerHour = 12f;  // ~8h from full to empty
    public float energyPerHour = 6f;
    public float starvingDamagePerHour = 10f;
    public float regenPerHour = 5f;

    [Header("Night exposure")]
    [Tooltip("Health lost per in-game hour while outside at night with no house. 0 = off.")]
    public float nightExposurePerHour = 3f;
    [NonSerialized] public bool sheltered;   // set by the brain: true while he is inside a built house

    /// In-game speed. Set it on the GameClock object. 1 = real time.
    public float timeScale => GameClock.Scale;

    public bool IsDead => health <= 0f;
    public event Action Died;
    bool diedFired;

    void Update()
    {
        if (IsDead) return;

        float hours = Time.deltaTime * timeScale / 3600f;

        hunger = Mathf.Max(0f, hunger - hungerPerHour * hours);
        thirst = Mathf.Max(0f, thirst - thirstPerHour * hours);
        energy = Mathf.Max(0f, energy - energyPerHour * hours);

        bool starving = hunger <= 0f || thirst <= 0f || energy <= 0f;
        if (starving)
            health -= starvingDamagePerHour * hours;
        else if (hunger > 50f && thirst > 50f && energy > 50f)
            health = Mathf.Min(100f, health + regenPerHour * hours);

        if (GameClock.IsNight && !sheltered)
            health -= nightExposurePerHour * hours;

        CheckDeath();
    }

    public void Heal(float amount)
    {
        if (!IsDead) health = Mathf.Min(100f, health + amount);
    }

    public void TakeDamage(float amount)
    {
        if (IsDead) return;
        health = Mathf.Max(0f, health - amount);
        CheckDeath();
    }

    void CheckDeath()
    {
        if (IsDead && !diedFired)
        {
            diedFired = true;
            Died?.Invoke();
        }
    }

    /// 0 = no concern, 1 = desperate. Squared so it ramps up late, like a person who ignores hunger until it hurts.
    public static float Urgency(float value) => Mathf.Pow(1f - Mathf.Clamp01(value / 100f), 2f);

    public float Value(ResourceType t) => t == ResourceType.Water ? thirst : hunger;

    public void Restore(ResourceType t, float amount)
    {
        if (t == ResourceType.Water) thirst = Mathf.Min(100f, thirst + amount);
        else hunger = Mathf.Min(100f, hunger + amount);
    }
}