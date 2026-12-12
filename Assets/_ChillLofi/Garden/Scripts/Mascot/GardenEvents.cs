using System;
using UnityEngine;

/// <summary>
/// Typed garden events (MASCOT_SYSTEM.md, section 4). GardenDesigner, GardenVisitor and the drag code raise
/// them; the mascot listens. Raising does nothing while <see cref="Muted"/> (save loading, startup catch-up),
/// so she doesn't cheer for every plant that grew while the game was closed.
/// </summary>
public static class GardenEvents
{
    /// <summary>Set while a save loads and for the first frames after, so catch-up changes stay silent.</summary>
    public static bool Muted;

    public static event Action<GardenItem> ItemPopped;          // pot or mystery box produced an item
    public static event Action<GardenItem> ItemPlaced;          // player dropped an item or tile on a cell
    public static event Action<GardenItem> ItemRemoved;         // removed, returned to the stack or stored in the chest
    public static event Action<GardenItem> CoinCollected;
    public static event Action<GardenItem> CoinFedToPot;
    public static event Action<GardenItem> SeedPlanted;         // the plant that grew from the seed
    public static event Action<GardenItem> PlantWatered;
    public static event Action<GardenItem, int> PlantStageChanged; // (plant, new stage); GardenPlant.Harvestable = ready
    public static event Action<GardenItem> PlantHarvested;
    public static event Action<GardenItem> BoxArrived;          // a mystery box landed on the island
    public static event Action<GardenItem> BoxOpened;
    public static event Action<Vector3> VisitorClicked;         // world position of the fairy that gave a coin
    public static event Action<Vector3> DragStarted;            // world position under the pointer
    public static event Action DragEnded;
    public static event Action<GardenItem> ItemToggled;         // lantern on/off, weathervane spin, wobble...
    /// <summary>A click that picked no garden item (screen position). The mascot checks whether it hit her.</summary>
    public static event Action<Vector2> EmptyClick;

    /// <summary>True while the player drags or places something; <see cref="DragPoint"/> is where.</summary>
    public static bool Dragging { get; private set; }
    public static Vector3 DragPoint { get; private set; }

    public static void RaisePopped(GardenItem i) { if (!Muted && i != null) ItemPopped?.Invoke(i); }
    public static void RaisePlaced(GardenItem i) { if (!Muted && i != null) ItemPlaced?.Invoke(i); }
    public static void RaiseRemoved(GardenItem i) { if (!Muted && i != null) ItemRemoved?.Invoke(i); }
    public static void RaiseCoinCollected(GardenItem i) { if (!Muted && i != null) CoinCollected?.Invoke(i); }
    public static void RaiseCoinFedToPot(GardenItem i) { if (!Muted && i != null) CoinFedToPot?.Invoke(i); }
    public static void RaiseSeedPlanted(GardenItem i) { if (!Muted && i != null) SeedPlanted?.Invoke(i); }
    public static void RaisePlantWatered(GardenItem i) { if (!Muted && i != null) PlantWatered?.Invoke(i); }
    public static void RaisePlantStageChanged(GardenItem i, int stage) { if (!Muted && i != null) PlantStageChanged?.Invoke(i, stage); }
    public static void RaisePlantHarvested(GardenItem i) { if (!Muted && i != null) PlantHarvested?.Invoke(i); }
    public static void RaiseBoxArrived(GardenItem i) { if (!Muted && i != null) BoxArrived?.Invoke(i); }
    public static void RaiseBoxOpened(GardenItem i) { if (!Muted && i != null) BoxOpened?.Invoke(i); }
    public static void RaiseVisitorClicked(Vector3 at) { if (!Muted) VisitorClicked?.Invoke(at); }
    public static void RaiseToggled(GardenItem i) { if (!Muted && i != null) ItemToggled?.Invoke(i); }
    public static void RaiseEmptyClick(Vector2 screen) { if (!Muted) EmptyClick?.Invoke(screen); }

    /// <summary>Called every frame by the designer: raises DragStarted / DragEnded on the edges.</summary>
    public static void SetDrag(bool dragging, Vector3 world)
    {
        if (dragging) DragPoint = world;
        if (dragging == Dragging) return;
        Dragging = dragging;
        if (Muted) return;
        if (dragging) DragStarted?.Invoke(world);
        else DragEnded?.Invoke();
    }
}
