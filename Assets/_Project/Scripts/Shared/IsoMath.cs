using UnityEngine;

namespace Game.Shared
{
    /// <summary>Conversões da câmera isométrica. Sem dependência de rede.</summary>
    public static class IsoMath
    {
        /// <summary>Giro da câmera em Y. Mantém W apontando para "cima" na tela.</summary>
        public const float CameraYaw = 0f; // escolhido no painel F1 (câmera olhando para o norte)

        /// <summary>Giro atual da câmera do cliente (o painel F1 pode mudar). Só o cliente usa.</summary>
        public static float ViewYaw = CameraYaw;

        /// <summary>Converte o input da tela (WASD) para direção no mundo, com módulo no máximo 1.</summary>
        public static Vector3 ScreenToWorld(Vector2 input) => ScreenToWorld(input, CameraYaw);

        /// <summary>Igual, para um giro de câmera qualquer.</summary>
        public static Vector3 ScreenToWorld(Vector2 input, float yaw)
        {
            input = Vector2.ClampMagnitude(input, 1f);
            Vector3 dir = new Vector3(input.x, 0f, input.y);
            return Quaternion.Euler(0f, yaw, 0f) * dir;
        }
    }
}
