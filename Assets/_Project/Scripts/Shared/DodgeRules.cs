using UnityEngine;

namespace Game.Shared
{
    /// <summary>
    /// Regras da esquiva e da mira, sem rede. Rodam iguais no cliente (predição) e no servidor.
    /// Tempos são convertidos para ticks, para a recarga fazer parte do estado reconciliado.
    /// </summary>
    public static class DodgeRules
    {
        /// <summary>Distância total da esquiva, em metros.</summary>
        public const float Distance = 4f;
        /// <summary>Duração da esquiva, em segundos.</summary>
        public const float DurationSeconds = 0.2f;
        /// <summary>Recarga contada a partir do início da esquiva, em segundos.</summary>
        public const float CooldownSeconds = 1.2f;

        /// <summary>Converte segundos em ticks inteiros, arredondando para cima (mínimo 1).</summary>
        public static int SecondsToTicks(float seconds, float tickDelta)
        {
            if (tickDelta <= 0f) return 1;
            // Desconta erro de ponto flutuante (0,2 / (1/30) = 6,0000005 não deve virar 7).
            return Mathf.Max(1, Mathf.CeilToInt(seconds / tickDelta - 1e-4f));
        }

        public static int DurationTicks(float tickDelta) => SecondsToTicks(DurationSeconds, tickDelta);

        public static int CooldownTicks(float tickDelta) => SecondsToTicks(CooldownSeconds, tickDelta);

        /// <summary>Pode começar uma esquiva agora? Não durante outra, nem em recarga.</summary>
        public static bool CanStart(int dodgeTicksLeft, int cooldownTicksLeft) =>
            dodgeTicksLeft <= 0 && cooldownTicksLeft <= 0;

        /// <summary>Velocidade horizontal durante a esquiva, em m/s, para percorrer a distância exata no número de ticks.</summary>
        public static Vector3 Velocity(Vector3 direction, float tickDelta)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-6f || tickDelta <= 0f) return Vector3.zero;
            float perTick = Distance / DurationTicks(tickDelta);
            return direction.normalized * (perTick / tickDelta);
        }

        /// <summary>
        /// Direção da esquiva: a do movimento, se houver; senão a da mira (para onde o personagem olha).
        /// </summary>
        public static Vector3 Direction(Vector2 moveInput, Vector3 facing)
        {
            Vector2 m = PlayerMovement.SanitizeInput(moveInput); // já em direção do mundo
            Vector3 move = new Vector3(m.x, 0f, m.y);
            if (move.sqrMagnitude > 1e-4f) return move.normalized;
            facing.y = 0f;
            return facing.sqrMagnitude > 1e-6f ? facing.normalized : Vector3.forward;
        }

        /// <summary>
        /// Mira vinda do cliente (vetor no plano XZ do mundo). Inválida ou zerada mantém a mira atual.
        /// </summary>
        public static Vector2 SanitizeAim(Vector2 aim, Vector2 current)
        {
            bool finite = !float.IsNaN(aim.x) && !float.IsNaN(aim.y) &&
                          !float.IsInfinity(aim.x) && !float.IsInfinity(aim.y);
            if (!finite || aim.sqrMagnitude < 1e-4f) return current;
            return aim.normalized;
        }
    }
}
