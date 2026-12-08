using System;
using UnityEngine;

/// Two small circles that act as his hands/fists. They rest at his sides and shoot out when he punches.
/// Also draws the club when he is holding one. Hand 0 = left, hand 1 = right.
/// Put this on the Survivor. Everything is created automatically if you leave the fields empty.
public class SurvivorFists : MonoBehaviour
{
    [Header("Setup (auto-created if left empty)")]
    public Transform leftFist;
    public Transform rightFist;

    [Header("Look")]
    [Tooltip("World units across.")]
    public float fistSize = 0.3f;
    [Tooltip("World units. 0.5 matches Unity's default circle at scale 1.")]
    public float bodyRadius = 0.5f;
    public Color fistColor = new Color(1f, 0.82f, 0.65f);
    [Tooltip("A hand that is carrying something (not a weapon) turns this color.")]
    public Color busyHandColor = new Color(0.55f, 0.55f, 0.55f);
    public Color clubColor = new Color(0.55f, 0.35f, 0.15f);
    [Tooltip("Width and length of the club, in world units.")]
    public Vector2 clubSize = new Vector2(0.2f, 0.9f);

    [Header("Turning")]
    [Tooltip("Lower = turns more sharply, higher = lazier turns.")]
    public float facingSmoothTime = 0.1f;
    [Tooltip("Fastest he can turn, in degrees per second.")]
    public float maxTurnSpeed = 540f;

    [Header("Punch (fists)")]
    [Tooltip("How far past his body the fist travels.")]
    public float reach = 0.6f;
    [Tooltip("Seconds for the fist to go out and come back.")]
    public float punchDuration = 0.22f;

    [Header("Club swing")]
    [Tooltip("Seconds for one sweep from one side to the other.")]
    public float clubSwingDuration = 0.32f;
    [Tooltip("Degrees to each side of the target. The club rests at one side, then sweeps to the other.")]
    public float swingArc = 70f;
    [Tooltip("Seconds to raise the club from his side into its fighting position.")]
    public float clubWindUp = 0.12f;
    [Tooltip("After the last swing, how long he keeps the club up before lowering it.")]
    public float clubReadyTime = 1.6f;
    [Tooltip("Seconds to lower the club smoothly back to his side.")]
    public float clubReturnTime = 0.45f;

    public bool IsPunching => punchTimer >= 0f;
    /// Direction he is actually facing. It turns smoothly toward the direction the brain asks for.
    public Vector2 Facing => facing;

    /// Ask him to turn toward dir. He turns smoothly, he doesn't snap.
    public void FaceToward(Vector2 dir)
    {
        if (dir.sqrMagnitude > 0.0001f) desiredFacing = dir.normalized;
    }

    /// True once he is facing within maxDegrees of dir.
    public bool IsFacing(Vector2 dir, float maxDegrees) => Vector2.Angle(facing, dir) <= maxDegrees;

    SurvivorInventory inventory;
    SpriteRenderer leftSR, rightSR;
    Transform club;
    Transform activeFist;
    float punchTimer = -1f;
    float currentDuration = 0.22f;
    Vector2 punchDir;
    Vector2 facing = Vector2.up, desiredFacing = Vector2.up;
    float facingAngle = 90f, turnVelocity;
    Action onHit;
    bool hitFired;
    int nextHand;
    bool activeIsClub;

    // Club pose: angle is relative to the direction he is facing.
    float clubAngle;                 // where the club is held (degrees). Stays on the side the last swing ended.
    float clubBlend;                 // 0 = lowered at his side, 1 = raised in fighting position
    float swingStartAngle, swingEndAngle;
    float lastClubActivity = -999f;

    static Sprite squareSprite;

    void Awake()
    {
        inventory = GetComponent<SurvivorInventory>();
        var body = GetComponent<SpriteRenderer>();
        if (leftFist == null) leftFist = MakeFist("LeftFist", body);
        if (rightFist == null) rightFist = MakeFist("RightFist", body);
        leftSR = leftFist.GetComponent<SpriteRenderer>();
        rightSR = rightFist.GetComponent<SpriteRenderer>();
        club = MakeClub(body);
    }

    Transform MakeFist(string fistName, SpriteRenderer body)
    {
        var go = new GameObject(fistName);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        if (body != null)
        {
            sr.sprite = body.sprite;
            sr.sharedMaterial = body.sharedMaterial;
            sr.sortingLayerID = body.sortingLayerID;
            sr.sortingOrder = body.sortingOrder + 2;     // hands are drawn over the club handle
        }
        sr.color = fistColor;
        float parentScale = Mathf.Max(0.0001f, transform.lossyScale.x);
        go.transform.localScale = Vector3.one * (fistSize / parentScale);
        return go.transform;
    }

    Transform MakeClub(SpriteRenderer body)
    {
        var go = new GameObject("Club");
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetSquareSprite();
        if (body != null)
        {
            sr.sharedMaterial = body.sharedMaterial;
            sr.sortingLayerID = body.sortingLayerID;
            sr.sortingOrder = body.sortingOrder + 1;
        }
        sr.color = clubColor;
        float parentScale = Mathf.Max(0.0001f, transform.lossyScale.x);
        go.transform.localScale = new Vector3(clubSize.x / parentScale, clubSize.y / parentScale, 1f);
        go.SetActive(false);
        return go.transform;
    }

    // A 1x1 white square made in code, so no art is needed.
    static Sprite GetSquareSprite()
    {
        if (squareSprite != null) return squareSprite;
        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        squareSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        return squareSprite;
    }

    /// Starts a punch (or club swing) toward dir with the given hand (0 left, 1 right, -1 = alternate).
    /// The hit callback fires at full extension / the middle of the swing. Returns false if already mid-attack.
    public bool TryPunch(Vector2 dir, Action hit, int hand = -1)
    {
        if (IsPunching) return false;
        if (hand < 0) { hand = nextHand; nextHand = 1 - nextHand; }

        punchDir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Facing;
        FaceToward(punchDir);
        activeFist = hand == 0 ? leftFist : rightFist;
        activeIsClub = inventory != null && inventory.WeaponHand == hand;
        currentDuration = activeIsClub ? clubSwingDuration : punchDuration;

        if (activeIsClub)
        {
            // Coming from his side: start on this hand's own side. Otherwise continue from where the last swing ended.
            if (clubBlend < 0.5f) clubAngle = hand == 1 ? -swingArc : swingArc;
            swingStartAngle = clubAngle;
            swingEndAngle = clubAngle >= 0f ? -swingArc : swingArc;   // always sweep to the opposite side
        }

        onHit = hit;
        hitFired = false;
        punchTimer = 0f;
        return true;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;

        // Turn smoothly toward the direction he wants to face.
        float wantAngle = Mathf.Atan2(desiredFacing.y, desiredFacing.x) * Mathf.Rad2Deg;
        facingAngle = Mathf.SmoothDampAngle(facingAngle, wantAngle, ref turnVelocity, facingSmoothTime, maxTurnSpeed, dt);
        facing = new Vector2(Mathf.Cos(facingAngle * Mathf.Deg2Rad), Mathf.Sin(facingAngle * Mathf.Deg2Rad));

        Vector2 body = transform.position;
        Vector2 f = Facing.sqrMagnitude > 0.0001f ? Facing.normalized : Vector2.up;
        Vector2 side = new Vector2(-f.y, f.x);   // his left
        Vector2 leftRest = body + f * bodyRadius * 0.55f + side * bodyRadius * 0.85f;
        Vector2 rightRest = body + f * bodyRadius * 0.55f - side * bodyRadius * 0.85f;

        float extension = 0f;
        if (IsPunching)
        {
            punchTimer += dt;
            float p = punchTimer / currentDuration;
            if (p >= 0.5f && !hitFired)
            {
                hitFired = true;
                onHit?.Invoke();
            }
            if (p >= 1f)
            {
                punchTimer = -1f;
                if (activeIsClub) { clubAngle = swingEndAngle; lastClubActivity = Time.time; }
                activeFist = null;
            }
            else extension = Mathf.Sin(p * Mathf.PI);   // 0 -> 1 -> 0
        }

        Vector2 tip = body + punchDir * (bodyRadius + reach);
        Place(leftFist, leftFist == activeFist ? Vector2.Lerp(leftRest, tip, extension) : leftRest);
        Place(rightFist, rightFist == activeFist ? Vector2.Lerp(rightRest, tip, extension) : rightRest);

        int wh = inventory != null ? inventory.WeaponHand : -1;
        Vector2 clubDir = f;
        if (wh >= 0)
            clubDir = UpdateClubPose(dt, body, f, wh, wh == 0 ? leftRest : rightRest, wh == 0 ? rightRest : leftRest);

        UpdateHeldItems(wh, clubDir);
    }

    /// Moves the club hand (and the off hand, if it joins the grip). Returns the direction the club points.
    Vector2 UpdateClubPose(float dt, Vector2 body, Vector2 f, int wh, Vector2 handRest, Vector2 offHandRest)
    {
        if (IsPunching && activeIsClub)
        {
            // Ease in and out so the sweep accelerates and settles instead of moving at a flat speed.
            float t = Mathf.Clamp01(punchTimer / currentDuration);
            float eased = t * t * (3f - 2f * t);
            clubAngle = Mathf.Lerp(swingStartAngle, swingEndAngle, eased);
            clubBlend = Mathf.MoveTowards(clubBlend, 1f, dt / clubWindUp);
            lastClubActivity = Time.time;
        }
        else
        {
            // Between swings the club stays up on the side it finished. After a while it lowers smoothly.
            bool ready = Time.time - lastClubActivity <= clubReadyTime;
            float speed = ready ? 1f / clubWindUp : 1f / clubReturnTime;
            clubBlend = Mathf.MoveTowards(clubBlend, ready ? 1f : 0f, speed * dt);
        }

        float b = clubBlend * clubBlend * (3f - 2f * clubBlend);   // smoothstep: no snapping in or out
        Vector2 handCombat = body + Rotate(f, clubAngle) * (bodyRadius + 0.2f);
        Vector2 handPos = Vector2.Lerp(handRest, handCombat, b);
        Vector2 dir = Rotate(f, clubAngle * b);

        Place(wh == 0 ? leftFist : rightFist, handPos);

        // With the other hand free he grips the club with both hands.
        if (inventory.IsHandFree(1 - wh))
        {
            Vector2 grip = handPos + dir * 0.28f;
            Place(wh == 0 ? rightFist : leftFist, Vector2.Lerp(offHandRest, grip, b));
        }
        return dir;
    }

    void UpdateHeldItems(int wh, Vector2 clubDir)
    {
        if (inventory == null) return;

        if (leftSR != null) leftSR.color = inventory.IsHandCarrying(0) ? busyHandColor : fistColor;
        if (rightSR != null) rightSR.color = inventory.IsHandCarrying(1) ? busyHandColor : fistColor;

        bool show = wh >= 0;
        if (club.gameObject.activeSelf != show) club.gameObject.SetActive(show);
        if (!show) return;

        Transform holder = wh == 0 ? leftFist : rightFist;
        float angle = Mathf.Atan2(clubDir.y, clubDir.x) * Mathf.Rad2Deg - 90f;   // club's long side points along clubDir
        club.rotation = Quaternion.Euler(0f, 0f, angle);
        Vector2 hp = holder.position;
        club.position = new Vector3(hp.x + clubDir.x * 0.3f, hp.y + clubDir.y * 0.3f, transform.position.z);
    }

    static Vector2 Rotate(Vector2 v, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad;
        float c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    void Place(Transform fist, Vector2 pos)
    {
        fist.position = new Vector3(pos.x, pos.y, transform.position.z);
    }
}