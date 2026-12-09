using System.Globalization;

public static class ltFloat { 
    public static float Parse(object val)
    {
        if (val is float) return (float)val;
        return float.Parse(val + "", CultureInfo.CreateSpecificCulture("en-US"));
    }
}
