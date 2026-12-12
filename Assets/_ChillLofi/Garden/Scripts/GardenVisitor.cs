using DG.Tweening;
using UnityEngine;

/// <summary>
/// A little flame fairy (after the reference clips' visitors). It hops between free ground cells,
/// idles a while, and gives a coin when clicked; then its flame dims while it rests.
/// Spawned and owned by <see cref="GardenVisitors"/>.
/// </summary>
public class GardenVisitor : MonoBehaviour
{
    public float Speed = 0.9f;
    public float HopHeight = 0.07f;
    [Tooltip("Seconds of rest after giving a coin.")]
    public float Cooldown = 20f;
    [Tooltip("How far (cells) it wanders per walk.")]
    public int WanderRange = 3;

    public Vector2Int Cell { get; private set; }
    public bool Ready => Time.time >= readyAt;
    public float RestLeft => Mathf.Max(0f, readyAt - Time.time);

    GardenDesigner designer;
    GardenVisitors owner;
    Transform body;
    Light glow;
    // Flame material slots (the model is one mesh with a material per part)
    readonly System.Collections.Generic.List<(Renderer r, int slot, Color color)> flames = new System.Collections.Generic.List<(Renderer, int, Color)>();
    MaterialPropertyBlock mpb;

    Vector3 from, to;
    float walkT, walkLength;
    bool walking;
    float idleUntil;
    float readyAt;
    float phase;
    bool busy; // mid jump / leaving
    bool? shownReady;

    public void Init(GardenVisitors owner, GardenDesigner designer, Vector2Int cell)
    {
        this.owner = owner;
        this.designer = designer;
        Cell = cell;
        body = transform.Find("Body") ?? transform;
        glow = GetComponentInChildren<Light>();
        mpb = new MaterialPropertyBlock();
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && mats[i].name.Contains("flame"))
                    flames.Add((r, i, mats[i].HasProperty("_BaseColor") ? mats[i].GetColor("_BaseColor") : Color.yellow));
        }
        phase = Random.value * 10f;
        transform.position = designer.CellTopWorld(cell);
        transform.rotation = Quaternion.Euler(0f, Random.Range(0, 8) * 45f, 0f);
        idleUntil = Time.time + Random.Range(0.5f, 2f);
        readyAt = Time.time;
        // Pop in
        Vector3 s = transform.localScale;
        transform.localScale = Vector3.zero;
        transform.DOScale(s, 0.4f).SetEase(Ease.OutBack).SetLink(gameObject);
    }

    void Update()
    {
        if (designer == null) return;
        float t = Time.time + phase;

        if (walking)
        {
            walkT += Time.deltaTime * Speed / Mathf.Max(0.01f, walkLength);
            float u = Mathf.Clamp01(walkT);
            Vector3 p = Vector3.Lerp(from, to, u);
            // Little hops along the way
            float hops = Mathf.Max(1f, Mathf.Round(walkLength / 0.35f));
            p.y += Mathf.Abs(Mathf.Sin(u * hops * Mathf.PI)) * HopHeight + Mathf.Sin(u * Mathf.PI) * Mathf.Max(0f, Mathf.Abs(to.y - from.y)) * 0.6f;
            transform.position = p;
            Vector3 dir = to - from; dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(-dir), 1f - Mathf.Exp(-10f * Time.deltaTime));
            if (u >= 1f)
            {
                walking = false;
                idleUntil = Time.time + Random.Range(1.5f, 4.5f);
            }
        }
        else if (!busy)
        {
            // Its cell got taken or lost its ground: move on (or leave if there is nowhere to go)
            if (!designer.IsWalkable(Cell))
            {
                if (!WalkSomewhere()) { Leave(); return; }
            }
            else if (Time.time >= idleUntil && !WalkSomewhere())
                idleUntil = Time.time + 1.5f;
        }

        // Breathing squash, a brighter flicker while it has a coin to give
        if (!busy)
        {
            float breathe = 1f + Mathf.Sin(t * 3f) * 0.03f;
            body.localScale = new Vector3(1f / Mathf.Sqrt(breathe), breathe, 1f / Mathf.Sqrt(breathe));
        }
        bool ready = Ready;
        if (glow != null)
            glow.intensity = ready ? 0.55f + Mathf.PerlinNoise(t * 4f, 0f) * 0.35f : 0.08f;
        if (ready != shownReady)
        {
            shownReady = ready;
            foreach (var (r, slot, color) in flames)
            {
                r.GetPropertyBlock(mpb, slot);
                mpb.SetColor("_BaseColor", ready ? color : Color.Lerp(color, new Color(0.45f, 0.42f, 0.4f), 0.75f));
                mpb.SetColor("_EmissionColor", ready ? color * 0.8f : Color.black);
                r.SetPropertyBlock(mpb, slot);
            }
            if (ready) { body.DOKill(true); body.DOPunchScale(Vector3.one * 0.2f, 0.3f, 5, 0.5f).SetLink(gameObject); }
        }
    }

    bool WalkSomewhere()
    {
        var options = new System.Collections.Generic.List<Vector2Int>();
        foreach (var c in designer.Cells)
        {
            if (c.Pos == Cell || (c.Pos - Cell).sqrMagnitude > WanderRange * WanderRange) continue;
            if (!designer.IsWalkable(c.Pos) || owner.IsTaken(c.Pos, this)) continue;
            options.Add(c.Pos);
        }
        if (options.Count == 0) return false;
        Cell = options[Random.Range(0, options.Count)];
        from = transform.position;
        to = designer.CellTopWorld(Cell) + new Vector3(Random.Range(-0.2f, 0.2f), 0f, Random.Range(-0.2f, 0.2f));
        walkLength = Vector3.Distance(new Vector3(from.x, 0f, from.z), new Vector3(to.x, 0f, to.z));
        walkT = 0f;
        walking = true;
        return true;
    }

    /// <summary>Clicked: a coin if it has one, else a sleepy wobble.</summary>
    public void Poke()
    {
        if (busy) return;
        if (!Ready)
        {
            body.DOKill(true);
            body.DOPunchScale(new Vector3(0.15f, -0.2f, 0.15f), 0.35f, 6, 0.6f).SetLink(gameObject);
            designer.ShowToast($"The fairy is resting ({Mathf.CeilToInt(RestLeft)}s)");
            return;
        }
        walking = false;
        busy = true;
        Vector3 at = transform.position;
        body.DOKill(true);
        var seq = DOTween.Sequence().SetLink(gameObject);
        seq.Append(body.DOScale(new Vector3(1.25f, 0.7f, 1.25f), 0.1f));
        seq.Append(transform.DOJump(at, 0.35f, 1, 0.4f));
        seq.Join(body.DOScale(Vector3.one, 0.25f).SetEase(Ease.OutBack));
        seq.Join(body.DOLocalRotate(new Vector3(0f, 360f, 0f), 0.4f, RotateMode.LocalAxisAdd));
        seq.InsertCallback(0.3f, () =>
        {
            if (designer.GiveCoin(body.position + Vector3.up * 0.45f, Cell))
            {
                readyAt = Time.time + Cooldown;
                GardenEvents.RaiseVisitorClicked(body.position);
            }
            else designer.ShowToast("No room for a coin");
        });
        seq.OnComplete(() => { busy = false; idleUntil = Time.time + 1f; });
    }

    void Leave()
    {
        busy = true;
        transform.DOKill();
        transform.DOScale(Vector3.zero, 0.3f).SetEase(Ease.InBack).SetLink(gameObject).OnComplete(() => Destroy(gameObject));
        owner.Forget(this);
    }
}
