using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

/// <summary>
/// Ambient life for the island (visual only, no gameplay): birds that fly in and perch on items, bees that live in the
/// beehive and visit flowers, and butterflies that drift between flowers. They follow the anchors on item prefabs
/// (<see cref="GardenAnchors"/>) and keep away at night. Added by GardenDesigner.Start.
/// Prefabs: Resources/GardenAmbience/{Bird,Bee,Butterfly}, built by GardenPrefabBuilder from Forma models.
/// </summary>
public class GardenAmbience : MonoBehaviour
{
    public const string Folder = "GardenAmbience";

    [Header("Birds")]
    public int MaxBirds = 2;
    [Tooltip("Seconds between two birds arriving.")]
    public Vector2 BirdEvery = new Vector2(12f, 35f);
    [Tooltip("Seconds a bird stays.")]
    public Vector2 BirdStay = new Vector2(15f, 45f);
    [Tooltip("Chance a bird lands on the grass to peck instead of on an item.")]
    [Range(0f, 1f)] public float BirdGroundChance = 0.3f;
    public float BirdScale = 1.25f;

    [Header("Bees")]
    public int BeesPerHive = 2;
    public int MaxBees = 4;
    public float BeeScale = 2f;

    [Header("Butterflies")]
    public int MaxButterflies = 2;
    public Vector2 ButterflyEvery = new Vector2(8f, 25f);
    public float ButterflyScale = 2f;
    public Color[] ButterflyColors =
    {
        new Color(1f, 0.62f, 0.25f), new Color(0.45f, 0.7f, 1f), new Color(1f, 0.92f, 0.45f),
        new Color(1f, 0.98f, 0.95f), new Color(1f, 0.62f, 0.78f), new Color(0.72f, 0.6f, 1f),
    };

    [Header("Day")]
    public int NightStartsHour = 19;
    public int NightEndsHour = 6;

    internal GardenDesigner D;
    internal readonly List<Transform> Perches = new List<Transform>();
    internal readonly List<Transform> Flowers = new List<Transform>();
    internal readonly List<Transform> Homes = new List<Transform>();
    /// <summary>Anchors in use (one bird per perch, one critter per flower).</summary>
    internal readonly HashSet<Transform> Claimed = new HashSet<Transform>();
    internal Vector3 Center;
    internal float Radius = 3f;
    internal bool Night;

    readonly List<Critter> critters = new List<Critter>();
    GameObject birdPrefab, beePrefab, butterflyPrefab;
    Transform container;
    float refreshIn, nextBird, nextButterfly, nextWildBee;

    void Start()
    {
        D = GetComponent<GardenDesigner>();
        if (D == null) D = GardenDesigner.Instance;
        birdPrefab = Resources.Load<GameObject>(Folder + "/Bird");
        beePrefab = Resources.Load<GameObject>(Folder + "/Bee");
        butterflyPrefab = Resources.Load<GameObject>(Folder + "/Butterfly");
        container = new GameObject("GardenAmbience").transform;
        nextBird = Time.time + Random.Range(3f, 10f);
        nextButterfly = Time.time + Random.Range(2f, 6f);
        nextWildBee = Time.time + Random.Range(5f, 15f);
    }

    void OnDestroy()
    {
        if (container != null) Destroy(container.gameObject);
    }

    void Update()
    {
        if (D == null) return;
        float dt = Time.deltaTime;
        refreshIn -= dt;
        if (refreshIn <= 0f)
        {
            refreshIn = 2f;
            Refresh();
            SpawnWhatsMissing();
        }
        for (int i = critters.Count - 1; i >= 0; i--)
        {
            var c = critters[i];
            c.Tick(dt);
            if (!c.Gone) continue;
            c.Release();
            critters.RemoveAt(i);
        }
    }

    void Refresh()
    {
        GardenAnchors.Collect(D, GardenAnchors.BirdLanding, Perches);
        GardenAnchors.Collect(D, GardenAnchors.Flower, Flowers);
        GardenAnchors.Collect(D, GardenAnchors.BeeHome, Homes);

        Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        foreach (var c in D.Cells)
        {
            if (!c.HasGround) continue;
            var p = D.CellTopWorld(c.Pos);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        if (min.x <= max.x)
        {
            Center = (min + max) * 0.5f;
            Radius = Mathf.Max(2f, Vector3.Distance(new Vector3(min.x, 0f, min.z), new Vector3(max.x, 0f, max.z)) * 0.5f);
        }

        int h = DateTime.Now.Hour;
        Night = NightStartsHour > NightEndsHour ? h >= NightStartsHour || h < NightEndsHour
                                                : h >= NightStartsHour && h < NightEndsHour;
    }

    void SpawnWhatsMissing()
    {
        if (Night) return;
        int birds = 0, bees = 0, butterflies = 0, wildBees = 0;
        var housed = new Dictionary<Transform, int>();
        foreach (var c in critters)
        {
            if (c is BirdCritter) birds++;
            else if (c is ButterflyCritter) butterflies++;
            else if (c is BeeCritter b)
            {
                bees++;
                if (b.Home == null) wildBees++;
                else housed[b.Home] = housed.TryGetValue(b.Home, out int n) ? n + 1 : 1;
            }
        }

        if (birdPrefab != null && birds < MaxBirds && Time.time >= nextBird)
        {
            nextBird = Time.time + Random.Range(BirdEvery.x, BirdEvery.y);
            var bird = new BirdCritter();
            if (bird.Begin(this, Make(birdPrefab, BirdScale))) critters.Add(bird);
        }

        if (beePrefab != null)
        {
            // Bees live in hives: a few per hive. Without a hive, now and then a wild bee comes for the flowers.
            foreach (var home in Homes)
            {
                housed.TryGetValue(home, out int n);
                for (; n < BeesPerHive && bees < MaxBees; n++, bees++)
                {
                    var bee = new BeeCritter { Home = home };
                    bee.Begin(this, Make(beePrefab, BeeScale));
                    critters.Add(bee);
                }
            }
            if (Homes.Count == 0 && Flowers.Count > 0 && wildBees == 0 && bees < MaxBees && Time.time >= nextWildBee)
            {
                nextWildBee = Time.time + Random.Range(20f, 45f);
                var bee = new BeeCritter();
                bee.Begin(this, Make(beePrefab, BeeScale));
                critters.Add(bee);
            }
        }

        int wantButterflies = Flowers.Count > 0 ? MaxButterflies : Mathf.Min(1, MaxButterflies);
        if (butterflyPrefab != null && butterflies < wantButterflies && Time.time >= nextButterfly)
        {
            nextButterfly = Time.time + Random.Range(ButterflyEvery.x, ButterflyEvery.y);
            var b = new ButterflyCritter();
            b.Begin(this, Make(butterflyPrefab, ButterflyScale));
            b.Tint(ButterflyColors[Random.Range(0, ButterflyColors.Length)]);
            critters.Add(b);
        }
    }

    GameObject Make(GameObject prefab, float scale)
    {
        var go = Instantiate(prefab, container);
        go.transform.localScale = Vector3.one * scale;
        return go;
    }

    // ------------------------------------------------------------ helpers for the critters

    /// <summary>Off the island, up in the air: where critters come from and go to.</summary>
    internal Vector3 EdgePoint(float height)
    {
        float a = Random.Range(0f, Mathf.PI * 2f);
        return Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Radius + 4f) + Vector3.up * height;
    }

    /// <summary>A random free anchor from the list (not claimed by another critter).</summary>
    internal Transform PickFree(List<Transform> anchors, Transform not = null)
    {
        int n = anchors.Count;
        if (n == 0) return null;
        int start = Random.Range(0, n);
        for (int i = 0; i < n; i++)
        {
            var a = anchors[(start + i) % n];
            if (a != not && !Claimed.Contains(a) && GardenAnchors.Usable(a) && !ItemBusy(a)) return a;
        }
        return null;
    }

    /// <summary>A free grass cell's top, for birds that land on the ground.</summary>
    internal bool GroundSpot(out Vector3 at)
    {
        at = default;
        var free = new List<Vector2Int>();
        foreach (var c in D.Cells)
            if (c.HasGround && c.Occupant == null && c.TopTile != null && c.TopTile.Id != "Tile_Water") free.Add(c.Pos);
        if (free.Count == 0) return false;
        var pos = free[Random.Range(0, free.Count)];
        at = D.CellTopWorld(pos) + new Vector3(Random.Range(-0.25f, 0.25f), 0f, Random.Range(-0.25f, 0.25f));
        return true;
    }

    /// <summary>The player has picked up or selected the item this anchor belongs to.</summary>
    internal bool ItemBusy(Transform anchor)
    {
        var item = anchor != null ? anchor.GetComponentInParent<GardenItem>() : null;
        return item != null && (item == D.Selected || item == D.Moving);
    }

    /// <summary>Something big is close: the player dragging, or the mascot walking by.</summary>
    internal bool Disturbed(Vector3 p, float radius)
    {
        if (GardenEvents.Dragging && Flat(GardenEvents.DragPoint - p) < radius) return true;
        var m = MascotController.Instance;
        return m != null && m.isActiveAndEnabled && Flat(m.transform.position - p) < radius * 0.5f;
    }

    static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
}

// ================================================================================================================
// Critters
// ================================================================================================================

/// <summary>A body with two wings. The wings turn around the body's forward axis: positive raises the tips.</summary>
abstract class Critter
{
    public bool Gone;
    protected GardenAmbience A;
    protected Transform Root, Body, WingL, WingR;
    protected float Clock;
    protected readonly FlightPath Path = new FlightPath();
    float yawVel;

    protected void Setup(GardenAmbience a, GameObject go)
    {
        A = a;
        Root = go.transform;
        Body = Root.Find("Body");
        if (Body == null) Body = Root;
        WingL = Body.Find("WingL");
        WingR = Body.Find("WingR");
        Clock = Random.value * 10f;
    }

    public abstract void Tick(float dt);

    /// <summary>Lets go of its anchor and removes the GameObject.</summary>
    public virtual void Release()
    {
        if (Root != null) Object.Destroy(Root.gameObject);
    }

    protected void Wings(float degrees)
    {
        if (WingL != null) WingL.localRotation = Quaternion.Euler(0f, 0f, degrees);
        if (WingR != null) WingR.localRotation = Quaternion.Euler(0f, 0f, -degrees); // mirrored by its -1 x scale
    }

    /// <summary>Turns smoothly to face a horizontal direction.</summary>
    protected void Face(Vector3 dir, float dt, float smooth = 0.12f)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-6f) return;
        float target = Quaternion.LookRotation(dir).eulerAngles.y;
        float yaw = Mathf.SmoothDampAngle(Root.eulerAngles.y, target, ref yawVel, smooth);
        Root.rotation = Quaternion.Euler(0f, yaw, 0f);
    }
}

/// <summary>A gentle curved flight from A to B (quadratic Bézier) at a steady speed.</summary>
class FlightPath
{
    Vector3 a, b, c;
    float length, u;
    public bool Done => u >= 1f;
    public float Progress => u;

    public void Set(Vector3 from, Vector3 to, float arc)
    {
        a = from; c = to;
        Vector3 side = Vector3.Cross(Vector3.up, to - from).normalized * Random.Range(-0.3f, 0.3f) * Vector3.Distance(from, to);
        b = (from + to) * 0.5f + Vector3.up * arc + side;
        length = Mathf.Max(0.01f, (Vector3.Distance(a, b) + Vector3.Distance(b, c) + Vector3.Distance(a, c)) * 0.5f);
        u = 0f;
    }

    /// <summary>Moves on by <paramref name="distance"/>; returns the new point.</summary>
    public Vector3 Advance(float distance)
    {
        u = Mathf.Min(1f, u + distance / length);
        return Eval(u);
    }

    public Vector3 Eval(float t) => (1 - t) * (1 - t) * a + 2 * t * (1 - t) * b + t * t * c;
    public Vector3 Direction => Eval(Mathf.Min(1f, u + 0.02f)) - Eval(Mathf.Max(0f, u - 0.02f));
}

// ------------------------------------------------------------------------------------------------ bird

/// <summary>
/// Flies in from off the island, perches on a <see cref="GardenAnchors.BirdLanding"/> anchor (or pecks on the grass),
/// hops, turns and pecks for a while, then flies off. Leaves early when the player drags near it, the mascot walks
/// by, its item is picked up or removed, or night falls.
/// </summary>
class BirdCritter : Critter
{
    enum State { FlyIn, Perched, FlyOut }
    State state;
    Transform perch;
    Vector3 spot, home;
    bool onGround;
    float leaveAt, nextAction, actionT, actionLength;
    int action; // 0 none, 1 peck, 2 turn-hop, 3 look, 4 flutter
    float yawFrom, yawTo;
    float wing = -75f;

    public bool Begin(GardenAmbience a, GameObject go)
    {
        Setup(a, go);
        perch = Random.value >= A.BirdGroundChance ? A.PickFree(A.Perches) : null;
        if (perch != null) { spot = perch.position; A.Claimed.Add(perch); }
        else if (A.GroundSpot(out spot)) onGround = true;
        else { Gone = true; Object.Destroy(go); return false; }

        Root.position = A.EdgePoint(Random.Range(2f, 3.5f));
        Path.Set(Root.position, spot, 1.2f);
        state = State.FlyIn;
        return true;
    }

    public override void Release()
    {
        if (perch != null) A.Claimed.Remove(perch);
        base.Release();
    }

    public override void Tick(float dt)
    {
        Clock += dt;
        switch (state)
        {
            case State.FlyIn:
                if (perch != null && (!GardenAnchors.Usable(perch) || A.ItemBusy(perch))) { Leave(); break; }
                if (perch != null) { spot = perch.position; } // the item may have been nudged
                float slow = Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(0.75f, 1f, Path.Progress));
                Root.position = Path.Advance(2.2f * slow * dt);
                Face(Path.Direction, dt, 0.08f);
                // Flap hard, then glide in with the wings out
                wing = Path.Progress < 0.8f ? 15f + Mathf.Sin(Clock * Mathf.PI * 2f * 9f) * 55f : Mathf.Lerp(wing, 30f, dt * 8f);
                Body.localRotation = Quaternion.Euler(-10f * (1f - Path.Progress), 0f, 0f);
                if (Path.Done) Land();
                break;

            case State.Perched:
                if (perch != null && (!GardenAnchors.Usable(perch) || A.ItemBusy(perch))) { Leave(); break; }
                if (perch != null) Root.position = perch.position;
                if (Time.time >= leaveAt || A.Night || A.Disturbed(Root.position, 1.6f)) { Leave(); break; }
                wing = Mathf.Lerp(wing, -75f, dt * 10f);
                Idle(dt);
                break;

            case State.FlyOut:
                Root.position = Path.Advance(2.8f * dt);
                Face(Path.Direction, dt, 0.08f);
                wing = 15f + Mathf.Sin(Clock * Mathf.PI * 2f * 10f) * 55f;
                Body.localRotation = Quaternion.Euler(-12f, 0f, 0f);
                if (Path.Done) Gone = true;
                break;
        }
        Wings(wing);
    }

    void Land()
    {
        state = State.Perched;
        Root.position = spot;
        home = spot;
        leaveAt = Time.time + Random.Range(A.BirdStay.x, A.BirdStay.y);
        nextAction = Time.time + Random.Range(0.4f, 1.2f);
        Body.localRotation = Quaternion.identity;
        Body.localScale = new Vector3(1.1f, 0.85f, 1.1f); // a little squash on touchdown, eased out in Idle
    }

    void Leave()
    {
        if (state == State.FlyOut) return;
        if (perch != null) { A.Claimed.Remove(perch); perch = null; }
        state = State.FlyOut;
        Body.localScale = Vector3.one;
        Path.Set(Root.position, A.EdgePoint(Random.Range(3f, 4.5f)), 1.5f);
    }

    void Idle(float dt)
    {
        Body.localScale = Vector3.Lerp(Body.localScale, Vector3.one, dt * 10f);
        if (action == 0)
        {
            if (Time.time < nextAction) return;
            float r = Random.value;
            action = onGround ? (r < 0.45f ? 1 : r < 0.8f ? 2 : 3) : (r < 0.3f ? 1 : r < 0.6f ? 2 : r < 0.9f ? 3 : 4);
            actionT = 0f;
            actionLength = action == 1 ? 0.6f : action == 2 ? 0.28f : action == 3 ? 0.5f : 0.5f;
            yawFrom = Root.eulerAngles.y;
            yawTo = yawFrom + (Random.value < 0.5f ? -1f : 1f) * (action == 2 ? Random.Range(40f, 140f) : Random.Range(15f, 35f));
            if (action == 2 && onGround)
            {
                // A small hop forward on the grass (stays near where it landed)
                Vector3 step = Quaternion.Euler(0f, yawTo, 0f) * Vector3.forward * 0.08f;
                Vector3 to = Root.position + step;
                if ((to - home).sqrMagnitude < 0.3f * 0.3f) home = to; // `home` doubles as the hop target
            }
            return;
        }

        actionT += dt;
        float k = Mathf.Clamp01(actionT / actionLength);
        switch (action)
        {
            case 1: // peck, peck
                Body.localRotation = Quaternion.Euler(Mathf.Abs(Mathf.Sin(k * Mathf.PI * 2f)) * 40f, 0f, 0f);
                break;
            case 2: // turn with a hop
                Root.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(yawFrom, yawTo, k), 0f);
                if (onGround) Root.position = Vector3.Lerp(Root.position, home, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.035f);
                else Body.localPosition = Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.03f);
                break;
            case 3: // look around
                Root.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(yawFrom, yawTo, Mathf.Sin(k * Mathf.PI)), 0f);
                break;
            case 4: // ruffle the wings
                wing = -75f + Mathf.Sin(k * Mathf.PI) * 70f;
                break;
        }
        if (k >= 1f)
        {
            action = 0;
            Body.localRotation = Quaternion.identity;
            Body.localPosition = Vector3.zero;
            nextAction = Time.time + Random.Range(0.6f, 2.4f);
        }
    }
}

// ------------------------------------------------------------------------------------------------ bee

/// <summary>
/// Lives in a hive (<see cref="GardenAnchors.BeeHome"/>): comes out, buzzes from flower to flower, hovers or lands
/// on each, then goes home to rest. A wild bee (no hive) visits a few flowers and flies off the island.
/// </summary>
class BeeCritter : Critter
{
    public Transform Home;
    enum State { Resting, Flying, AtFlower, Leaving }
    State state;
    Transform flower;
    float until;
    int visitsLeft;
    bool landed;
    float scale;

    public void Begin(GardenAmbience a, GameObject go)
    {
        Setup(a, go);
        scale = Root.localScale.x;
        visitsLeft = Random.Range(3, 7);
        if (Home != null)
        {
            // Starts inside: pops out a moment later, so a hive's bees don't all leave at once
            Root.position = Home.position;
            Root.localScale = Vector3.zero;
            state = State.Resting;
            until = Time.time + Random.Range(0.5f, 8f);
        }
        else
        {
            Root.position = A.EdgePoint(Random.Range(1f, 2f));
            NextFlower();
        }
    }

    public override void Release()
    {
        if (flower != null) A.Claimed.Remove(flower);
        base.Release();
    }

    public override void Tick(float dt)
    {
        Clock += dt;
        if (Home != null && !GardenAnchors.Usable(Home)) Home = null; // hive removed: becomes a wild bee
        Wings(landed ? 10f + Mathf.Sin(Clock * 6f) * 8f : 25f + Mathf.Sin(Clock * Mathf.PI * 2f * 22f) * 35f);

        switch (state)
        {
            case State.Resting:
                if (Home == null) { Gone = true; break; }
                Root.position = Home.position;
                if (Time.time < until || A.Night) break;
                Root.localScale = Vector3.one * scale;
                visitsLeft = Random.Range(3, 7);
                NextFlower();
                break;

            case State.Flying:
            case State.Leaving:
                if (state == State.Flying && flower != null && !GardenAnchors.Usable(flower)) { NextFlower(); break; }
                Vector3 p = Path.Advance(0.75f * dt);
                // Bees wobble along their way
                Vector3 wobble = new Vector3(Mathf.Sin(Clock * 3.1f), Mathf.Sin(Clock * 5.3f) * 0.6f, Mathf.Cos(Clock * 2.7f)) * 0.03f;
                Root.position = p + wobble * Mathf.Sin(Path.Progress * Mathf.PI);
                Face(Path.Direction, dt, 0.1f);
                if (state == State.Leaving && Home != null && Path.Progress > 0.85f)
                    Root.localScale = Vector3.one * scale * Mathf.InverseLerp(1f, 0.85f, Path.Progress); // in through the door
                if (!Path.Done) break;
                if (state == State.Leaving)
                {
                    if (Home == null) { Gone = true; break; }
                    state = State.Resting;
                    Root.localScale = Vector3.zero;
                    until = Time.time + Random.Range(6f, 15f);
                }
                else
                {
                    state = State.AtFlower;
                    landed = Random.value < 0.4f;
                    until = Time.time + Random.Range(1.5f, 4f);
                }
                break;

            case State.AtFlower:
                if (!GardenAnchors.Usable(flower)) { NextFlower(); break; }
                Vector3 at = flower.position + Vector3.up * (landed ? 0.005f : 0.04f);
                if (!landed) at += new Vector3(Mathf.Sin(Clock * 4f), Mathf.Sin(Clock * 7f), Mathf.Cos(Clock * 3f)) * 0.008f;
                Root.position = at;
                if (Time.time < until && !A.Night) break;
                landed = false;
                if (--visitsLeft <= 0 || A.Night) GoHome();
                else NextFlower();
                break;
        }
    }

    void NextFlower()
    {
        var last = flower;
        if (flower != null) { A.Claimed.Remove(flower); flower = null; }
        landed = false;
        flower = A.PickFree(A.Flowers, last); // a different flower each time (with only one, it heads home)
        if (flower == null) { GoHome(); return; }
        A.Claimed.Add(flower);
        state = State.Flying;
        Path.Set(Root.position, flower.position + Vector3.up * 0.04f, 0.25f);
    }

    void GoHome()
    {
        if (flower != null) { A.Claimed.Remove(flower); flower = null; }
        state = State.Leaving;
        Path.Set(Root.position, Home != null ? Home.position : A.EdgePoint(Random.Range(1f, 2f)), 0.3f);
    }
}

// ------------------------------------------------------------------------------------------------ butterfly

/// <summary>
/// Drifts in from off the island, flutters between flowers (<see cref="GardenAnchors.Flower"/>), rests on them with
/// slowly opening wings, sometimes wanders, and after a while drifts away. Each one gets its own wing colour.
/// </summary>
class ButterflyCritter : Critter
{
    enum State { Flying, Resting, Leaving }
    State state;
    Transform flower;
    float until, leaveAt;
    Vector3 target;

    public void Begin(GardenAmbience a, GameObject go)
    {
        Setup(a, go);
        Root.position = A.EdgePoint(Random.Range(1f, 2f));
        leaveAt = Time.time + Random.Range(45f, 120f);
        Next();
    }

    public override void Release()
    {
        if (flower != null) A.Claimed.Remove(flower);
        base.Release();
    }

    /// <summary>Colours the wings (the white "bf_wing" material); the spots stay dark.</summary>
    public void Tint(Color color)
    {
        var block = new MaterialPropertyBlock();
        foreach (var r in Root.GetComponentsInChildren<MeshRenderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !mats[i].name.Contains("bf_wing")) continue;
                r.GetPropertyBlock(block, i);
                block.SetColor("_BaseColor", color);
                r.SetPropertyBlock(block, i);
            }
        }
    }

    public override void Tick(float dt)
    {
        Clock += dt;
        switch (state)
        {
            case State.Flying:
            case State.Leaving:
                if (state == State.Flying && flower != null && !GardenAnchors.Usable(flower)) { Next(); break; }
                Vector3 p = Path.Advance(0.5f * dt);
                float flap = Mathf.Abs(Mathf.Sin(Clock * Mathf.PI * 6f));
                // Rises a little on each down-stroke, meanders sideways
                Root.position = p + Vector3.up * (flap * 0.04f) + Vector3.Cross(Vector3.up, Path.Direction.normalized) * Mathf.Sin(Clock * 1.7f) * 0.06f * Mathf.Sin(Path.Progress * Mathf.PI);
                Face(Path.Direction, dt, 0.25f);
                Wings(10f + flap * 75f);
                if (!Path.Done) break;
                if (state == State.Leaving) { Gone = true; break; }
                if (flower != null) { state = State.Resting; until = Time.time + Random.Range(4f, 10f); }
                else Next();
                break;

            case State.Resting:
                if (!GardenAnchors.Usable(flower) || A.Disturbed(Root.position, 1.2f)) { Next(); break; }
                Root.position = flower.position;
                Wings(50f + Mathf.Sin(Clock * 1.8f) * 38f); // slowly opens and closes
                if (Time.time >= until) Next();
                break;
        }
    }

    void Next()
    {
        var last = flower;
        if (flower != null) { A.Claimed.Remove(flower); flower = null; }
        if (A.Night || Time.time >= leaveAt)
        {
            state = State.Leaving;
            Path.Set(Root.position, A.EdgePoint(Random.Range(1.5f, 2.5f)), 0.6f);
            return;
        }
        state = State.Flying;
        // Another flower than the last (wanders instead when there's no other)
        flower = Random.value < 0.8f ? A.PickFree(A.Flowers, last) : null;
        if (flower != null)
        {
            A.Claimed.Add(flower);
            target = flower.position;
        }
        else
        {
            // Wander: somewhere over the island
            Vector2 r = Random.insideUnitCircle * A.Radius * 0.8f;
            target = A.Center + new Vector3(r.x, Random.Range(0.4f, 1.1f), r.y);
        }
        Path.Set(Root.position, target, Random.Range(0.2f, 0.5f));
    }
}
