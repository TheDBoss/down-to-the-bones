using System;
using System.Collections;
using System.IO;
using Game.Net;
using UnityEngine;

namespace Game.Client
{
    /// <summary>
    /// Capturas automáticas da interface para revisão (só com "-uishots &lt;pasta&gt;" na linha de comando; com
    /// "-uishotsquit" fecha no fim). Use num cliente com janela e "-botmove": tira o HUD, o inventário aberto,
    /// o menu de pausa e a primeira janela de saque que o bot abrir. Não existe no jogo normal.
    /// </summary>
    public class UiShots : MonoBehaviour
    {
        private string _dir;
        private bool _lootTaken;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-uishots");
            if (i < 0 || i + 1 >= args.Length) return;
            var go = new GameObject("UiShots");
            DontDestroyOnLoad(go);
            go.AddComponent<UiShots>()._dir = args[i + 1];
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(_dir);
            while (PlayerEquipment.Local == null) yield return null;
            yield return new WaitForSeconds(14f);
            yield return Shot("hud");

            InventoryScreen.PreviewOpen = true;
            yield return new WaitForSeconds(0.5f);
            yield return Shot("inventario");
            InventoryScreen.PreviewOpen = false;

            MainMenu.PreviewMenu = true;
            yield return new WaitForSeconds(0.5f);
            yield return Shot("menu");
            MainMenu.PreviewMenu = false;

            float until = Time.time + 90f;
            while (!_lootTaken && Time.time < until) yield return null;
            yield return new WaitForSeconds(1f);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-uishotsquit") >= 0) Application.Quit();
        }

        // O bot pega tudo assim que o primeiro item aparece, então as fotos seguem o estado do saque
        // (girando: revelação em andamento; revelado: primeiro item à mostra), não um tempo fixo.
        private bool _spinShot, _busy;

        private void Update()
        {
            if (_lootTaken || _busy || !InventoryScreen.LootOpen || PlayerEquipment.Local == null) return;
            LootDrop drop = null;
            foreach (LootDrop d in LootDrop.All)
                if (d != null && !d.Taken && d.Looter == PlayerEquipment.Local.OwnerId) { drop = d; break; }
            if (drop == null) return;
            if (!_spinShot && drop.IsRevealing && drop.RevealedCount == 0 && drop.RevealProgress(FishNet.InstanceFinder.TimeManager.Tick) > 0.35f)
            {
                _spinShot = true;
                StartCoroutine(Take("saque-girando", false));
            }
            else if (drop.RevealedCount > 0)
            {
                _lootTaken = true;
                StartCoroutine(Take("saque-revelado", true));
            }
        }

        private IEnumerator Take(string name, bool last)
        {
            _busy = true;
            yield return Shot(name);
            _busy = false;
            if (last) _lootTaken = true;
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            // Caminho absoluto e gravação direta: no player, CaptureScreenshot com caminho relativo não grava na pasta pedida.
            string path = Path.GetFullPath(Path.Combine(_dir, $"ui-{name}.png"));
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            Debug.Log($"[UiShots] {path}");
            yield return null;
        }
    }
}
