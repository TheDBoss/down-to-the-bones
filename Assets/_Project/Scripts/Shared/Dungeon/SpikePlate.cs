using UnityEngine;

namespace Game.Shared
{
    /// <summary>
    /// Placa de espinhos da sala de Armadilhas (só visual; o dano é do servidor).
    /// Abaixada, aviso vermelho, levantada, em ciclo. O ciclo vem do tick da rede, então todos veem a mesma coisa.
    /// </summary>
    public class SpikePlate : MonoBehaviour
    {
        public Transform Spikes;
        public GameObject Warning;
        [Tooltip("Defasagem do ciclo em ticks, para as placas não subirem todas juntas.")]
        public int Offset;

        /// <summary>Tick atual da rede, atualizado pela camada de rede.</summary>
        public static long Tick;
        public static bool ClockRunning;
        public static int DownTicks = 45, WarnTicks = 12, UpTicks = 24;

        private const float DownHeight = 0.2f;
        private const float UpHeight = 1f;

        public SpikePhase Phase => SpikeRules.Phase(Tick, Offset, DownTicks, WarnTicks, UpTicks);

        private void Update()
        {
            SpikePhase phase = ClockRunning ? Phase : SpikePhase.Down;
            if (Spikes != null)
            {
                Vector3 s = Spikes.localScale;
                float target = phase == SpikePhase.Up ? UpHeight : DownHeight;
                // Sobe rápido, desce devagar.
                s.y = Mathf.MoveTowards(s.y, target, Time.deltaTime * (phase == SpikePhase.Up ? 12f : 2f));
                Spikes.localScale = s;
            }
            if (Warning != null && Warning.activeSelf != (phase == SpikePhase.Warning))
                Warning.SetActive(phase == SpikePhase.Warning);
        }
    }
}
