using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Shared
{
    /// <summary>Sala posicionada na grade.</summary>
    public sealed class PlacedRoom
    {
        public RoomTemplate Template;
        public int X;
        public int Y;
        /// <summary>Índice da sala de onde esta saiu (-1 na Entrada).</summary>
        public int Parent = -1;
        /// <summary>Índices (em Template.Sockets) das portas usadas por corredores.</summary>
        public readonly List<int> UsedSockets = new();

        public RoomType Type => Template.Type;
        public RectInt Rect => new RectInt(X, Y, Template.Width, Template.Height);

        public Vector2Int SocketCell(int socket) => new Vector2Int(X + Template.Sockets[socket].X, Y + Template.Sockets[socket].Y);
    }

    /// <summary>Corredor reto de 1 célula de largura ligando a porta de uma sala à de outra.</summary>
    public sealed class Corridor
    {
        public int From;
        public int To;
        public int FromSocket;
        public int ToSocket;
        /// <summary>Direção de From para To.</summary>
        public Dir Direction;
        public readonly List<Vector2Int> Cells = new();
    }

    /// <summary>Resultado do gerador: salas e corredores na grade. Mesma seed, mesmo layout.</summary>
    public sealed class DungeonLayout
    {
        public int Seed;
        /// <summary>Quantas tentativas internas foram precisas (a seed é refeita se uma tentativa falhar).</summary>
        public int Attempts;
        public readonly List<PlacedRoom> Rooms = new();
        public readonly List<Corridor> Corridors = new();

        public int IndexOf(RoomType type)
        {
            for (int i = 0; i < Rooms.Count; i++)
                if (Rooms[i].Type == type) return i;
            return -1;
        }

        /// <summary>Hash do layout (FNV-1a), para comparar servidor e clientes no log.</summary>
        public uint Hash()
        {
            uint h = 2166136261;
            void Mix(int v)
            {
                unchecked
                {
                    for (int i = 0; i < 4; i++)
                    {
                        h ^= (byte)(v >> (i * 8));
                        h *= 16777619;
                    }
                }
            }
            foreach (PlacedRoom r in Rooms)
            {
                foreach (char c in r.Template.Id) Mix(c);
                Mix(r.X);
                Mix(r.Y);
                Mix(r.Parent);
            }
            foreach (Corridor c in Corridors)
            {
                Mix(c.From);
                Mix(c.To);
                foreach (Vector2Int cell in c.Cells)
                {
                    Mix(cell.x);
                    Mix(cell.y);
                }
            }
            return h;
        }

        /// <summary>A célula é chão (sala ou corredor)?</summary>
        public bool IsWalkableCell(Vector2Int cell)
        {
            foreach (PlacedRoom r in Rooms)
                if (r.Rect.Contains(cell)) return true;
            foreach (Corridor c in Corridors)
                if (c.Cells.Contains(cell)) return true;
            return false;
        }

        public bool IsWalkable(Vector3 world) => IsWalkableCell(RoomCatalog.WorldToCell(world));

        /// <summary>Distância em salas (pelos corredores) da Entrada até cada sala.</summary>
        public int[] GraphDistances()
        {
            var dist = new int[Rooms.Count];
            for (int i = 0; i < dist.Length; i++) dist[i] = -1;
            if (Rooms.Count == 0) return dist;
            var queue = new Queue<int>();
            dist[0] = 0;
            queue.Enqueue(0);
            while (queue.Count > 0)
            {
                int a = queue.Dequeue();
                foreach (Corridor c in Corridors)
                {
                    int b = c.From == a ? c.To : c.To == a ? c.From : -1;
                    if (b < 0 || dist[b] >= 0) continue;
                    dist[b] = dist[a] + 1;
                    queue.Enqueue(b);
                }
            }
            return dist;
        }

        /// <summary>
        /// Confere as regras do andar: sem sobreposição, tudo alcançável, Entrada primeiro e Saída a mais distante.
        /// </summary>
        public bool Validate(out string error)
        {
            error = null;
            if (Rooms.Count == 0 || Rooms[0].Type != RoomType.Entrance) { error = "Entrada não é a primeira sala"; return false; }

            for (int i = 0; i < Rooms.Count; i++)
                for (int j = i + 1; j < Rooms.Count; j++)
                    if (Rooms[i].Rect.Overlaps(Rooms[j].Rect)) { error = $"salas {i} e {j} se sobrepõem"; return false; }

            var corridorCells = new HashSet<Vector2Int>();
            foreach (Corridor c in Corridors)
                foreach (Vector2Int cell in c.Cells)
                {
                    if (!corridorCells.Add(cell)) { error = $"corredores se cruzam em {cell}"; return false; }
                    foreach (PlacedRoom r in Rooms)
                        if (r.Rect.Contains(cell)) { error = $"corredor dentro de sala em {cell}"; return false; }
                }

            int[] dist = GraphDistances();
            for (int i = 0; i < dist.Length; i++)
                if (dist[i] < 0) { error = $"sala {i} ({Rooms[i].Template.Id}) inalcançável"; return false; }

            int exit = IndexOf(RoomType.Exit);
            if (exit < 0) { error = "sem Saída"; return false; }
            for (int i = 0; i < dist.Length; i++)
                if (i != exit && dist[i] >= dist[exit]) { error = $"sala {i} tão longe quanto a Saída"; return false; }

            foreach (RoomType t in (RoomType[])Enum.GetValues(typeof(RoomType)))
                if (IndexOf(t) < 0) { error = $"falta sala {t}"; return false; }
            return true;
        }
    }

    /// <summary>
    /// Gera o andar a partir de uma seed. Caminho principal: Entrada → Combate → Armadilhas → Saída;
    /// Tesouro num ramo lateral saindo do Combate. Salas encaixam por portas, com corredores de 1 ou 2 células.
    /// Determinístico: usa só System.Random com a seed.
    /// </summary>
    public static class DungeonGenerator
    {
        public const int MaxAttempts = 64;
        private static readonly int[] CorridorLengths = { 1, 2 };

        public static DungeonLayout Generate(int seed)
        {
            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                var rng = new System.Random(MixSeed(seed, attempt));
                DungeonLayout layout = TryBuild(rng);
                if (layout != null && layout.Validate(out _))
                {
                    layout.Seed = seed;
                    layout.Attempts = attempt + 1;
                    return layout;
                }
            }
            throw new InvalidOperationException($"Não foi possível gerar o andar com a seed {seed}");
        }

        private static DungeonLayout TryBuild(System.Random rng)
        {
            var layout = new DungeonLayout();
            layout.Rooms.Add(new PlacedRoom { Template = Pick(RoomCatalog.OfType(RoomType.Entrance), rng), X = 0, Y = 0 });

            int combat = Attach(layout, 0, RoomType.Combat, rng);
            if (combat < 0) return null;
            int trap = Attach(layout, combat, RoomType.Trap, rng);
            if (trap < 0) return null;
            if (Attach(layout, trap, RoomType.Exit, rng) < 0) return null;
            if (Attach(layout, combat, RoomType.Treasure, rng) < 0) return null;
            return layout;
        }

        /// <summary>Encaixa uma sala nova numa porta livre da sala <paramref name="parent"/>. Devolve o índice ou -1.</summary>
        private static int Attach(DungeonLayout layout, int parent, RoomType type, System.Random rng)
        {
            PlacedRoom from = layout.Rooms[parent];
            List<int> sockets = Shuffled(Range(from.Template.Sockets.Length), rng);
            List<RoomTemplate> templates = Shuffled(RoomCatalog.OfType(type), rng);

            foreach (int s in sockets)
            {
                if (from.UsedSockets.Contains(s)) continue;
                SocketDef fromSocket = from.Template.Sockets[s];
                Dir dir = fromSocket.Dir;
                Vector2Int doorCell = from.SocketCell(s);

                foreach (RoomTemplate template in templates)
                {
                    List<int> childSockets = Shuffled(Range(template.Sockets.Length), rng);
                    foreach (int cs in childSockets)
                    {
                        if (template.Sockets[cs].Dir != dir.Opposite()) continue;
                        foreach (int length in Shuffled(new List<int>(CorridorLengths), rng))
                        {
                            var corridor = new Corridor { From = parent, FromSocket = s, ToSocket = cs, Direction = dir };
                            for (int i = 1; i <= length; i++) corridor.Cells.Add(doorCell + dir.Offset() * i);

                            Vector2Int childDoor = doorCell + dir.Offset() * (length + 1);
                            var child = new PlacedRoom
                            {
                                Template = template,
                                X = childDoor.x - template.Sockets[cs].X,
                                Y = childDoor.y - template.Sockets[cs].Y,
                                Parent = parent,
                            };
                            if (!Fits(layout, child, corridor)) continue;

                            from.UsedSockets.Add(s);
                            child.UsedSockets.Add(cs);
                            layout.Rooms.Add(child);
                            corridor.To = layout.Rooms.Count - 1;
                            layout.Corridors.Add(corridor);
                            return corridor.To;
                        }
                    }
                }
            }
            return -1;
        }

        /// <summary>A sala nova fica a pelo menos 1 célula de qualquer outra, e o corredor não invade nada.</summary>
        private static bool Fits(DungeonLayout layout, PlacedRoom child, Corridor corridor)
        {
            RectInt rect = child.Rect;
            foreach (PlacedRoom r in layout.Rooms)
            {
                RectInt grown = new RectInt(r.X - 1, r.Y - 1, r.Template.Width + 2, r.Template.Height + 2);
                if (grown.Overlaps(rect)) return false;
            }
            foreach (Vector2Int cell in corridor.Cells)
            {
                if (rect.Contains(cell)) return false;
                for (int i = 0; i < layout.Rooms.Count; i++)
                {
                    PlacedRoom r = layout.Rooms[i];
                    if (r.Rect.Contains(cell)) return false;
                    // Corredor encostado na lateral de outra sala deixaria paredes duplicadas.
                    if (i != corridor.From && new RectInt(r.X - 1, r.Y - 1, r.Template.Width + 2, r.Template.Height + 2).Contains(cell))
                        return false;
                }
                foreach (Corridor c in layout.Corridors)
                    foreach (Vector2Int other in c.Cells)
                        if (Mathf.Abs(other.x - cell.x) + Mathf.Abs(other.y - cell.y) <= 1) return false;
            }
            foreach (Corridor c in layout.Corridors)
                foreach (Vector2Int other in c.Cells)
                {
                    RectInt grown = new RectInt(rect.x - 1, rect.y - 1, rect.width + 2, rect.height + 2);
                    if (grown.Contains(other)) return false;
                }
            return true;
        }

        /// <summary>Espalha seeds vizinhas (System.Random dá começos parecidos para seeds próximas).</summary>
        private static int MixSeed(int seed, int attempt)
        {
            unchecked
            {
                ulong z = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL + (ulong)attempt * 0xBF58476D1CE4E5B9UL + 0x94D049BB133111EBUL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return (int)(z & 0x7FFFFFFF);
            }
        }

        private static List<int> Range(int count)
        {
            var list = new List<int>(count);
            for (int i = 0; i < count; i++) list.Add(i);
            return list;
        }

        private static T Pick<T>(List<T> list, System.Random rng) => list[rng.Next(list.Count)];

        private static List<T> Shuffled<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }
    }
}
