using System.Collections.Generic;
using FishNet;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using Game.Shared;
using UnityEngine;

namespace Game.Net
{
    /// <summary>
    /// Item no chão (ouro, material ou chave) ou mochila de um jogador morto. Objeto de rede simples, parado:
    /// o conteúdo fica só no servidor; os clientes recebem o tipo, a quantidade e o rótulo para desenhar.
    /// Itens são pegos sozinhos ao passar por cima; a mochila precisa de F.
    /// </summary>
    public class LootDrop : NetworkBehaviour
    {
        public const byte BackpackId = 255;

        public static readonly List<LootDrop> All = new();

        [Tooltip("Um filho por item (Ouro, Osso, Ferro, Cristal, Chave) e um para a mochila, na ordem do ItemId.")]
        [SerializeField] private GameObject[] _visuals = new GameObject[0];
        [SerializeField] private GameObject _backpackVisual;

        private readonly SyncVar<byte> _item = new(0);
        private readonly SyncVar<int> _count = new(0);
        private readonly SyncVar<string> _label = new(string.Empty);

        /// <summary>Conteúdo da mochila (só no servidor).</summary>
        public int[] Contents { get; private set; }
        public bool IsBackpack => _item.Value == BackpackId;
        public ItemId Item => (ItemId)_item.Value;
        public int Count => _count.Value;
        public string Label => _label.Value;
        /// <summary>Já pego (o servidor ainda está tirando da rede).</summary>
        public bool Taken { get; private set; }
        public float SpawnTime { get; private set; }

        private float _bobSeed;

        private void Awake()
        {
            _item.OnChange += (_, _, _) => RefreshVisual();
            _bobSeed = Random.value * 10f;
        }

        public override void OnStartNetwork()
        {
            All.Add(this);
            SpawnTime = Time.time;
            RefreshVisual();
        }

        public override void OnStopNetwork() => All.Remove(this);

        private void RefreshVisual()
        {
            bool backpack = IsBackpack;
            for (int i = 0; i < _visuals.Length; i++)
                if (_visuals[i] != null) _visuals[i].SetActive(!backpack && i == _item.Value);
            if (_backpackVisual != null) _backpackVisual.SetActive(backpack);
        }

        private void Update()
        {
            // Itens giram e flutuam um pouco para chamar atenção no escuro; a mochila fica parada.
            if (IsBackpack || IsServerOnlyStarted) return;
            for (int i = 0; i < _visuals.Length; i++)
            {
                GameObject v = _visuals[i];
                if (v == null || !v.activeSelf) continue;
                v.transform.localRotation = Quaternion.Euler(0f, Time.time * 90f + _bobSeed * 36f, 0f);
                Vector3 p = v.transform.localPosition;
                p.y = 0.35f + Mathf.Sin(Time.time * 2.5f + _bobSeed) * 0.08f;
                v.transform.localPosition = p;
            }
        }

        [Server]
        public void ServerMarkTaken()
        {
            if (Taken) return;
            Taken = true;
            if (NetworkObject != null && NetworkObject.IsSpawned) NetworkObject.Despawn();
        }

        /// <summary>Faz nascer um item no chão. Só no servidor.</summary>
        public static LootDrop SpawnItem(LootDrop prefab, Vector3 position, ItemId item, int count)
        {
            if (prefab == null || count <= 0) return null;
            LootDrop drop = Instantiate(prefab, position, Quaternion.identity);
            InstanceFinder.ServerManager.Spawn(drop.gameObject);
            drop._item.Value = (byte)item;
            drop._count.Value = count;
            return drop;
        }

        /// <summary>Faz nascer a mochila de um jogador morto com todo o conteúdo. Só no servidor.</summary>
        public static LootDrop SpawnBackpack(LootDrop prefab, Vector3 position, int[] contents, string label)
        {
            if (prefab == null) return null;
            LootDrop drop = Instantiate(prefab, position, Quaternion.identity);
            drop.Contents = contents;
            InstanceFinder.ServerManager.Spawn(drop.gameObject);
            drop._item.Value = BackpackId;
            drop._count.Value = 1;
            drop._label.Value = label;
            return drop;
        }
    }
}
