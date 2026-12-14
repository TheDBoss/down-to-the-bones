namespace Game.Shared
{
    /// <summary>Evento sorteado para o andar (ideia noturna, ver Docs/ideias-noturnas.md).</summary>
    public enum FloorEvent
    {
        Nenhum,
        /// <summary>Baús e esqueletos soltam o dobro de itens.</summary>
        Abencoado,
        /// <summary>A segunda onda vem com dois guerreiros a mais.</summary>
        Horda,
        /// <summary>As tochas das paredes estão apagadas: só a tocha do jogador ilumina.</summary>
        Escuridao,
    }

    /// <summary>
    /// O evento sai da seed do andar: servidor e clientes chegam ao mesmo resultado sem mandar nada pela rede.
    /// Metade dos andares não tem evento.
    /// </summary>
    public static class FloorEvents
    {
        /// <summary>Liga e desliga a ideia inteira (Luiz decide se fica).</summary>
        public static bool Enabled = true;

        public static FloorEvent For(int seed)
        {
            if (!Enabled || seed < 0) return FloorEvent.Nenhum;
            // Mistura a seed (o gerador usa System.Random com a mesma seed; aqui não pode dar sempre igual a ele).
            uint h = (uint)seed * 2654435761u;
            h ^= h >> 15;
            int roll = (int)(h % 6u);
            return roll switch
            {
                3 => FloorEvent.Abencoado,
                4 => FloorEvent.Horda,
                5 => FloorEvent.Escuridao,
                _ => FloorEvent.Nenhum,
            };
        }

        public static string Name(FloorEvent e) => e switch
        {
            FloorEvent.Abencoado => "Andar abençoado: o dobro de loot",
            FloorEvent.Horda => "Horda: a segunda onda é maior",
            FloorEvent.Escuridao => "Escuridão: as tochas das paredes estão apagadas",
            _ => "",
        };

        public static int LootRolls(FloorEvent e) => e == FloorEvent.Abencoado ? 2 : 1;
        public static int ExtraWarriors(FloorEvent e, int wave) => e == FloorEvent.Horda && wave == 2 ? 2 : 0;
    }
}
