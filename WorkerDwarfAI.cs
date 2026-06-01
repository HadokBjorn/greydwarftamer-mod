using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GreyDwarfTamer
{
    public class WorkerDwarfAI : MonoBehaviour
    {
        // Chaves ZDO
        internal static readonly int KEY_IS_WORKER = "gdtWorker".GetStableHashCode();
        internal static readonly int KEY_HOME_X    = "gdtHomeX".GetStableHashCode();
        internal static readonly int KEY_HOME_Y    = "gdtHomeY".GetStableHashCode();
        internal static readonly int KEY_HOME_Z    = "gdtHomeZ".GetStableHashCode();
        internal static readonly int KEY_HOME_POS  = KEY_HOME_X;

        // Chaves internas do Valheim usadas pelo Pickable
        private static readonly int HASH_PICKED      = "picked".GetStableHashCode();
        private static readonly int HASH_PICKED_TIME = "pickedTime".GetStableHashCode();

        private static readonly string[] BerryPrefabNames =
        {
            "Pickable_Blueberries",
            "Pickable_Raspberries"
        };

        private ZNetView _nview    = null!;
        private bool _initialized  = false;
        private bool _isWorker     = false;
        private Vector3 _homePos;

        // ── Ciclo Unity ──────────────────────────────────────────────────────

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
        }

        private void Start()
        {
            // ZNetView pode não estar pronto ainda — aguarda via Invoke
            Invoke(nameof(DelayedStart), 2f);
        }

        private void DelayedStart()
        {
            if (_nview == null || !_nview.IsValid()) return;
            ReadWorkerState();

            if (_isWorker)
            {
                float delay = Random.Range(10f, Plugin.CollectionInterval.Value);
                InvokeRepeating(nameof(CollectTick), delay, Plugin.CollectionInterval.Value);
                Plugin.Log.LogDebug("[GreyDwarfTamer] WorkerDwarfAI ativado.");
            }
        }

        private void ReadWorkerState()
        {
            if (_initialized) return;
            var zdo = _nview?.GetZDO();
            if (zdo == null) return;

            _isWorker = zdo.GetBool(KEY_IS_WORKER);
            if (_isWorker)
            {
                _homePos = new Vector3(
                    zdo.GetFloat(KEY_HOME_X),
                    zdo.GetFloat(KEY_HOME_Y),
                    zdo.GetFloat(KEY_HOME_Z));
            }
            _initialized = true;
        }

        private void CollectTick()
        {
            if (_nview == null || !_nview.IsValid() || !_nview.IsOwner()) return;
            if (!_initialized) ReadWorkerState();
            if (!_isWorker) return;

            TryCollect();
        }

        // ── Inicialização pelo TotemPiece ────────────────────────────────────

        public void InitializeAsWorker(Vector3 homePos)
        {
            var nview = GetComponent<ZNetView>();
            if (nview == null || !nview.IsValid()) return;

            var zdo = nview.GetZDO();
            zdo.Set(KEY_IS_WORKER, true);
            zdo.Set(KEY_HOME_X, homePos.x);
            zdo.Set(KEY_HOME_Y, homePos.y);
            zdo.Set(KEY_HOME_Z, homePos.z);
            zdo.Set(ZDOVars.s_tamed, true);

            _homePos     = homePos;
            _isWorker    = true;
            _initialized = true;

            var tameable = GetComponent<Tameable>();
            if (tameable != null)
            {
                Traverse.Create(tameable).Field("m_tamed").SetValue(true);
                Traverse.Create(tameable).Field("m_commandable").SetValue(false);
            }

            // Muda faction para Players — o jogo trata o anão como aliado,
            // parando ataques de torretas, outros mobs hostis, e do próprio anão ao jogador
            var character = GetComponent<Character>();
            if (character != null)
                Traverse.Create(character).Field("m_faction").SetValue(Character.Faction.Players);

            var monsterAI = GetComponent<MonsterAI>();
            if (monsterAI != null)
            {
                Traverse.Create(monsterAI).Field("m_attackPlayerObjects").SetValue(false);
                // Limpa alvo atual — sem isso o anão continua atacando se já tinha
                // o jogador na mira no momento do spawn
                monsterAI.ResetPatrolPoint();
                Traverse.Create(monsterAI).Field("m_targetCreature").SetValue(null);
                Traverse.Create(monsterAI).Field("m_targetStatic").SetValue(null);
            }

            CancelInvoke(nameof(CollectTick));
            float delay = Random.Range(10f, Plugin.CollectionInterval.Value);
            InvokeRepeating(nameof(CollectTick), delay, Plugin.CollectionInterval.Value);
        }

        // ── Coleta ───────────────────────────────────────────────────────────

        private void TryCollect()
        {
            var harvested = HarvestNearbyBerries(_homePos);
            if (harvested.Count == 0) return;

            var chest = FindNearestChest(_homePos);
            if (chest == null)
            {
                Plugin.Log.LogDebug("[GreyDwarfTamer] Nenhum baú encontrado perto do totem.");
                return;
            }

            DepositToChest(chest, harvested);
        }

        private static List<ItemDrop.ItemData> HarvestNearbyBerries(Vector3 origin)
        {
            var result    = new List<ItemDrop.ItemData>();
            var colliders = Physics.OverlapSphere(origin, Plugin.BerrySearchRadius.Value);

            foreach (var col in colliders)
            {
                if (col == null) continue;

                var pickable = col.GetComponent<Pickable>()
                            ?? col.GetComponentInParent<Pickable>();
                if (pickable == null) continue;

                var pnview = pickable.GetComponent<ZNetView>();
                if (pnview == null || !pnview.IsValid() || !pnview.IsOwner()) continue;
                if (!pickable.CanBePicked()) continue;
                if (!IsBerryBush(GetPrefabName(pickable.gameObject))) continue;

                var itemPrefab = Traverse.Create(pickable)
                    .Field<GameObject>("m_itemPrefab").Value;
                if (itemPrefab == null) continue;

                var itemDrop = itemPrefab.GetComponent<ItemDrop>();
                if (itemDrop == null) continue;

                int amount = Traverse.Create(pickable).Field<int>("m_amount").Value;
                if (amount <= 0) continue;

                // Marca o arbusto como colhido diretamente no ZDO —
                // mesmo que Pickable.RPC_Pick faz internamente, sem gerar drop no chão
                var zdo = pnview.GetZDO();
                zdo.Set(HASH_PICKED, true);
                zdo.Set(HASH_PICKED_TIME, (float)ZNet.instance.GetTimeSeconds());

                // Desativa o GameObject até o respawn (igual ao comportamento vanilla)
                pickable.gameObject.SetActive(false);

                var itemData = itemDrop.m_itemData.Clone();
                itemData.m_stack = amount;
                result.Add(itemData);

                Plugin.Log.LogDebug(
                    $"[GreyDwarfTamer] Colheu {amount}x {itemPrefab.name}.");
            }

            return result;
        }

        private static Container? FindNearestChest(Vector3 origin)
        {
            var colliders = Physics.OverlapSphere(origin, Plugin.ChestSearchRadius.Value);
            Container? best     = null;
            float      bestDist = float.MaxValue;

            foreach (var col in colliders)
            {
                if (col == null) continue;
                var c = col.GetComponent<Container>()
                     ?? col.GetComponentInParent<Container>();
                if (c == null) continue;
                if (c.GetComponent<Piece>() == null) continue;

                var cnview = c.GetComponent<ZNetView>();
                if (cnview == null || !cnview.IsValid() || !cnview.IsOwner()) continue;

                float dist = Vector3.Distance(origin, c.transform.position);
                if (dist < bestDist) { bestDist = dist; best = c; }
            }

            return best;
        }

        private static void DepositToChest(Container chest, List<ItemDrop.ItemData> items)
        {
            var  inv   = chest.GetInventory();
            bool dirty = false;

            foreach (var itemData in items)
            {
                bool added = inv.AddItem(itemData);
                if (added)
                {
                    dirty = true;
                    Plugin.Log.LogDebug(
                        $"[GreyDwarfTamer] Depositou {itemData.m_stack}x " +
                        $"{itemData.m_shared.m_name} no baú.");
                }
            }

            if (dirty)
                Traverse.Create(chest).Method("Save").GetValue();
        }

        // ── Helpers ──────────────────────────────────────────────────────────

        private static bool IsBerryBush(string name)
        {
            foreach (var n in BerryPrefabNames)
                if (n == name) return true;
            return false;
        }

        private static string GetPrefabName(GameObject go)
        {
            var name = go.name;
            var idx  = name.IndexOf('(');
            return idx > 0 ? name.Substring(0, idx).TrimEnd() : name;
        }
    }
}