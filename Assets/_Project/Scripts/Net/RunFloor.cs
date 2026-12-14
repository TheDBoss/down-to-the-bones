using System;
using System.Collections.Generic;
using Game.Shared;
using UnityEngine;

namespace Game.Net
{
    /// <summary>
    /// Peças da partida no andar montado neste processo (servidor e clientes montam igual, pela seed):
    /// baús, porta trancada do Tesouro, placas de espinho e portal de extração. A ordem das listas é a mesma
    /// em todos, então o servidor manda só índices (baú 0 aberto, etc.).
    /// </summary>
    public static class RunFloor
    {
        public struct Chest
        {
            public Vector3 Position;
            public bool Treasure;
            public Transform Model;
        }

        public static readonly List<Chest> Chests = new();
        public static readonly List<SpikePlate> Plates = new();
        public static bool HasDoor { get; private set; }
        public static Vector3 DoorPosition { get; private set; }
        /// <summary>Ponto do lado de fora da porta (no corredor).</summary>
        public static Vector3 DoorOutside { get; private set; }
        public static GameObject Door { get; private set; }
        public static bool HasPortal { get; private set; }
        public static Vector3 Portal { get; private set; }
        public static bool DoorOpen { get; private set; }
        public static int ChestMask { get; private set; }

        /// <summary>Andar montado ou estado mudado (porta, baús).</summary>
        public static event Action Changed;

        public static void Setup(GameObject root, GameObject doorPrefab, MatchSettings settings, float tickDelta)
        {
            Chests.Clear();
            Plates.Clear();
            HasDoor = false;
            HasPortal = false;
            DoorOpen = false;
            ChestMask = 0;
            Door = null;
            if (root == null) return;

            foreach (RoomMarker m in DungeonAssembler.Markers(root, MarkerKind.Chest))
            {
                var room = m.GetComponentInParent<RoomInstance>();
                Transform model = null;
                foreach (Transform sibling in m.transform.parent)
                    if (sibling.name.StartsWith("chest") && (sibling.position - m.transform.position).sqrMagnitude < 0.1f)
                        model = sibling;
                Chests.Add(new Chest
                {
                    Position = m.transform.position,
                    Treasure = room != null && RoomCatalog.Get(room.TemplateId)?.Type == RoomType.Treasure, // vale para treasure_b
                    Model = model,
                });
            }

            List<RoomMarker> plates = DungeonAssembler.Markers(root, MarkerKind.SpikeTrap);
            for (int i = 0; i < plates.Count; i++)
            {
                var plate = plates[i].GetComponent<SpikePlate>();
                if (plate == null) continue;
                plate.Offset = i * 17;
                Plates.Add(plate);
            }
            MatchSettings s = settings != null ? settings : MatchSettings.Defaults;
            SpikePlate.DownTicks = DodgeRules.SecondsToTicks(s.SpikeDownSeconds, tickDelta);
            SpikePlate.WarnTicks = DodgeRules.SecondsToTicks(s.SpikeWarningSeconds, tickDelta);
            SpikePlate.UpTicks = DodgeRules.SecondsToTicks(s.SpikeUpSeconds, tickDelta);

            List<RoomMarker> portals = DungeonAssembler.Markers(root, MarkerKind.ExtractionPortal);
            if (portals.Count > 0)
            {
                HasPortal = true;
                Portal = Flat(portals[0].transform.position);
            }

            List<RoomMarker> doors = DungeonAssembler.Markers(root, MarkerKind.LockedDoor);
            if (doors.Count > 0)
            {
                Transform marker = doors[0].transform;
                var socket = marker.GetComponentInParent<RoomSocket>();
                Dir dir = socket != null ? socket.Direction : Dir.North;
                Vector2Int step = dir.Offset();
                HasDoor = true;
                DoorPosition = Flat(marker.position);
                DoorOutside = DoorPosition + new Vector3(step.x, 0f, step.y) * 1.6f;
                if (doorPrefab != null)
                {
                    Door = UnityEngine.Object.Instantiate(doorPrefab, marker.position, marker.rotation, root.transform);
                    Door.name = "Porta trancada";
                    if (dir.FacesCamera())
                    {
                        // Lado de baixo da tela: porta baixa, como as paredes, para não esconder o jogador.
                        Transform visual = Door.transform.Find("Visual");
                        if (visual != null)
                        {
                            Vector3 sc = visual.localScale;
                            visual.localScale = new Vector3(sc.x, 1.2f, sc.z);
                            visual.localPosition = new Vector3(visual.localPosition.x, 0.6f, visual.localPosition.z);
                        }
                    }
                }
            }
            Physics.SyncTransforms();
            Changed?.Invoke();
        }

        public static bool IsChestOpened(int index) => (ChestMask & (1 << index)) != 0;

        /// <summary>Aplica o estado vindo do servidor (ou decidido nele).</summary>
        public static void Apply(int chestMask, bool doorOpen)
        {
            bool changed = chestMask != ChestMask || doorOpen != DoorOpen;
            for (int i = 0; i < Chests.Count; i++)
            {
                if (Chests[i].Model == null) continue;
                bool open = (chestMask & (1 << i)) != 0;
                // Baú aberto: tampa some de vista (fica mais baixo e escuro).
                Chests[i].Model.localScale = open ? new Vector3(1f, 0.55f, 1f) : Vector3.one;
            }
            ChestMask = chestMask;
            DoorOpen = doorOpen;
            if (Door != null && Door.activeSelf == doorOpen)
            {
                Door.SetActive(!doorOpen);
                Physics.SyncTransforms();
            }
            if (changed) Changed?.Invoke();
        }

        public static int NearestPlateUnder(Vector3 position)
        {
            for (int i = 0; i < Plates.Count; i++)
                if (Plates[i] != null && SpikeRules.IsOnPlate(Plates[i].transform.position, position, RoomCatalog.CellSize * 0.9f))
                    return i;
            return -1;
        }

        public static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
