using System.Collections.Generic;
using UnityEngine;

namespace Game.Shared
{
    /// <summary>
    /// Corpos que se bloqueiam sem física: jogador e esqueleto são círculos no chão. O movimento do jogador perde a
    /// parte que entraria num esqueleto (desliza em volta), e o esqueleto é empurrado para fora do jogador.
    /// Assim o CharacterController do jogador não colide com objetos que se mexem só no servidor (o que estragaria a predição).
    /// </summary>
    public static class BodyRules
    {
        /// <summary>Distância mínima entre os centros de jogador e esqueleto (0,4 + 0,4).</summary>
        public const float ContactDistance = 0.8f;

        /// <summary>
        /// Tira de <paramref name="move"/> (plano XZ) a parte que aproximaria <paramref name="position"/> de algum
        /// centro em <paramref name="bodies"/> a menos de <paramref name="minDistance"/>. Afastar-se é sempre livre.
        /// </summary>
        public static Vector3 Clip(Vector3 position, Vector3 move, IReadOnlyList<Vector3> bodies, float minDistance)
        {
            float y = move.y;
            move.y = 0f;
            for (int i = 0; i < bodies.Count; i++)
            {
                Vector3 to = bodies[i] - position;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist < 1e-4f || dist > minDistance + move.magnitude + 0.05f) continue;
                Vector3 n = to / dist;
                float toward = Vector3.Dot(move, n);
                if (toward <= 0f) continue; // afastando-se ou passando de lado
                // Quanto ainda dá para andar na direção do corpo antes de encostar.
                float room = Mathf.Max(0f, dist - minDistance);
                if (toward > room) move -= n * (toward - room);
            }
            move.y = y;
            return move;
        }

        /// <summary>Empurrão que tira um esqueleto de cima de um jogador (zero se não estão encostados).</summary>
        public static Vector3 Separation(Vector3 monster, Vector3 player, float minDistance)
        {
            Vector3 away = monster - player;
            away.y = 0f;
            float dist = away.magnitude;
            if (dist >= minDistance) return Vector3.zero;
            if (dist < 1e-4f) return new Vector3(minDistance, 0f, 0f);
            return away / dist * (minDistance - dist);
        }
    }
}
