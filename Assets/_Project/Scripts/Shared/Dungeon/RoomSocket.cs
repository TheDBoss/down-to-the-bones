using System;
using UnityEngine;

namespace Game.Shared
{
    /// <summary>
    /// Porta possível de uma sala. Quando o gerador liga um corredor nela, fica aberta;
    /// senão, a parede fechada aparece no lugar.
    /// </summary>
    public class RoomSocket : MonoBehaviour
    {
        public Dir Direction;
        /// <summary>Índice em RoomTemplate.Sockets.</summary>
        public int Index;
        public GameObject Open;
        public GameObject Closed;

        public void SetOpen(bool open)
        {
            if (Open != null) Open.SetActive(open);
            if (Closed != null) Closed.SetActive(!open);
        }
    }
}
