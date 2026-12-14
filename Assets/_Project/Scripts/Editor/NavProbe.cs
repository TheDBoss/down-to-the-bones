using System;
using System.Collections.Generic;
using Game.Net;
using Game.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Editor
{
    /// <summary>
    /// Diagnóstico: monta andares de várias seeds, faz o NavMesh dos bots (raio 0,45) e confere se dá para andar
    /// da entrada até cada baú, portal e ponto de monstro. Lista o que não dá.
    /// -executeMethod Game.Editor.NavProbe.Run [-seeds 200]
    /// </summary>
    public static class NavProbe
    {
        [MenuItem("Down to the Bones/Fase 0/Conferir caminhos (NavMesh)")]
        public static void Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-seeds");
            int count = i >= 0 && int.TryParse(args[i + 1], out int n) ? n : 200;
            var library = AssetDatabase.LoadAssetAtPath<RoomLibrary>(RoomPrefabBuilder.LibraryPath);
            var badRooms = new Dictionary<string, int>();
            int bad = 0;
            for (int seed = 0; seed < count; seed++)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                DungeonLayout layout = DungeonGenerator.Generate(seed);
                GameObject root = DungeonAssembler.Build(layout, library);
                NavMeshDataInstance nav = NavBaker.Bake(root, 0.45f, "Probe");
                Vector3 start = DungeonAssembler.Markers(root, MarkerKind.PlayerSpawn)[0].transform.position;
                NavMesh.SamplePosition(start, out NavMeshHit sh, 3f, NavMesh.AllAreas);
                foreach (MarkerKind kind in new[] { MarkerKind.Chest, MarkerKind.ExtractionPortal, MarkerKind.MonsterSpawn, MarkerKind.PlayerSpawn })
                {
                    foreach (RoomMarker m in DungeonAssembler.Markers(root, kind))
                    {
                        string room = m.GetComponentInParent<RoomInstance>()?.TemplateId;
                        // O Tesouro fica atrás da porta trancada: aqui ela não existe (sem RunFloor), então conta.
                        bool sampled = NavMesh.SamplePosition(m.transform.position, out NavMeshHit h, 3f, NavMesh.AllAreas);
                        var path = new NavMeshPath();
                        bool ok = sampled && NavMesh.CalculatePath(sh.position, h.position, NavMesh.AllAreas, path) &&
                                  path.status == NavMeshPathStatus.PathComplete;
                        if (ok) continue;
                        bad++;
                        string key = $"{room} {kind}";
                        badRooms[key] = badRooms.TryGetValue(key, out int c) ? c + 1 : 1;
                        if (badRooms[key] <= 2)
                            Debug.Log($"[Probe] SEM CAMINHO seed={seed} {key} pos={m.transform.position} salas={DungeonRuntime.Describe(layout)}");
                    }
                }
                NavBaker.Release(nav);
            }
            foreach (var kv in badRooms) Debug.Log($"[Probe] resumo {kv.Key}: {kv.Value} vezes");
            Debug.Log($"[Probe] {count} seeds, {bad} pontos sem caminho");
        }
    }
}
