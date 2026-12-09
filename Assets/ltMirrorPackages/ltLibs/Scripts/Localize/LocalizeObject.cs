public class LocalizeObject : RefreshableUI
{

    public string ID;
    public string Format;

    public bool upperCase;
    public mEvent OnUpdated;

    // Subclasses override these (and call base) so LocalizeManager.ChangeLanguage can reach
    // every enabled LocalizeObject without searching the scenes.
    protected virtual void OnEnable()
    {
        LocalizeManager.Active.Add(this);
        UpdateLocalize();
    }
    protected virtual void OnDisable()
    {
        LocalizeManager.Active.Remove(this);
    }
    public virtual void UpdateLocalize()
    {

    }

    protected string GetText()
    {
        string result = string.Empty;
        if (string.IsNullOrEmpty(Format))
        {
            if (upperCase)
                result = GetLocalized().ToUpper();
            else
                result = GetLocalized();
        }
        else
        {
            if (upperCase)
                result = string.Format(Format, GetLocalized().ToUpper());
            else
                result = string.Format(Format, GetLocalized());
        }

        return result;
    }

    string GetLocalized()
    {
        if (string.IsNullOrEmpty(ID))
            return $"[{this.gameObject.name}] - Empty ID";

        return LocalizeManager.GetLocalizedText(ID);
    }
    protected string GetLocalizedCN()
    {
        if (string.IsNullOrEmpty(ID))
            return $"[{this.gameObject.name}] - Empty ID";

        return LocalizeManager.GetLocalizedText(ID, LocalizeManager.Language.ZH);
    }

}
