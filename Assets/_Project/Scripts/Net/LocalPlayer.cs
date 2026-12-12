using System;
using UnityEngine;

namespace Game.Net
{
    /// <summary>Avisa o resto do cliente (câmera, UI) quando o personagem local aparece ou some.</summary>
    public static class LocalPlayer
    {
        public static Transform Current { get; private set; }
        public static event Action<Transform> Changed;

        internal static void Set(Transform player)
        {
            Current = player;
            Changed?.Invoke(player);
        }
    }
}
