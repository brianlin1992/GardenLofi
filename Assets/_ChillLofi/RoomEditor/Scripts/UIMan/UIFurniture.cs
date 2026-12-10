using UnuGames;
using UnuGames.MVVM;

public class UIFurniture : ObservableModel
{
    string _icon = "";
    [UIManProperty]
    public string Icon
    {
        get { return _icon; }
        set { _icon = value; OnPropertyChanged(); }
    }
    string _itemName = "";
    [UIManProperty]
    public string ItemName
    {
        get { return _itemName; }
        set { _itemName = value; OnPropertyChanged(); }
    }
    bool _bCharacter = false;
    [UIManProperty]
    public bool IsCharacter
    {
        get { return _bCharacter; }
        set { _bCharacter = value; OnPropertyChanged(); }
    }
}
