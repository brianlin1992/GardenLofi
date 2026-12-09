using System.Collections;
using System.Collections.Generic;
using UnityEngine;
//Import this
using Pathfinding.Serialization.JsonFx;

//Json -> c# class website: http://json2csharp.com/

public class TestInfo 
{

    public class Reward
    {
        public int gold { get; set; }
    }

    public class Target
    {
        public int cure { get; set; }
    }

    public class EventList
    {
        public string event_code { get; set; }
        public string event_end_datetime { get; set; }
        public string event_name { get; set; }
        public string event_start_datetime { get; set; }
        public List<object> extra_data { get; set; }
        public string insert_date { get; set; }
        public List<object> join_conditions { get; set; }
        public string project_id { get; set; }
        public Reward reward { get; set; }
        public Target target { get; set; }
    }

    public class RootObject
    {
		public string event_list { get; set; }
        public string message { get; set; }
        public string status { get; set; }
    }
    public static readonly string FILE_NAME = "TEST";

    public static void init()
    {
        TextAsset content = (TextAsset)Resources.Load("JSON/" + FILE_NAME, typeof(TextAsset));
        RootObject jsonObject = JsonReader.Deserialize<RootObject>(content.text);
        //ltDebug.Log(" ===== "+jsonObject.event_list[0].event_code);
    }
}

