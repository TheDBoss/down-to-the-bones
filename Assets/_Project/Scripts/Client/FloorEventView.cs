using Game.Net;
using Game.Shared;
using UnityEngine;

namespace Game.Client
{
    /// <summary>
    /// Mostra o evento do andar (faixa no topo por alguns segundos) e apaga as tochas das paredes na "Escuridão".
    /// O evento sai da seed (FloorEvents.For): nada extra vem pela rede.
    /// </summary>
    public class FloorEventView : MonoBehaviour
    {
        private const float BannerSeconds = 7f;
        private FloorEvent _event;
        private float _shownAt = -100f;
        private GUIStyle _style;

        private void OnEnable() => DungeonNetwork.FloorBuilt += OnFloorBuilt;
        private void OnDisable() => DungeonNetwork.FloorBuilt -= OnFloorBuilt;

        private void OnFloorBuilt(GameObject root)
        {
            _event = FloorEvents.For(DungeonNetwork.CurrentSeed);
            _shownAt = Time.time;
            if (_event != FloorEvent.Nenhum) Debug.Log($"[Evento] {FloorEvents.Name(_event)}");
            if (_event != FloorEvent.Escuridao || root == null) return;
            // Tochas de parede: luzes com TorchFlicker dentro de "Paredes" (o brilho do portal fica, para achar a saída).
            foreach (TorchFlicker flicker in root.GetComponentsInChildren<TorchFlicker>(true))
            {
                if (flicker.transform.parent == null || !flicker.transform.parent.name.StartsWith("Tocha")) continue;
                if (flicker.TryGetComponent(out Light light)) light.enabled = false;
            }
        }

        private void OnGUI()
        {
            if (_event == FloorEvent.Nenhum || Time.time - _shownAt > BannerSeconds) return;
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            float alpha = Mathf.Clamp01((BannerSeconds - (Time.time - _shownAt)) / 1.5f);
            Color previous = GUI.color;
            var rect = new Rect(0f, 70f, Screen.width, 36f);
            GUI.color = new Color(0f, 0f, 0f, alpha * 0.8f);
            GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), FloorEvents.Name(_event), _style);
            GUI.color = new Color(1f, 0.82f, 0.45f, alpha);
            GUI.Label(rect, FloorEvents.Name(_event), _style);
            GUI.color = previous;
        }
    }
}
