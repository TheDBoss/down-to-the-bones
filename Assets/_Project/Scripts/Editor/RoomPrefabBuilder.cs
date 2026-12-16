using System.Collections.Generic;
using System.IO;
using Game.Shared;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Gera os prefabs das salas (Assets/_Project/Prefabs/Rooms) a partir do RoomCatalog, com as peças do KayKit Dungeon.
    /// Cada sala tem chão, paredes com colisor, portas (RoomSocket: aberta ou fechada), luz e marcadores.
    /// Paredes dos lados sul e oeste (virados para a câmera) ficam baixas para não tampar a visão.
    /// Menu: Down to the Bones > Fase 0 > Gerar salas. Também roda dentro do Phase0SceneBuilder.BuildAll.
    /// </summary>
    public static class RoomPrefabBuilder
    {
        public const string RoomsFolder = "Assets/_Project/Prefabs/Rooms";
        public const string LibraryPath = "Assets/_Project/Data/RoomLibrary.asset";
        private const float Cell = RoomCatalog.CellSize;
        private const float WallHeight = 4f;
        private const float LowWallScale = 0.3f;
        private const float DoorOpening = 2f;
        // Baú próprio (concept FLUX -> TripoSG + Hunyuan Paint -> Tools/Blender/bake_lowpoly.py). Substitui o "chest" do KayKit.
        private const string OwnChestFbx = "Assets/_Project/Art/Models/Chest/SM_Chest_Dark.fbx";
        private const string OwnChestAlbedo = "Assets/_Project/Art/Models/Chest/SM_Chest_Dark_albedo.png";
        private const string OwnChestMat = "Assets/_Project/Art/Models/Chest/M_Chest_Dark.mat";
        /// <summary>Sala sendo montada usa o kit próprio (DungeonKit) em vez das paredes KayKit.</summary>
        private static bool _kit;

        [MenuItem("Down to the Bones/Fase 0/Gerar salas")]
        public static RoomLibrary BuildAll()
        {
            EnsureFolder(RoomsFolder);
            var entries = new List<RoomLibrary.Entry>();
            foreach (RoomTemplate template in RoomCatalog.All)
            {
                GameObject root = BuildRoom(template);
                string path = $"{RoomsFolder}/Room_{template.Id}.prefab";
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                Object.DestroyImmediate(root);
                entries.Add(new RoomLibrary.Entry { Id = template.Id, Prefab = prefab });
            }

            var library = AssetDatabase.LoadAssetAtPath<RoomLibrary>(LibraryPath);
            if (library == null)
            {
                EnsureFolder(Path.GetDirectoryName(LibraryPath));
                library = ScriptableObject.CreateInstance<RoomLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.Rooms = entries.ToArray();
            library.CorridorNorthSouth = SaveCorridor(true);
            library.CorridorEastWest = SaveCorridor(false);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Salas] {entries.Count} salas e 2 corredores gerados em {RoomsFolder}");
            return library;
        }

        // ---------- Salas ----------

        private static GameObject BuildRoom(RoomTemplate t)
        {
            var root = new GameObject($"Room_{t.Id}");
            root.AddComponent<RoomInstance>().TemplateId = t.Id;
            _kit = DungeonKit.Rooms.Contains(t.Id);
            float w = t.Width * Cell, h = t.Height * Cell;

            // Chão: um piso grande por célula e um colisor único.
            Transform floor = Child(root.transform, "Chao");
            for (int x = 0; x < t.Width; x++)
                for (int y = 0; y < t.Height; y++)
                    if (!IsSpikeCell(t, x, y)) Piece("floor_tile_large", floor, CellLocal(x, y), 0f, Vector3.one); // espinhos: SpikePlate
            Box(floor, "Colisor", new Vector3(w / 2f, -0.1f, h / 2f), new Vector3(w, 0.2f, h));

            // Paredes e portas.
            Transform walls = Child(root.transform, "Paredes");
            for (int x = 0; x < t.Width; x++)
            {
                Edge(t, walls, x, t.Height - 1, Dir.North);
                Edge(t, walls, x, 0, Dir.South);
            }
            for (int y = 0; y < t.Height; y++)
            {
                Edge(t, walls, t.Width - 1, y, Dir.East);
                Edge(t, walls, 0, y, Dir.West);
            }
            // Pilares nos cantos cobrem a emenda das paredes.
            CornerPillar(walls, new Vector3(0f, 0f, 0f), true);
            CornerPillar(walls, new Vector3(w, 0f, 0f), true);
            CornerPillar(walls, new Vector3(0f, 0f, h), true);
            CornerPillar(walls, new Vector3(w, 0f, h), false);

            // Masmorra escura: só tochas fracas nas paredes altas (norte e leste), para orientação.
            WallTorch(t, walls, Dir.North);
            WallTorch(t, walls, Dir.East);

            Transform content = Child(root.transform, "Conteudo");
            switch (t.Id)
            {
                case "entrance": FillEntrance(content, w, h); break;
                case "combat_a": FillCombatA(content); break;
                case "combat_b": FillCombatB(content); break;
                case "trap_a": FillTrap(content, t, new Vector2Int(1, 4), 180f); break;
                case "trap_b": FillTrap(content, t, new Vector2Int(4, 0), 270f); break;
                case "treasure": FillTreasure(content, w, h); break;
                case "exit": FillExit(content, w, h); break;
                case "entrance_b": FillEntranceB(content, w, h); break;
                case "combat_c": FillCombatC(content); break;
                case "trap_c": FillTrap(content, t, new Vector2Int(2, 2), 225f); break;
                case "treasure_b": FillTreasureB(content, w, h); break;
                case "exit_b": FillExitB(content, w, h); break;
            }
            if (_kit) DungeonKit.Decorate(t, root.transform);
            _kit = false;
            return root;
        }

        private static void FillEntrance(Transform c, float w, float h)
        {
            Vector3 center = new Vector3(w / 2f, 0.1f, h / 2f);
            Marker(c, MarkerKind.PlayerSpawn, center + new Vector3(-2f, 0f, 0f));
            Marker(c, MarkerKind.PlayerSpawn, center + new Vector3(2f, 0f, 0f));
            Marker(c, MarkerKind.PlayerSpawn, center + new Vector3(0f, 0f, -2f));
            Marker(c, MarkerKind.PlayerSpawn, center + new Vector3(0f, 0f, 2f));
            Obstacle(c, "barrel_large", new Vector3(1.5f, 0f, h - 1.5f), new Vector3(1.6f, 2f, 1.6f));
            Obstacle(c, "barrel_small_stack", new Vector3(w - 1.5f, 0f, h - 1.5f), new Vector3(1.4f, 1.5f, 1.4f));
        }

        private static void FillCombatA(Transform c)
        {
            // 16 x 16 m: quatro pilares e caixas no meio como cobertura.
            foreach (Vector3 p in new[] { new Vector3(4.5f, 0, 4.5f), new Vector3(11.5f, 0, 4.5f), new Vector3(4.5f, 0, 11.5f), new Vector3(11.5f, 0, 11.5f) })
                Obstacle(c, "pillar", p, new Vector3(1.5f, WallHeight, 1.5f));
            // Mesmos colisores de antes; com o kit, o visual vira bloco caído e pilha de caixas em escala real.
            Obstacle(c, "box_large", new Vector3(8f, 0f, 8.8f), new Vector3(1.5f, 1.5f, 1.5f));
            Obstacle(c, "crates_stacked", new Vector3(7.2f, 0f, 7f), new Vector3(2f, 2.2f, 2.2f));
            foreach (Vector3 p in new[] { new Vector3(2f, 0.1f, 2f), new Vector3(14f, 0.1f, 2f), new Vector3(2f, 0.1f, 14f), new Vector3(14f, 0.1f, 14f) })
                Marker(c, MarkerKind.MonsterSpawn, p);
        }

        private static void FillCombatB(Transform c)
        {
            // 20 x 12 m: salão comprido com duas fileiras de cobertura.
            foreach (Vector3 p in new[] { new Vector3(6f, 0, 3.5f), new Vector3(14f, 0, 8.5f) })
                Obstacle(c, "pillar", p, new Vector3(1.5f, WallHeight, 1.5f));
            Obstacle(c, "box_large", new Vector3(6f, 0f, 8.5f), new Vector3(1.5f, 1.5f, 1.5f));
            Obstacle(c, "box_large", new Vector3(14f, 0f, 3.5f), new Vector3(1.5f, 1.5f, 1.5f));
            Obstacle(c, "barrel_large", new Vector3(10f, 0f, 6f), new Vector3(1.6f, 2f, 1.6f)); // antes em (10, 2): tampava a porta sul
            foreach (Vector3 p in new[] { new Vector3(2.5f, 0.1f, 2.5f), new Vector3(17.5f, 0.1f, 2.5f), new Vector3(2.5f, 0.1f, 9.5f), new Vector3(17.5f, 0.1f, 9.5f) })
                Marker(c, MarkerKind.MonsterSpawn, p);
        }

        /// <summary>Células com placa de espinhos em cada sala de armadilha (marcadores; a lógica é da tarefa 10).</summary>
        private static bool IsSpikeCell(RoomTemplate t, int x, int y) => t.Id switch
        {
            "trap_a" => (x == 0 && y == 1) || (x == 1 && y == 3),
            "trap_b" => (x == 1 && y == 1) || (x == 3 && y == 0),
            "trap_c" => (x == 1 && y == 1) || (x == 0 && y == 2) || (x == 2 && y == 0),
            _ => false,
        };

        private static void FillTrap(Transform c, RoomTemplate t, Vector2Int chestCell, float chestYaw)
        {
            for (int x = 0; x < t.Width; x++)
                for (int y = 0; y < t.Height; y++)
                    if (IsSpikeCell(t, x, y)) SpikeTrap(c, CellLocal(x, y));
            Vector3 chest = CellLocal(chestCell.x, chestCell.y);
            // trap_c: baú no canto, puxado para o meio da sala (encostado nas duas paredes, o ponto andável mais perto
            // ficava do lado de fora da parede e às vezes não tinha caminho).
            if (t.Id == "trap_c") chest += new Vector3(-0.8f, 0f, -0.8f);
            Obstacle(c, "chest", chest, new Vector3(1.7f, 1.3f, 1.45f), chestYaw);
            Marker(c, MarkerKind.Chest, chest);
        }

        private static void FillTreasure(Transform c, float w, float h)
        {
            Vector3 center = new Vector3(w / 2f, 0f, h / 2f);
            Obstacle(c, "chest_gold", center, new Vector3(1.7f, 1.3f, 1.45f), 180f);
            Marker(c, MarkerKind.Chest, center);
            Piece("coin_stack_large", c, center + new Vector3(-2f, 0f, 1f), 0f, Vector3.one);
            Piece("coin_stack_medium", c, center + new Vector3(2f, 0f, -1f), 0f, Vector3.one);
        }

        // ---------- Variações (noite de 14/12) ----------

        private static void FillEntranceB(Transform c, float w, float h)
        {
            // 16 x 12 m: acampamento com mesa e barris; quatro pontos de entrada.
            Vector3 center = new Vector3(w / 2f, 0.1f, h / 2f);
            foreach (Vector3 o in new[] { new Vector3(-3f, 0f, -1.5f), new Vector3(3f, 0f, -1.5f), new Vector3(-3f, 0f, 1.5f), new Vector3(3f, 0f, 1.5f) })
                Marker(c, MarkerKind.PlayerSpawn, center + o);
            Obstacle(c, "table_long_decorated_A", new Vector3(w / 2f, 0f, h / 2f), new Vector3(1.4f, 1.1f, 3.2f), 90f);
            Obstacle(c, "barrel_large", new Vector3(1.5f, 0f, h - 1.5f), new Vector3(1.6f, 2f, 1.6f));
            Obstacle(c, "keg", new Vector3(w - 1.5f, 0f, 1.5f), new Vector3(1.4f, 1.4f, 1.4f));
        }

        private static void FillCombatC(Transform c)
        {
            // 16 x 20 m: duas fileiras de colunas e escombros; esqueletos nos quatro cantos.
            foreach (float z in new[] { 5f, 10f, 15f })
            {
                Obstacle(c, "pillar_decorated", new Vector3(4f, 0f, z), new Vector3(1.5f, WallHeight, 1.5f));
                Obstacle(c, "pillar_decorated", new Vector3(12f, 0f, z), new Vector3(1.5f, WallHeight, 1.5f));
            }
            Obstacle(c, "rubble_large", new Vector3(8f, 0f, 12.5f), new Vector3(2f, 1f, 2f));
            Obstacle(c, "box_stacked", new Vector3(1.8f, 0f, 10f), new Vector3(1.6f, 2f, 1.6f));
            foreach (Vector3 p in new[] { new Vector3(2f, 0.1f, 2f), new Vector3(14f, 0.1f, 2f), new Vector3(2f, 0.1f, 18f), new Vector3(14f, 0.1f, 18f) })
                Marker(c, MarkerKind.MonsterSpawn, p);
        }

        private static void FillTreasureB(Transform c, float w, float h)
        {
            // 16 x 12 m: baú de ouro no fundo, estantes e moedas.
            Vector3 chest = new Vector3(w / 2f - 2f, 0f, h - 3f);
            Obstacle(c, "chest_gold", chest, new Vector3(1.7f, 1.3f, 1.45f), 180f);
            Marker(c, MarkerKind.Chest, chest);
            Obstacle(c, "shelf_large", new Vector3(2f, 0f, h - 1f), new Vector3(3f, 3f, 1f));
            Piece("coin_stack_large", c, chest + new Vector3(2f, 0f, 0.5f), 0f, Vector3.one);
            Piece("coin_stack_medium", c, new Vector3(3f, 0f, 3f), 0f, Vector3.one);
            Piece("sword_shield_gold", c, new Vector3(w - 2f, 0f, 2.5f), 30f, Vector3.one);
        }

        private static void FillExitB(Transform c, float w, float h)
        {
            // 16 x 16 m: portal no meio, cercado por quatro colunas.
            FillExit(c, w, h);
            foreach (Vector3 p in new[] { new Vector3(4f, 0, 4f), new Vector3(12f, 0, 4f), new Vector3(4f, 0, 12f), new Vector3(12f, 0, 12f) })
                Obstacle(c, "column", p, new Vector3(1.2f, WallHeight, 1.2f));
        }

        private static void FillExit(Transform c, float w, float h)
        {
            Vector3 center = new Vector3(w / 2f, 0f, h / 2f);
            Marker(c, MarkerKind.ExtractionPortal, center);
            // Visual provisório do portal: disco azul no chão, sem colisor.
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.name = "Portal (visual)";
            disc.transform.SetParent(c, false);
            disc.transform.localPosition = center + Vector3.up * 0.08f;
            disc.transform.localScale = new Vector3(3f, 0.03f, 3f);
            disc.GetComponent<MeshRenderer>().sharedMaterial = PortalMaterial();

            // Brilho azul do portal, pulsando devagar: dá para achar a saída no escuro.
            Transform glow = Child(c, "Brilho do portal");
            glow.localPosition = center + Vector3.up * 1.5f;
            var light = glow.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.35f, 0.8f, 1f);
            light.intensity = 3f;
            light.range = 9f;
            light.shadows = LightShadows.None;
            var pulse = glow.gameObject.AddComponent<TorchFlicker>();
            pulse.Amount = 0.25f;
            pulse.Speed = 1.2f;
        }

        // ---------- Paredes e portas ----------

        /// <summary>Um trecho de parede de 4 m na borda de uma célula; vira porta se o RoomTemplate tiver socket ali.</summary>
        private static void Edge(RoomTemplate t, Transform parent, int x, int y, Dir dir)
        {
            float w = t.Width * Cell, h = t.Height * Cell;
            Vector3 pos;
            float yaw;
            switch (dir)
            {
                case Dir.North: pos = new Vector3((x + 0.5f) * Cell, 0f, h); yaw = 0f; break;
                case Dir.South: pos = new Vector3((x + 0.5f) * Cell, 0f, 0f); yaw = 180f; break;
                case Dir.East: pos = new Vector3(w, 0f, (y + 0.5f) * Cell); yaw = 90f; break;
                default: pos = new Vector3(0f, 0f, (y + 0.5f) * Cell); yaw = 270f; break;
            }

            int socketIndex = -1;
            for (int i = 0; i < t.Sockets.Length; i++)
                if (t.Sockets[i].X == x && t.Sockets[i].Y == y && t.Sockets[i].Dir == dir) socketIndex = i;

            bool low = dir.FacesCamera();
            if (socketIndex < 0)
            {
                Wall(parent, $"Parede {dir} {x},{y}", pos, yaw, low);
                return;
            }

            Transform socketTr = Child(parent, $"Porta {socketIndex} ({dir})");
            socketTr.localPosition = pos;
            socketTr.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var socket = socketTr.gameObject.AddComponent<RoomSocket>();
            socket.Direction = dir;
            socket.Index = socketIndex;
            socket.Closed = Wall(socketTr, "Fechada", Vector3.zero, 0f, low).gameObject;
            socket.Open = Doorway(socketTr, low).gameObject;
            if (t.Type == RoomType.Treasure)
                Marker(socket.Open.transform, MarkerKind.LockedDoor, Vector3.zero);
            socket.SetOpen(false);
        }

        private static Transform Wall(Transform parent, string name, Vector3 pos, float yaw, bool low)
        {
            Transform tr = Child(parent, name);
            tr.localPosition = pos;
            tr.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (_kit)
                Piece(low ? "SM_DK_RuinLow" : ((Mathf.RoundToInt(pos.x + pos.z) / 4) % 3 == 1 ? "SM_DK_Wall_B" : "SM_DK_Wall_A"),
                      tr, Vector3.zero, low ? 180f : 0f, Vector3.one);
            else
                Piece("wall", tr, Vector3.zero, 0f, low ? new Vector3(1f, LowWallScale, 1f) : Vector3.one);
            Box(tr, "Colisor", new Vector3(0f, WallHeight / 2f, 0f), new Vector3(Cell, WallHeight, 1f));
            return tr;
        }

        private static Transform Doorway(Transform parent, bool low)
        {
            Transform tr = Child(parent, "Aberta");
            // Duas meias paredes encurtadas (a wall_doorway do pacote vem com a porta fechada desenhada).
            float side = (Cell - DoorOpening) / 2f;
            float offset = DoorOpening / 2f + side / 2f;
            var scale = new Vector3(side / 2f, low ? LowWallScale : 1f, 1f); // wall_half tem 2 m, de -2 a 0
            if (_kit)
                Piece(low ? "SM_DK_RuinLowDoor" : "SM_DK_Doorway", tr, Vector3.zero, 0f, Vector3.one);
            else
            {
                Piece("wall_half", tr, new Vector3(-DoorOpening / 2f, 0f, 0f), 0f, scale);
                Piece("wall_half", tr, new Vector3(DoorOpening / 2f, 0f, 0f), 180f, scale);
            }
            Box(tr, "Colisor E", new Vector3(-offset, WallHeight / 2f, 0f), new Vector3(side, WallHeight, 1f));
            Box(tr, "Colisor D", new Vector3(offset, WallHeight / 2f, 0f), new Vector3(side, WallHeight, 1f));
            return tr;
        }

        private static void CornerPillar(Transform parent, Vector3 pos, bool low)
        {
            Transform tr = Child(parent, "Canto");
            tr.localPosition = pos;
            if (_kit)
                Piece("SM_DK_Corner", tr, Vector3.zero, 0f, low ? new Vector3(0.9f, 0.32f, 0.9f) : Vector3.one);
            else
                Piece("pillar", tr, Vector3.zero, 0f, low ? new Vector3(0.8f, LowWallScale, 0.8f) : new Vector3(0.8f, 1f, 0.8f));
            Box(tr, "Colisor", new Vector3(0f, WallHeight / 2f, 0f), new Vector3(1.2f, WallHeight, 1.2f));
        }

        /// <summary>
        /// Tocha presa na parede de um lado, na célula mais central que não seja porta. Luz fraca, sem sombra
        /// (sombras de luz pontual são caras; só a tocha do jogador local tem).
        /// </summary>
        private static void WallTorch(RoomTemplate t, Transform parent, Dir side)
        {
            int count = side == Dir.North ? t.Width : t.Height;
            int chosen = -1;
            for (int k = 0; k < count && chosen < 0; k++)
            {
                // Do centro para fora: c, c+1, c-1, c+2...
                int i = count / 2 + ((k % 2 == 0) ? k / 2 : -(k / 2 + 1));
                if (i < 0 || i >= count) continue;
                bool door = false;
                foreach (SocketDef s in t.Sockets)
                    if (s.Dir == side && (side == Dir.North ? s.X : s.Y) == i) door = true;
                if (!door) chosen = i;
            }
            if (chosen < 0) return;

            float w = t.Width * Cell, h = t.Height * Cell;
            Vector3 pos;
            float yaw;
            if (side == Dir.North) { pos = new Vector3((chosen + 0.5f) * Cell, 2.2f, h - 0.5f); yaw = 180f; }
            else { pos = new Vector3(w - 0.5f, 2.2f, (chosen + 0.5f) * Cell); yaw = 270f; }

            Transform tr = Child(parent, $"Tocha {side}");
            tr.localPosition = pos;
            tr.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Piece("torch_mounted", tr, Vector3.zero, 0f, Vector3.one);
            Transform lightTr = Child(tr, "Luz");
            lightTr.localPosition = new Vector3(0f, 0.6f, 0.6f);
            var light = lightTr.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.6f, 0.3f);
            light.intensity = 1.6f;
            light.range = 7f;
            light.shadows = LightShadows.None;
            lightTr.gameObject.AddComponent<TorchFlicker>();
        }

        // ---------- Corredores ----------

        private static GameObject SaveCorridor(bool northSouth)
        {
            var root = new GameObject(northSouth ? "Corridor_NS" : "Corridor_EW");
            Piece("floor_tile_large", root.transform, Vector3.zero, 0f, Vector3.one);
            Box(root.transform, "Colisor chao", new Vector3(0f, -0.1f, 0f), new Vector3(Cell, 0.2f, Cell));
            float half = Cell / 2f;
            if (northSouth)
            {
                Wall(root.transform, "Parede L", new Vector3(half, 0f, 0f), 90f, false);
                Wall(root.transform, "Parede O", new Vector3(-half, 0f, 0f), 270f, true);
            }
            else
            {
                Wall(root.transform, "Parede N", new Vector3(0f, 0f, half), 0f, false);
                Wall(root.transform, "Parede S", new Vector3(0f, 0f, -half), 180f, true);
            }
            string path = $"{RoomsFolder}/{root.name}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ---------- Utilitários ----------

        private static Vector3 CellLocal(int x, int y) => new Vector3((x + 0.5f) * Cell, 0f, (y + 0.5f) * Cell);

        private static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>Visual do kit para os obstáculos KayKit (o colisor continua o mesmo). Falso = sem troca.</summary>
        private static bool KitObstacle(string piece, Transform tr, Vector3 size)
        {
            switch (piece)
            {
                case "pillar":
                case "pillar_decorated":
                    Piece("SM_DK_Pillar", tr, Vector3.zero, 0f, new Vector3(size.x / 1.5f, 1f, size.z / 1.5f));
                    return true;
                case "box_large":
                case "rubble_large":
                    Piece("SM_DK_FallenBlocks", tr, Vector3.zero, 35f, new Vector3(size.x / 2f, Mathf.Min(1f, size.y / 1.46f), size.z / 2f));
                    return true;
                case "crates_stacked":
                case "box_stacked":
                    // Pilha de caixas de 0,8 m e um barril de 0,9 m dentro da pegada do colisor.
                    Piece("SM_DK_Crate", tr, new Vector3(-0.42f, 0f, -0.45f), 5f, Vector3.one);
                    Piece("SM_DK_Crate", tr, new Vector3(0.42f, 0f, -0.4f), -8f, Vector3.one);
                    Piece("SM_DK_Crate", tr, new Vector3(0f, 0.8f, -0.42f), 20f, Vector3.one);
                    Piece("SM_DK_Barrel", tr, new Vector3(-0.35f, 0f, 0.5f), 0f, Vector3.one);
                    Piece("SM_DK_Barrel", tr, new Vector3(0.4f, 0f, 0.55f), 30f, Vector3.one);
                    return true;
                case "barrel_large":
                    Piece("SM_DK_Barrel", tr, new Vector3(-0.3f, 0f, 0f), 0f, Vector3.one);
                    Piece("SM_DK_Barrel", tr, new Vector3(0.38f, 0f, 0.2f), 40f, Vector3.one);
                    Piece("SM_DK_Barrel", tr, new Vector3(0.05f, 0f, -0.5f), 80f, Vector3.one);
                    return true;
            }
            return false;
        }

        private static GameObject Piece(string name, Transform parent, Vector3 localPos, float yaw, Vector3 scale)
        {
            if (DungeonKit.IsKit(name))
            {
                GameObject k = DungeonKit.Instantiate(name, parent);
                if (k != null)
                {
                    k.transform.localPosition = localPos;
                    k.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    k.transform.localScale = scale;
                    return k;
                }
            }
            bool ownChest = name.StartsWith("chest");
            GameObject model = ownChest ? AssetDatabase.LoadAssetAtPath<GameObject>(OwnChestFbx) : null;
            if (model == null)
            {
                ownChest = false;
                model = AssetDatabase.LoadAssetAtPath<GameObject>(KayKitProbe.DungeonFbx + name + ".fbx");
            }
            GameObject go;
            if (model != null)
            {
                go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
                if (ownChest)
                    foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterials = new[] { OwnChestMaterial() };
            }
            else
            {
                Debug.LogWarning($"[Salas] Peça '{name}' não encontrada; usando cubo.");
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(parent, false);
            }
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
            foreach (Collider col in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
            return go;
        }

        /// <summary>Peça com colisor de caixa (cobertura, baú, barril).</summary>
        private static void Obstacle(Transform parent, string piece, Vector3 pos, Vector3 size, float yaw = 0f)
        {
            Transform tr = Child(parent, piece);
            tr.localPosition = pos;
            tr.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (!_kit || !KitObstacle(piece, tr, size)) Piece(piece, tr, Vector3.zero, 0f, Vector3.one);
            Box(tr, "Colisor", new Vector3(0f, size.y / 2f, 0f), size);
        }

        private static void Box(Transform parent, string name, Vector3 center, Vector3 size)
        {
            Transform tr = Child(parent, name);
            var box = tr.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        private static void Marker(Transform parent, MarkerKind kind, Vector3 pos)
        {
            Transform tr = Child(parent, $"Marcador {kind}");
            tr.localPosition = pos;
            tr.gameObject.AddComponent<RoomMarker>().Kind = kind;
        }

        /// <summary>Placa de espinhos: piso com espinhos que sobem e descem (SpikePlate) e aviso vermelho no chão.</summary>
        private static void SpikeTrap(Transform parent, Vector3 pos)
        {
            Transform tr = Child(parent, $"Marcador {MarkerKind.SpikeTrap}");
            tr.localPosition = pos;
            tr.gameObject.AddComponent<RoomMarker>().Kind = MarkerKind.SpikeTrap;
            var plate = tr.gameObject.AddComponent<SpikePlate>();
            plate.Spikes = Piece("floor_tile_big_spikes", tr, Vector3.zero, 0f, new Vector3(1f, 0.2f, 1f)).transform;

            var warning = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(warning.GetComponent<Collider>());
            warning.name = "Aviso";
            warning.transform.SetParent(tr, false);
            warning.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            warning.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            warning.transform.localScale = new Vector3(Cell * 0.9f, Cell * 0.9f, 1f);
            warning.GetComponent<MeshRenderer>().sharedMaterial = FlatMaterial("Assets/_Project/Art/Materials/SpikeWarning.mat", new Color(1f, 0.15f, 0.1f, 0.4f));
            warning.SetActive(false);
            plate.Warning = warning;
        }

        private static Material FlatMaterial(string path, Color color)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                EnsureFolder(Path.GetDirectoryName(path));
                material = new Material(Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material OwnChestMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(OwnChestMat);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, OwnChestMat);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(OwnChestAlbedo));
            material.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material PortalMaterial()
        {
            const string path = "Assets/_Project/Art/Materials/Portal.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                EnsureFolder(Path.GetDirectoryName(path));
                material = new Material(Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = new Color(0.3f, 0.85f, 1f, 0.7f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
