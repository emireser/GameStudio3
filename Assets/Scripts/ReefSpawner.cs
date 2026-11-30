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

    private readonly List<(GameObject root, bool hazard)> spawned = new();
    private Camera view;
    private float nextReefY;
    private float nextHazardY;
    private int reefIndex;
    private int hazardIndex;
    private bool wasDiving;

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
    }

    void Update()
    {
        float cameraY = view.transform.position.y;
        float halfHeight = view.orthographicSize;
        if (diveCamera.isDiving)
        {
            float spawnLine = cameraY - halfHeight - 2f;
            float halfWidth = halfHeight * view.aspect;
            while (nextReefY >= spawnLine)
            {
                AddReef(halfWidth);
                nextReefY -= 4f;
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

    void AddReef(float halfWidth)
    {
        float side = reefIndex % 2 == 0 ? -1f : 1f;
        var group = new GameObject("Reef Cluster");
        group.transform.SetParent(transform, true);
        group.transform.position = new Vector3(view.transform.position.x + side * halfWidth * 0.80f, nextReefY, 0f);

        var stone = AddSprite(group.transform, rock, new Vector2(side * 0.22f, -0.32f), 2.5f, -18);
        stone.gameObject.AddComponent<SolidRock>();
        if (plants.Length > 0)
        {
            AddSprite(group.transform, plants[(reefIndex * 2) % plants.Length],
                new Vector2(side * 0.37f, 0.55f), 1.75f, -19);
            AddSprite(group.transform, plants[(reefIndex * 2 + 1) % plants.Length],
                new Vector2(-side * 0.6f, 0.1f), 1.15f, -17);
        }
        if (reefIndex % 3 == 1 && glowPlant != null)
        {
            var plant = AddSprite(group.transform, glowPlant, new Vector2(-side * 1.2f, -0.15f), 1.15f, -17);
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
        ContactHazard hazard = Instantiate(prefab, new Vector3(x, nextHazardY, 0f), Quaternion.identity, transform);
        spawned.Add((hazard.gameObject, true));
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

    static SpriteRenderer AddSprite(Transform parent, Sprite sprite, Vector2 offset, float scale, int sortOrder)
    {
        var item = new GameObject(sprite.name);
        item.transform.SetParent(parent, false);
        item.transform.localPosition = offset;
        item.transform.localScale = new Vector3(scale, scale, 1f);
        var visual = item.AddComponent<SpriteRenderer>();
        visual.sprite = sprite;
        visual.sortingOrder = sortOrder;
        return visual;
    }
}
