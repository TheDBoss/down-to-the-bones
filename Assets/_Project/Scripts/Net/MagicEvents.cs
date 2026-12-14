using System;
using UnityEngine;

namespace Game.Net
{
    /// <summary>Tipo de projétil, para o visual no cliente.</summary>
    public enum ProjectileKind : byte
    {
        Staff = 0,
        Fireball = 1,
        Arrow = 2,
    }

    /// <summary>
    /// Avisos de efeitos de magia para o cliente desenhar (Game.Client escuta).
    /// Disparados pelos RPCs de observadores de <see cref="PlayerMagic"/>; nada aqui muda o jogo.
    /// </summary>
    public static class MagicEvents
    {
        /// <summary>(id, tipo, origem, direção, velocidade, distância máxima)</summary>
        public static event Action<int, ProjectileKind, Vector3, Vector3, float, float> ProjectileFired;
        /// <summary>(id, tipo, ponto final, raio da explosão ou 0)</summary>
        public static event Action<int, ProjectileKind, Vector3, float> ProjectileEnded;
        /// <summary>(origem, frente, alcance, ângulo total)</summary>
        public static event Action<Vector3, Vector3, float, float> FrostCast;
        /// <summary>(jogador curado, duração em segundos)</summary>
        public static event Action<PlayerHealth, float> HealStarted;

        internal static void RaiseProjectileFired(int id, ProjectileKind kind, Vector3 origin, Vector3 dir, float speed, float maxDistance) =>
            ProjectileFired?.Invoke(id, kind, origin, dir, speed, maxDistance);

        internal static void RaiseProjectileEnded(int id, ProjectileKind kind, Vector3 point, float radius) =>
            ProjectileEnded?.Invoke(id, kind, point, radius);

        internal static void RaiseFrostCast(Vector3 origin, Vector3 forward, float range, float angle) =>
            FrostCast?.Invoke(origin, forward, range, angle);

        internal static void RaiseHealStarted(PlayerHealth target, float seconds) =>
            HealStarted?.Invoke(target, seconds);
    }
}
