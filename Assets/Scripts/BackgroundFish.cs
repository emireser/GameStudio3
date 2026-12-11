using System.Collections.Generic;
using UnityEngine;

// Level 1 ambience: far behind the action, small see-through schools of fish swim past, and now and then a
// lone shark cruises through. When a shark arrives while a school is on screen it hunts the school and
// the fish scatter away from it. Frames come from Resources/BGClownFish, BGPufferFish and BGShark.
// Every fish sits on one of three depth layers: the further back, the smaller, fainter, bluer and slower, and
// the less it follows the camera (parallax). Created automatically in Level 1, so no scene setup is needed.
public class BackgroundFish : MonoBehaviour
{
    const float FrameRate = 10f;                 // The GIFs run at 10 fps
    const float FirstDelay = 2.5f;               // After the dive starts, first school
    const float GapMin = 6f, GapMax = 14f;       // Seconds between schools
    const int MaxSchools = 2;                    // At most two schools, of different species when possible

    const float SharkFirstMin = 18f, SharkFirstMax = 28f;
    const float SharkGapMin = 22f, SharkGapMax = 40f;
    const float FleeRadius = 4.2f;               // Fish this close to the shark bolt
    const float FleeAccel = 16f, FleeMax = 6.5f, FleeDecay = 1.1f;
    const float DiverFleeRadius = 2.6f;          // Fish this close to the diver dart away (and the school scatters)
    const float DiverFleeAccel = 22f;

    class Species
    {
        public Sprite[] frames;
        public bool facesRight;                   // Which way the frames look
        public float sizeMul;
        public float frameRate = FrameRate;
        public bool pixelArt;                     // Fixed sizes per layer, no random stretch: keeps the pixels even
        public Color nearTint, farTint;
        public int countMin, countMax;
    }

    class Fish
    {
        public Transform t;
        public SpriteRenderer sr;
        public float speed, bobAmp, bobFreq, bobPhase, baseY, animOffset, baseAlpha;
        public float layerParallax, x;
        public Color tint;
        public Vector2 flee;                      // Extra velocity while running from the shark
        public bool lookingRight;
        public bool done;
    }

    class School
    {
        public Species species;
        public GameObject root;
        public List<Fish> fish = new();
        public float dir;                         // +1 swims right, -1 left
        public float camYAtSpawn;
        public float startX, endX;
    }

    class Shark
    {
        public Transform t;
        public SpriteRenderer sr;
        public float dir, x, y, speed, follow, camYAtSpawn, endX, bobPhase;
        public School target;                     // null when just cruising
    }

    private readonly List<Species> species = new();
    private Sprite[] sharkFrames = System.Array.Empty<Sprite>();
    private Camera cam;
    private Transform diver;
    private CameraScroll scroll;
    private readonly List<School> schools = new();
    private Shark shark;
    private float timer = FirstDelay;
    private float sharkTimer;
    private int sharkRetries;
    private bool wasDiving;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (LevelSettings.Instance == null || LevelSettings.Instance.levelNumber != 1) return;
        if (FindFirstObjectByType<BackgroundFish>() != null) return;
        new GameObject("Background Fish").AddComponent<BackgroundFish>();
    }

    static Sprite[] LoadFrames(string folder)
    {
        Sprite[] frames = Resources.LoadAll<Sprite>(folder);
        System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
        return frames;
    }

    void Start()
    {
        // Small schools of clownfish and now and then a pufferfish or two (Resources/BGClownFish, BGPufferFish:
        // the team's pixel art at its true pixel size, see Blender/make_bgfish2.py), and the shark that hunts them.
        species.Add(new Species
        {
            frames = LoadFrames("BGClownFish"), facesRight = true, sizeMul = 1f, frameRate = 6f, pixelArt = true,
            nearTint = Color.white, farTint = new Color(0.7f, 0.82f, 1f),
            countMin = 8, countMax = 14,
        });
        species.Add(new Species
        {
            frames = LoadFrames("BGPufferFish"), facesRight = true, sizeMul = 1f, frameRate = 5f, pixelArt = true,
            nearTint = Color.white, farTint = new Color(0.7f, 0.85f, 1f),
            countMin = 3, countMax = 6,
        });
        // The big blue shark (it read as a dolphin) no longer swims through the background

        species.RemoveAll(s => s.frames.Length == 0);
        if (species.Count == 0) enabled = false;
        sharkTimer = Random.Range(SharkFirstMin, SharkFirstMax);
    }

    void Update()
    {
        if (cam == null)
        {
            cam = Camera.main;
            if (cam != null) scroll = cam.GetComponent<CameraScroll>();
            if (cam == null) return;
        }

        bool diving = scroll != null && scroll.isDiving;
        if (diving && !wasDiving)
        {
            timer = FirstDelay;
            sharkTimer = Random.Range(SharkFirstMin, SharkFirstMax);
            sharkRetries = 0;
        }
        wasDiving = diving;

        if (diving)
        {
            timer -= Time.deltaTime;
            if (timer <= 0f && schools.Count < MaxSchools)
            {
                SpawnSchool(PickSpecies());
                timer = Random.Range(GapMin, GapMax);
            }

            if (shark == null && sharkFrames.Length > 0)
            {
                sharkTimer -= Time.deltaTime;
                if (sharkTimer <= 0f) TrySpawnShark();
            }
        }

        for (int i = schools.Count - 1; i >= 0; i--)
        {
            if (!UpdateSchool(schools[i]))
            {
                if (shark != null && shark.target == schools[i]) shark.target = null;
                Destroy(schools[i].root);
                schools.RemoveAt(i);
            }
        }

        if (shark != null && !UpdateShark()) { Destroy(shark.t.gameObject); shark = null; }
    }

    // A species that isn't on screen yet, otherwise any
    Species PickSpecies()
    {
        var free = species.FindAll(sp => !schools.Exists(s => s.species == sp));
        var pool = free.Count > 0 ? free : species;
        return pool[Random.Range(0, pool.Count)];
    }

    void SpawnSchool(Species species)
    {
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;

        var s = new School { species = species };
        s.root = new GameObject("Fish School");
        s.root.transform.SetParent(transform, false);
        s.dir = Random.value < 0.5f ? 1f : -1f;
        s.camYAtSpawn = cam.transform.position.y;

        float margin = 3f;
        s.startX = -s.dir * (halfW + margin);
        s.endX = s.dir * (halfW + margin + 6f);   // Extra room: the school trails out behind its leader

        float centreY = Random.Range(-halfH * 0.65f, halfH * 0.65f);
        float leaderSpeed = Random.Range(1.6f, 2.6f);
        int count = Random.Range(species.countMin, species.countMax + 1);

        for (int i = 0; i < count; i++)
        {
            int layer = Random.Range(0, 3);                // 0 = nearest of the background, 2 = furthest
            float depth = layer / 2f;
            var f = new Fish();
            var go = new GameObject("Fish");
            go.transform.SetParent(s.root.transform, false);
            f.t = go.transform;
            f.sr = go.AddComponent<SpriteRenderer>();
            f.sr.sprite = species.frames[0];
            f.sr.sortingOrder = -34 - layer;               // Behind the reef (-18), in front of the backdrop (-40)
            f.lookingRight = s.dir > 0f;
            f.sr.flipX = f.lookingRight != species.facesRight;

            float size = species.pixelArt
                ? (layer == 0 ? 1f : layer == 1 ? 0.85f : 0.7f) * species.sizeMul
                : Mathf.Lerp(0.95f, 0.55f, depth) * species.sizeMul * Random.Range(0.85f, 1.15f);
            f.t.localScale = Vector3.one * size;
            f.baseAlpha = 1f;                              // Full colour, as drawn (no see-through fade)
            // Every fish keeps its own colour
            f.tint = Color.white;
            f.layerParallax = Mathf.Lerp(0.75f, 0.35f, depth);
            f.speed = leaderSpeed * Mathf.Lerp(1f, 0.7f, depth) * Random.Range(0.92f, 1.08f);
            f.bobAmp = Random.Range(0.12f, 0.35f);
            f.bobFreq = Random.Range(0.8f, 1.6f);
            f.bobPhase = Random.Range(0f, 6.28f);
            f.animOffset = Random.Range(0f, 1f);

            // Loose cluster: spread along the swim direction and around the school's centre line
            // (big schools spread out more, so the fish don't pile up on each other)
            float lag = Random.Range(0f, Mathf.Max(4.5f, count * 0.55f));
            float spreadY = 1.6f + count * 0.06f;
            f.baseY = centreY + Random.Range(-spreadY, spreadY) + (layer - 1) * 0.5f;
            f.x = s.startX - s.dir * lag;
            s.fish.Add(f);
        }
        schools.Add(s);
    }

    // ---------- Shark ----------

    void TrySpawnShark()
    {
        // Hunting needs prey: if the water is empty, often wait a few seconds for a school to show up
        if (schools.Count == 0 && sharkRetries < 3 && Random.value < 0.5f)
        {
            sharkRetries++;
            sharkTimer = 4f;
            return;
        }
        sharkRetries = 0;
        sharkTimer = Random.Range(SharkGapMin, SharkGapMax);
        SpawnShark(schools.Count > 0 ? schools[Random.Range(0, schools.Count)] : null);
    }

    void SpawnShark(School prey)
    {
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;

        var s = new Shark();
        s.target = prey;
        // Hunting: comes in from behind the school, faster than it, so it closes in
        s.dir = prey != null ? prey.dir : (Random.value < 0.5f ? 1f : -1f);
        s.speed = prey != null ? Random.Range(4.0f, 4.6f) : Random.Range(2.6f, 3.2f);
        s.follow = 0.55f;
        s.camYAtSpawn = cam.transform.position.y;
        s.x = -s.dir * (halfW + 4f);
        s.endX = s.dir * (halfW + 5f);
        s.y = Random.Range(-halfH * 0.5f, halfH * 0.5f);
        s.bobPhase = Random.Range(0f, 6.28f);

        var go = new GameObject("Shark");
        go.transform.SetParent(transform, false);
        s.t = go.transform;
        s.t.localScale = Vector3.one * 1.45f;
        s.sr = go.AddComponent<SpriteRenderer>();
        s.sr.sprite = sharkFrames[0];
        s.sr.sortingOrder = -35;
        s.sr.flipX = s.dir > 0f;                           // The shark frames look left
        shark = s;
    }

    // Returns false once the shark has crossed the screen
    bool UpdateShark()
    {
        Shark s = shark;
        float camY = cam.transform.position.y, camX = cam.transform.position.x;
        float t = Time.time;
        float halfW = cam.orthographicSize * cam.aspect;

        s.x += s.dir * s.speed * Time.deltaTime;
        float baseY = camY * s.follow + s.camYAtSpawn * (1f - s.follow);

        // Hunting: steer towards the closest fish of the school
        if (s.target != null)
        {
            Fish nearest = null;
            float best = float.MaxValue;
            foreach (Fish f in s.target.fish)
            {
                if (f.done) continue;
                float d = Mathf.Abs(f.t.position.x - (camX + s.x));
                if (d < best) { best = d; nearest = f; }
            }
            if (nearest != null)
            {
                float currentWorldY = baseY + s.y;
                float want = nearest.t.position.y - currentWorldY;
                s.y += Mathf.Clamp(want, -1.6f * Time.deltaTime, 1.6f * Time.deltaTime);
            }
        }

        float bob = Mathf.Sin(t * 1.2f + s.bobPhase) * 0.18f;
        s.t.position = new Vector3(camX + s.x, baseY + s.y + bob, 0f);
        s.sr.sprite = sharkFrames[Mathf.FloorToInt(t * FrameRate) % sharkFrames.Length];

        float edgeFade = Mathf.Clamp01((halfW + 3.5f - Mathf.Abs(s.x)) / 2.5f);
        s.sr.color = new Color(0.82f, 0.9f, 1f, 0.62f * edgeFade);

        return s.dir * s.x < s.dir * s.endX;
    }

    // ---------- Schools ----------

    // Returns false once every fish has left the screen or run off
    bool UpdateSchool(School s)
    {
        float camY = cam.transform.position.y, camX = cam.transform.position.x;
        float t = Time.time;
        float halfW = cam.orthographicSize * cam.aspect;
        bool anyAlive = false;
        Vector3 sharkPos = shark != null ? shark.t.position : Vector3.zero;
        if (diver == null)
        {
            PlayerMovement pm = FindFirstObjectByType<PlayerMovement>();
            if (pm != null) diver = pm.transform;
        }
        Vector2 diverPos = diver != null ? (Vector2)diver.position : new Vector2(9999f, 9999f);

        foreach (Fish f in s.fish)
        {
            if (f.done) continue;

            // Scatter from the shark: push away from it, fading out once it's gone
            if (shark != null)
            {
                Vector2 away = (Vector2)(f.t.position - sharkPos);
                if (away.magnitude < FleeRadius)
                {
                    f.flee += away.normalized * (FleeAccel * Time.deltaTime);
                    if (f.flee.magnitude > FleeMax) f.flee = f.flee.normalized * FleeMax;
                }
            }
            // Scatter from the diver too: the closer, the harder they dart away, each with a little random twist
            // so the school breaks up instead of moving as one block
            Vector2 fromDiver = (Vector2)f.t.position - diverPos;
            float dist = fromDiver.magnitude;
            if (dist < DiverFleeRadius)
            {
                Vector2 dir = dist > 0.01f ? fromDiver / dist : Random.insideUnitCircle.normalized;
                dir = (Vector2)(Quaternion.Euler(0f, 0f, Mathf.Sin(f.bobPhase * 7.3f) * 35f) * dir);
                float push = 1f - dist / DiverFleeRadius;
                f.flee += dir * (DiverFleeAccel * (0.4f + push) * Time.deltaTime);
                if (f.flee.magnitude > FleeMax) f.flee = f.flee.normalized * FleeMax;
            }
            f.flee *= Mathf.Exp(-FleeDecay * Time.deltaTime);

            float velX = s.dir * f.speed + f.flee.x;
            f.x += velX * Time.deltaTime;
            f.baseY += f.flee.y * Time.deltaTime;

            // Face the way it is actually swimming
            if (Mathf.Abs(velX) > 0.5f) f.lookingRight = velX > 0f;
            f.sr.flipX = f.lookingRight != s.species.facesRight;

            // Parallax: far fish follow the dive less, so they drift upward on screen
            float follow = f.layerParallax;
            float bobY = f.baseY + Mathf.Sin(t * f.bobFreq + f.bobPhase) * f.bobAmp;
            Vector3 p = new Vector3(f.x, bobY, 0f);

            f.t.position = new Vector3(camX + p.x,
                camY * follow + s.camYAtSpawn * (1f - follow) + p.y, 0f);

            // Fleeing fish beat their tails faster
            float animRate = s.species.frameRate * (1f + f.flee.magnitude * 0.12f);
            int frame = Mathf.FloorToInt((t * animRate) + f.animOffset * s.species.frames.Length) % s.species.frames.Length;
            f.sr.sprite = s.species.frames[frame];

            // Fade in and out near the screen edges so fish never pop
            float edgeFade = Mathf.Clamp01((halfW + 2.5f - Mathf.Abs(p.x)) / 2f);
            float vis = Mathf.Clamp01((camY + cam.orthographicSize + 1.5f - f.t.position.y) / 1.5f)
                      * Mathf.Clamp01((f.t.position.y - (camY - cam.orthographicSize - 1.5f)) / 1.5f);
            Color c = f.tint;
            c.a = f.baseAlpha * edgeFade * vis;
            f.sr.color = c;
            f.sr.enabled = c.a > 0.005f;


            bool passedEnd = s.dir * p.x >= s.dir * s.endX;
            bool ranOff = Mathf.Abs(p.x) > halfW + 12f || Mathf.Abs(f.t.position.y - camY) > cam.orthographicSize + 6f;
            if (passedEnd || ranOff)
            {
                f.done = true;
                f.sr.enabled = false;
            }
            else anyAlive = true;
        }
        return anyAlive;
    }
}
