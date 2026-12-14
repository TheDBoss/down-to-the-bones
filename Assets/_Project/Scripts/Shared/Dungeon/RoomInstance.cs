using System;
using UnityEngine;

namespace Game.Shared
{
    /// <summary>Fica na raiz do prefab de cada sala, com o id do RoomTemplate que a gerou.</summary>
    public class RoomInstance : MonoBehaviour
    {
        public string TemplateId;
    }
}
