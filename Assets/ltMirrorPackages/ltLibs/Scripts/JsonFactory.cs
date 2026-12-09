using System;
using System.Text;
using UnityEngine;
using System.Collections.Generic;
using Pathfinding.Serialization.JsonFx;

/**
 * Json Convert Factory
 * Convert Json string to any class which extends JsonConvert<T> interface
 */
public interface JsonConvert<T>
{
    void setJsonObj(T jsonObj);
}


public class JsonFactorySpecial {
	public static string[] jsonToArray (string json) {
		if (json.Length == 0 || json.ToCharArray() [0] != '[' || json.ToCharArray() [json.Length - 1] != ']') {
			//print ("invalid string");
			return new string[0];
		}

		string newJson = json.Substring (1, json.Length - 2);
		//newJson = newJson.Replace(" ", String.Empty);

		return newJson.Split (',');
	}
	public static Dictionary<string, string> jsonToDictionary(string json) {
		return JsonReader.Deserialize<Dictionary<string, string>>(json);
	}
}

public static class JsonFactory
{
    public enum ParserState {
        READING_OBJECT,
        READING_ARRAY
    }


    public static List<String> extractObjects(String array) {
        ParserState state = ParserState.READING_ARRAY;
        List<String> result = new List<String>();
        StringBuilder currentObject = null;
        int i = 0;
        int parenthesisBalance = 0;
        foreach (char c in array.ToCharArray()) {
            switch (c) {
                case '{': {
                    if (state == ParserState.READING_ARRAY) {
                        state = ParserState.READING_OBJECT;
                        currentObject = new StringBuilder();
                    }
                    parenthesisBalance++;
                    currentObject.Append(c);
                    break;
                }
                case '}': {
                    if (state == ParserState.READING_ARRAY) {
                        //error
                    } else {
                        currentObject.Append(c);
                        parenthesisBalance--;
                        if (parenthesisBalance == 0) {
                            state = ParserState.READING_ARRAY;
                            result.Add(currentObject.ToString());
                        }
                    }
                    break;
                }
                default: {
                    if (state == ParserState.READING_OBJECT) {
                        currentObject.Append(c);
                    }
                    break;
                }
            }
            i++;
        }
        return result;
    }
    public static List<T> SerializeJsonList<T>(List<string> jsonList) where T : class
    {
        List<T> result = new List<T>();
        foreach (string json in jsonList)
        {
            T obj = JsonUtility.FromJson<T>(json);
            result.Add(obj);
        }
        return result;
    }
    public static T convertStringToObject<T, J>(string jsonString)
        where T : JsonConvert<J>, new()
        where J : class
    {
        T finalObj = new T();
        if (jsonString.Length > 0) if (jsonString[0] == '[') return finalObj;
        if (JsonFactory.extractObjects(jsonString).Count > 1)
        {
            return finalObj;
        }
        finalObj.setJsonObj(JsonUtility.FromJson<J>(jsonString));
        return finalObj;
    }
    public static List<T> convertStringToArray<T, J>(string jsonString)
        where T : JsonConvert<J>, new()
        where J : class
    {
        List<T> finalObjList = new List<T>();
        List<J> jsonConvertList = JsonFactory.SerializeJsonList<J>(JsonFactory.extractObjects(jsonString));
        foreach (J jsonConvertInfo in jsonConvertList)
        {
            T finalObj = new T();
            finalObj.setJsonObj(jsonConvertInfo);
            finalObjList.Add(finalObj);
        }
        return finalObjList;
    }
    public static string convertDictionaryToJson(Dictionary<string, string> data)
    {
        List<string> tempData = new List<string>();
        foreach (var item in data)
        {
            tempData.Add(string.Format("\"{0}\":\"{1}\"", item.Key, item.Value));
        }
        return "{" + string.Join(",", tempData.ToArray()) + "}";
    }
    public static string convertDictionaryToDataString(Dictionary<string, string> data, string seperator)
    {
        List<string> tempData = new List<string>();
        foreach (var item in data)
        {
            tempData.Add(string.Format("{0}:{1}", item.Key, item.Value));
        }
        return string.Join(seperator, tempData.ToArray());
    }
    public static Dictionary<string, string> convertDataStringToDictionary(string data, char[] seperator)
    {
        Dictionary<string, string> dict = new Dictionary<string, string>();
        string[] tempData = data.Split(seperator);
        foreach (string item in tempData)
        {
            string[] comps = item.Split(':');
            dict.Add(comps[0], comps[1]);
        }
        return dict;
    }

}
