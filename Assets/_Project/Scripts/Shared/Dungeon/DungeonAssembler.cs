using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Shared
{
    /// <summary>
    /// Monta na cena o andar descrito por um DungeonLayout, usando os prefabs da RoomLibrary.
    /// Servidor e clientes chamam com a mesma seed e obtêm o mesmo andar.
    /// </summary>
    public static class DungeonAssembler
    {
        public static GameObject Build(DungeonLayout layout, RoomLibrary library)
        {
            var root = new GameObject($"Andar (seed {layout.Seed})");

            for (int i = 0; i < layout.Rooms.Count; i++)
            {
                PlacedRoom room = layout.Rooms[i];
                GameObject prefab = library.Get(room.Template.Id);
                if (prefab == null) throw new InvalidOperationException($"Sala '{room.Template.Id}' sem prefab na RoomLibrary");

                Vector3 origin = new Vector3(room.X * RoomCatalog.CellSize, 0f, room.Y * RoomCatalog.CellSize);
                GameObject go = UnityEngine.Object.Instantiate(prefab, origin, Quaternion.identity, root.transform);
                go.name = $"{i:00} {room.Template.Id}";
                foreach (RoomSocket socket in go.GetComponentsInChildren<RoomSocket>(true))
                    socket.SetOpen(room.UsedSockets.Contains(socket.Index));
            }

            foreach (Corridor corridor in layout.Corridors)
            {
                bool northSouth = corridor.Direction == Dir.North || corridor.Direction == Dir.South;
                GameObject prefab = northSouth ? library.CorridorNorthSouth : library.CorridorEastWest;
                foreach (Vector2Int cell in corridor.Cells)
                {
                    GameObject go = UnityEngine.Object.Instantiate(prefab, RoomCatalog.CellCenter(cell.x, cell.y), Quaternion.identity, root.transform);
                    go.name = $"Corredor {corridor.From}-{corridor.To}";
                }
            }
            return root;
        }

        /// <summary>Marcadores ativos de um tipo (portas fechadas desligam os seus).</summary>
        public static List<RoomMarker> Markers(GameObject root, MarkerKind kind)
        {
            var list = new List<RoomMarker>();
            foreach (RoomMarker m in root.GetComponentsInChildren<RoomMarker>(false))
                if (m.Kind == kind) list.Add(m);
            return list;
        }
    }

    /// <summary>O andar montado neste processo (servidor ou cliente).</summary>
    public static class DungeonRuntime
    {
        public static DungeonLayout Current { get; private set; }
        public static GameObject Root { get; private set; }
        public static event Action<DungeonLayout> Built;

        public static GameObject Build(int seed, RoomLibrary library)
        {
            if (Root != null) UnityEngine.Object.Destroy(Root);
            Current = DungeonGenerator.Generate(seed);
            Root = DungeonAssembler.Build(Current, library);
            Physics.SyncTransforms();
            Built?.Invoke(Current);
            return Root;
        }

        /// <summary>Resumo para o log: "entrance@0,0 combat_b@-6,4 ...".</summary>
        public static string Describe(DungeonLayout layout)
        {
            var parts = new List<string>();
            foreach (PlacedRoom r in layout.Rooms) parts.Add($"{r.Template.Id}@{r.X},{r.Y}");
            return string.Join(" ", parts);
        }
    }
}
