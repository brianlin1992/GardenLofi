using Sirenix.OdinInspector;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Formatters.Binary;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

public delegate bool Predicate();
[System.Serializable] public class mEvent : UnityEngine.Events.UnityEvent { }
[System.Serializable] public class mEventVector2 : UnityEngine.Events.UnityEvent<Vector2> { }

[System.Serializable]
public struct EventAction
{
    public string action;
    [TextArea(3, 10)]
    public string param;
}
[InlineProperty(LabelWidth = 30)]
[System.Serializable]
public class RangeInt
{
    [HorizontalGroup]
    public int min;
    [HorizontalGroup]
    public int max;
    public int value { get { return UnityEngine.Random.Range(min, max + 1); } }
    public RangeInt()
    {

    }
    public RangeInt(string data)//1-2
    {
        string[] strArr = null;
        if (data.Contains("-"))
        {
            strArr = data.Split('-');
        }
        if (data.Contains("~"))
        {
            strArr = data.Split('~');
        }
        if (strArr == null) strArr = new string[] { data };
        if (strArr.Length == 2)
        {
            min = strArr[0].ParseIntInvariantCulture();
            max = strArr[1].ParseIntInvariantCulture();
        }
        if (strArr.Length == 1)
        {
            min = strArr[0].ParseIntInvariantCulture();
            max = strArr[0].ParseIntInvariantCulture();
        }
    }
    public RangeInt(int _min, int _max)//1-2
    {
        min = _min;
        max = _max;
    }
    public bool CheckInRange(int val)
    {
        return val >= min && val <= max;
    }
}
//[InlineProperty(LabelWidth = 30)]
[System.Serializable]
public class RangeFloat
{
    //[HorizontalGroup]
    public float min;
    //[HorizontalGroup]
    public float max;
    public float value { get { return UnityEngine.Random.Range(min, max); } }
    public RangeFloat()
    {

    }
    public RangeFloat(float _min, float _max)//1-2
    {
        min = _min;
        max = _max;
    }
    public float ValueByRatio(float ratio)
    {
        return min + ratio * (max - min);
    }
}
[System.Serializable] public class mEventString : UnityEngine.Events.UnityEvent<string> { }
[System.Serializable] public class mEventBool : UnityEngine.Events.UnityEvent<bool> { }
[System.Serializable] public class mEventInt : UnityEngine.Events.UnityEvent<int> { }
[System.Serializable] public class mEventFloat : UnityEngine.Events.UnityEvent<float> { }
[System.Serializable] public class mEventColor : UnityEngine.Events.UnityEvent<Color> { }
public static class MyRandom
{
    public static float p2Random
    {
        get { return 0.8f + 0.4f * UnityEngine.Random.value; }
    }
    public static float p3Random
    {
        get { return 0.7f + 0.6f * UnityEngine.Random.value; }
    }
    public static float p4Random
    {
        get { return 0.6f + 0.8f * UnityEngine.Random.value; }
    }
    public static float p5Random
    {
        get { return 0.5f + 1f * UnityEngine.Random.value; }
    }
    public static float p5UpDownRandom
    {
        get { return -0.5f + 1f * UnityEngine.Random.value; }
    }
}
public static class AudioHelper
{
    public static int getBytePositionBySecond(int skipToTime, int sampleRate, int frameSize, int OFFSET)
    {
        int numberOfFrames = (skipToTime * sampleRate) / 1152;
        numberOfFrames -= 2; // Or whatever it took to reach a stable frame size
        int skipPositionInBytes = (numberOfFrames * frameSize) + OFFSET;
        return skipPositionInBytes;
    }

}
public static class TransformUtility
{
    public static bool AreEqual(this Vector3[] array1, Vector3[] array2)
    {
        if (array1 == null || array2 == null) return false;
        if (array1.Length != array2.Length)
        {
            return false;
        }

        for (int i = 0; i < array1.Length; i++)
        {
            if (array1[i] != array2[i])
            {
                return false;
            }
        }

        return true;
    }
    public static int RemoveAll<TKey, TValue>(this Dictionary<TKey, TValue> dictionary, Predicate<TValue> match)
    {
        if (dictionary == null)
            throw new ArgumentNullException(nameof(dictionary));

        if (match == null)
            throw new ArgumentNullException(nameof(match));

        var keysToRemove = new List<TKey>();

        // Collect keys to remove
        foreach (var kvp in dictionary)
        {
            if (match(kvp.Value))
            {
                keysToRemove.Add(kvp.Key);
            }
        }

        // Remove collected keys
        foreach (var key in keysToRemove)
        {
            dictionary.Remove(key);
        }

        return keysToRemove.Count; // Return the number of removed entries
    }
    public static void ScaleToFitSize(this Image img, Vector2 targetSize)
    {
        img.SetNativeSize();
        var tex = img.sprite.texture;
        float scaleX = tex.width * 1f / targetSize.x;
        float scaleY = tex.height * 1f / targetSize.y;
        float realScale = 1;
        realScale = 1f / (scaleX < scaleY ? scaleY : scaleX);
        img.rectTransform.localScale = new Vector3(realScale, realScale, 1f);
    }

    public static string AddBold(this string str, bool bBold = true)
    {
        if (bBold)
            return $"<b>{str}</b>";
        return str;
    }
    public static string AddColor(this string str, string color)
    {
        return $"<color={color}>{str}</color>";
    }
    public static void SetLayer(this Transform trans, int layer)
    {
        trans.gameObject.layer = layer;
        foreach (Transform child in trans)
            child.SetLayer(layer);
    }
    public static Transform FindTransform(Transform parent, string name)
    {
        if (parent == null)
        {
            Debug.LogError("FindTransform: " + name + " is null");
            return null;
        }
        if (parent.name.Equals(name)) return parent;
        foreach (Transform child in parent)
        {
            Transform result = FindTransform(child, name);
            if (result != null) return result;
        }
        return null;
    }
    public static List<Transform> FindTransformList(Transform parent, string name)
    {
        List<Transform> transformList;
        if (parent == null)
        {
            Debug.LogError("FindTransform: " + name + " is null");
            return null;
        }
        transformList = new List<Transform>(parent.GetComponentsInChildren<Transform>());
        if (transformList.Count > 0)
        {
            return transformList.FindAll(t => t.name.Equals(name));
        }
        return null;
    }
    public static bool IsNullOrEmpty<T>(this List<T> list)
    {
        if (list == null) return true;
        if (list.Count == 0) return true;
        return false;
    }
    public static List<T> Clone<T>(this List<T> list) where T : class
    {
        if (list == null) return null;
        return new List<T>(list);
    }
    public static bool IsNullOrEmpty<T>(this T[] list)
    {
        if (list == null) return true;
        if (list.Length == 0) return true;
        return false;
    }
    public static void GetAllChild(List<Transform> toList, Transform parent, int childLevelMax)
    {
        if (childLevelMax == 0)
            return;
        toList.Add(parent);
        foreach (Transform child in parent)
        {
            GetAllChild(toList, child, childLevelMax - 1);
        }
    }
    public static string ResolveTextSize(string input, int lineLength)
    {

        // Split string by char " "         
        string[] words = input.Split(" "[0]);

        // Prepare result
        string result = "";

        // Temp line string
        string line = "";

        // for each all words        
        foreach (string s in words)
        {
            // Append current word into line
            string temp = line + " " + s;

            // If line length is bigger than lineLength
            if (temp.Length > lineLength)
            {

                // Append current line into result
                result += line + "\n";
                // Remain word append into new line
                line = s;
            }
            // Append current word into current line
            else
            {
                line = temp;
            }
        }

        // Append last line into result        
        result += line;

        // Remove first " " char
        return result.Substring(1, result.Length - 1);
    }
    public static T[] Shuffle<T>(this T[] texts)
    {
        // Knuth shuffle algorithm :: courtesy of Wikipedia :)
        for (int t = 0; t < texts.Length; t++)
        {
            T tmp = texts[t];
            int r = UnityEngine.Random.Range(t, texts.Length);
            texts[t] = texts[r];
            texts[r] = tmp;
        }
        return texts;
    }
    public static List<T> Shuffle<T>(this List<T> texts)
    {
        // Knuth shuffle algorithm :: courtesy of Wikipedia :)
        for (int t = 0; t < texts.Count; t++)
        {
            T tmp = texts[t];
            int r = UnityEngine.Random.Range(t, texts.Count);
            texts[t] = texts[r];
            texts[r] = tmp;
        }
        return texts;
    }
    public static bool CompareListsUnordered<T>(this List<T> a, List<T> b, Func<T, T, bool> check)
    {
        if (a.Count != b.Count)
            return false;

        // Make a mutable copy of b so we can "consume" matches
        var remaining = new List<T>(b);

        foreach (var itemA in a)
        {
            bool matched = false;

            for (int i = 0; i < remaining.Count; i++)
            {
                if (check(itemA, remaining[i]))
                {
                    // Found a match → remove it so duplicates are correctly handled
                    remaining.RemoveAt(i);
                    matched = true;
                    break;
                }
            }

            if (!matched)
                return false; // A's item has no match in B
        }

        return true; // All items matched
    }

    public static string getGeneratedId()
    {
        string PEID;
        string charString;
        int i;
        string[] charArray;
        PEID = "";
        charString = "a b c d e f g h i j k l m n o p q r s t u v w x y z A B C D E F G H I J K L M N O P Q R S T U V W X Y Z 1 2 3 4 5 6 7 8 9 0";
        charArray = charString.Split(' ');

        for (i = 0; i < 4; i++)
        {
            PEID = PEID + charArray[UnityEngine.Random.Range(0, charArray.Length)];
        }
        PEID.Replace(" ", "");

        return PEID;
    }
    public static string colorToHex(Color32 color)
    {
        string hex = color.r.ToString("X2") + color.g.ToString("X2") + color.b.ToString("X2");
        return hex;
    }

    public static Color hexToColor(string hex)
    {
        hex = hex.Replace("0x", "");//in case the string is formatted 0xFFFFFF
        hex = hex.Replace("#", "");//in case the string is formatted #FFFFFF
        byte a = 255;//assume fully visible unless specified in hex
        byte r = byte.Parse(hex.Substring(0, 2), System.Globalization.NumberStyles.HexNumber);
        byte g = byte.Parse(hex.Substring(2, 2), System.Globalization.NumberStyles.HexNumber);
        byte b = byte.Parse(hex.Substring(4, 2), System.Globalization.NumberStyles.HexNumber);
        //Only use alpha if the string has enough characters
        if (hex.Length == 8)
        {
            a = byte.Parse(hex.Substring(6, 2), System.Globalization.NumberStyles.HexNumber);
        }
        return new Color32(r, g, b, a);
    }
    public static string convertTimeToString(float time)
    {
        /* if (time < 3)
         {
             return time.ToString("F2") + "s";
         }*/
        if (time <= 61)
        {
            return (int)time + "s";
        }
        if (time <= 3601)
        {
            return (int)(time / 60) + "m" + (int)(time % 60) + "s";
        }
        if (time <= 86401)
        {
            return (int)(time / 3600) + "h" + (int)((time % 3600) / 60) + "m" + (int)((time % 3600) % 60) + "s";
        }
        return (int)(time / 86401) + "D" + (int)((time % 86401) / 3600) + "hr" + (int)((time % 86401) % 3600 / 60) + "m";

    }

    /*
     * String.Format("{0:n0}", 9876); // No digits after the decimal point. Output: 9,876 However, the format maybe different from country to country
     *   string comma = value.ToString("{#,##0}");
     */
    public static string customNumberToString(long value)
    {
        //string comma = value.ToString("#,##0");
        string sign = value < 0 ? "-" : "";
        value = Math.Abs(value);
        string num = value.ToString();
        string comma = "";
        for (int i = num.Length; i-- > 0;)
        {
            comma = num[i] + comma;
            if ((num.Length - i) % 3 == 0 && i != 0)
                comma = "," + comma;
        }
        if (value < 99999)
            return sign + comma;
        string front = comma.Substring(0, Mathf.Min(comma.Length, 4));
        if (front.EndsWith(","))
            front = front.Substring(0, front.Length - 1);
        int commaCount = comma.Split(',').Length - 1;
        front = front.Replace(",", ".");
        front = front.Replace("-.", "-0.");
        if (commaCount < 5)
        {
            switch (commaCount)
            {
                case 0:
                    return sign + front;
                case 1:
                    return sign + front + "K";
                case 2:
                    return sign + front + "M";
                case 3:
                    return sign + front + "B";
                case 4:
                    return sign + front + "T";
                default:
                    break;
            }
        }
        else
        {
            string[] charArray = "a b c d e f g h i j k l m n o p q r s t u v w x y z".Split(' ');
            if (commaCount >= charArray.Length + 5)
                return sign + string.Format("{0:E2}", value);
            string charPick = charArray[(commaCount - 5) % charArray.Length];
            return sign + front + charPick + charPick;
        }
        return sign + front;
        /*
        for (int i = 0; i < 20; i++)
        {
            ulong value = 123;
            print(TransformUtility.customNumberToString((long)(value * System.Math.Pow(10, i))));
        }*/
    }

    public static string ToAbbreviatedString(long value)
    {
        string sign = value < 0 ? "-" : "";
        value = Math.Abs(value);

        if (value < 1000)
        {
            return sign + value.ToString();
        }

        string num = value.ToString();
        string comma = "";
        for (int i = num.Length; i-- > 0;)
        {
            comma = num[i] + comma;
            if ((num.Length - i) % 3 == 0 && i != 0)
                comma = "," + comma;
        }

        int commaCount = comma.Split(',').Length - 1;

        string front = comma.Substring(0, Mathf.Min(comma.Length, 4));

        if (front.EndsWith(","))
            front = front.Substring(0, front.Length - 1);

        front = front.Replace(",", ".");

        if (front.EndsWith(".0"))
            front = front.Substring(0, front.Length - 2);

        if (front.StartsWith(".")) front = "0" + front;

        if (commaCount < 5)
        {
            switch (commaCount)
            {
                case 1: return sign + front + "K";
                case 2: return sign + front + "M";
                case 3: return sign + front + "B";
                case 4: return sign + front + "T";
                default: return sign + front;
            }
        }
        else
        {
            string[] charArray = "a b c d e f g h i j k l m n o p q r s t u v w x y z".Split(' ');

            if (commaCount >= charArray.Length + 5)
                return sign + string.Format("{0:E2}", value);

            string charPick = charArray[(commaCount - 5) % charArray.Length];
            return sign + front + charPick + charPick;
        }
    }

    public static Vector3 GetRandomLocWithinRadius(Vector3 Origin, float DistanceMax, float DistanceMin)
    {
        Vector3 V = Vector3.zero;
        Vector3 Vmin = Vector3.zero;
        float Angle = 0;
        float newDistanceMin = 0;

        newDistanceMin += (DistanceMax - DistanceMin) / 2;
        Angle = UnityEngine.Random.value * Mathf.PI * 2.0f;

        V.x = Mathf.Sin(Angle) * (DistanceMax - newDistanceMin) * UnityEngine.Random.value;
        V.z = Mathf.Cos(Angle) * (DistanceMax - newDistanceMin) * UnityEngine.Random.value;
        Vmin.x = Mathf.Sin(Angle) * (newDistanceMin);
        Vmin.z = Mathf.Cos(Angle) * (newDistanceMin);
        return Origin + Vmin + V;
    }
    public static Vector3 GetRandom2DLocWithinRadius(Vector3 Origin, float DistanceMax, float DistanceMin)
    {
        Vector3 V = Vector3.zero;
        Vector3 Vmin = Vector3.zero;
        float Angle = 0;
        float newDistanceMin = 0;

        newDistanceMin += (DistanceMax - DistanceMin) / 2;
        Angle = UnityEngine.Random.value * Mathf.PI * 2.0f;

        V.x = Mathf.Sin(Angle) * (DistanceMax - newDistanceMin) * UnityEngine.Random.value;
        V.y = Mathf.Cos(Angle) * (DistanceMax - newDistanceMin) * UnityEngine.Random.value;
        Vmin.x = Mathf.Sin(Angle) * (newDistanceMin);
        Vmin.y = Mathf.Cos(Angle) * (newDistanceMin);
        return Origin + Vmin + V;
    }
    public static T ParseEnum<T>(string value)
    {
        try
        {
            return (T)System.Enum.Parse(typeof(T), value, true);
        }
        catch (System.ArgumentException e)
        {
            Debug.LogWarning(value + " is not a valid value of " + typeof(T));
            Debug.LogError(e.Message);
        }
        return default(T);
    }
    public static T ParseEnum<T>(string value, T defaultVal)
    {
        T result;
        EnumTryParse(value, defaultVal, out result);
        //try
        //{
        //    return (T)System.Enum.Parse(typeof(T), value, true);
        //}
        //catch (System.ArgumentException e)
        //{
        //    return defaultVal;
        //}
        return result;
    }
    public static bool EnumTryParse<T>(string input, T defaultVal, out T theEnum)
    {
        foreach (string en in System.Enum.GetNames(typeof(T)))
        {
            if (en.Equals(input, System.StringComparison.CurrentCultureIgnoreCase))
            {
                theEnum = (T)System.Enum.Parse(typeof(T), input, true);
                return true;
            }
        }

        theEnum = defaultVal;
        return false;
    }
    public static List<T> ParseEnumList<T>(string input, char separator)
    {
        List<T> result = new List<T>();
        var strArr = input.Split(separator);
        foreach (var str in strArr)
        {
            result.Add(ParseEnum<T>(str));
        }
        return result;
    }
    public static T Random<T>(this List<T> list) where T : class
    {
        if (list.Count == 1) return list[0];
        return list.Count == 0 ? null : list[UnityEngine.Random.Range(0, list.Count)];
    }
    public static T Random<T>(this T[] list) where T : class
    {
        return list.Length == 0 ? null : list[UnityEngine.Random.Range(0, list.Length)];
    }
    public static int RandomIndexExcept<T>(this List<T> list, int exceptionIndex) where T : class
    {
        if (list.Count == 0) return -1;
        if (exceptionIndex < 0 || exceptionIndex >= list.Count)
        {
            return UnityEngine.Random.Range(0, list.Count);
        }
        var index = UnityEngine.Random.Range(0, list.Count - 1);
        if (index >= exceptionIndex) return index + 1;
        return index;
    }
    public static int RandomIndexExcept<T>(this T[] list, int exceptionIndex)
    {
        if (list.Length == 0) return -1;
        if (exceptionIndex < 0 || exceptionIndex >= list.Length)
        {
            return UnityEngine.Random.Range(0, list.Length);
        }
        var index = UnityEngine.Random.Range(0, list.Length - 1);
        if (index >= exceptionIndex) return index + 1;
        return index;
    }
    public static List<T> TakeRandom<T>(this List<T> list, int count) where T : class
    {
        List<T> result = new List<T>();
        int numToChoose = count;
        for (int numLeft = list.Count; numLeft > 0; numLeft--)
        {
            float prob = (float)numToChoose / numLeft;
            if (UnityEngine.Random.value <= prob)
            {
                numToChoose--;
                result.Add(list[numLeft - 1]);
                if (numToChoose == 0)
                    break;
            }
        }
        return result;
        //var cnt = Mathf.Min(list.Count, count);
        //if (cnt == 0) return new List<T>();
        //    List<T> newList = new List<T>(list.ToArray());
        //newList.Shuffle();
        //while (newList.Count > cnt) newList.RemoveAt(newList.Count - 1);
        //return newList;
    }
    public static List<T> TakeRandomExceptFromList<T>(this List<T> list, int count, List<T> exceptionList) where T : class
    {
        List<T> filteredList = list.Except(exceptionList).ToList();
        return filteredList.TakeRandom(count);
    }
    public static T RandomWithChance<T>(this List<T> list, System.Func<T, int> GetChance) where T : class
    {
        // Error handling for empty list
        if (list == null || list.Count == 0)
            return null;

        // Calculate total chance
        int totalChance = 0;
        foreach (T item in list)
        {
            totalChance += GetChance(item);
        }

        // Generate a random number within total chance
        int randomNumber = UnityEngine.Random.Range(0, totalChance);

        // Iterate through the list to find the selected item
        int accumulatedChance = 0;
        foreach (T item in list)
        {
            accumulatedChance += GetChance(item);
            if (randomNumber < accumulatedChance)
            {
                return item;
            }
        }

        // This line should never be reached, but to satisfy compiler
        return null;
    }
    public static T RandomExceptList<T>(this List<T> list, List<T> exceptionList) where T : class
    {
        if (list == null || list.Count == 0)
        {
            return null;
        }
        // Create a HashSet for the exception list for faster lookups
        HashSet<T> exceptionSet = new HashSet<T>(exceptionList);

        // Filter the list to exclude items in the exception list
        T[] filteredList = list.Where(item => !exceptionSet.Contains(item)).ToArray();

        // Return a random item from the filtered list or null if the filtered list is empty
        return filteredList.Length == 0 ? null : filteredList[UnityEngine.Random.Range(0, filteredList.Length)];
    }
    public static T TakeAnyAndRemove<T>(this List<T> list, int startIndex = 0)
    {
        if (list == null || list.Count == 0)
        {
            return default(T);
        }
        int index = UnityEngine.Random.Range(startIndex, list.Count);
        T item = list[index];
        list.RemoveAt(index);
        return item;
    }
    public static int RandomIndexWithChance<T>(this List<T> list, System.Func<T, int> GetChance)
    {
        // Error handling for empty list
        if (list == null || list.Count == 0)
            return -1;

        // Calculate total chance
        int totalChance = 0;
        foreach (T item in list)
        {
            totalChance += GetChance(item);
        }

        // Generate a random number within total chance
        int randomNumber = UnityEngine.Random.Range(0, totalChance);

        // Iterate through the list to find the selected item
        int accumulatedChance = 0;
        for (int i = 0; i < list.Count; i++)
        {
            T item = list[i];
            accumulatedChance += GetChance(item);
            if (randomNumber < accumulatedChance)
            {
                return i;
            }
        }

        // This line should never be reached, but to satisfy compiler
        return -1;
    }
    public static void CopyTransform(Transform from, Transform to)
    {
        to.localPosition = from.localPosition;
        to.localRotation = from.localRotation;
        to.localScale = from.localScale;
    }
    public static void ClonePrefabToListByCount<T>(
    T prefab,
    List<T> list,
    int count,
    Transform parent,
    Action<T, int> updateItemAction = null) where T : MonoBehaviour
    {
        if (prefab == null) return;
        if (list == null) return;

        count = Mathf.Max(0, count);

        // -----------------------------
        // Destroy extras
        // -----------------------------
        for (int i = list.Count - 1; i >= count; i--)
        {
            if (list[i] != null)
                UnityEngine.Object.Destroy(list[i].gameObject);

            list.RemoveAt(i);
        }

        // -----------------------------
        // Create missing
        // -----------------------------
        while (list.Count < count)
        {
            GameObject go = UnityEngine.Object.Instantiate(prefab.gameObject);
            go.transform.SetParent(parent, false);
            go.SetActive(true);

            T comp = go.GetComponent<T>();
            if (comp == null)
            {
                UnityEngine.Object.Destroy(go);
                return;
            }

            list.Add(comp);
        }

        // -----------------------------
        // Update all active items
        // -----------------------------
        if (updateItemAction != null)
        {
            for (int i = 0; i < count; i++)
            {
                if (list[i] != null)
                    updateItemAction.Invoke(list[i], i);
            }
        }
    }
    public static void AlignCenterToParent(this RectTransform target)
    {
        target.anchorMin = new Vector2(0.5f, 0.5f);
        target.anchorMax = new Vector2(0.5f, 0.5f);
        target.anchoredPosition = Vector2.zero;
    }
    public static T DeepClone<T>(T obj)
    {
        using (var ms = new MemoryStream())
        {
            var formatter = new BinaryFormatter();
            formatter.Serialize(ms, obj);
            ms.Position = 0;

            return (T)formatter.Deserialize(ms);
        }
    }

    public static void AlignAndParentTo(Transform obj, Transform to)
    {
        obj.parent = to.transform;
        obj.localPosition = Vector3.zero;
        obj.localRotation = new Quaternion();
    }
    public static int CompareWithAtLeastOneNull(object a, object b)
    {
        if (a == null)
            if (b == null)
                return 0;
            else
                return -1;
        return 1;

    }
    public static int GetRandomIntFromString(string value)
    {
        if (!value.Contains("~"))
        {
            return int.Parse(value);
        }
        var strList = value.Split('~');
        var start = strList[0].ParseIntInvariantCulture();
        var end = strList[1].ParseIntInvariantCulture();
        return UnityEngine.Random.Range(start, end + 1);
    }
    public static string RemoveSpecialCharacters(string str)
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (char c in str)
        {
            if (c != '<' && c != '>' && c != '?' && c != '!' && c != '@' && c != '#' && c != '$' && c != '%' && c != '^' && c != '&' && c != '*' && c != '+' && c != '-' && c != ':' && c != ';' && c != ',' && c != '|'
                  && c != '=' && c != '[' && c != ']' && c != '{' && c != '}' && c != '\'' && c != '"' && c != '/' && c != '\\')
            //if ((c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '.' || c == '_')
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }
    public static int GetClampIntByIndex(this string dataStr, char separator, int index)
    {
        var list = dataStr.Split(separator);
        index = Mathf.Clamp(index, 0, list.Length - 1);
        return int.Parse(list[index]);
    }
    public static string GetClampStringByIndex(this string dataStr, char separator, int index)
    {
        var list = dataStr.Split(separator);
        index = Mathf.Clamp(index, 0, list.Length - 1);
        return list[index];
    }
    public static bool HasValue(this double value)
    {
        return !System.Double.IsNaN(value) && !System.Double.IsInfinity(value);
    }
    public static System.DateTime ChangeTime(this System.DateTime dateTime, int hours, int minutes, int seconds, int milliseconds)
    {
        return new System.DateTime(
            dateTime.Year,
            dateTime.Month,
            dateTime.Day,
            hours,
            minutes,
            seconds,
            milliseconds,
            dateTime.Kind);
    }
    public static System.DateTime ChangeTime(this System.DateTime dateTime, int years, int months, int days)
    {
        return new System.DateTime(
           years,
           months,
           days,
            dateTime.Hour,
            dateTime.Minute,
            dateTime.Second,
            dateTime.Millisecond,
            dateTime.Kind);
    }

    static float REF_HEIGHT = 800;
    static float DEVICE_HEIGHT = 0;
    static float ADJUST_RATIO_BY_HEIGHT = 0;
    public static float AdjustRatioByHeight
    {
        get
        {
            if (DEVICE_HEIGHT == 0)
#if UNITY_EDITOR
                DEVICE_HEIGHT = Camera.main.pixelHeight;
#else
                DEVICE_HEIGHT = Screen.currentResolution.height;
#endif
            if (ADJUST_RATIO_BY_HEIGHT == 0)
            {
                ADJUST_RATIO_BY_HEIGHT = DEVICE_HEIGHT / REF_HEIGHT;
            }
            return ADJUST_RATIO_BY_HEIGHT;
        }
    }
#if UNITY_EDITOR
    [UnityEditor.MenuItem("Tools/Open Persistent Data Path", false, 0)]
    public static void OpenPersistentDataPath()
    {
        var path = Application.persistentDataPath + @"/";
        Debug.Log("Open " + path.Replace(@"/", @"\"));
        System.Diagnostics.Process.Start("explorer.exe", "/select," + path.Replace(@"/", @"\"));
    }
#endif

    public static float ParseFloatInvariantCulture(this string input)
    {
        return float.Parse(input, CultureInfo.InvariantCulture);
    }
    public static int ParseIntInvariantCulture(this string input)
    {
        return int.Parse(input, CultureInfo.InvariantCulture);
    }
    public static float ParseFloatInvariantCulture(this string input, float defaultVal)
    {
        if (string.IsNullOrEmpty(input)) return defaultVal;
        return float.Parse(input, CultureInfo.InvariantCulture);
    }
    public static int ParseIntInvariantCulture(this string input, int defaultVal)
    {
        if (string.IsNullOrEmpty(input)) return defaultVal;
        return int.Parse(input, CultureInfo.InvariantCulture);
    }
    public static T RandomElement<T>(this IEnumerable<T> enumerable)
    {
        return enumerable.ElementAt(UnityEngine.Random.Range(0, enumerable.Count()));
    }
    public static int CeilToInt(this float val)
    {
        return Mathf.CeilToInt(val);
    }
    public static string GetTimeStr(this float battleTiming)
    {
        int totalSeconds = Mathf.FloorToInt(battleTiming);
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        return string.Format("{0:D2} : {1:D2}", minutes, seconds);
    }
    public static string ToTimeStr(this int battleTiming)
    {
        int totalSeconds = Mathf.FloorToInt(battleTiming);
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        return string.Format("{0:D2} : {1:D2}", minutes, seconds);
    }
    public static void SplitNameAndNumber(string input, out string text, out int number)
    {
        Match match = Regex.Match(input, @"^(.*?)(\d+)$");

        if (match.Success)
        {
            text = match.Groups[1].Value;
            int.TryParse(match.Groups[2].Value, out number);
        }
        else
        {
            text = input;
            number = 0;
        }
    }
}

public class ApplicationUtil
{
    public static RuntimePlatform platform
    {
        get
        {
#if UNITY_ANDROID
            return RuntimePlatform.Android;
#elif UNITY_IOS
                 return RuntimePlatform.IPhonePlayer;
#elif UNITY_STANDALONE_OSX
                 return RuntimePlatform.OSXPlayer;
#elif UNITY_STANDALONE_WIN
            return RuntimePlatform.WindowsPlayer;
#endif
            return Application.platform;
        }
    }
}

public static class ScrollRectExtensions
{
    public static float GetValue(this UnityEngine.UI.ScrollRect scrollRect, float value)
    {
        return scrollRect.horizontal ?
                scrollRect.horizontalNormalizedPosition :
                scrollRect.verticalNormalizedPosition;
    }

    public static void SetValue(this UnityEngine.UI.ScrollRect scrollRect, float value)
    {
        if (scrollRect.horizontal)
        {
            scrollRect.horizontalNormalizedPosition = value;
        }
        else
        {
            scrollRect.verticalNormalizedPosition = value;
        }
    }
    public static float SetDecimal(this float val, int toDecimal)
    {
        if (toDecimal == 0) return Mathf.RoundToInt(val);
        float mul = Mathf.Pow(10, toDecimal);
        return Mathf.RoundToInt(val * mul) * 1f / mul;
    }
    /// <summary>
    /// Puts the string into the Clipboard.
    /// </summary>
    public static void CopyToClipboard(this string str)
    {
        GUIUtility.systemCopyBuffer = str;
    }
}