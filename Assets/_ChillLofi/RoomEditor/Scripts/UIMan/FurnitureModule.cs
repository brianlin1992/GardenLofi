using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class FurnitureModule : UnuGames.UIManModule<UIFurniture>
{
    public UnityEngine.GameObject PlacedTick;

    void Update()
    {
        bool isPlaced = RoomComfort.IsPlaced(DataInstance.ItemName);
        if (PlacedTick.activeSelf != isPlaced)
            PlacedTick.SetActive(isPlaced);
    }
}
