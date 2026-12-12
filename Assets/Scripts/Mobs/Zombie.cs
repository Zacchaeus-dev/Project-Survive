using System.Collections.Generic;
using UnityEngine;

/// A very simple zombie: wanders, chases the survivor when it notices him, hits when close.
/// Put this on a red circle. Needs a SpriteRenderer.
public class Zombie : MonoBehaviour
{
    public static readonly List<Zombie> All = new List<Zombie>();

    public float health = 30f;
    public float moveSpeed = 1.3f;
    public float senseRadius = 4f;
    [Tooltip("Gives up the chase beyond this distance.")]
    public float loseRadius = 7f;
    public float attackRange = 1.0f;
    public float attackDamage = 8f;
    public float attackCooldown = 1.2f;
    public float wanderRadius = 5f;

    [Header("Knockback")]
    [Tooltip("Initial push speed. Distance pushed is about speed^2 / (2 x decay). 4 and 24 = about 1/3 of a unit.")]
    public float knockbackSpeed = 4f;
    public float knockbackDecay = 24f;

    SurvivorBrain target;
    SpriteRenderer sr;
    Color baseColor = Color.white;
    Vector2 wanderPoint;
    float wanderTimer, attackTimer, flashTimer;
    Vector2 knock;
    bool chasing;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr != null) baseColor = sr.color;
    }

    void Start()
    {
        target = FindFirstObjectByType<SurvivorBrain>();
        PickWanderPoint();
    }

    void Update()
    {
        attackTimer -= Time.deltaTime;
        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            if (flashTimer <= 0f && sr != null) sr.color = baseColor;
        }

        if (knock.sqrMagnitude > 0.0001f)
        {
            transform.position += (Vector3)(knock * Time.deltaTime);
            knock = Vector2.MoveTowards(knock, Vector2.zero, knockbackDecay * Time.deltaTime);
        }

        if (target != null && target.Needs.sheltered) chasing = false;   // can't reach him inside a house

        if (target != null && !target.Needs.IsDead && !target.Needs.sheltered)
        {
            float d = Vector2.Distance(transform.position, target.transform.position);
            if (!chasing && d <= senseRadius) chasing = true;
            else if (chasing && d > loseRadius) chasing = false;

            if (chasing)
            {
                if (d > attackRange) MoveToward(target.transform.position, moveSpeed);
                else if (attackTimer <= 0f)
                {
                    attackTimer = attackCooldown;
                    target.Needs.TakeDamage(attackDamage);
                    target.Knockback(((Vector2)target.transform.position - (Vector2)transform.position).normalized);
                }
                return;
            }
        }

        // Wander slowly
        wanderTimer -= Time.deltaTime;
        if (wanderTimer <= 0f || Vector2.Distance(transform.position, wanderPoint) < 0.2f) PickWanderPoint();
        MoveToward(wanderPoint, moveSpeed * 0.5f);
    }

    void PickWanderPoint()
    {
        wanderPoint = (Vector2)transform.position + Random.insideUnitCircle * wanderRadius;
        wanderTimer = Random.Range(3f, 7f);
    }

    void MoveToward(Vector2 point, float speed)
    {
        transform.position = Vector2.MoveTowards(transform.position, point, speed * Time.deltaTime);
    }

    public void TakeDamage(float amount, Vector2 from, float knockbackMultiplier = 1f)
    {
        health -= amount;
        chasing = true;                                   // getting hit makes him notice
        Vector2 away = ((Vector2)transform.position - from).normalized;
        knock = away * knockbackSpeed * knockbackMultiplier;   // slides back, then stops
        if (sr != null) { sr.color = Color.white; flashTimer = 0.1f; }
        if (health <= 0f) Destroy(gameObject);
    }
}