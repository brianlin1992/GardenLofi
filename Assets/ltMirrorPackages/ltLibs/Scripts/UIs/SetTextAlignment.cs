using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Text))]
public class SetTextAlignment : MonoBehaviour
{
    public TextAnchor defaultAlignment;
    public bool bResetAlignmentOnEnable = true;
    // Start is called before the first frame update
    void OnEnable()
    {
        if(bResetAlignmentOnEnable)
            ResetAlignment();
    }
    public void ResetAlignment()
    {
        SetAlignment(defaultAlignment);
    }
    public void SetAlignment(TextAnchor align)
    {
        GetComponent<Text>().alignment = align;
    }

}
