using System.Collections.Generic;
using Game.Shared;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Gera os ScriptableObjects de itens da Etapa A em Assets/_Project/Data/Items e o catálogo (Itens.asset).
    /// Item que já existe (mesmo Id) é mantido como está: dá para afinar números no Inspector sem perder.
    /// </summary>
    public static class ItemAssetBuilder
    {
        public const string Folder = "Assets/_Project/Data/Items";
        public const string CatalogPath = "Assets/_Project/Data/Itens.asset";

        [MenuItem("Down to the Bones/Fase 0/Gerar itens")]
        public static ItemCatalog LoadOrCreateCatalog()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                if (!AssetDatabase.IsValidFolder("Assets/_Project/Data")) AssetDatabase.CreateFolder("Assets/_Project", "Data");
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Items");
            }

            var items = new List<ItemDefinition>();
            foreach (ItemDefinition def in ItemCatalog.DefaultItems())
            {
                string path = $"{Folder}/{def.Id}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
                if (existing != null)
                {
                    Object.DestroyImmediate(def);
                    items.Add(existing);
                    continue;
                }
                AssetDatabase.CreateAsset(def, path);
                items.Add(def);
            }

            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ItemCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            // A ordem é a do código (é o índice que vai pela rede); itens extras criados à mão ficam no fim.
            var ordered = new List<ItemDefinition>(items);
            foreach (ItemDefinition extra in catalog.Items)
                if (extra != null && !ordered.Contains(extra)) ordered.Add(extra);
            catalog.Items = ordered.ToArray();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return catalog;
        }
    }
}
