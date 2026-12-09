using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

public class TextDesignStyleText : MonoBehaviour
{
    public TextDesignStyleConfigSO Config;
    public TextDesignStyleConfigSO.DesignParagraphStyle Style;

    [Header("Components to copy from template")]
    public bool CopyGradient = true;
    public bool CopyOutline = true;
    public bool CopyShadow = true;

    private void Start()
    {
        LoadTextStyle();
    }

    [Button]
    public void LoadTextStyle()
    {
        if (Config == null) return;

        var styleData = Config.GetDesignDataByStyle(Style);
        if (styleData == null || styleData.Template == null)
        {
            Debug.LogWarning($"[TextDesignStyleText] No template for style {Style} in {Config.name}", this);
            return;
        }

        var template = styleData.Template;
        if (CopyGradient) ApplyGradient(template);
        if (CopyOutline) ApplyShadow<Outline>(template.GetComponent<Outline>());
        if (CopyShadow) ApplyShadow<Shadow>(GetExact<Shadow>(template));
    }

    // Outline derives from Shadow, so GetComponent<Shadow>() could return the Outline.
    static T GetExact<T>(GameObject go) where T : Shadow
    {
        foreach (var s in go.GetComponents<T>())
            if (s.GetType() == typeof(T)) return s;
        return null;
    }

    // UIGradient lives in Assembly-CSharp-firstpass, which this asmdef assembly cannot reference,
    // so it is handled by reflection.
    const string GradientTypeName = "JoshH.UI.UIGradient";
    static System.Type _gradientType;

    static System.Type GradientType
    {
        get
        {
            if (_gradientType != null) return _gradientType;
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                _gradientType = asm.GetType(GradientTypeName);
                if (_gradientType != null) break;
            }
            return _gradientType;
        }
    }

    void ApplyGradient(GameObject template)
    {
        var type = GradientType;
        if (type == null)
        {
            Debug.LogWarning($"[TextDesignStyleText] {GradientTypeName} not found", this);
            return;
        }

        var src = template.GetComponent(type);
        var dst = GetComponent(type);
        if (src == null)
        {
            if (dst != null) DestroyComp(dst);
            return;
        }
        if (dst == null) dst = gameObject.AddComponent(type);

        ((Behaviour)dst).enabled = ((Behaviour)src).enabled;
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic
            | System.Reflection.BindingFlags.DeclaredOnly;
        foreach (var f in type.GetFields(flags))
        {
            if (!f.IsPublic && !System.Attribute.IsDefined(f, typeof(SerializeField))) continue;
            var value = f.GetValue(src);
            if (value is Gradient g)
            {
                var copy = new Gradient();
                copy.SetKeys(g.colorKeys, g.alphaKeys);
                copy.mode = g.mode;
                value = copy;
            }
            f.SetValue(dst, value);
        }
        var update = type.GetMethod("ForceUpdateGraphic");
        if (update != null) update.Invoke(dst, null);
    }

    void ApplyShadow<T>(T src) where T : Shadow
    {
        var dst = GetExact<T>(gameObject);
        if (src == null)
        {
            if (dst != null) DestroyComp(dst);
            return;
        }
        if (dst == null) dst = gameObject.AddComponent<T>();

        dst.enabled = src.enabled;
        dst.effectColor = src.effectColor;
        dst.effectDistance = src.effectDistance;
        dst.useGraphicAlpha = src.useGraphicAlpha;
    }

    static void DestroyComp(Object o)
    {
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }
}
