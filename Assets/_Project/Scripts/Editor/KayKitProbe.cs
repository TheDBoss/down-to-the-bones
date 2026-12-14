using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Mostra no log o tamanho e o pivô das peças do KayKit Dungeon usadas nas salas.
    /// Linha de comando: -executeMethod Game.Editor.KayKitProbe.Log
    /// </summary>
    public static class KayKitProbe
    {
        public const string DungeonFbx =
            "Assets/_Project/Art/KayKit/KayKit_Dungeon_Pack_1.1_FREE/KayKit_Dungeon_Pack_1.1_FREE/Assets/fbx(unity)/";

        private static readonly string[] Pieces =
        {
            "floor_tile_large", "floor_tile_big_spikes", "wall", "wall_half", "wall_doorway", "wall_gated", "wall_corner",
            "pillar", "box_large", "crates_stacked", "chest", "chest_gold", "torch_lit", "torch_mounted", "barrel_large",
            "wall_doorway_sides", "wall_arched", "wall_open_scaffold", "wall_endcap", "wall_half_endcap", "wall_archedwindow_open", "wall_doorway_Tsplit",
        };

        [MenuItem("Down to the Bones/Ferramentas/Medir peças do KayKit")]
        public static void Log()
        {
            foreach (string name in Pieces)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DungeonFbx + name + ".fbx");
                if (prefab == null)
                {
                    Debug.Log($"[Probe] {name}: não encontrado");
                    continue;
                }
                var go = (GameObject)Object.Instantiate(prefab);
                var bounds = new Bounds(go.transform.position, Vector3.zero);
                bool first = true;
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                {
                    if (first) { bounds = r.bounds; first = false; }
                    else bounds.Encapsulate(r.bounds);
                }
                Debug.Log($"[Probe] {name}: centro={bounds.center:F2} tamanho={bounds.size:F2} min={bounds.min:F2}");
                Object.DestroyImmediate(go);
            }
        }
    }
}
