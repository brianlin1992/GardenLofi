using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class OpenURL : MonoBehaviour
{
    public string url;
    public GameObject OpenLinkRedirect;
    public void OpenLink()
    {
        if (OpenLinkRedirect != null)
        {
            OpenLinkRedirect.SendMessage("OpenURL", url);
        }
        else
            Application.OpenURL(url);
    }
}
