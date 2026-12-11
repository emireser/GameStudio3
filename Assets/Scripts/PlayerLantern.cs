using UnityEngine;

// The diver carries a light in every level: the diving flashlight from Resources/Flashlight (made in Blender, see
// Blender/make_flashlight.py), or, if that is missing, the small lantern drawn below. It glows warm around the diver and throws a beam
// in the aim direction (the same way the harpoon flies); in Level 2 the beam cuts through the DarknessOverlay.
// No art needed: the lantern sprite is drawn in code as small pixel art.
// Level 2's player has it in the scene; in other scenes it is added to the player automatically.
public class PlayerLantern : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        PlayerMovement p = FindFirstObjectByType<PlayerMovement>();
        if (p == null || p.GetComponent<PlayerLantern>() != null) return;
        p.gameObject.AddComponent<PlayerLantern>().player = p;
    }

    public static PlayerLantern Instance { get; private set; }

    public PlayerMovement player;

    [Header("Beam")]
    public float beamLength = 7.5f;        // A short, wide torch beam
    public float beamHalfAngle = 30f;      // Degrees: a wide triangle that opens out from the lens
    public float beamTurnSpeed = 8f;       // How quickly the beam follows the stick
    [Range(0f, 1f)] public float beamStrength = 0.9f;

    [Header("Lantern")]
    public Vector2 handOffset = new Vector2(0.2f, -0.02f); // The diver's hand (right-facing sprite); mirrored when facing left
    [Tooltip("Top of the diver's helmet, in diver-sprite pixels from the bottom-centre of its 64x64 frame (facing right). The flashlight stands here.")]
    public Vector2 headMount = new Vector2(5.5f, 59.5f);
    public float lanternSize = 0.45f;      // World height of the lantern sprite (18 px at the diver's 40 px per unit)
    public Color lightColor = new Color(1f, 0.82f, 0.45f, 1f);
    public float haloRadius = 1.3f;
    [Range(0f, 1f)] public float haloIntensity = 0.45f;
    public float flicker = 0.08f;
    public int sortingOrder = 112;

    // Where the beam starts (the lens); worked out once per frame, DarknessOverlay asks for it per texel
    public Vector3 BeamOrigin => originValid ? origin : LensWorld();
    public bool BeamShown { get; private set; }
    private Vector3 origin;
    private bool originValid;
    private float cosEdge, cosSoft;        // Beam sides as cosines (no Acos per texel)
    Vector3 LensWorld() => lantern == null ? transform.position
        : flashlight != null ? lantern.TransformPoint(lensLocal) : lantern.position;
    public Vector3 BeamDirection { get; private set; } = Vector3.right;
    public float FlickerFactor { get; private set; } = 1f;

    private Transform lantern;
    private SpriteRenderer halo;
    private SpriteRenderer beam;           // Visible light cone (dark levels only): soft outer glow
    private SpriteRenderer beamCore;       // and a narrower bright core
    private Transform[] motes;             // Dust specks drifting in the beam
    private Vector3[] moteState;           // (along 0..1, across -1..1, phase)
    private Transform hand;                // The diver's sprite: the lantern follows its bob and tilt
    private float swing;
    private SpriteRenderer flashlight;     // The diving flashlight (Resources/Flashlight, made in Blender), if present
    private Vector3 lensLocal;             // Its lens, in the flashlight's local space: the beam starts here

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        if (player == null) player = GetComponent<PlayerMovement>();
        BuildLantern();
        // Lit levels (Level 1): the torch is only carried, it throws no light. In the dark the lens only gets a
        // small glint, no circle of light around the diver.
        if (DarknessOverlay.Instance == null) halo.enabled = false;
        else { haloRadius = 0.16f; haloIntensity = 0.7f; }
    }

    void BuildLantern()
    {
        GameObject go = new GameObject("Lantern");
        hand = player != null && player.spriteRend != null ? player.spriteRend.transform : transform;
        go.transform.SetParent(hand, false);
        lantern = go.transform;
        Vector3 ps = hand.lossyScale;
        lantern.localScale = new Vector3(1f / Mathf.Max(Mathf.Abs(ps.x), 0.001f), 1f / Mathf.Max(Mathf.Abs(ps.y), 0.001f), 1f);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = sortingOrder;
        Sprite torch = Resources.Load<Sprite>("Flashlight/flashlight");
        if (torch != null)
        {
            // Held in the hand and pointed where the diver aims; cool white-cyan light from its lens
            go.name = "Flashlight";
            sr.sprite = torch;
            flashlight = sr;
            lensLocal = new Vector3(torch.bounds.max.x - 0.02f, torch.bounds.center.y, 0f);
            lightColor = new Color(0.75f, 0.95f, 1f, 1f);
        }
        else
        {
            Texture2D tex = DrawLanternTexture();
            sr.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.85f), tex.height / lanternSize, 0, SpriteMeshType.FullRect);
        }

        GameObject h = new GameObject("LanternHalo");
        h.transform.SetParent(lantern, false);
        h.transform.localPosition = flashlight != null ? lensLocal : new Vector3(0f, -lanternSize * 0.45f, 0f);
        halo = h.AddComponent<SpriteRenderer>();
        halo.sprite = LightTextures.Glow();
        halo.sortingOrder = sortingOrder - 1;

        // In the dark the beam is also drawn, a soft warm cone, so you can see where the lantern points
        if (DarknessOverlay.Instance != null)
        {
            GameObject b = new GameObject("LanternBeam");
            beam = b.AddComponent<SpriteRenderer>();
            beam.sprite = BeamSprite(false);
            beam.sortingOrder = sortingOrder - 3;
            beamCore = new GameObject("LanternBeamCore").AddComponent<SpriteRenderer>();
            beamCore.transform.SetParent(b.transform, false);
            beamCore.sprite = BeamSprite(true);
            beamCore.sortingOrder = sortingOrder - 2;

            Sprite speck = MoteSprite();
            motes = new Transform[22];
            moteState = new Vector3[motes.Length];
            for (int i = 0; i < motes.Length; i++)
            {
                var m = new GameObject("BeamMote").AddComponent<SpriteRenderer>();
                m.sprite = speck;
                m.sortingOrder = sortingOrder - 1;
                motes[i] = m.transform;
                moteState[i] = new Vector3(Random.value, Random.Range(-1f, 1f), Random.value * 10f);
            }
        }
    }

    void OnDestroy()
    {
        if (beam != null) Destroy(beam.gameObject);
        if (motes != null) foreach (Transform m in motes) if (m != null) Destroy(m.gameObject);
    }

    void LateUpdate()
    {
        if (lantern == null) return;

        // Hidden in the boat until the diver jumps in
        bool shown = player == null || (player.HasDived && player.DiverVisible);
        lantern.gameObject.SetActive(shown);
        BeamShown = shown && beam != null;
        if (beam != null) beam.gameObject.SetActive(shown);
        if (motes != null) foreach (Transform m in motes) m.gameObject.SetActive(shown);
        originValid = false;
        if (!shown) return;

        bool left = player != null && player.FacingLeft;
        Vector3 aim = player != null ? player.AimDirection : Vector3.right;
        if (aim.sqrMagnitude < 0.01f) aim = left ? Vector3.left : Vector3.right;

        // Smoothly turn the beam toward the aim direction
        BeamDirection = Vector3.Slerp(BeamDirection, aim.normalized, Time.deltaTime * beamTurnSpeed).normalized;

        // Lantern hangs from the hand and swings a little
        swing = Mathf.Sin(Time.time * 3f) * 8f;
        Vector3 hs = hand.lossyScale;
        float sx = Mathf.Max(Mathf.Abs(hs.x), 0.001f), sy = Mathf.Max(Mathf.Abs(hs.y), 0.001f);
        if (flashlight != null && player != null && player.spriteRend != null && player.spriteRend.sprite != null)
        {
            // Strapped onto the helmet: follows the diver's bob, tilt and squash exactly
            // The diver frames' pivot is the bottom-centre of the 64x64 canvas, so canvas pixels / ppu = local units
            float ppu = player.spriteRend.sprite.pixelsPerUnit;
            float mx = headMount.x / ppu, my = headMount.y / ppu;
            lantern.localPosition = new Vector3(player.spriteRend.flipX ? -mx : mx, my, -0.1f);
        }
        else lantern.localPosition = new Vector3((left ? -handOffset.x : handOffset.x) / sx, handOffset.y / sy, -0.1f);
        lantern.localScale = new Vector3(1f / sx, 1f / sy, 1f); // Stays the same size while the diver squashes
        if (flashlight != null)
        {
            // Sits on its base (the sprite's pivot) and points along the beam. Aiming left it is mirrored
            // instead of turned upside down, so it stays the right way up on the helmet.
            float angle = Mathf.Atan2(BeamDirection.y, BeamDirection.x) * Mathf.Rad2Deg;
            bool back = Mathf.Abs(angle) > 90f;
            flashlight.flipX = back;
            lantern.rotation = Quaternion.Euler(0f, 0f, back ? angle - 180f : angle);
            Bounds b = flashlight.sprite.bounds;
            lensLocal = new Vector3(back ? -(b.max.x - 0.02f) : b.max.x - 0.02f, b.center.y, 0f);
            halo.transform.localPosition = lensLocal;
        }
        else lantern.localRotation = Quaternion.Euler(0f, 0f, swing);

        FlickerFactor = 1f + (Mathf.PerlinNoise(Time.time * 9f, 3f) - 0.5f) * 2f * flicker;

        Color c = lightColor;
        c.a = haloIntensity * FlickerFactor;
        halo.color = c;
        float s = haloRadius * 2f * FlickerFactor;
        halo.transform.localScale = new Vector3(s, s, 1f) / Mathf.Max(lantern.lossyScale.x, 0.001f);

        origin = LensWorld();
        originValid = true;
        float half = beamHalfAngle * FlickerFactor * Mathf.Deg2Rad;
        cosEdge = Mathf.Cos(half);
        cosSoft = Mathf.Cos(half * 0.55f);

        if (beam != null)
        {
            Vector3 o = origin;
            float ang = Mathf.Atan2(BeamDirection.y, BeamDirection.x) * Mathf.Rad2Deg;
            beam.transform.position = new Vector3(o.x, o.y, o.z - 0.05f);
            beam.transform.rotation = Quaternion.Euler(0f, 0f, ang);
            float width = 2f * beamLength * Mathf.Tan(half);
            beam.transform.localScale = new Vector3(beamLength, width * 2f, 1f); // Sprite is 1 x 0.5 units
            Color bc = lightColor;
            bc.a = 0.26f * FlickerFactor;
            beam.color = bc;
            Color cc = Color.Lerp(lightColor, Color.white, 0.5f);
            cc.a = 0.32f * FlickerFactor;
            beamCore.color = cc;

            // Dust drifting slowly through the light; brightest near the lens, gone at the far end
            Vector3 dir = BeamDirection, side = new Vector3(-dir.y, dir.x, 0f);
            for (int i = 0; i < motes.Length; i++)
            {
                Vector3 st = moteState[i];
                st.x += Time.deltaTime * 0.025f;
                st.y += Mathf.Sin(Time.time * 0.7f + st.z) * Time.deltaTime * 0.08f;
                if (st.x > 1f) st = new Vector3(0.05f, Random.Range(-1f, 1f), Random.value * 10f);
                moteState[i] = st;
                float along = st.x * beamLength * 0.9f;
                float across = Mathf.Clamp(st.y, -1f, 1f) * along * Mathf.Tan(half) * 0.8f;
                motes[i].position = o + dir * along + side * across + new Vector3(0f, 0f, -0.06f);
                float twinkle = 0.6f + 0.4f * Mathf.Sin(Time.time * 2.3f + st.z * 3f);
                var msr = motes[i].GetComponent<SpriteRenderer>();
                Color mc = Color.white;
                mc.a = 0.5f * twinkle * Mathf.Pow(1f - st.x, 1.2f) * Mathf.Clamp01(st.x * 12f) * (1f - Mathf.Abs(st.y) * 0.5f);
                msr.color = mc;
                float sz = 0.03f + 0.03f * Mathf.Repeat(st.z, 1f);
                motes[i].localScale = new Vector3(sz, sz, 1f);
            }
        }
    }

    // One soft white dot for the dust specks (1 unit across)
    static Sprite moteSprite;
    static Sprite MoteSprite()
    {
        if (moteSprite != null) return moteSprite;
        Sprite g = LightTextures.Glow();
        return moteSprite = g;
    }

    // A 1 x 1 unit cone, pivot at the left middle: bright near the lantern, fading out to the tip and the sides
    static Sprite beamSprite, coreSprite;
    // A cone 1 unit long and 0.5 tall, pivot at the left middle (the lens). The outer one has soft, feathered
    // sides; the core is a narrower bright streak down the middle. Both start at a point and widen straight out,
    // and fade slowly towards the far end, like a real torch.
    static Sprite BeamSprite(bool core)
    {
        if (core && coreSprite != null) return coreSprite;
        if (!core && beamSprite != null) return beamSprite;
        const int W = 192, H = 96;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            float u = (x + 0.5f) / W;                         // 0 at the lens, 1 at the far end
            float v = Mathf.Abs((y + 0.5f) / H - 0.5f) * 2f;  // 0 on the axis, 1 at the cone's widest
            float rel = v / Mathf.Max(u, 0.004f);             // 0 on the axis, 1 on the cone's side
            float a;
            if (core)
            {
                float k = Mathf.Clamp01(1f - rel / 0.45f);
                a = k * k * Mathf.Pow(1f - u, 1.6f) * Mathf.Clamp01(u * 30f);
            }
            else
            {
                float side = 1f - Mathf.SmoothStep(0.55f, 1f, rel);     // Feathered edge
                a = side * (0.55f + 0.45f * (1f - rel)) * Mathf.Pow(1f - u, 0.9f) * Mathf.Clamp01(u * 25f);
            }
            px[y * W + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
        }
        tex.SetPixels32(px);
        tex.Apply();
        Sprite sp = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0f, 0.5f), W, 0, SpriteMeshType.FullRect);
        if (core) coreSprite = sp; else beamSprite = sp;
        return sp;
    }

    // 0..1 light from the beam at a world position (used by DarknessOverlay)
    public float BeamLightAt(float px, float py)
    {
        Vector3 o = BeamOrigin;
        float vx = px - o.x, vy = py - o.y;
        float d2 = vx * vx + vy * vy;
        if (d2 > beamLength * beamLength) return 0f;
        if (d2 < 0.0001f) return beamStrength;
        float d = Mathf.Sqrt(d2);
        float cos = (vx * BeamDirection.x + vy * BeamDirection.y) / d;
        if (cos <= cosEdge) return 0f;
        float edge = Mathf.SmoothStep(0f, 1f, (cos - cosEdge) / Mathf.Max(cosSoft - cosEdge, 0.0001f)); // Feathered sides
        float fall = Mathf.Pow(1f - d / beamLength, 0.8f);                                             // Reaches far
        return edge * fall * beamStrength;
    }

    // 12x18 pixel-art lantern: ring handle, brass cap, iron cage over warm glass with a bright flame, brass base
    static Texture2D DrawLanternTexture()
    {
        string[] rows =
        {
            "....HHHH....",
            "...H....H...",
            "...H....H...",
            "....HHHH....",
            "..BBBBBBBB..",
            ".BbbbbbbbbB.",
            ".FYYFYYFYYF.",
            ".FYYFWWFYYF.",
            ".FYWFWWFWYF.",
            ".FYWWWWWWYF.",
            ".FYYWWWWYYF.",
            ".FOYYWWYYOF.",
            ".FOOYYYYOOF.",
            ".FFFFFFFFFF.",
            ".BbbbbbbbbB.",
            "..BBBBBBBB..",
            "....BBBB....",
            "............",
        };
        int w = rows[0].Length, h = rows.Length;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < h; y++)
        {
            string row = rows[h - 1 - y]; // Texture rows go bottom-up
            for (int x = 0; x < w; x++)
            {
                Color c;
                switch (row[x])
                {
                    case 'H': c = new Color(0.35f, 0.33f, 0.3f); break;   // Handle
                    case 'F': c = new Color(0.22f, 0.2f, 0.18f); break;   // Iron frame
                    case 'Y': c = new Color(1f, 0.78f, 0.3f); break;      // Glass
                    case 'W': c = new Color(1f, 0.97f, 0.8f); break;      // Flame core
                    case 'O': c = new Color(1f, 0.55f, 0.15f); break;     // Warm bottom
                    case 'B': c = new Color(0.55f, 0.38f, 0.16f); break;  // Brass
                    case 'b': c = new Color(0.82f, 0.62f, 0.3f); break;   // Brass highlight
                    default: c = new Color(0f, 0f, 0f, 0f); break;
                }
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply();
        return tex;
    }
}
