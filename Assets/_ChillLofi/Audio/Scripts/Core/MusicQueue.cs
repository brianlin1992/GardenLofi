using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Picks the next track from a playlist. Plain C# so it can be tested on its own.
/// Shuffle bag: the playlist is shuffled (Fisher-Yates), played through, then reshuffled; after a reshuffle
/// the first tracks are never among the last min(3, count/2) played. Hidden, locked and broken tracks are
/// skipped through the isPlayable test. History keeps the last 50 ids, so Previous works after a shuffle.
/// </summary>
public sealed class MusicQueue
{
    public const int HistorySize = 50;

    readonly List<string> bag = new List<string>();
    readonly List<string> history = new List<string>();
    readonly Random rng;
    IReadOnlyList<string> source = Array.Empty<string>();
    Func<string, bool> isPlayable = _ => true;
    Func<string, bool> isFavorite;

    public MusicPlayMode Mode = MusicPlayMode.ShuffleAll;
    /// <summary>Favorites appear twice per bag.</summary>
    public bool WeightFavorites;

    public MusicQueue(int? seed = null) => rng = seed.HasValue ? new Random(seed.Value) : new Random();

    public IReadOnlyList<string> History => history;
    public string Current => history.Count > 0 ? history[history.Count - 1] : null;
    public int BagCount => bag.Count;

    public void SetSource(IReadOnlyList<string> ids, Func<string, bool> playable, Func<string, bool> favorite = null)
    {
        source = ids ?? Array.Empty<string>();
        isPlayable = playable ?? (_ => true);
        isFavorite = favorite;
        bag.Clear();
    }

    /// <summary>Forget the current bag (e.g. a track was hidden or the mode changed); the next call refills it.</summary>
    public void ResetBag() => bag.Clear();

    public string Next()
    {
        if (Mode == MusicPlayMode.RepeatOne && Current != null && isPlayable(Current)) return Current;
        string id = TakeFromBag();
        if (id == null) return null;
        Push(id);
        return id;
    }

    /// <summary>The id Next() would return, without taking it (to preload the next song).</summary>
    public string Peek()
    {
        if (Mode == MusicPlayMode.RepeatOne && Current != null && isPlayable(Current)) return Current;
        DropUnplayable();
        if (bag.Count == 0) Refill();
        return bag.Count > 0 ? bag[0] : null;
    }

    /// <summary>Steps back in history: the current track returns to the front of the bag. Null if there is nothing before it.</summary>
    public string Previous()
    {
        if (history.Count < 2) return null;
        string current = history[history.Count - 1];
        history.RemoveAt(history.Count - 1);
        bag.Remove(current);
        bag.Insert(0, current);
        return history[history.Count - 1];
    }

    /// <summary>Jump to a track; the queue continues after it.</summary>
    public void PlayNow(string id)
    {
        bag.Remove(id);
        Push(id);
    }

    void Push(string id)
    {
        history.Add(id);
        if (history.Count > HistorySize) history.RemoveAt(0);
    }

    string TakeFromBag()
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            DropUnplayable();
            if (bag.Count == 0) Refill();
            if (bag.Count == 0) return null;
            string id = bag[0];
            bag.RemoveAt(0);
            if (isPlayable(id)) return id;
        }
        return null;
    }

    void DropUnplayable()
    {
        while (bag.Count > 0 && !isPlayable(bag[0])) bag.RemoveAt(0);
    }

    void Refill()
    {
        bag.Clear();
        foreach (var id in source)
        {
            if (!isPlayable(id) || bag.Contains(id)) continue;
            bag.Add(id);
        }
        if (Mode == MusicPlayMode.InOrder)
        {
            // continue after the current track rather than from the top
            int at = Current != null ? bag.IndexOf(Current) : -1;
            if (at >= 0)
            {
                var head = bag.GetRange(0, at + 1);
                bag.RemoveRange(0, at + 1);
                bag.AddRange(head);
            }
            return;
        }
        if (WeightFavorites && isFavorite != null)
            foreach (var id in bag.Where(isFavorite).ToList()) bag.Add(id);

        for (int i = bag.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (bag[i], bag[j]) = (bag[j], bag[i]);
        }

        // keep the most recent tracks out of the first slots
        int distinct = bag.Distinct().Count();
        int guard = Math.Min(3, distinct / 2);
        var recent = new HashSet<string>(Enumerable.Reverse(history).Take(guard));
        for (int i = 0; i < guard && i < bag.Count; i++)
        {
            if (!recent.Contains(bag[i])) continue;
            int swap = bag.FindIndex(guard, x => !recent.Contains(x));
            if (swap >= 0) (bag[i], bag[swap]) = (bag[swap], bag[i]);
        }
        if (WeightFavorites) SpreadDuplicates();
    }

    // A favorite appears twice per bag: never let the same id play twice in a row (also across the bag start).
    void SpreadDuplicates()
    {
        for (int pass = 0; pass < 3; pass++)
        {
            bool clean = true;
            for (int i = 0; i < bag.Count; i++)
            {
                string before = i > 0 ? bag[i - 1] : Current;
                if (bag[i] != before) continue;
                clean = false;
                for (int j = 0; j < bag.Count; j++)
                    if (bag[j] != bag[i] && FitsAt(bag[j], i, j) && FitsAt(bag[i], j, i))
                    {
                        (bag[i], bag[j]) = (bag[j], bag[i]);
                        break;
                    }
            }
            if (clean) return;
        }
    }

    // Would id sit well at index 'at' if the item at 'leaving' moved away?
    bool FitsAt(string id, int at, int leaving)
    {
        string before = at > 0 ? (at - 1 == leaving ? null : bag[at - 1]) : Current;
        string after = at + 1 < bag.Count ? (at + 1 == leaving ? null : bag[at + 1]) : null;
        return id != before && id != after;
    }
}
