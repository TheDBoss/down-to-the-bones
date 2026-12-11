namespace Game.Shared
{
    /// <summary>Valores fixos de rede e simulação. Números de balanceamento ficam em ScriptableObjects (Data/).</summary>
    public static class GameConstants
    {
        /// <summary>Ticks de simulação por segundo no servidor (configurar igual no TimeManager do FishNet).</summary>
        public const int TickRate = 30;
        public const float TickDelta = 1f / TickRate;
        public const int MaxPlayersPerMatchPhase0 = 2;
    }
}
