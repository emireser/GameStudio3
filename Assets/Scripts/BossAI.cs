using UnityEngine;
using System.Collections;

// Patrol and charge behavior shared by the level bosses.
// Patrol: swims side to side in the upper half of the screen.
// Every few seconds: Telegraph (stops, shakes, flashes, roar) -> Charge (bites straight at where the
// player was) -> Return (swims back up). Gets faster and charges more often below half health.
public class BossAI : MonoBehaviour
{
    [Min(1)] public int health = 5;
    public float moveSpeed = 1.2f;        // Patrol sweep speed
    public float patrolWidth = 5.5f;

    [Header("Charge attack")]
    public float chargeInterval = 5f;     // Seconds of patrol between charges
    public float telegraphTime = 0.8f;    // Fair warning before the bite
    public float chargeSpeed = 11f;
    public float chargeMaxDistance = 9f;
    public float returnSpeed = 5f;
    [Tooltip("Below half health everything speeds up by this much: patrol, tell, charge and return.")]
    [Min(1f)] public float enrageSpeedMultiplier = 1.35f;
    [Tooltip("Below half health the wait between charges is multiplied by this (smaller = more frequent attacks).")]
    [Range(0.2f, 1f)] public float enrageIntervalMultiplier = 0.75f;
    [Tooltip("Below half health a bite hurts this much more.")]
    [Min(1f)] public float enrageDamageMultiplier = 1.35f;

    [Header("Tentacle reach (instead of the charge)")]
    [Tooltip("The boss doesn't lunge: it swims up beside the player, winds up and swipes its tentacle out to the side (the octopus).")]
    public bool reachAttack = false;
    [Tooltip("Tentacle hit box in the attack sprite's local units, as drawn facing its own way.")]
    public Vector2 reachCenter = new Vector2(1.48f, -0.08f);
    public Vector2 reachSize = new Vector2(1.47f, 1.1f);
    public float reachTime = 0.55f;          // How long the tentacle stays out
    public float reachDistance = 2.6f;       // Gets this close (sideways) to the player before swiping
    public float approachSpeed = 3f;
    public float approachMaxTime = 2.2f;

    [Header("Visuals")]
    public bool spriteFacesRight = true;
    public string healthBarLabel = "BOSS 1";
    public Sprite attackSprite;
    [Tooltip("Optional: frames that loop while patrolling and returning (e.g. the octopus idle frames).")]
    public Sprite[] idleFrames;
    public float idleFrameRate = 4f;
    [Tooltip("Optional: wind-up frame shown during the telegraph. When set, attackSprite is shown during the charge itself.")]
    public Sprite chargeUpSprite;

    private enum State { Patrol, Approach, Telegraph, Charge, Reach, Return }
    private State state = State.Patrol;

    private Transform player;
    private Transform cam;
    private Vector3 patrolOffset;          // Patrol height relative to the camera
    private float patrolPhase;
    private float chargeTimer;
    private float stateTimer;
    private Vector3 chargeStart;
    private Vector3 chargeDir;
    private Collider hitbox;
    private BoxCollider tentacle;

    private Renderer rend;
    private SpriteRenderer spriteRend;
    private Sprite patrolSprite;
    private Transform spriteTf;
    private Vector3 spriteBasePos;
    private Color originalColor;
    private bool isDefeated = false;

    public int MaxHealth { get; private set; }
    public bool IsTargetable => isActiveAndEnabled && !isDefeated;
    public Vector3 AimPoint => hitbox != null ? hitbox.bounds.center : transform.position;

    void Awake()
    {
        health = Mathf.Max(1, health);
        MaxHealth = health;
        hitbox = GetComponent<Collider>();
    }

    // Hitbox drawn in the Scene view when the shark is selected
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        foreach (Collider c in GetComponentsInChildren<Collider>())
            Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
    }

    void Start()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) player = playerObj.transform;
        if (Camera.main != null) cam = Camera.main.transform;

        // Patrol line = where we spawned, kept relative to the camera
        patrolOffset = cam != null ? transform.position - cam.position : transform.position;
        patrolOffset.z = 0f;
        chargeTimer = chargeInterval * 0.6f;

        spriteRend = GetComponentInChildren<SpriteRenderer>();
        if (spriteRend != null)
        {
            originalColor = spriteRend.color;
            patrolSprite = spriteRend.sprite;
            spriteTf = spriteRend.transform;
            spriteBasePos = spriteTf.localPosition;
            if (reachAttack) BuildTentacle();
        }
        else
        {
            rend = GetComponent<Renderer>();
            if (rend != null) originalColor = rend.material.color;
        }
    }

    bool Enraged => health <= MaxHealth / 2;

    // How much harder this boss's bite hits right now (1 normally, more once enraged)
    public float DamageMultiplier => Enraged ? enrageDamageMultiplier : 1f;

    Vector3 PatrolPoint()
    {
        Vector3 basePos = (cam != null ? new Vector3(0f, cam.position.y, 0f) : Vector3.zero) + new Vector3(0f, patrolOffset.y, 0f);
        float x = Mathf.Sin(patrolPhase) * patrolWidth;
        float bob = Mathf.Sin(patrolPhase * 2f) * 0.2f;
        return new Vector3(x, basePos.y + bob, 0f);
    }

    void Update()
    {
        if (player == null || isDefeated) return;

        float speedMul = Enraged ? enrageSpeedMultiplier : 1f;
        stateTimer -= Time.deltaTime;

        switch (state)
        {
            case State.Patrol:
            {
                Vector3 before = transform.position;
                patrolPhase += Time.deltaTime * moveSpeed * speedMul;
                transform.position = Vector3.MoveTowards(transform.position, PatrolPoint(), 12f * Time.deltaTime);
                FaceDirection(transform.position.x - before.x);
                SetTilt(0f);

                chargeTimer -= Time.deltaTime;
                if (chargeTimer <= 0f && reachAttack)
                {
                    state = State.Approach;
                    stateTimer = approachMaxTime;
                }
                else if (chargeTimer <= 0f)
                {
                    state = State.Telegraph;
                    stateTimer = Mathf.Max(0.5f, telegraphTime / speedMul); // Never so short the bite can't be dodged
                    Sprite tell = chargeUpSprite != null ? chargeUpSprite : attackSprite;
                    if (spriteRend != null && tell != null) spriteRend.sprite = tell;
                    AudioManager.PlaySfx(Sfx.ChaserLunge, -0.4f); // Low roar
                }
                break;
            }

            case State.Approach:
            {
                // Swim (not lunge) to a spot beside the player, on the side the boss is already on
                float side = transform.position.x < player.position.x ? -1f : 1f;
                Vector3 spot = player.position + new Vector3(side * reachDistance, 0f, 0f);
                Vector3 before = transform.position;
                transform.position = Vector3.MoveTowards(transform.position, spot, approachSpeed * speedMul * Time.deltaTime);
                FaceDirection(player.position.x - transform.position.x);
                SetTilt(0f);
                if (Vector3.Distance(transform.position, spot) < 0.3f || stateTimer <= 0f)
                    BeginTelegraph(speedMul);
                break;
            }

            case State.Reach:
            {
                // Stays put; the tentacle is out
                if (stateTimer <= 0f)
                {
                    if (tentacle != null) tentacle.enabled = false;
                    state = State.Return;
                    if (spriteRend != null) spriteRend.sprite = patrolSprite;
                }
                break;
            }

            case State.Telegraph:
            {
                // Stop, face the player, shake and flash: "I'm coming for you"
                Vector3 toPlayer = player.position - transform.position;
                FaceDirection(toPlayer.x);
                SetTilt(toPlayer);
                if (spriteTf != null) spriteTf.localPosition = spriteBasePos + (Vector3)(Random.insideUnitCircle * 0.08f);
                if (spriteRend != null)
                    spriteRend.color = Mathf.Repeat(Time.time * 10f, 1f) > 0.5f ? new Color(1f, 0.55f, 0.55f) : originalColor;

                if (stateTimer <= 0f && reachAttack)
                {
                    if (spriteTf != null) spriteTf.localPosition = spriteBasePos;
                    if (spriteRend != null) spriteRend.color = originalColor;
                    if (spriteRend != null && attackSprite != null) spriteRend.sprite = attackSprite; // Swipe!
                    PlaceTentacle();
                    state = State.Reach;
                    stateTimer = reachTime;
                }
                else if (stateTimer <= 0f)
                {
                    chargeDir = toPlayer.normalized; // Locks at the end of the tell, so the player can dodge
                    chargeStart = transform.position;
                    state = State.Charge;
                    if (spriteTf != null) spriteTf.localPosition = spriteBasePos;
                    if (spriteRend != null) spriteRend.color = originalColor;
                    if (spriteRend != null && chargeUpSprite != null && attackSprite != null) spriteRend.sprite = attackSprite; // Strike!
                }
                break;
            }

            case State.Charge:
                transform.position += chargeDir * chargeSpeed * speedMul * Time.deltaTime;
                if (Vector3.Distance(chargeStart, transform.position) >= chargeMaxDistance || OutOfView())
                {
                    state = State.Return;
                    if (spriteRend != null && (attackSprite != null || chargeUpSprite != null)) spriteRend.sprite = patrolSprite;
                }
                break;

            case State.Return:
            {
                Vector3 target = PatrolPoint();
                Vector3 before = transform.position;
                transform.position = Vector3.MoveTowards(transform.position, target, returnSpeed * speedMul * Time.deltaTime);
                FaceDirection(transform.position.x - before.x);
                SetTilt(target - transform.position);
                if (Vector3.Distance(transform.position, target) < 0.2f)
                {
                    state = State.Patrol;
                    chargeTimer = Enraged ? chargeInterval * enrageIntervalMultiplier / speedMul : chargeInterval;
                    SetTilt(0f);
                }
                break;
            }
        }

        // Idle animation while swimming around (and while swimming up for a tentacle swipe) (not during the wind-up or the strike)
        if (spriteRend != null && idleFrames != null && idleFrames.Length > 0 && (state == State.Patrol || state == State.Return || state == State.Approach))
            spriteRend.sprite = idleFrames[Mathf.FloorToInt(Time.time * idleFrameRate) % idleFrames.Length];

        Vector3 p = transform.position;
        p.z = 0f;
        transform.position = p;
    }

    void BeginTelegraph(float speedMul)
    {
        state = State.Telegraph;
        stateTimer = Mathf.Max(0.5f, telegraphTime / speedMul);
        Sprite tell = chargeUpSprite != null ? chargeUpSprite : attackSprite;
        if (spriteRend != null && tell != null) spriteRend.sprite = tell;
        AudioManager.PlaySfx(Sfx.ChaserLunge, -0.4f);
    }

    // Trigger box over the tentacle in the attack frame; tagged Boss so touching it hurts like a bite
    void BuildTentacle()
    {
        var go = new GameObject("Tentacle");
        go.tag = "Boss";
        go.transform.SetParent(spriteTf, false);
        tentacle = go.AddComponent<BoxCollider>();
        tentacle.isTrigger = true;
        tentacle.enabled = false;
    }

    void PlaceTentacle()
    {
        if (tentacle == null) return;
        bool flipped = spriteRend != null && spriteRend.flipX;
        float sign = flipped ? -1f : 1f;
        tentacle.center = new Vector3(reachCenter.x * sign, reachCenter.y, 0f);
        tentacle.size = new Vector3(reachSize.x, reachSize.y, 1.5f);
        tentacle.enabled = true;
    }

    bool OutOfView()
    {
        if (cam == null) return false;
        Vector3 d = transform.position - cam.position;
        return Mathf.Abs(d.x) > 8f || Mathf.Abs(d.y) > 4.5f;
    }

    void FaceDirection(float dx)
    {
        if (spriteRend == null || Mathf.Abs(dx) < 0.001f) return;
        spriteRend.flipX = spriteFacesRight ? dx < 0f : dx > 0f;
    }

    // Nose points toward the movement direction (small angle, looks like diving)
    void SetTilt(Vector3 dir)
    {
        if (spriteTf == null || dir.sqrMagnitude < 0.0001f) return;
        float facing = spriteRend.flipX ? -1f : 1f;
        float angle = Mathf.Clamp(Mathf.Atan2(dir.y, Mathf.Abs(dir.x)) * Mathf.Rad2Deg, -35f, 35f) * facing;
        spriteTf.localRotation = Quaternion.Slerp(spriteTf.localRotation, Quaternion.Euler(0f, 0f, angle), Time.deltaTime * 8f);
    }

    void SetTilt(float angle)
    {
        if (spriteTf == null) return;
        spriteTf.localRotation = Quaternion.Slerp(spriteTf.localRotation, Quaternion.Euler(0f, 0f, angle), Time.deltaTime * 8f);
    }

    public void TakeHarpoonHit()
    {
        if (!IsTargetable) return;

        health--;
        if (health <= 0)
        {
            LevelComplete();
        }
        else
        {
            StartCoroutine(FlashRed());
            AudioManager.PlaySfx(Sfx.BossHit);
        }
    }

    IEnumerator FlashRed()
    {
        if (spriteRend != null)
        {
            spriteRend.color = Color.red;
            yield return new WaitForSeconds(0.15f);
            spriteRend.color = originalColor;
        }
        else if (rend != null)
        {
            rend.material.color = Color.red;
            yield return new WaitForSeconds(0.15f);
            rend.material.color = originalColor;
        }
    }

    void LevelComplete()
    {
        Debug.Log(healthBarLabel + " DEFEATED");
        isDefeated = true;

        AudioManager.PlaySfx(Sfx.BossHit);
        AudioManager.PlaySfx(Sfx.EnemyExplode);

        // Hide instead of destroying right away: the scene change is handled by LevelSettings
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (GlowLight glow in GetComponentsInChildren<GlowLight>()) glow.enabled = false;

        LevelSettings.Complete();
    }
}
