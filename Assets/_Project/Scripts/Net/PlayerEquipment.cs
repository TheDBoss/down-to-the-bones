using System;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using Game.Shared;
using UnityEngine;

namespace Game.Net
{
    /// <summary>
    /// Equipamento, mochila de itens, bolsa de consumíveis (1–5) e bolso mágico de um jogador (Etapa A).
    /// O servidor é dono do <see cref="Loadout"/>: toda troca passa por ele e é validada.
    /// O resultado vai aos clientes por SyncList, e os números (dano, vida extra, habilidades) vão ao motor.
    /// </summary>
    [RequireComponent(typeof(PlayerMotor), typeof(PlayerHealth))]
    public class PlayerEquipment : NetworkBehaviour
    {
        [SerializeField] private ItemCatalog _catalog;

        private readonly SyncList<ItemStack> _equipped = new();
        private readonly SyncList<ItemStack> _backpack = new();
        private readonly SyncList<ItemStack> _bag = new();
        private readonly SyncList<ItemStack> _pocket = new();

        private Loadout _loadout;
        private PlayerMotor _motor;
        private PlayerHealth _health;
        private PlayerRun _run;
        private float _nextRequest;

        public ItemCatalog Catalog => _catalog != null ? _catalog : ItemCatalog.Defaults;
        public Loadout ServerLoadout => _loadout;

        public ItemStack Equipped(EquipSlot slot) => (int)slot < _equipped.Count ? _equipped[(int)slot] : ItemStack.Empty;
        public IReadOnlyList<ItemStack> Backpack => _backpack;
        public IReadOnlyList<ItemStack> Bag => _bag;
        public IReadOnlyList<ItemStack> Pocket => _pocket;
        public int BagSlots => Equipped(EquipSlot.Bolsa).IsEmpty ? 0 : RarityRules.BagSlots(Equipped(EquipSlot.Bolsa).Rarity);
        public Vector2Int BackpackGrid => GridRules.Backpack(!Equipped(EquipSlot.Mochila).IsEmpty, Equipped(EquipSlot.Mochila).Rarity);
        public int BackpackCapacity => BackpackGrid.x * BackpackGrid.y;
        public Vector2Int SizeOf(ItemStack s) => Def(s) is { } d ? d.GridSize : Vector2Int.one;
        /// <summary>Casas ocupadas da mochila.</summary>
        public int BackpackUsedCells
        {
            get
            {
                int n = 0;
                foreach (ItemStack s in _backpack) { Vector2Int z = SizeOf(s); n += z.x * z.y; }
                return n;
            }
        }
        /// <summary>Cliente: o item caberia com o canto em (x, y)? (o servidor confere de novo).</summary>
        public bool Fits(ItemStack item, int x, int y, int ignore = -1) => GridRules.Fits(_backpack, SizeOf, BackpackGrid, SizeOf(item), x, y, ignore);
        public int PocketSlots => Equipped(EquipSlot.BolsoMagico).IsEmpty ? 0 : RarityRules.PocketSlots(Equipped(EquipSlot.BolsoMagico).Rarity);
        public ItemDefinition Def(ItemStack s) => s.IsEmpty ? null : Catalog.Get(s.Def);

        /// <summary>Algo no equipamento mudou (cliente: redesenhar).</summary>
        public event Action Changed;

        public static PlayerEquipment Local { get; private set; }

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _health = GetComponent<PlayerHealth>();
            _run = GetComponent<PlayerRun>();
            _equipped.OnChange += (_, _, _, _, _) => Changed?.Invoke();
            _backpack.OnChange += (_, _, _, _, _) => Changed?.Invoke();
            _bag.OnChange += (_, _, _, _, _) => Changed?.Invoke();
            _pocket.OnChange += (_, _, _, _, _) => Changed?.Invoke();
        }

        public override void OnStartServer()
        {
            _loadout = new Loadout(Catalog);
            ServerGiveStartingKit();
        }

        public override void OnStartClient()
        {
            if (IsOwner) Local = this;
        }

        public override void OnStopClient()
        {
            if (Local == this) Local = null;
        }

        /// <summary>
        /// Kit inicial (provisório até existir base/estoque): espada, armadura média, botas, lanterna, bolsa de
        /// utilidades com 2 espaços (2 poções e 1 pergaminho) e bolso. SEM mochila: o armazenamento começa pequeno
        /// (4x2) e cresce quando acha uma. Um cajado vai no armazenamento para quem quiser trocar.
        /// Com <paramref name="keepPocket"/>, o bolso mágico e o que está nele continuam (morte).
        /// </summary>
        [Server]
        public void ServerGiveStartingKit(bool keepPocket = false)
        {
            ItemCatalog c = Catalog;
            ItemStack pocketItem = _loadout.Get(EquipSlot.BolsoMagico);
            var pocket = new List<ItemStack>(_loadout.Pocket);
            _loadout.Clear();
            _loadout.Equipped[(int)EquipSlot.Arma] = c.Stack("espada_escudo", Rarity.Comum);
            _loadout.Equipped[(int)EquipSlot.Armadura] = c.Stack("armadura_media", Rarity.Comum);
            _loadout.Equipped[(int)EquipSlot.Botas] = c.Stack("botas_comuns", Rarity.Comum);
            _loadout.Equipped[(int)EquipSlot.Reliquia] = c.Stack("lanterna", Rarity.Comum);
            _loadout.Equipped[(int)EquipSlot.Bolsa] = c.Stack("bolsa", Rarity.Incomum);
            _loadout.Equipped[(int)EquipSlot.BolsoMagico] = c.Stack("bolso_magico", Rarity.Comum);
            if (keepPocket && !pocketItem.IsEmpty)
            {
                _loadout.Equipped[(int)EquipSlot.BolsoMagico] = pocketItem;
                _loadout.Pocket.AddRange(pocket);
            }
            _loadout.Bag[0] = c.Stack("pocao_vida", Rarity.Comum, 2);
            _loadout.Bag[1] = c.Stack("pergaminho_fogo", Rarity.Comum, 1);
            _loadout.PlaceInBackpack(c.Stack("cajado", Rarity.Comum));
            ServerApply();
        }

        // ---------- Pedidos do dono ----------

        /// <summary>Cliente: equipar o item da mochila (troca com o que estava no espaço).</summary>
        public void RequestEquip(int backpackIndex)
        {
            if (!IsOwner || !Throttle()) return;
            ServerEquip(backpackIndex);
        }

        /// <summary>Cliente: tirar um equipamento para a mochila (na casa x,y; -1 = primeira livre).</summary>
        public void RequestUnequip(EquipSlot slot, int x = -1, int y = -1)
        {
            if (!IsOwner || !Throttle()) return;
            ServerUnequip((byte)slot, (sbyte)x, (sbyte)y);
        }

        /// <summary>Cliente: tirar um consumível da bolsa para a mochila (na casa x,y; -1 = primeira livre).</summary>
        public void RequestUnbag(int bagIndex, int x = -1, int y = -1)
        {
            if (!IsOwner || !Throttle()) return;
            ServerUnbag(bagIndex, (sbyte)x, (sbyte)y);
        }

        /// <summary>Cliente: mover um item dentro da grade da mochila.</summary>
        public void RequestMove(int backpackIndex, int x, int y)
        {
            if (!IsOwner || !Throttle()) return;
            ServerMove(backpackIndex, (sbyte)x, (sbyte)y);
        }

        /// <summary>Cliente: consumível da mochila para um espaço da bolsa (1–5).</summary>
        public void RequestToBag(int backpackIndex, int bagIndex)
        {
            if (!IsOwner || !Throttle()) return;
            ServerToBag(backpackIndex, bagIndex);
        }

        /// <summary>Cliente: item da mochila para o bolso mágico.</summary>
        public void RequestToPocket(int backpackIndex)
        {
            if (!IsOwner || !Throttle()) return;
            ServerToPocket(backpackIndex);
        }

        /// <summary>Cliente: item do bolso mágico para a mochila (na casa x,y; -1 = primeira livre).</summary>
        public void RequestFromPocket(int pocketIndex, int x = -1, int y = -1)
        {
            if (!IsOwner || !Throttle()) return;
            ServerFromPocket(pocketIndex, (sbyte)x, (sbyte)y);
        }

        /// <summary>Cliente: largar um item da mochila no chão (vira contêiner).</summary>
        public void RequestDrop(int backpackIndex)
        {
            if (!IsOwner || !Throttle()) return;
            ServerDrop(backpackIndex);
        }

        private bool Throttle()
        {
            if (Time.unscaledTime < _nextRequest) return false;
            _nextRequest = Time.unscaledTime + 0.15f;
            return true;
        }

        [ServerRpc]
        private void ServerEquip(int backpackIndex)
        {
            if (!CanChange()) return;
            if (!_loadout.EquipFromBackpack(backpackIndex, out string error))
            {
                Notice($"Não deu para equipar: {error}");
                return;
            }
            DropOverflow();
            ServerApply();
            Log("equipar");
        }

        [ServerRpc]
        private void ServerUnequip(byte slot, sbyte x, sbyte y)
        {
            if (!CanChange() || slot >= Loadout.SlotCount) return;
            if (!_loadout.Unequip((EquipSlot)slot, out string error, x, y))
            {
                Notice($"Não deu para tirar: {error}");
                return;
            }
            DropOverflow();
            ServerApply();
            Log("tirar");
        }

        [ServerRpc]
        private void ServerUnbag(int bagIndex, sbyte x, sbyte y)
        {
            if (!CanChange()) return;
            if (!_loadout.UnequipBag(bagIndex, out string error, x, y))
            {
                Notice($"Não deu: {error}");
                return;
            }
            ServerApply();
        }

        [ServerRpc]
        private void ServerMove(int backpackIndex, sbyte x, sbyte y)
        {
            if (!CanChange()) return;
            if (_loadout.MoveInBackpack(backpackIndex, x, y, out _)) ServerApply();
        }

        [ServerRpc]
        private void ServerToBag(int backpackIndex, int bagIndex)
        {
            if (!CanChange()) return;
            if (!_loadout.BackpackToBag(backpackIndex, bagIndex, out string error)) Notice($"Não deu: {error}");
            else ServerApply();
        }

        [ServerRpc]
        private void ServerToPocket(int backpackIndex)
        {
            if (!CanChange()) return;
            if (!_loadout.BackpackToPocket(backpackIndex, out string error)) Notice($"Não deu: {error}");
            else ServerApply();
        }

        [ServerRpc]
        private void ServerFromPocket(int pocketIndex, sbyte x, sbyte y)
        {
            if (!CanChange()) return;
            if (!_loadout.PocketToBackpack(pocketIndex, out string error, x, y)) Notice($"Não deu: {error}");
            else ServerApply();
        }

        [ServerRpc]
        private void ServerDrop(int backpackIndex)
        {
            if (!CanChange() || backpackIndex < 0 || backpackIndex >= _loadout.Backpack.Count) return;
            ItemStack item = _loadout.Backpack[backpackIndex];
            _loadout.Backpack.RemoveAt(backpackIndex);
            ServerSpawnLoose(new List<LootEntry> { ToEntry(item) }, "item largado");
            ServerApply();
        }

        private bool CanChange() => _loadout != null && !_health.IsOut;

        private void DropOverflow()
        {
            if (_loadout.LastOverflow.Count == 0) return;
            var entries = new List<LootEntry>();
            foreach (ItemStack s in _loadout.LastOverflow) entries.Add(ToEntry(s));
            _loadout.LastOverflow.Clear();
            ServerSpawnLoose(entries, "itens que não couberam");
            Notice("Armazenamento cheio: o que não coube ficou no chão");
        }

        /// <summary>Item da grade para linha de contêiner (recurso volta a ser linha de recurso).</summary>
        public LootEntry ToEntry(ItemStack s)
        {
            ItemDefinition d = Def(s);
            return d != null && d.Kind == ItemKind.Recurso ? LootEntry.OfResource(d.Resource, s.Count) : LootEntry.OfItem(s.At(0, 0));
        }

        /// <summary>Ctrl+clique no saque: equipa direto. O que saiu e não coube volta em <paramref name="displaced"/>.</summary>
        [Server]
        public bool ServerEquipDirect(ItemStack item, out ItemStack displaced)
        {
            displaced = ItemStack.Empty;
            if (!CanChange()) return false;
            if (!_loadout.EquipDirect(item, out displaced, out string error))
            {
                Notice($"Não deu para equipar: {error}");
                return false;
            }
            DropOverflow();
            ServerApply();
            Log("equipar do saque");
            return true;
        }

        /// <summary>Shift+clique com saque aberto: tira do armazenamento para guardar no contêiner.</summary>
        [Server]
        public bool ServerTakeForContainer(int backpackIndex, out LootEntry entry)
        {
            entry = default;
            if (!CanChange() || !_loadout.TakeFromBackpack(backpackIndex, out ItemStack item)) return false;
            entry = ToEntry(item);
            ServerApply();
            return true;
        }

        private void ServerSpawnLoose(List<LootEntry> entries, string label)
        {
            if (RunDirector.Instance != null) RunDirector.Instance.ServerSpawnContainer(transform.position, ContainerKind.Mochila, entries, label);
        }

        // ---------- Servidor ----------

        /// <summary>Guarda um item achado (consumível vai para a bolsa se couber). False se não coube.</summary>
        [Server]
        public bool ServerAddFound(ItemStack item, int x = -1, int y = -1)
        {
            if (_loadout == null || !_loadout.AddFound(item, x, y)) return false;
            ServerApply();
            return true;
        }

        /// <summary>Usa o consumível do espaço 1–5 (índice 0–4). Só no servidor.</summary>
        [Server]
        public bool ServerUseBag(int bagIndex, float aimDistance)
        {
            if (_loadout == null || _health.IsOut) return false;
            ItemDefinition def = _loadout.UseBag(bagIndex, out Rarity rarity);
            if (def == null) return false;
            float mult = RarityRules.Multiplier(rarity);
            var magic = GetComponent<PlayerMagic>();
            switch (def.Effect)
            {
                case ConsumableEffect.PocaoDeVida:
                    _health.ServerStartHeal(Mathf.RoundToInt(def.Power * mult), 2f, "pocao_vida");
                    if (magic != null) magic.ServerHealEffect(2f);
                    break;
                case ConsumableEffect.PergaminhoBolaDeFogo:
                    if (magic != null) magic.ServerCastFireballScroll(Mathf.RoundToInt(def.Power * mult), aimDistance);
                    break;
            }
            Debug.Log($"[Item] usou jogador={OwnerId} item={def.Id} raridade={rarity}");
            TelemetryLog.Write("consumable_use", "jogador", OwnerId, "item", def.Id, "raridade", rarity.ToString());
            ServerApply();
            return true;
        }

        /// <summary>Morte: a mochila de itens sai inteira (o equipamento fica). Regra completa de morte: Etapa C.</summary>
        [Server]
        public List<ItemStack> ServerTakeBackpack()
        {
            var list = new List<ItemStack>(_loadout.Backpack);
            _loadout.Backpack.Clear();
            ServerApply();
            return list;
        }

        /// <summary>
        /// Morte: tira tudo (equipamento, bolsa de utilidades e armazenamento) e devolve a lista para virar o
        /// contêiner do corpo. O bolso mágico e o que está nele ficam. Depois veste o kit inicial.
        /// </summary>
        [Server]
        public List<ItemStack> ServerTakeEverything()
        {
            var list = new List<ItemStack>(_loadout.Backpack);
            for (int i = 0; i < Loadout.SlotCount; i++)
                if (i != (int)EquipSlot.BolsoMagico && !_loadout.Equipped[i].IsEmpty) list.Add(_loadout.Equipped[i].At(0, 0));
            foreach (ItemStack s in _loadout.Bag)
                if (!s.IsEmpty) list.Add(s.At(0, 0));
            ServerGiveStartingKit(keepPocket: true);
            return list;
        }

        // ---------- Recursos ----------

        [Server]
        public int ServerAddResource(ItemId id, int count, int x = -1, int y = -1)
        {
            if (_loadout == null) return 0;
            int added = _loadout.AddResource(id, count, x, y);
            if (added > 0) ServerApply();
            return added;
        }

        [Server]
        public bool ServerRemoveResource(ItemId id, int count)
        {
            if (_loadout == null || !_loadout.RemoveResource(id, count)) return false;
            ServerApply();
            return true;
        }

        [Server]
        public int[] ServerTakeResources()
        {
            if (_loadout == null) return new int[LootSettings.ItemCount];
            int[] counts = _loadout.TakeAllResources();
            ServerApply();
            return counts;
        }

        /// <summary>Copia o Loadout para as SyncLists e manda os números ao motor e à vida.</summary>
        [Server]
        public void ServerApply()
        {
            Copy(_equipped, _loadout.Equipped);
            Copy(_backpack, _loadout.Backpack);
            Copy(_bag, _loadout.Bag);
            Copy(_pocket, _loadout.Pocket);
            EquipStats stats = _loadout.Stats();
            _motor.ServerSetEquipStats(stats);
            _health.ServerSetBonusHealth(stats.BonusHealth);
            if (_run != null) _run.ServerSyncResources(_loadout.ResourceCounts());
        }

        private static void Copy(SyncList<ItemStack> target, IReadOnlyList<ItemStack> source)
        {
            for (int i = 0; i < source.Count; i++)
            {
                if (i < target.Count)
                {
                    if (!target[i].Equals(source[i])) target[i] = source[i];
                }
                else target.Add(source[i]);
            }
            while (target.Count > source.Count) target.RemoveAt(target.Count - 1);
        }

        private void Notice(string text)
        {
            if (_run != null) _run.ServerNotice(text);
        }

        private void Log(string what)
        {
            ItemStack w = _loadout.Get(EquipSlot.Arma), a = _loadout.Get(EquipSlot.Armadura);
            Debug.Log($"[Item] {what} jogador={OwnerId} arma={Catalog.Describe(w)} armadura={Catalog.Describe(a)} mochila={_loadout.BackpackUsedCells}/{_loadout.BackpackCapacity}");
            TelemetryLog.Write("equip_change", "jogador", OwnerId, "acao", what, "arma", Catalog.Describe(w), "armadura", Catalog.Describe(a));
        }
    }
}
