using UnityEditor;

/// <summary>Menu toggle: Scene view shows the garden billboards instead of the 3D meshes.</summary>
static class GardenBakerMenu
{
    const string Path = "ChillLofi/Garden/Scene View Shows Billboards";

    [MenuItem(Path, priority = 200)]
    static void Toggle() => GardenBaker.SceneViewShowsBillboards = !GardenBaker.SceneViewShowsBillboards;

    [MenuItem(Path, true)]
    static bool ToggleValidate()
    {
        Menu.SetChecked(Path, GardenBaker.SceneViewShowsBillboards);
        return true;
    }
}
