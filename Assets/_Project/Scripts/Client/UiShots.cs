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

        private void Update()
        {
            if (_lootTaken || !InventoryScreen.LootOpen) return;
            _lootTaken = true;
            StartCoroutine(LootShots());
        }

        private IEnumerator LootShots()
        {
            yield return new WaitForSeconds(0.6f);
            yield return Shot("saque-girando");
            yield return new WaitForSeconds(2.5f);
            yield return Shot("saque-revelado");
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(_dir, $"ui-{name}.png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"[UiShots] {path}");
            yield return null;
        }
    }
}
