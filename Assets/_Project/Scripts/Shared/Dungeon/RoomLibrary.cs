using System;
using UnityEngine;

namespace Game.Shared
{
    /// <summary>Liga os ids das salas aos prefabs. Gerado pelo builder em Assets/_Project/Data/RoomLibrary.asset.</summary>
    [CreateAssetMenu(menuName = "Down to the Bones/Room Library")]
    public class RoomLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string Id;
            public GameObject Prefab;
        }

        public Entry[] Rooms = Array.Empty<Entry>();
        /// <summary>Célula de corredor norte-sul (paredes a leste e oeste).</summary>
        public GameObject CorridorNorthSouth;
        /// <summary>Célula de corredor leste-oeste (paredes ao norte e ao sul).</summary>
        public GameObject CorridorEastWest;

        public GameObject Get(string id)
        {
            foreach (Entry e in Rooms)
                if (e.Id == id) return e.Prefab;
            return null;
        }
    }
}
