using System.Threading.Tasks;
using UnityEngine.UI;

public static class LayoutHelper
{

    public static async void UpdateLayout(this HorizontalOrVerticalLayoutGroup group)
    {
        await Task.Delay(1);
        group.SetLayoutVertical();
        group.SetLayoutHorizontal();
        group.enabled = false;
        group.enabled = true;

        if (group.transform.parent == null) return;

        HorizontalOrVerticalLayoutGroup parentLg = group.transform.parent.GetComponent<HorizontalOrVerticalLayoutGroup>();
        if (parentLg)
        {
            parentLg.UpdateLayout();
            parentLg.enabled = false;
            parentLg.enabled = true;
        }
    }

}