using UnuGames;

// This code is generated automatically by UIMan - UI Generator, please do not modify!

public partial class UIRoomEditorHUDScreen : UIManScreen
{

    bool _IsDLC = false;
    [UIManProperty]
    public bool IsDLC
    {
        get { return _IsDLC; }
        set { _IsDLC = value; OnPropertyChanged(); }
    }

    string _DisplayMoney = "";
    [UIManProperty]
    public string DisplayMoney
    {
        get { return _DisplayMoney; }
        set { _DisplayMoney = value; OnPropertyChanged(); }
    }
    bool _IsHideHUD = false;
    [UIManProperty]
    public bool IsHideHUD
    {
        get { return _IsHideHUD; }
        set { _IsHideHUD = value; OnPropertyChanged(); }
    }
    bool _IsSelectingObject = false;
    [UIManProperty]
    public bool IsSelectingObject
    {
        get { return _IsSelectingObject; }
        set { _IsSelectingObject = value; OnPropertyChanged(); }
    }

    int _ItemState = 0;
    [UIManProperty]
    public int ItemState
    {
        get { return _ItemState; }
        set { _ItemState = value; OnPropertyChanged(); }
    }
}
