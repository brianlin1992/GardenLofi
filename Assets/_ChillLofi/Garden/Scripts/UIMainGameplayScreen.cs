using UnityEngine;
using UnuGames;

/// <summary>
/// UIMan screen holding the garden HUD (<see cref="GardenHUD"/> on the same object builds its panels in
/// code as children of this screen). Prefab: A1UIMan/Resources/Screens/UIMainGameplayScreen, made by
/// ChillLofi/Garden/Build Main Gameplay Screen. <see cref="GardenDesigner"/> shows it on start with
/// UIMan.Instance.ShowScreen&lt;UIMainGameplayScreen&gt;() and hides it when the garden closes.
/// </summary>
[RequireComponent(typeof(GardenHUD))]
public class UIMainGameplayScreen : UIManScreen
{
    /// <summary>The screen once UIMan has loaded it (null before the first ShowScreen).</summary>
    public static UIMainGameplayScreen Current { get; private set; }

    public GardenHUD Hud { get; private set; }

    void Awake()
    {
        Current = this;
        Hud = GetComponent<GardenHUD>();
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    public override void OnShow(params object[] args)
    {
        base.OnShow(args);
        var designer = args != null && args.Length > 0 && args[0] is GardenDesigner d ? d : GardenDesigner.Instance;
        if (designer != null) Hud.Bind(designer);
    }

    public override void OnHide()
    {
        Hud.Unbind();
        base.OnHide();
    }
}
