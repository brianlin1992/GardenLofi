using DG.Tweening;
using Exoa.Designer;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnuGames;
using UnuGames.MVVM;
using static Exoa.Designer.DataModel;

public enum FurnitureType
{
    None = 0,
    Appliances,
    Furniture,
    Characters, // A2 room characters; not ported, the folder stays empty
}
public enum ItemStateType
{
    None = 0,
    Selecting,
    Moving,
}
public partial class UIRoomEditorHUDScreen : UIManScreen
{
    /// <summary>
    /// Which items the player owns. Null: every Appliance and Furniture prefab is listed.
    /// Hook a shop / inventory here, e.g. <c>name => Inventory.Has(name)</c> (prefab name in lower case).
    /// </summary>
    public static System.Func<string, bool> IsItemOwned;

    #region Fields
    public FurnitureType CurrentTab = FurnitureType.Appliances;
    public ObservableList<UIFurniture> obsFurnitureList = new ObservableList<UIFurniture>();
    public GameObject RootObj;
    public GameObject NotifyAppliances;
    public GameObject NotifyFurniture;
    public GameObject NotifyCharacters;
    [Tooltip("Test only: list every Appliance and Furniture prefab, even when IsItemOwned says no.")]
    public bool bCheatAll;
    public GameObject SelectedMenu;

    public UnityEvent OnClickInfo = new UnityEvent();
    public UnityEvent OnClickMove = new UnityEvent();
    public UnityEvent OnClickDelete = new UnityEvent();
    public Button InfoBtn;
    public Button MoveBtn;
    public Button DeleteBtn;

    public Text ComfortText;
    public RectTransform ComfortCurrentMarker;
    public RectTransform ComfortTargetMarker;
    public float ComfortMarkerTweenTime = 0.4f;
    private Tween comfortMarkerTween;
    private float displayedComfort;
    public Text MoneyAddedText;
    public RectTransform SaveButton;
    public Text SavingText;
    public float SavingMinTime = 1f;
    private float savingVisibleUntil;
    public float SavedPulseTime = 0.35f;
    public int SavedTextSize = 24;
    public float MoneyAddedDrop = 30f;
    public float MoneyAddedTime = 1.5f;
    public Color ComfortMetColor = new Color(0.6f, 1f, 0.5f);
    public Color ComfortLowColor = new Color(1f, 0.5f, 0.4f);
    public Color TripleMoneyColor = new Color(1f, 0.8f, 0.2f);
    private int shownComfort = -1;
    private int shownRequired = -1;
    #endregion

    #region Built-in Events
    public override void OnShow(params object[] args)
    {
        base.OnShow(args);
        // Scene started directly
        if (SaveSetting.Current == null)
            SaveLoad.LoadGameSetting();
        if (SaveData.Current == null)
            SaveLoad.Load(SaveLoad.SlotIndex);
        CheckAndShowNotifications();
        InteriorDesigner.instance.UIRoom = this;
        OnClickDelete.AddListener(InteriorDesigner.instance.ConfirmDeleteSelectedObject);
        OnClickMove.AddListener(InteriorDesigner.instance.OnClickMove);
        OnClickInfo.AddListener(InteriorDesigner.instance.ShowInfo);
        IsDLC = false;
        // The Root VisibleBinder shows the panels and Hide button on true and never applies the
        // default false, so the HUD would open with both Show and Hide live
        IsHideHUD = true;
        UpdateMoney(SaveData.Current.Money);
        IsSelectingObject = false;
        ItemState = (int)ItemStateType.None;
        A2AppController.A2Instance.ToggleSelectingObject += ToggleSelectingObject;
        A2AppController.A2Instance.ToggleToMovingStateObject += ToggleMovingObject;
    }

    public override void OnShowComplete()
    {
        base.OnShowComplete();
        RefreshFurnitureList();
        SelectType(FurnitureType.Appliances.ToString());
    }

    public override void OnHide()
    {
        base.OnHide();
        A2AppController.A2Instance.ToggleSelectingObject -= ToggleSelectingObject;
        A2AppController.A2Instance.ToggleToMovingStateObject -= ToggleMovingObject;
    }

    public override void OnHideComplete()
    {
        base.OnHideComplete();
    }
    #endregion

    #region Custom implementation
    protected override void VisibleUpdate()
    {
        base.VisibleUpdate();
        UpdateSavingText();

        int comfort = RoomComfort.Score;
        int required = RoomComfort.RequiredNow;
        if (comfort == shownComfort && required == shownRequired) return;

        shownComfort = comfort;
        shownRequired = required;
        float barMax = RoomComfort.BarMax;
        SetBarMarker(ComfortTargetMarker, RoomComfort.Config.BarTargetRatio);
        float markerRatio = barMax > 0f ? Mathf.Clamp01(comfort / barMax) : 1f;
        float startRatio = ComfortCurrentMarker.anchorMin.x;
        float startComfort = displayedComfort;
        comfortMarkerTween?.Kill();
        comfortMarkerTween = DOTween.To(() => 0f, t =>
            {
                SetBarMarker(ComfortCurrentMarker, Mathf.Lerp(startRatio, markerRatio, t));
                displayedComfort = Mathf.Lerp(startComfort, comfort, t);
                ComfortText.text = Mathf.RoundToInt(displayedComfort).ToString();
            }, 1f, ComfortMarkerTweenTime)
            .SetEase(Ease.OutCubic)
            .SetLink(gameObject);
        ComfortText.color = RoomComfort.IsMaxed ? TripleMoneyColor : RoomComfort.IsMet ? ComfortMetColor : ComfortLowColor;
    }

    void SetBarMarker(RectTransform marker, float ratio)
    {
        marker.anchorMin = new Vector2(ratio, marker.anchorMin.y);
        marker.anchorMax = new Vector2(ratio, marker.anchorMax.y);
    }

    public void UpdateMoney(int money)
    {
        DisplayMoney = TransformUtility.customNumberToString(money);
    }

    // HUD buttons that opened A2 screens (settings, BGM list, gallery, achievements, cross reward).
    // Kept so the prefab's button bindings stay valid; wire them to ChillLofi's own screens.
    public void ShowSetting()
    {
        RoomEditorManager.Instance.SavePendingChanges();
        Debug.Log("[UIRoomEditorHUDScreen] ShowSetting: no settings screen in ChillLofi yet.");
    }

    public void ShowBGMList() { Debug.Log("[UIRoomEditorHUDScreen] ShowBGMList: not hooked up in ChillLofi yet."); }
    public void ShowGallery() { Debug.Log("[UIRoomEditorHUDScreen] ShowGallery: not hooked up in ChillLofi yet."); }
    public void ShowAchievement() { Debug.Log("[UIRoomEditorHUDScreen] ShowAchievement: not hooked up in ChillLofi yet."); }
    public void ShowCrossReward() { Debug.Log("[UIRoomEditorHUDScreen] ShowCrossReward: not hooked up in ChillLofi yet."); }

    public void RefreshFurnitureList()
    {
        obsFurnitureList.Clear();
        TextAsset ta = Resources.Load<TextAsset>(HDSettings.CATEGORIES_JSON);
        var data = JsonUtility.FromJson<InteriorCategories>(ta.text);
        foreach (InteriorCategory tab in data.folders)
        {
            if (tab.name != CurrentTab.ToString() || tab.name == FurnitureType.Characters.ToString()) continue;

            GameObject[] prefabs = Resources.LoadAll<GameObject>(HDSettings.MODULES_FOLDER + tab.folder);
            foreach (var prefab in prefabs)
            {
                if (IsItemAvailable(prefab))
                    obsFurnitureList.Add(new UIFurniture() { ItemName = prefab.name, Icon = prefab.name, IsCharacter = false });
            }
        }
    }
    public void SelectFurniture(FurnitureModule module)
    {
        if (InteriorDesigner.instance != null)
            InteriorDesigner.instance.SelectPrefab(module.DataInstance.ItemName);
    }
    public void SelectType(string typ)
    {
        CurrentTab = TransformUtility.ParseEnum<FurnitureType>(typ);
        int currentCount = GetCountForType(CurrentTab);
        SaveData.Current.RoomEditorItemCount[CurrentTab.ToString()] = currentCount;
        SaveLoad.Save();
        if (CurrentTab == FurnitureType.Appliances) NotifyAppliances?.SetActive(false);
        if (CurrentTab == FurnitureType.Furniture) NotifyFurniture?.SetActive(false);
        if (CurrentTab == FurnitureType.Characters) NotifyCharacters?.SetActive(false);
        RefreshFurnitureList();
    }

    // A2 went back to its out-game scene here; ChillLofi has no such scene yet, so this only saves
    public void BackToMainGame()
    {
        RoomEditorManager.Instance.RunAfterSave(() =>
            Debug.Log("[UIRoomEditorHUDScreen] BackToMainGame: room saved; no scene to return to yet."));
    }

    public void Save()
    {
        RoomEditorManager.Instance.SaveRoom();
    }

    // The write takes milliseconds, so this lingers long enough to be read
    public void ShowSaving()
    {
        savingVisibleUntil = Time.unscaledTime + SavingMinTime;
    }

    void UpdateSavingText()
    {
        bool isVisible = Time.unscaledTime < savingVisibleUntil;
        if (SavingText.gameObject.activeSelf != isVisible)
            SavingText.gameObject.SetActive(isVisible);
        if (isVisible)
            SavingText.text = "Saving" + new string('.', 1 + (int)(Time.unscaledTime * 3f) % 3);
    }

    // Quiet on purpose: auto-save lands here after every pause in editing
    public void ShowSaved()
    {
        SaveButton.DOKill(true);
        SaveButton.DOPunchScale(Vector3.one * 0.2f, SavedPulseTime, 4);

        Text text = Instantiate(MoneyAddedText, MoneyAddedText.transform.parent);
        text.gameObject.SetActive(true);
        text.text = LocalizeOrDefault("msg_save_success", "Saved");
        text.fontSize = SavedTextSize;
        text.alignment = TextAnchor.UpperRight;
        text.rectTransform.pivot = Vector2.one;

        // Right-aligned to the button: it sits near the screen edge
        var corners = new Vector3[4];
        SaveButton.GetWorldCorners(corners);
        Vector3 start = corners[3];
        text.rectTransform.position = start;
        text.rectTransform.DOMoveY(start.y - MoneyAddedDrop, MoneyAddedTime);
        text.DOFade(0f, MoneyAddedTime).SetEase(Ease.InQuad).OnComplete(() => Destroy(text.gameObject));
    }

    static string LocalizeOrDefault(string key, string fallback)
    {
        string text = LocalizeManager.GetLocalizedText(key);
        return string.IsNullOrEmpty(text) || text.StartsWith("N/A[") ? fallback : text;
    }

    private void CheckAndShowNotifications()
    {
        CheckNotifyForType(FurnitureType.Appliances, NotifyAppliances);
        CheckNotifyForType(FurnitureType.Furniture, NotifyFurniture);
        CheckNotifyForType(FurnitureType.Characters, NotifyCharacters);
    }
    private void CheckNotifyForType(FurnitureType type, GameObject notifyObj)
    {
        if (notifyObj == null) return;

        int currentCount = GetCountForType(type);
        SaveData.Current.RoomEditorItemCount.TryGetValue(type.ToString(), out int savedCount);
        notifyObj.SetActive(currentCount > savedCount);
    }

    private bool IsItemAvailable(GameObject prefab)
    {
        if (bCheatAll || IsItemOwned == null)
            return true;
        return IsItemOwned(prefab.name.ToLower());
    }

    private int GetCountForType(FurnitureType type)
    {
        if (type == FurnitureType.Characters) return 0;

        int count = 0;
        TextAsset ta = Resources.Load<TextAsset>(HDSettings.CATEGORIES_JSON);
        var data = JsonUtility.FromJson<InteriorCategories>(ta.text);

        foreach (InteriorCategory tab in data.folders)
        {
            if (tab.name == type.ToString())
            {
                foreach (var prefab in Resources.LoadAll<GameObject>(HDSettings.MODULES_FOLDER + tab.folder))
                {
                    if (IsItemAvailable(prefab))
                        count++;
                }
                break;
            }
        }
        return count;
    }
    public Vector3 SelectMenuOffset = new Vector3(0, 2f, 0);
    public void ShowSelectedMenu(Transform target)
    {
        SelectedMenu.SetActive(true);
        Vector3 worldPosition = target.position + SelectMenuOffset;
        Vector3 screenPosition = Camera.main.WorldToScreenPoint(worldPosition);
        if (screenPosition.z < 0)
        {
            SelectedMenu.SetActive(false);
            return;
        }
        RectTransform rect = SelectedMenu.GetComponent<RectTransform>();
        rect.position = screenPosition;
        InfoBtn?.onClick.RemoveAllListeners();
        // Menu stays: the item is still selected after its info closes, so Move / Delete stay reachable
        InfoBtn?.onClick.AddListener(() => OnClickInfo.Invoke());

        DeleteBtn?.onClick.RemoveAllListeners();
        // Menu stays until the confirm's Yes deletes the item (DeleteSelectedObject hides it), so No keeps the selection usable
        DeleteBtn?.onClick.AddListener(() => OnClickDelete.Invoke());

        MoveBtn?.onClick.RemoveAllListeners();
        MoveBtn?.onClick.AddListener(() =>
        {
            OnClickMove.Invoke();
            HideSelectedMenu();
        });
    }

    public void HideSelectedMenu()
    {
        SelectedMenu.SetActive(false);
    }
    public void ToggleHUD(bool bOn)
    {
        IsHideHUD = bOn;
    }
    public void ToggleSelectingObject(bool bSelecting, ModuleController target)
    {
        ItemState = bSelecting ? ((int)ItemStateType.Selecting) : 0;
    }
    public void ToggleMovingObject(bool bSelecting, ModuleController target)
    {
        ItemState = bSelecting ? ((int)ItemStateType.Moving) : 0;
    }
    #endregion
}
