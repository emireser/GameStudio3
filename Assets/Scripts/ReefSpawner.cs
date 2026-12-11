using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ReefSpawner : MonoBehaviour
{
    [SerializeField] private CameraScroll diveCamera;
    [SerializeField] private Sprite rock;
    [SerializeField] private Sprite[] plants = System.Array.Empty<Sprite>();
    [SerializeField] private Sprite glowPlant;
    [SerializeField] private ContactHazard jellyfish;
    [SerializeField] private ContactHazard seaUrchin;
    [SerializeField, Min(1f)] private float hazardSpacing = 7.5f;

    // ---------- Reef variety ----------
    // Every cluster rolls its own rock size/tilt/flip, tint, plant mix and placement, so the sides never repeat.
    const float RockXMin = 0.84f, RockXMax = 0.92f;   // Cluster centre as a fraction of the half-width
    // Kept small on purpose: the 64px pixel art shows big square pixels when scaled up a lot
    const float RockScaleMin = 1.2f, RockScaleMax = 1.7f;
    const float PebbleScaleMin = 0.7f, PebbleScaleMax = 1.05f;
    const float PlantScaleMin = 0.75f, PlantScaleMax = 1.5f;
    const float Tight = 0.62f;                        // Offsets inside a cluster shrink with the rocks
    const float GapMin = 2.6f, GapMax = 5.8f;         // Vertical distance to the next cluster
    const float ItemMargin = 0.7f;                    // Room for a pickup and its pulse next to a rock

    // ---------- Level 1 wavy rock walls (hand-drawn formations in Resources/ReefWalls) ----------
    // Both sides stay open at the start. Deeper down the walls creep inward in slow waves, so the
    // corridor narrows the further you dive. Pieces are placed flush against that wavy edge and the
    // gap behind them (towards the screen edge) is filled with darker layers for depth.
    const float WallStartDepth = 6f;      // Units below the start before the first rocks appear
    const float WallRampDepth = 42f;      // Units over which the walls grow to full size
    const float MaxCoverFrac = 0.5f;     // Share of the half-width one wall can cover at a wave crest, full depth
    const float WaveFloor = 0.45f;        // Wave trough keeps this share of the crest, so the wall never breaks up
    const float WaveSlow = 0.21f, WaveFast = 0.52f; // Wave frequencies along depth (radians per unit)
    const float ScreenEdgeInset = 0.12f;  // Formations stay this far inside the screen edge, so none are cut off
    const float WallItemMargin = 1.0f;   // Pickups keep this far from the wall's wave crest

    private Sprite[] wallSprites;
    private bool wallMode;
    private float diveStartY;
    private readonly float[] nextWallY = new float[2];       // [0] left, [1] right
    private readonly float[] wavePhase = new float[2];
    private readonly int[] lastWallIndex = { -1, -1 };
    private int piecesSinceArch = 99;
    // ---------- Level 1 cave walls (Resources/CaveShaft) ----------
    // Two tall pieces cut from the team's cave picture, each with its outer edge on the left. They are stacked
    // down the left screen edge, and mirrored down the right edge, so the dive is one long descent between walls.
    const float ShaftTexelsPerUnit = 54f;  // Piece pixels per world unit (about 2 screen pixels each, kept crisp)
    const float ShaftOverlapPx = 12f;      // Pieces end in whole boulders; overlapping a little lets them interlock
    const float ShaftEdgeTuck = 0.03f;     // The rock runs this far past the screen edge, so no hairline gap shows
    const float ShaftStartDepth = 12f;     // The cave begins this far below the bottom of the starting screen
    private Sprite[] shaftSprites;
    private bool shaftMode, darkCave;
    private float shaftScale, shaftFreeHalfWidth, shaftStartY;
    private readonly float[] nextShaftTop = new float[2];
    private readonly int[] shaftIndex = new int[2];

    private readonly List<(GameObject root, bool hazard)> spawned = new();
    private Camera view;
    private float nextReefY;
    private float nextHazardY;
    private int reefIndex;
    private int hazardIndex;
    private bool wasDiving;
    private float lastSide = 1f;

    void Start()
    {
        if (diveCamera != null) view = diveCamera.GetComponent<Camera>();
        if (view == null || rock == null)
        {
            enabled = false;
            return;
        }

        float cameraY = view.transform.position.y;
        nextReefY = cameraY - view.orthographicSize + 1f;
        nextHazardY = cameraY - view.orthographicSize - 3.5f;

        ItemHalfWidth = ComputeItemHalfWidth();

        // Level 1 sides: the cave walls only (Resources/CaveShaft). Later levels keep the small reef clusters.
        // Level 2 descends the same cave, in the dark: the painted mushrooms glow and glowing plants grow on it
        int level = LevelSettings.Instance != null ? LevelSettings.Instance.levelNumber : 0;
        darkCave = level == 2;
        if (level == 1 || level == 2)
        {
            shaftSprites = new[]
            {
                Resources.Load<Sprite>("CaveShaft/cave_wall_left"),
                Resources.Load<Sprite>("CaveShaft/cave_wall_right"),
            };
            shaftSprites = System.Array.FindAll(shaftSprites, sp => sp != null);
            shaftMode = shaftSprites.Length > 0;
            wallMode = shaftMode;
            wallSprites = new Sprite[0];
        }
        if (wallMode)
        {
            diveStartY = cameraY;
            if (shaftMode)
            {
                float halfW = view.orthographicSize * view.aspect;
                shaftScale = shaftSprites[0].pixelsPerUnit / ShaftTexelsPerUnit;
                float reach = 0f;
                foreach (Sprite sp in shaftSprites) reach = Mathf.Max(reach, CaveShaftCollider.MaxReachPixels(sp));
                reach = reach / ShaftTexelsPerUnit - ShaftEdgeTuck;
                shaftFreeHalfWidth = Mathf.Max(2.5f, halfW - reach - WallItemMargin);
                // Level 1: open water first, the cave walls begin a little deeper.
                // Level 2 starts deep inside the cave: the walls already run up past the top of the screen.
                shaftStartY = darkCave ? cameraY + view.orthographicSize + 2f
                                       : cameraY - view.orthographicSize - ShaftStartDepth;
                nextShaftTop[0] = shaftStartY;
                nextShaftTop[1] = nextShaftTop[0] - 1.2f; // The sides don't line up
                shaftIndex[1] = 1;                         // and start on different pieces
            }
            nextWallY[0] = nextWallY[1] = cameraY - view.orthographicSize;
            nextWallY[1] -= Random.Range(0.5f, 1.5f); // Sides don't line up
            wavePhase[0] = Random.Range(0f, 6.28f);
            wavePhase[1] = Random.Range(0f, 6.28f);
        }
        Instance = this;
    }

    void OnDestroy()
    {
        ItemHalfWidth = float.PositiveInfinity;
        if (Instance == this) Instance = null;
    }

    private static ReefSpawner Instance;

    // How far in from the centre pickups and enemies may spawn at world height y
    public static float ItemHalfWidthAt(float y)
    {
        if (Instance == null) return float.PositiveInfinity;
        if (!Instance.wallMode) return ItemHalfWidth;
        if (Instance.shaftMode) return y > Instance.shaftStartY + 0.5f ? ItemHalfWidth : Instance.shaftFreeHalfWidth;

        float halfWidth = Instance.view.orthographicSize * Instance.view.aspect;
        float widest = Instance.WallCoverage(y, 1f); // Wave crest: the worst case at this depth
        return Mathf.Max(2.5f, halfWidth - widest - WallItemMargin);
    }

    // Units a wall reaches in from the screen edge at height y. wave01 = 1 gives the crest (maximum).
    float WallCoverage(float y, float wave01)
    {
        float depth = diveStartY - y;
        float grow = Mathf.SmoothStep(0f, 1f, (depth - WallStartDepth) / WallRampDepth);
        float halfWidth = view.orthographicSize * view.aspect;
        return halfWidth * MaxCoverFrac * grow * Mathf.Lerp(WaveFloor, 1f, wave01);
    }

    // 0..1 irregular wave along depth, different for each side
    float WaveAt(float y, int sideIdx)
    {
        float p = wavePhase[sideIdx];
        return 0.5f + 0.28f * Mathf.Sin(y * WaveFast + p) + 0.22f * Mathf.Sin(y * WaveSlow + p * 1.7f);
    }

    // Pickups and enemies must spawn inside this |x| range, clear of the solid rocks on both sides
    public static float ItemHalfWidth { get; private set; } = float.PositiveInfinity;

    float ComputeItemHalfWidth()
    {
        // Worst case: the biggest, most inward rock, plus a little for its tilt
        float rockReach = rock.bounds.extents.x * RockScaleMax + 0.2f;
        float halfWidth = view.orthographicSize * view.aspect;
        return Mathf.Max(2f, halfWidth * RockXMin - rockReach - ItemMargin);
    }

    void Update()
    {
        float cameraY = view.transform.position.y;
        float halfHeight = view.orthographicSize;
        if (diveCamera.isDiving)
        {
            float spawnLine = cameraY - halfHeight - 2f;
            float halfWidth = halfHeight * view.aspect;
            if (wallMode)
            {
                if (shaftMode)
                {
                    for (int s = 0; s < 2; s++)
                        while (nextShaftTop[s] >= spawnLine) AddShaftPiece(s, halfWidth);
                }
                else
                {
                    for (int s = 0; s < 2; s++)
                        while (nextWallY[s] >= spawnLine) AddWallPiece(s, halfWidth);
                }
            }
            else
            {
                while (nextReefY >= spawnLine)
                {
                    AddReef(halfWidth);
                    nextReefY -= Random.Range(GapMin, GapMax);
                }
            }
            while (nextHazardY >= spawnLine)
            {
                AddHazard(halfWidth);
                nextHazardY -= hazardSpacing;
            }

            RemoveSpawned(cameraY + halfHeight + 3f, false);
        }
        else if (wasDiving)
        {
            RemoveSpawned(float.PositiveInfinity, true);
        }

        wasDiving = diveCamera.isDiving;
    }

    // Picks a wall sprite by weight. The cave arch is rare and never twice in a row; neighbours differ.
    int PickWallSprite(int sideIdx, float depth01)
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            int i = Random.Range(0, wallSprites.Length);
            if (i == lastWallIndex[sideIdx] && wallSprites.Length > 1) continue;

            string n = wallSprites[i].name;
            float weight = n.Contains("arch") ? 0.18f : (n.Contains("kelp") || n.Contains("coral")) ? 0.7f : 1f;
            if (n.Contains("arch") && piecesSinceArch < 8) continue;
            if (Random.value > weight) continue;

            if (n.Contains("arch")) piecesSinceArch = 0;
            lastWallIndex[sideIdx] = i;
            return i;
        }
        return Random.Range(0, wallSprites.Length);
    }

    void AddWallPiece(int sideIdx, float halfWidth)
    {
        float side = sideIdx == 0 ? -1f : 1f;
        float y = nextWallY[sideIdx];

        float depth01 = Mathf.Clamp01((diveStartY - y - WallStartDepth) / WallRampDepth);
        int idx = PickWallSprite(sideIdx, depth01);
        piecesSinceArch++;
        Sprite sprite = wallSprites[idx];
        float desiredScale = Random.Range(1.1f, 1.5f);
        float spriteW = sprite.bounds.size.x, spriteH = sprite.bounds.size.y;

        // Individual formations with open water between them; the gaps tighten a little with depth
        float gapLo = Mathf.Lerp(1.3f, 1.0f, depth01), gapHi = Mathf.Lerp(2.2f, 1.6f, depth01);
        nextWallY[sideIdx] -= Mathf.Max(1.6f, spriteH * desiredScale * Random.Range(gapLo, gapHi));

        // How far in from the screen edge this formation may reach (never past the wave line, so items stay safe)
        float cover = WallCoverage(y, WaveAt(y, sideIdx)) * Random.Range(0.8f, 1f);
        if (cover < 0.6f) return;                       // Still too shallow: this side stays open
        if (Random.value < 0.15f) return;               // Now and then a formation is simply missing

        // The whole formation sits inside the screen: it shrinks to fit rather than being cut by the edge
        float scale = Mathf.Min(desiredScale, (cover - ScreenEdgeInset) / spriteW);
        if (scale < 0.55f) return;
        float pieceW = spriteW * scale;

        var group = new GameObject("Wall Piece");
        group.transform.SetParent(transform, true);
        float centreX = view.transform.position.x;
        float edge = halfWidth - ScreenEdgeInset - pieceW; // Inner edge; the outer edge stops just short of the screen edge
        group.transform.position = new Vector3(centreX + side * edge, y, 0f);

        // Front piece: solid, its inner edge sits on the wave line
        bool flip = Random.value < 0.5f;
        var front = AddSprite(group.transform, sprite, new Vector2(side * pieceW * 0.5f, 0f), scale, -18,
            0f, flip, WallTone(0));
        front.gameObject.AddComponent<SpriteShapeCollider>(); // After flipX: the collider reads it in Awake

        spawned.Add((group, false));
    }

    // Level 2: halos on the glowing things painted on the piece, plus a few glowing plants on the column's edge
    void AddCaveGlows(Transform group, SpriteRenderer sr, bool mirrored)
    {
        Sprite sprite = sr.sprite;
        float toWorld = shaftScale / sprite.pixelsPerUnit;
        float flip = mirrored ? -1f : 1f;
        Vector2 centre = sr.transform.localPosition;
        Vector2 PixelToLocal(Vector2 p) =>
            centre + new Vector2((p.x - sprite.pivot.x) * toWorld * flip, (p.y - sprite.pivot.y) * toWorld);

        foreach (Vector2 p in CaveShaftCollider.GlowSpots(sprite))
        {
            var spot = new GameObject("Mushroom Glow");
            spot.transform.SetParent(group, false);
            spot.transform.localPosition = PixelToLocal(p);
            var glow = spot.AddComponent<GlowLight>();
            glow.glowColor = new Color(0.3f, 1f, 0.9f);
            glow.radius = 0.55f;
            glow.intensity = 0.4f;
            glow.pulseSpeed = Random.Range(1.2f, 2f);
            glow.drawItemAboveDarkness = false; // Only the halo: the rock itself stays dark around it
            glow.revealRadius = 0.9f;
        }

        // The glowing plant from the old Level 2 reef, now growing out of the cave wall
        if (glowPlant == null) return;
        float h = sprite.rect.height;
        int count = Random.Range(1, 3);
        for (int i = 0; i < count; i++)
        {
            float y = h * (i + Random.Range(0.25f, 0.75f)) / count;
            float reach = CaveShaftCollider.ReachAtPixelY(sprite, y);
            var plant = AddSprite(group, glowPlant, PixelToLocal(new Vector2(reach - 4f, y)),
                Random.Range(0.6f, 0.85f), -17, -flip * Random.Range(55f, 80f), Random.value < 0.5f, Color.white);
            var sway = plant.gameObject.AddComponent<ReefSway>();
            sway.amplitude = Random.Range(1.5f, 3f);
            sway.speed = Random.Range(0.6f, 1.1f);
            var glow = plant.gameObject.AddComponent<GlowLight>();
            glow.glowColor = new Color(0.18f, 0.75f, 1f);
            glow.radius = 0.72f;
            glow.intensity = 0.3f;
            glow.revealRadius = 1.25f;
        }
    }

    // One cave wall piece on side 0 (left) or 1 (right), flush with the screen edge, its top at nextShaftTop[side]
    void AddShaftPiece(int side, float halfWidth)
    {
        Sprite sprite = shaftSprites[shaftIndex[side] % shaftSprites.Length];
        float w = sprite.rect.width / ShaftTexelsPerUnit;
        float h = sprite.rect.height / ShaftTexelsPerUnit;
        float sign = side == 0 ? -1f : 1f;
        float x = view.transform.position.x + sign * (halfWidth + ShaftEdgeTuck - w * 0.5f);

        var group = new GameObject("Cave Wall");
        group.transform.SetParent(transform, true);
        // The root sits at the piece's bottom edge, so it is only cleaned up once all of it is above the screen
        group.transform.position = new Vector3(x, nextShaftTop[side] - h, 0f);
        var sr = AddSprite(group.transform, sprite, new Vector2(0f, h * 0.5f), shaftScale,
            shaftIndex[side] % 2 == 0 ? -19 : -18, 0f, side == 1, Color.white); // Right side: mirrored
        sr.gameObject.AddComponent<CaveShaftCollider>(); // After flipX: the collider reads it in Awake
        if (darkCave) AddCaveGlows(group.transform, sr, side == 1);
        spawned.Add((group, false));
        nextShaftTop[side] -= h - ShaftOverlapPx / ShaftTexelsPerUnit; // Pieces end between boulders
        shaftIndex[side]++;
    }

    // Each layer further from the water darker, so the wall has depth
    static Color WallTone(int layer)
    {
        float b = Mathf.Pow(0.82f, layer) * Random.Range(0.94f, 1f);
        return new Color(b, b, Mathf.Min(1f, b * 1.04f));
    }

    void AddReef(float halfWidth)
    {
        // Mostly alternate sides, sometimes stay on one side, rarely wall in both at once
        float side = Random.value < 0.72f ? -lastSide : lastSide;
        lastSide = side;
        BuildCluster(side, halfWidth, nextReefY);
        if (Random.value < 0.18f) BuildCluster(-side, halfWidth, nextReefY + Random.Range(-0.8f, 0.8f));
    }

    void BuildCluster(float side, float halfWidth, float y)
    {
        var group = new GameObject("Reef Cluster");
        group.transform.SetParent(transform, true);
        float x = view.transform.position.x + side * halfWidth * Random.Range(RockXMin, RockXMax);
        group.transform.position = new Vector3(x, y, 0f);

        // Main rock: random size, flip and tilt (the colliders follow), slightly different stone tone
        float rockScale = Random.Range(RockScaleMin, RockScaleMax);
        var stone = AddSprite(group.transform, rock, new Vector2(side * Random.Range(0f, 0.4f), Random.Range(-0.45f, -0.2f)) * Tight,
            rockScale, -18, Random.Range(-7f, 7f), Random.value < 0.5f, RandomTone(0.84f));
        stone.gameObject.AddComponent<SolidRock>(); // After flipX is set: the collider reads it in Awake

        // Smaller second boulder pressed against the first, towards the wall
        if (Random.value < 0.45f)
        {
            float s = Random.Range(PebbleScaleMin, PebbleScaleMax);
            var pebble = AddSprite(group.transform, rock,
                new Vector2(side * Random.Range(0.9f, 1.5f), Random.Range(-0.9f, 0.9f)) * Tight,
                s, -19, Random.Range(-14f, 14f), Random.value < 0.5f, RandomTone(0.78f));
            pebble.gameObject.AddComponent<SolidRock>();
        }

        // 1-3 plants, each a different sprite, placed on top of the rock or beside it
        if (plants.Length > 0)
        {
            int count = Random.Range(1, Mathf.Min(3, plants.Length) + 1);
            int start = Random.Range(0, plants.Length);
            for (int i = 0; i < count; i++)
            {
                Sprite sprite = plants[(start + i) % plants.Length];
                bool onTop = Random.value < 0.55f;
                Vector2 pos = onTop
                    ? new Vector2(side * Random.Range(-0.5f, 0.7f), Random.Range(0.35f, 0.95f))
                    : new Vector2(-side * Random.Range(0.5f, 1.6f), Random.Range(-0.45f, 0.35f));
                var plant = AddSprite(group.transform, sprite, pos * Tight, Random.Range(PlantScaleMin, PlantScaleMax),
                    Random.Range(-20, -15), Random.Range(-6f, 6f), Random.value < 0.5f, RandomTone(0.8f));
                var sway = plant.gameObject.AddComponent<ReefSway>();
                sway.amplitude = Random.Range(1.5f, 4f);
                sway.speed = Random.Range(0.6f, 1.3f);
            }
        }

        // Glowing plant (lights the dark in Level 2): not every cluster, not in a fixed spot
        if (glowPlant != null && Random.value < 0.3f)
        {
            var plant = AddSprite(group.transform, glowPlant, new Vector2(-side * Random.Range(1.0f, 1.9f), Random.Range(-0.4f, 0.25f)) * Tight,
                Random.Range(0.75f, 1.0f), -17, Random.Range(-5f, 5f), Random.value < 0.5f, Color.white);
            var glow = plant.gameObject.AddComponent<GlowLight>();
            glow.glowColor = new Color(0.18f, 0.75f, 1f);
            glow.radius = 0.72f;
            glow.intensity = 0.28f;
            glow.revealRadius = 1.25f;
        }

        reefIndex++;
        spawned.Add((group, false));
    }

    void AddHazard(float halfWidth)
    {
        bool floating = hazardIndex % 2 == 0;
        ContactHazard prefab = floating ? jellyfish : seaUrchin;
        float side = hazardIndex % 4 < 2 ? -1f : 1f;
        hazardIndex++;
        if (prefab == null) return;

        float x = view.transform.position.x + side * halfWidth * (floating ? 0.31f : 0.58f);
        if (wallMode) // Never inside the wall (Level 1 walls creep inward)
        {
            float limit = ItemHalfWidthAt(nextHazardY) - 0.4f;
            x = Mathf.Clamp(x, view.transform.position.x - limit, view.transform.position.x + limit);
        }
        ContactHazard hazard = Instantiate(prefab, new Vector3(x, nextHazardY, 0f), Quaternion.identity, transform);
        spawned.Add((hazard.gameObject, true));
    }

    // ---------- Level 1 boss fight seabed ----------
    // When the boss sequence starts the side walls fade away and a seabed rises into the bottom corners,
    // leaving the middle of the screen open for the fight.
    const float ArenaWidthFrac = 0.15f;       // Each corner cluster's share of the screen width
    const float ArenaFadeTime = 1f, ArenaRiseTime = 1.6f;

    public static void BeginBossArena()
    {
        // Level 1 only: in Level 2's cave the walls stay for the octopus fight
        if (Instance != null && Instance.wallMode && !Instance.darkCave) Instance.StartCoroutine(Instance.BossArenaRoutine());
    }

    IEnumerator BossArenaRoutine()
    {
        // Walls stop being solid at once and fade out
        var fading = new List<(SpriteRenderer sr, Color color)>();
        var wallRoots = new List<GameObject>();
        foreach (var entry in spawned)
        {
            if (entry.root == null || entry.hazard) continue;
            wallRoots.Add(entry.root);
            foreach (Collider c in entry.root.GetComponentsInChildren<Collider>()) c.enabled = false;
            foreach (SpriteRenderer sr in entry.root.GetComponentsInChildren<SpriteRenderer>()) fading.Add((sr, sr.color));
        }

        GameObject arena = BuildBossArena();

        float t = 0f;
        float total = Mathf.Max(ArenaFadeTime, ArenaRiseTime);
        Vector3 arenaTarget = arena != null ? arena.transform.position : Vector3.zero;
        float drop = arena != null ? arenaDropDistance : 0f;
        if (arena != null) arena.transform.position = arenaTarget + Vector3.down * drop; // Starts below the screen
        while (t < total)
        {
            t += Time.deltaTime;
            float fade = 1f - Mathf.Clamp01(t / ArenaFadeTime);
            foreach (var f in fading)
            {
                if (f.sr == null) continue;
                Color c = f.color;
                c.a *= fade;
                f.sr.color = c;
            }
            if (arena != null)
            {
                float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / ArenaRiseTime));
                arena.transform.position = arenaTarget + Vector3.down * drop * (1f - rise);
            }
            yield return null;
        }

        foreach (GameObject root in wallRoots) if (root != null) Destroy(root);
        spawned.RemoveAll(e => e.root == null || !e.hazard);
    }

    private float arenaDropDistance;

    GameObject BuildBossArena()
    {
        Sprite reef = Resources.Load<Sprite>("BossArena/boss_reef");
        if (reef == null) return null;
        Sprite skull = Resources.Load<Sprite>("BossArena/boss_skull");
        Sprite pedestal = Resources.Load<Sprite>("BossArena/boss_pedestal");

        float halfW = view.orthographicSize * view.aspect;
        float bottom = view.transform.position.y - view.orthographicSize;
        float centreX = view.transform.position.x;

        float scale = halfW * 2f * ArenaWidthFrac / reef.bounds.size.x;
        float w = reef.bounds.size.x * scale, h = reef.bounds.size.y * scale;
        arenaDropDistance = h + 0.5f;

        var arena = new GameObject("Boss Arena Seabed");
        arena.transform.SetParent(transform, true);
        arena.transform.position = new Vector3(centreX, bottom, 0f);

        // The sprite's right-hand ledge sits about 27% of its width right of centre, its top ~11% of its height above centre
        const float ledgeX = 0.27f, ledgeTop = 0.11f;
        const float sink = 0.07f;                              // The rounded bottom dips below the screen edge, so it sits on the floor

        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            bool flip = i == 1;                                // Right cluster is mirrored, so the two don't look cloned
            Vector3 pos = new Vector3(side * (halfW - w * 0.5f), h * (0.5f - sink), 0f);
            var group = new GameObject(i == 0 ? "Seabed Left" : "Seabed Right");
            group.transform.SetParent(arena.transform, false);
            group.transform.localPosition = pos;

            var body = AddSprite(group.transform, reef, Vector2.zero, scale, -18, 0f, flip, Color.white);
            body.gameObject.AddComponent<SpriteShapeCollider>();

            float ledgeLocalX = (flip ? -ledgeX : ledgeX) * w;
            float ledgeY = ledgeTop * h;
            if (i == 0 && pedestal != null)
            {
                float ps = scale * 0.75f;
                float ph = pedestal.bounds.size.y * ps;
                var ped = AddSprite(group.transform, pedestal, new Vector2(ledgeLocalX, ledgeY + ph * 0.5f - 0.06f), ps, -19, 0f, false, Color.white);
                var sway = ped.gameObject.AddComponent<ReefSway>();
                sway.amplitude = 1.5f;
                sway.speed = 0.8f;
            }
            else if (i == 1 && skull != null)
            {
                float ss = scale * 0.7f;
                float sh = skull.bounds.size.y * ss;
                AddSprite(group.transform, skull, new Vector2(ledgeLocalX, ledgeY + sh * 0.5f - 0.05f), ss, -17, 0f, true, Color.white);
            }
        }
        return arena;
    }

    void RemoveSpawned(float highestY, bool clearHazards)
    {
        for (int i = spawned.Count - 1; i >= 0; i--)
        {
            var entry = spawned[i];
            if (entry.root == null)
            {
                spawned.RemoveAt(i);
                continue;
            }
            if (entry.root.transform.position.y <= highestY && (!clearHazards || !entry.hazard)) continue;

            Destroy(entry.root);
            spawned.RemoveAt(i);
        }
    }

    // Slightly different brightness and a touch of blue/green per piece
    static Color RandomTone(float minBrightness)
    {
        float b = Random.Range(minBrightness, 1f);
        return new Color(b * Random.Range(0.92f, 1f), b * Random.Range(0.95f, 1f), b);
    }

    static SpriteRenderer AddSprite(Transform parent, Sprite sprite, Vector2 offset, float scale, int sortOrder,
        float tilt, bool flipX, Color tint)
    {
        var item = new GameObject(sprite.name);
        item.transform.SetParent(parent, false);
        item.transform.localPosition = offset;
        item.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
        item.transform.localScale = new Vector3(scale, scale, 1f);
        var visual = item.AddComponent<SpriteRenderer>();
        visual.sprite = sprite;
        visual.sortingOrder = sortOrder;
        visual.flipX = flipX;
        visual.color = tint;
        return visual;
    }
}
