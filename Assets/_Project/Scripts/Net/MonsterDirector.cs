using System.Collections.Generic;
using System.Diagnostics;
using FishNet;
using Game.Shared;
using UnityEngine;
using UnityEngine.AI;
using Debug = UnityEngine.Debug;

namespace Game.Net
{
    /// <summary>
    /// Só no servidor: monta o NavMesh do andar gerado e cuida do nascimento dos esqueletos.
    /// Sala de Combate: 2 ondas, ativadas quando um jogador entra. Tesouro e Saída: 1 esqueleto solto em cada.
    /// </summary>
    public class MonsterDirector : MonoBehaviour
    {
        private Monster _warriorPrefab;
        private Monster _archerPrefab;
        private MonsterSettings _settings;

        private DungeonLayout _layout;
        private GameObject _root;
        private int _combatRoom = -1;
        private readonly List<Vector3> _combatSpawns = new();
        private readonly List<Monster> _wave1 = new();
        private int _wave;
        private float _wave1Time;
        private float _nextCheck;
        private NavMeshDataInstance _navMesh;

        public static MonsterDirector Create(GameObject host, Monster warrior, Monster archer, MonsterSettings settings)
        {
            var director = host.AddComponent<MonsterDirector>();
            director._warriorPrefab = warrior;
            director._archerPrefab = archer;
            director._settings = settings != null ? settings : MonsterSettings.Defaults;
            return director;
        }

        /// <summary>Chamado depois que o servidor monta o andar.</summary>
        public void Begin(DungeonLayout layout, GameObject root)
        {
            _layout = layout;
            _root = root;
            BakeNavMesh(root);

            _combatRoom = layout.IndexOf(RoomType.Combat);
            Transform combat = root.transform.GetChild(_combatRoom); // salas são os primeiros filhos, na ordem do layout
            foreach (RoomMarker m in combat.GetComponentsInChildren<RoomMarker>())
                if (m.Kind == MarkerKind.MonsterSpawn) _combatSpawns.Add(m.transform.position);

        }

        private bool _looseSpawned;

        private void BakeNavMesh(GameObject root)
        {
            var timer = Stopwatch.StartNew();
            var sources = new List<NavMeshBuildSource>();
            var bounds = new Bounds(root.transform.position, Vector3.zero);
            foreach (Collider c in root.GetComponentsInChildren<Collider>()) bounds.Encapsulate(c.bounds);
            bounds.Expand(2f);
            NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), sources);
            // Só a geometria do andar (jogadores e monstros não entram no bake).
            sources.RemoveAll(s => s.component != null && !s.component.transform.IsChildOf(root.transform));

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.4f;
            settings.agentHeight = 2f;
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (_navMesh.valid) _navMesh.Remove();
            _navMesh = NavMesh.AddNavMeshData(data);
            Debug.Log($"[Monstro] NavMesh montado: {sources.Count} colisores em {timer.ElapsedMilliseconds} ms");
        }

        private void OnDestroy()
        {
            if (_navMesh.valid) _navMesh.Remove();
        }

        private void Update()
        {
            if (_layout == null || Time.time < _nextCheck) return;
            _nextCheck = Time.time + 0.25f;

            if (!_looseSpawned)
            {
                // Soltos: um guerreiro no Tesouro e um arqueiro na Saída (nunca na Entrada).
                _looseSpawned = true;
                SpawnInRoom(_layout.IndexOf(RoomType.Treasure), MonsterKind.Warrior, new Vector3(3f, 0f, -2.5f));
                SpawnInRoom(_layout.IndexOf(RoomType.Exit), MonsterKind.Archer, new Vector3(-2.5f, 0f, 2.5f));
            }

            if (_wave == 0)
            {
                if (PlayerInRoom(_combatRoom)) StartWave(1);
                return;
            }
            if (_wave == 1)
            {
                int alive = 0;
                foreach (Monster m in _wave1)
                    if (m != null && !m.IsDead) alive++;
                if (WaveRules.ShouldStartWave2(alive, Time.time - _wave1Time, _settings.Wave2DelaySeconds)) StartWave(2);
            }
        }

        private bool PlayerInRoom(int room)
        {
            RectInt rect = _layout.Rooms[room].Rect;
            foreach (PlayerHealth p in PlayerHealth.All)
            {
                if (p == null || p.IsDead) continue;
                if (rect.Contains(RoomCatalog.WorldToCell(p.transform.position))) return true;
            }
            return false;
        }

        private void StartWave(int wave)
        {
            _wave = wave;
            MonsterKind[] kinds = WaveRules.Composition(wave);
            Debug.Log($"[Onda] onda={wave} monstros={kinds.Length} sala={_layout.Rooms[_combatRoom].Template.Id}");
            if (wave == 1) _wave1Time = Time.time;
            for (int i = 0; i < kinds.Length; i++)
            {
                Vector3 pos = _combatSpawns.Count > 0 ? _combatSpawns[i % _combatSpawns.Count] : RoomCenter(_combatRoom);
                Monster m = Spawn(kinds[i], pos);
                if (wave == 1 && m != null) _wave1.Add(m);
            }
        }

        private void SpawnInRoom(int room, MonsterKind kind, Vector3 offsetFromCenter)
        {
            if (room < 0) return;
            Spawn(kind, RoomCenter(room) + offsetFromCenter);
        }

        private Vector3 RoomCenter(int room)
        {
            PlacedRoom r = _layout.Rooms[room];
            return new Vector3((r.X + r.Template.Width / 2f) * RoomCatalog.CellSize, 0f, (r.Y + r.Template.Height / 2f) * RoomCatalog.CellSize);
        }

        private Monster Spawn(MonsterKind kind, Vector3 position)
        {
            Monster prefab = kind == MonsterKind.Archer ? _archerPrefab : _warriorPrefab;
            if (prefab == null)
            {
                Debug.LogError($"[Monstro] Sem prefab para {kind}.");
                return null;
            }
            if (NavMesh.SamplePosition(position, out NavMeshHit hit, 3f, NavMesh.AllAreas)) position = hit.position;
            Monster m = Instantiate(prefab, position, Quaternion.Euler(0f, 180f, 0f));
            InstanceFinder.ServerManager.Spawn(m.gameObject);
            return m;
        }
    }
}
