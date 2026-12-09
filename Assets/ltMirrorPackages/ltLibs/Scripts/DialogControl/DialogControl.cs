
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class DialogControl : MonoBehaviour
{
    public static DialogControl Instance;
    public class DialogData {
        public string Id;
        public string NextId;
        public string Title;
        public string Message;
        public string Ans1;
        public string Ans1_Id;
        public string Ans2;
        public string Ans2_Id;
        public string Ans3;
        public string Ans3_Id;
        public Action OnDialogStart;
        public Action OnDialogEnd;
        public Action OnAns1Select;
        public Action OnAns2Select;
        public Action OnAns3Select;
        public bool bSkipable = true;
        public Func<String, String> MessageAct;

        public bool CheckCanBeSkip()
        {
            if (!bSkipable) return false;
            if (!string.IsNullOrEmpty(Ans1_Id)) return false;
            if (string.IsNullOrEmpty(NextId)) return false;
            //if (UIGameplayScreen.LevelId == "1_0") return false;
            return true;
        }
    }
    public List<DialogData> DialogList;
    public DialogData CurDialog;
    public bool bUpdating;

    public int UpdateIncrement = 2;

    public string Title;
    public string Message;
    public string Ans1;
    public string Ans2;
    public string Ans3;

    public mEvent DelOnShowDialog;
    public mEvent DelOnHideDialog;

    public mEvent DelStartDialog;
    public mEvent DelEndDialog;
    public mEvent DelPauseDialog;
    public mEvent DelResumeDialog;
    public mEvent DelBeginNormalDialog;
    public mEvent DelBegin2AnsDialog;
    public mEvent DelShow2AnsDialog;
    public mEvent DelBegin3AnsDialog;
    public mEvent DelShow3AnsDialog;
    public mEvent DelEndAnsDialog;

    public mEventString DelUpdateTitle;
    public mEventString DelUpdateMessage;
    public mEventString DelUpdateAns1;
    public mEventString DelUpdateAns2;
    public mEventString DelUpdateAns3;

    public float StartDelay = 1;
    public bool bUseTransparentUpdate;
    public mEventBool DelSkipAvailable;
    bool bPauseTemporaryDialog;

    // Start is called before the first frame update
    void Awake()
    {
        if (Instance != null)
            Destroy(Instance.gameObject);
        Instance = this;
    }

    // Update is called once per frame
    string tempMsg = "";
    void Update()
    {
        if(bUpdating)
        {
            Title = CurDialog.Title;//.Substring(0, Mathf.Min(Title.Length + UpdateIncrement, CurDialog.Title.Length));
            var subStringLen = Mathf.Min(tempMsg.Length + UpdateIncrement, CurDialog.Message.Length);
            tempMsg = CurDialog.Message.Substring(0, subStringLen);
            if (!bUseTransparentUpdate)
                Message = CurDialog.Message.Substring(0, subStringLen);
            else
                Message = CurDialog.Message.Substring(0, subStringLen) + $"<color=#0000ff00>{CurDialog.Message.Substring(subStringLen, CurDialog.Message.Length - subStringLen)}</color>";

            if (CurDialog.MessageAct != null)
                Message = CurDialog.MessageAct.Invoke(Message);
            if (subStringLen == CurDialog.Message.Length)
            {
                bUpdating = false;
                Ans1 = CurDialog.Ans1;
                Ans2 = CurDialog.Ans2;
                Ans3 = CurDialog.Ans3;
                if (!string.IsNullOrEmpty(Ans1) && !string.IsNullOrEmpty(Ans2) && !string.IsNullOrEmpty(Ans3))
                {
                    DelShow3AnsDialog?.Invoke();
                }
                else if (!string.IsNullOrEmpty(Ans1) && !string.IsNullOrEmpty(Ans2))
                {
                    DelShow2AnsDialog?.Invoke();
                }
            }
            UpdateUI();
        }
    }
    public void StartDialogList(List<DialogData> data, string startId)
    {
        //Debug.Log("StartDialogList");
        DialogList = data;
        DelOnShowDialog?.Invoke();
        ResetData();
        UpdateUI();
        StartCoroutine(_StartDialogList(data, startId));

    }
    IEnumerator _StartDialogList(List<DialogData> data, string startId)
    {
        yield return new WaitForSeconds(StartDelay * Time.timeScale);
        DelStartDialog?.Invoke();
        RunDialog(DialogList.Find(m=>m.Id == startId));

    }
    public void EndDialogList()
    {
        //Debug.Log("End Dialog");
        DelOnHideDialog?.Invoke();
        DelEndDialog?.Invoke();
        DialogList = null;
    }
    public void PauseDialog()
    {
        DelOnHideDialog?.Invoke();
        DelPauseDialog?.Invoke();
    }
    public bool ContinueDialog()
    {
        if (DialogList == null)
            return false;
        Debug.Log("ContinueDialog");
        DelOnShowDialog?.Invoke();
        DelResumeDialog?.Invoke();
        RunDialog(CurDialog);
        return true;
    }
    public void SkipDialog()
    {
        var skipToDialog = GetSkipToDialog();
        if(skipToDialog != null)
        {
            if (CurDialog != null)
            {
                CurDialog.OnDialogEnd?.Invoke();
            }
            RunDialog(skipToDialog);
            //DialogBoxClicked();
            //DialogBoxClicked();
        }

    }
    DialogData GetSkipToDialog()
    {
        string nextId = CurDialog.NextId;
        while(!string.IsNullOrEmpty(nextId))
        {
            var dialog = DialogList.Find(m=>m.Id == nextId);
            if(dialog == null)
            {
                return null;
            }
            //Debug.Log($"{dialog.Message} | {!dialog.bSkipable} | {!string.IsNullOrEmpty(dialog.Ans1)} | {string.IsNullOrEmpty(dialog.NextId)}");
            if (!dialog.CheckCanBeSkip()) return dialog;
            nextId = dialog.NextId;
        }
      
        return null;
    }
    void RunNextDialog(string nextId)
    {
        if(CurDialog != null)
        {
            CurDialog.OnDialogEnd?.Invoke();
        }
        if (bPauseTemporaryDialog)
            return;
        if (nextId == "RESTART")
            return;
        if (!string.IsNullOrEmpty(nextId))
        {
            var nextDialog = DialogList.Find(m => m.Id == nextId);
            if (nextDialog != null)
                RunDialog(nextDialog);
            else
                Debug.LogError("Cannot find next dialog with Id: " + nextId);
        }
        else
        {
            EndDialogList();
        }

    }
    void ResetData()
    {
        Title = "";
        tempMsg = "";
        Message = "";
        Ans1 = "";
        Ans2 = "";
        Ans3 = "";
        //bPauseTemporaryDialog = false;
    }
    void RunDialog(DialogData dialog)
    {
        CurDialog = dialog;
        bUpdating = true;
        ResetData(); 

        CurDialog.OnDialogStart?.Invoke();
        
        if (!string.IsNullOrEmpty(CurDialog.Ans1) && !string.IsNullOrEmpty(CurDialog.Ans2) && !string.IsNullOrEmpty(CurDialog.Ans3))
        {
            DelBegin3AnsDialog?.Invoke();
        }
        else if (!string.IsNullOrEmpty(CurDialog.Ans1) && !string.IsNullOrEmpty(CurDialog.Ans2))
        {
            DelBegin2AnsDialog?.Invoke();
        } else
        {
            DelBeginNormalDialog?.Invoke();
        }

        //DelSkipAvailable.Invoke(CurDialog.CheckCanBeSkip() && GetSkipToDialog() != null);
        if (CurDialog.CheckCanBeSkip())
        {
            DelSkipAvailable.Invoke(GetSkipToDialog() != null);
        }
        else
        {
            DelSkipAvailable.Invoke(false);
        }
    }
    public void DialogBoxClicked()
    {
        if (DialogList == null)
        {
            Debug.Log("DialogBoxClicked error");
            return;
        }
        if (bUpdating)
        {
            Message = CurDialog.MessageAct != null? CurDialog.MessageAct.Invoke(CurDialog.Message): CurDialog.Message;
            bUpdating = false;
            UpdateUI();
        }
        else
        {
            RunNextDialog(CurDialog.NextId);
        }
    }
    public void GoNextDialogImmediately()
    {
        bUpdating = false;
        RunNextDialog(CurDialog.NextId);
    }
    public void Ans1Clicked()
    {
        CurDialog.OnAns1Select?.Invoke();
        RunNextDialog(CurDialog.Ans1_Id);
        DelEndAnsDialog.Invoke();
    }
    public void Ans2Clicked()
    {
        CurDialog.OnAns2Select?.Invoke();
        RunNextDialog(CurDialog.Ans2_Id);
        DelEndAnsDialog.Invoke();
    }
    public void Ans3Clicked()
    {
        CurDialog.OnAns3Select?.Invoke();
        RunNextDialog(CurDialog.Ans3_Id);
        DelEndAnsDialog.Invoke();
    }
    void UpdateUI()
    {
        DelUpdateTitle?.Invoke(Title);
        DelUpdateMessage?.Invoke(Message);
        DelUpdateAns1?.Invoke(Ans1);
        DelUpdateAns2?.Invoke(Ans2);
        DelUpdateAns3?.Invoke(Ans3);
    }
    public void ToggleTemporaryDialog(bool val)
    {
        bPauseTemporaryDialog = val;
    }
}
