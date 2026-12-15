using System.Collections.Generic;
using UnityEngine;

namespace Game.Net
{
    /// <summary>
    /// Algo que leva dano no servidor: jogador ou monstro. Espada, cajado, magias e flechas usam esta interface,
    /// então tudo funciona contra e a favor dos dois lados.
    /// </summary>
    public interface ICombatant
    {
        Transform transform { get; }
        int Team { get; }
        bool IsDead { get; }
        /// <summary>Escudo levantado (só jogadores).</summary>
        bool IsBlocking { get; }
        /// <summary>Nome no log: número do dono para jogadores, "guerreiro_12" para monstros.</summary>
        string LogName { get; }
        void ServerTakeDamage(int damage, ICombatant attacker, string source);
        void ServerApplySlow(float seconds);
    }

    public static class Combatants
    {
        /// <summary>Todos os combatentes da cena (servidor e clientes).</summary>
        public static readonly List<ICombatant> All = new();

        public static string Name(ICombatant c) => c != null ? c.LogName : "ambiente";

        /// <summary>Cópia para iterar enquanto o dano pode matar e remover alguém da lista.</summary>
        public static ICombatant[] Snapshot() => All.ToArray();

        /// <summary>Raio do corpo para golpes e projéteis (chefes grandes contam pela borda).</summary>
        public static float RadiusOf(ICombatant c) => c is IBodyRadius b ? b.BodyRadius : Game.Shared.CombatRules.TargetRadius;
    }
}
