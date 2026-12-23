using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace EscapeFire.Generation
{
    /// <summary>
    /// Prefabs behind the catalog categories (plan V4.2): which PolygonOffice models a generated room may use for a
    /// "bookshelf", "server_rack"…, plus the working extinguisher / fire / character prefabs. Built by
    /// EscapeFire > V4 > Build Generated Scene; lives in Resources so the headset can build rooms at runtime.
    /// </summary>
    [CreateAssetMenu(menuName = "EscapeFire/Scenario Asset Library")]
    public class ScenarioAssetLibrary : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public string category;
            public GameObject[] prefabs = new GameObject[0];
            [Tooltip("Optional things put on top (computer on a computer desk).")]
            public GameObject[] toppers = new GameObject[0];
            [Tooltip("V5.2: things placed on the shelf levels (books on a bookshelf).")]
            public GameObject[] shelfFill = new GameObject[0];
        }

        [Header("Set dressing of a generated room (RoomFiller)")]
        public GameObject[] fillerDesk = new GameObject[0];
        public GameObject[] fillerWall = new GameObject[0];
        public GameObject[] fillerCorner = new GameObject[0];
        public GameObject[] fillerEdge = new GameObject[0];
        public GameObject[] fillerRug = new GameObject[0];

        public List<Entry> categories = new List<Entry>();
        public GameObject co2Extinguisher;
        public GameObject waterExtinguisher;
        public GameObject fire;
        public GameObject[] people = new GameObject[0];
        public TMP_FontAsset font;

        [Header("V6 room finishes (a generated room is no longer a grey box)")]
        public GameObject floorWood;
        public GameObject floorTiles;
        public GameObject ceilingTile;
        public Material ceilingMaterial;
        public Material lightDiffuser;
        public Material exitSign;
        public Material[] posters = new Material[0];

        public Entry Find(string category) => categories.Find(e => e.category == category);

        public int PrefabCount
        {
            get
            {
                int n = 0;
                foreach (var e in categories) n += e.prefabs.Length;
                return n;
            }
        }
    }
}
