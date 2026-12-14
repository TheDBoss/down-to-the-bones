using System;
using UnityEngine;

namespace Game.Shared
{
    /// <summary>O que um marcador de sala representa. A lógica de cada um vem nas tarefas 9 e 10.</summary>
    public enum MarkerKind : byte
    {
        PlayerSpawn = 0,
        MonsterSpawn = 1,
        SpikeTrap = 2,
        Chest = 3,
        LockedDoor = 4,
        ExtractionPortal = 5,
    }

    /// <summary>Marcador vazio dentro de uma sala (nascimento, monstro, armadilha, baú, porta, portal).</summary>
    public class RoomMarker : MonoBehaviour
    {
        public MarkerKind Kind;

        private void OnDrawGizmos()
        {
            Gizmos.color = Kind switch
            {
                MarkerKind.PlayerSpawn => Color.green,
                MarkerKind.MonsterSpawn => Color.red,
                MarkerKind.SpikeTrap => new Color(1f, 0.5f, 0f),
                MarkerKind.Chest => Color.yellow,
                MarkerKind.LockedDoor => Color.magenta,
                _ => Color.cyan,
            };
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, 0.5f);
        }
    }
}
