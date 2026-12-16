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

        /// <summary>Faixa de sangue seco no canto superior direito, como os avisos de evento do mockup Nanquim.</summary>
        private void OnGUI()
        {
            if (_event == FloorEvent.Nenhum || Time.time - _shownAt > BannerSeconds) return;
            float alpha = Mathf.Clamp01((BannerSeconds - (Time.time - _shownAt)) / 1.5f);
            InkUi.Begin();
            string name = FloorEvents.Name(_event);
            float w = Mathf.Max(260f, InkUi.Width(name, InkUi.Italic) + 40f);
            var r = new Rect(InkUi.W - 28f - w, 120f, w, 62f);
            InkUi.Fill(new Rect(r.x + 3f, r.y + 4f, r.width, r.height), new Color(0f, 0f, 0f, 0.55f * alpha));
            InkUi.Fill(r, new Color(InkUi.DeepBlood.r, InkUi.DeepBlood.g, InkUi.DeepBlood.b, alpha));
            InkUi.Frame(r, new Color(InkUi.Ink.r, InkUi.Ink.g, InkUi.Ink.b, alpha));
            var bone = new Color(InkUi.Bone.r, InkUi.Bone.g, InkUi.Bone.b, alpha);
            InkUi.Text(new Rect(r.x + 16f, r.y + 6f, w - 32f, 24f), "Evento do andar", InkUi.CapsS, bone, TextAnchor.MiddleRight);
            InkUi.Text(new Rect(r.x + 16f, r.y + 30f, w - 32f, 26f), name, InkUi.Italic, bone, TextAnchor.MiddleRight);
            InkUi.End();
        }
    }
}
