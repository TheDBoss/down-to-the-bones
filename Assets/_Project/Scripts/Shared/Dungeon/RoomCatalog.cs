using System.Collections.Generic;
using UnityEngine;

namespace Game.Shared
{
    /// <summary>Tipos de sala do andar.</summary>
    public enum RoomType : byte
    {
        Entrance = 0,
        Combat = 1,
        Trap = 2,
        Treasure = 3,
        Exit = 4,
    }

    /// <summary>Lados de uma sala na grade. Norte = +Z, Leste = +X.</summary>
    public enum Dir : byte
    {
        North = 0,
        South = 1,
        East = 2,
        West = 3,
    }

    public static class DirExtensions
    {
        public static Vector2Int Offset(this Dir d) => d switch
        {
            Dir.North => new Vector2Int(0, 1),
            Dir.South => new Vector2Int(0, -1),
            Dir.East => new Vector2Int(1, 0),
            _ => new Vector2Int(-1, 0),
        };

        public static Dir Opposite(this Dir d) => d switch
        {
            Dir.North => Dir.South,
            Dir.South => Dir.North,
            Dir.East => Dir.West,
            _ => Dir.East,
        };

        /// <summary>Lados virados para a câmera isométrica (que fica a sudoeste): paredes baixas ali.</summary>
        public static bool FacesCamera(this Dir d) => d == Dir.South || d == Dir.West;
    }

    /// <summary>Uma porta possível de uma sala: a célula da borda e o lado onde fica a abertura.</summary>
    public readonly struct SocketDef
    {
        public readonly int X;
        public readonly int Y;
        public readonly Dir Dir;

        public SocketDef(int x, int y, Dir dir)
        {
            X = x;
            Y = y;
            Dir = dir;
        }

        public Vector2Int Cell => new Vector2Int(X, Y);
    }

    /// <summary>Forma de uma sala na grade (sem rede, sem Unity objects). O prefab é gerado a partir disto.</summary>
    public sealed class RoomTemplate
    {
        public readonly string Id;
        public readonly RoomType Type;
        public readonly int Width;
        public readonly int Height;
        public readonly SocketDef[] Sockets;

        public RoomTemplate(string id, RoomType type, int width, int height, params SocketDef[] sockets)
        {
            Id = id;
            Type = type;
            Width = width;
            Height = height;
            Sockets = sockets;
        }

        /// <summary>Uma porta no meio de cada lado.</summary>
        public static SocketDef[] AllSides(int w, int h, int nx = -1, int sx = -1, int ey = -1, int wy = -1) => new[]
        {
            new SocketDef(nx >= 0 ? nx : w / 2, h - 1, Dir.North),
            new SocketDef(sx >= 0 ? sx : w / 2, 0, Dir.South),
            new SocketDef(w - 1, ey >= 0 ? ey : h / 2, Dir.East),
            new SocketDef(0, wy >= 0 ? wy : h / 2, Dir.West),
        };
    }

    /// <summary>
    /// As salas da Fase 0. Células de 4 m (o piso grande do KayKit). Mudar algo aqui muda o gerador
    /// e os prefabs (rode o builder de novo).
    /// </summary>
    public static class RoomCatalog
    {
        public const float CellSize = 4f;

        public static readonly RoomTemplate[] All =
        {
            new("entrance", RoomType.Entrance, 3, 3, RoomTemplate.AllSides(3, 3)),
            new("entrance_b", RoomType.Entrance, 4, 3, RoomTemplate.AllSides(4, 3, nx: 1, sx: 2)),
            // Combate: sala ampla quadrada e salão comprido, com portas em posições diferentes.
            new("combat_a", RoomType.Combat, 4, 4, RoomTemplate.AllSides(4, 4, nx: 1, sx: 2, ey: 1, wy: 2)),
            new("combat_b", RoomType.Combat, 5, 3, RoomTemplate.AllSides(5, 3)),
            // Cripta: sala alta com corredor central entre fileiras de colunas.
            new("combat_c", RoomType.Combat, 4, 5, RoomTemplate.AllSides(4, 5, nx: 1, sx: 2, ey: 3, wy: 1)),
            // Armadilhas: corredor norte-sul e corredor leste-oeste, só com portas nas pontas e uma lateral.
            new("trap_a", RoomType.Trap, 2, 5,
                new SocketDef(0, 4, Dir.North), new SocketDef(1, 0, Dir.South), new SocketDef(1, 2, Dir.East), new SocketDef(0, 2, Dir.West)),
            new("trap_b", RoomType.Trap, 5, 2,
                new SocketDef(4, 1, Dir.East), new SocketDef(0, 0, Dir.West), new SocketDef(2, 1, Dir.North), new SocketDef(2, 0, Dir.South)),
            // Armadilha quadrada: espinho no meio e em dois cantos.
            new("trap_c", RoomType.Trap, 3, 3, RoomTemplate.AllSides(3, 3)),
            new("treasure", RoomType.Treasure, 3, 3, RoomTemplate.AllSides(3, 3)),
            new("treasure_b", RoomType.Treasure, 4, 3, RoomTemplate.AllSides(4, 3)),
            new("exit", RoomType.Exit, 3, 3, RoomTemplate.AllSides(3, 3)),
            new("exit_b", RoomType.Exit, 4, 4, RoomTemplate.AllSides(4, 4, nx: 1, sx: 2, ey: 2, wy: 1)),
        };

        private static Dictionary<string, RoomTemplate> _byId;

        public static RoomTemplate Get(string id)
        {
            if (_byId == null)
            {
                _byId = new Dictionary<string, RoomTemplate>();
                foreach (RoomTemplate t in All) _byId[t.Id] = t;
            }
            return _byId.TryGetValue(id, out RoomTemplate template) ? template : null;
        }

        public static List<RoomTemplate> OfType(RoomType type)
        {
            var list = new List<RoomTemplate>();
            foreach (RoomTemplate t in All)
                if (t.Type == type) list.Add(t);
            return list;
        }

        /// <summary>Centro de uma célula da grade, no mundo (y = 0).</summary>
        public static Vector3 CellCenter(int x, int y) => new Vector3((x + 0.5f) * CellSize, 0f, (y + 0.5f) * CellSize);

        /// <summary>Célula da grade que contém uma posição do mundo.</summary>
        public static Vector2Int WorldToCell(Vector3 world) =>
            new Vector2Int(Mathf.FloorToInt(world.x / CellSize), Mathf.FloorToInt(world.z / CellSize));
    }
}
