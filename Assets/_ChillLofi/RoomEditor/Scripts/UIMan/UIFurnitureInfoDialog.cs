
using UnuGames;
using UnuGames.MVVM;

// This code is generated automatically by UIMan - UI Generator, please do not modify!

public partial class UIFurnitureInfoDialog : UIManDialog {

	string _id = "";
	[UIManProperty]
	public string Id {
		get { return _id; }
		set { _id = value; OnPropertyChanged(); }
	}

    string _name = "";
    [UIManProperty]
    public string Name
    {
        get { return _name; }
        set { _name = value; OnPropertyChanged(); }
    }

    string _desc = "";
    [UIManProperty]
    public string Desc
    {
        get { return _desc; }
        set { _desc = value; OnPropertyChanged(); }
    }

}
