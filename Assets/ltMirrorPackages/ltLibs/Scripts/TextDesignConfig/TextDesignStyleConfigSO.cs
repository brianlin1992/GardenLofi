using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "TextDesignStyleConfigSO", menuName = "Scriptable Objects/TextDesignStyleConfigSO")]
public class TextDesignStyleConfigSO : ScriptableObject
{
    public enum DesignParagraphStyle
    {
        NormalText = 0,
        Header1,
        Header2,
        Header3,
        Header4,
        SubHeader = 10,
        ButtonText = 15,
    }
    [System.Serializable]
    public class DesignData
    {
        public DesignParagraphStyle Style;
        public GameObject Template;
    }
    public List<DesignData> DataList;
    public DesignData GetDesignDataByStyle(DesignParagraphStyle style)
    {
        return DataList.Find(m => m.Style == style);
    }
}
