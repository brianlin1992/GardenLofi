using UnityEngine;
using UnuGames;
using UnuGames.MVVM;

public partial class UIFurnitureInfoDialog : UIManDialog {

    #region Fields

    // Your fields here
    // Character preview from A2 (not ported); kept hidden
    public GameObject SpineGraphicObj;
    #endregion

    #region Built-in Events
    public override void OnShow(params object[] args)
    {
        base.OnShow(args);
        string id = args[0] as string;
        Init(id);

        if (SpineGraphicObj != null)
            SpineGraphicObj.SetActive(false);
    }

    public void Init(string id)
	{
		Name = LocalizeManager.GetLocalizedText(id.ToLower() + "_name");
		Desc = LocalizeManager.GetLocalizedText(id.ToLower()+ "_desc");
		Id = id.ToLower();
	}

	public override void OnShowComplete ()
	{
		base.OnShowComplete ();
	}

	public override void OnHide ()
	{
		base.OnHide ();
		FurniturePreviewControl.Instance.ClearPreview();

    }

	public override void OnHideComplete ()
	{
		base.OnHideComplete ();
	}
#endregion

#region Custom implementation

	// Your custom code here
#endregion

#region Override animations
	/* Uncommend this for override show/hide animation of Screen/Dialog use tweening code
	public override IEnumerator AnimationShow ()
	{
		return base.AnimationShow ();
	}

	public override IEnumerator AnimationHide ()
	{
		return base.AnimationHide ();
	}

	public override IEnumerator AnimationIdle ()
	{
		return base.AnimationHide ();
	}
	*/
#endregion
}
