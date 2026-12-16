using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Shared
{
    /// <summary>
    /// Grade de inventário (estilo Rob Run): cada item ocupa um retângulo de casas. Regras puras, usadas pelo
    /// servidor (Loadout) e pelo cliente (desenho e arrastar). Tamanhos definidos pelo Luiz (16/12):
    /// armas 1x2 (em pé), armadura e mochila 2x2, o resto 1x1 (botas, relíquia, bolsa, bolso, consumíveis, recursos). Um item pode trocar o padrão no próprio asset.
    /// </summary>
    public static class GridRules
    {
        public static Vector2Int Size(ItemKind kind) => kind switch
        {
            ItemKind.Arma => new Vector2Int(1, 2),
            ItemKind.Armadura => new Vector2Int(2, 2),
            ItemKind.Mochila => new Vector2Int(2, 2),
            _ => new Vector2Int(1, 1),
        };

        /// <summary>
        /// Grade do armazenamento: sem mochila 4x2 (só os bolsos da roupa); mochila Comum 5x3; Incomum 6x3;
        /// Raro 6x4; Épico ou mais 7x4.
        /// </summary>
        public static Vector2Int Backpack(bool hasBackpack, Rarity r)
        {
            if (!hasBackpack) return new Vector2Int(4, 2);
            return RarityRules.PowerTier(r) switch
            {
                0 => new Vector2Int(5, 3),
                1 => new Vector2Int(6, 3),
                2 => new Vector2Int(6, 4),
                _ => new Vector2Int(7, 4),
            };
        }

        public static bool Overlaps(int ax, int ay, Vector2Int asz, int bx, int by, Vector2Int bsz) =>
            ax < bx + bsz.x && bx < ax + asz.x && ay < by + bsz.y && by < ay + asz.y;

        /// <summary>Um item de tamanho <paramref name="size"/> cabe com o canto em (x, y), sem sobrepor os outros?</summary>
        public static bool Fits(IReadOnlyList<ItemStack> items, Func<ItemStack, Vector2Int> sizeOf, Vector2Int grid,
            Vector2Int size, int x, int y, int ignore = -1)
        {
            if (x < 0 || y < 0 || x + size.x > grid.x || y + size.y > grid.y) return false;
            for (int i = 0; i < items.Count; i++)
            {
                if (i == ignore || items[i].IsEmpty) continue;
                if (Overlaps(x, y, size, items[i].X, items[i].Y, sizeOf(items[i]))) return false;
            }
            return true;
        }

        /// <summary>Primeira casa (linha por linha, da esquerda para a direita) onde o item cabe.</summary>
        public static bool FindSpot(IReadOnlyList<ItemStack> items, Func<ItemStack, Vector2Int> sizeOf, Vector2Int grid,
            Vector2Int size, out int x, out int y, int ignore = -1)
        {
            for (y = 0; y <= grid.y - size.y; y++)
            for (x = 0; x <= grid.x - size.x; x++)
                if (Fits(items, sizeOf, grid, size, x, y, ignore)) return true;
            x = y = -1;
            return false;
        }

        /// <summary>
        /// Arruma itens em ordem numa grade de <paramref name="columns"/> colunas (linhas crescem à vontade), cada um
        /// na primeira casa livre. Usado no contêiner de saque, cuja ordem vem do servidor. Devolve as posições.
        /// </summary>
        public static int Pack(IReadOnlyList<Vector2Int> sizes, int columns, List<Vector2Int> positions)
        {
            positions.Clear();
            var used = new List<RectInt>();
            int rows = 0;
            foreach (Vector2Int raw in sizes)
            {
                Vector2Int s = new(Mathf.Min(raw.x, columns), raw.y);
                bool placed = false;
                for (int y = 0; !placed; y++)
                for (int x = 0; x <= columns - s.x && !placed; x++)
                {
                    var r = new RectInt(x, y, s.x, s.y);
                    bool free = true;
                    foreach (RectInt u in used) if (u.Overlaps(r)) { free = false; break; }
                    if (!free) continue;
                    used.Add(r);
                    positions.Add(new Vector2Int(x, y));
                    rows = Mathf.Max(rows, y + s.y);
                    placed = true;
                }
            }
            return rows;
        }
    }
}
