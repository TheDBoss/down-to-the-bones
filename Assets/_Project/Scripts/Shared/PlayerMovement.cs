using UnityEngine;

namespace Game.Shared
{
    /// <summary>
    /// Regras de movimento do jogador, sem rede. O mesmo cálculo roda no cliente (predição)
    /// e no servidor (autoridade), então qualquer mudança aqui vale para os dois.
    /// </summary>
    public static class PlayerMovement
    {
        /// <summary>Velocidade máxima no chão, em m/s.</summary>
        public const float MoveSpeed = 5f;
        /// <summary>Giro máximo do personagem, em graus por segundo.</summary>
        public const float TurnSpeed = 720f;
        /// <summary>Velocidade de queda máxima, em m/s (valor negativo).</summary>
        public const float MaxFallSpeed = -20f;
        /// <summary>Velocidade vertical aplicada no chão para o CharacterController continuar "grudado".</summary>
        public const float GroundedVerticalSpeed = -1f;

        /// <summary>
        /// Limpa o input vindo do cliente: troca NaN/infinito por zero e limita o módulo a 1.
        /// É a proteção contra velocidade acima do permitido.
        /// </summary>
        public static Vector2 SanitizeInput(Vector2 input)
        {
            if (!IsFinite(input.x) || !IsFinite(input.y)) return Vector2.zero;
            return Vector2.ClampMagnitude(input, 1f);
        }

        /// <summary>Nova velocidade vertical após um tick: gruda no chão ou cai com gravidade, até o limite.</summary>
        public static float NextVerticalVelocity(float current, bool grounded, float gravity, float delta)
        {
            if (grounded && current <= 0f) return GroundedVerticalSpeed;
            return Mathf.Max(current + gravity * delta, MaxFallSpeed);
        }

        /// <summary>
        /// Velocidade horizontal em m/s. O input já vem em direção do mundo (X, Z): o cliente converte o WASD
        /// com o giro da sua câmera antes de enviar, assim a câmera pode girar sem mudar a regra no servidor.
        /// </summary>
        public static Vector3 HorizontalVelocity(Vector2 worldInput)
        {
            Vector2 v = SanitizeInput(worldInput);
            return new Vector3(v.x, 0f, v.y) * MoveSpeed;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
