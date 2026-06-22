using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GreyDwarfTamer
{
    public class TotemPiece : MonoBehaviour
    {
        private const float WorkerSearchRadius = 80f;
        private const string ChestPrefabName = "piece_chest_wood";

        private static readonly HashSet<string> AllowedItemDrops = new HashSet<string>
        {
            "Blueberries", "Raspberries", "Mushroom", "MushroomYellow", "Thistle", "Stone", "Wood", "RoundLog", "GreydwarfEye"
        };

        private ZNetView _nview = null!;
        private bool _routinesStarted = false;

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
        }

        private void Start()
        {
            StartCoroutine(WaitForZDOAndStart());
        }

        private IEnumerator WaitForZDOAndStart()
        {
            while (_nview == null || !_nview.IsValid())
                yield return new WaitForSeconds(1f);

            if (_routinesStarted) yield break;
            _routinesStarted = true;

            if (_nview.IsOwner())
            {
                InvokeRepeating(nameof(CheckAndMaintainWorkers), 5f, 60f);
                InvokeRepeating(nameof(DispatchCollectionRound), 15f, Plugin.CollectionInterval.Value);
            }
        }

        private void CheckAndMaintainWorkers()
        {
            if (!_nview.IsValid() || !_nview.IsOwner()) return;
            int current = CountLivingWorkersByZDOID();
            int target = Plugin.DwarfsPerTotem.Value;
            for (int i = current; i < target; i++) SpawnWorker(i);
        }

        private int CountLivingWorkersByZDOID()
        {
            var myPos = transform.position;
            var seen = new HashSet<ZDOID>();
            var cols = Physics.OverlapSphere(myPos, WorkerSearchRadius);
            foreach (var col in cols)
            {
                if (col == null) continue;
                var ai = col.GetComponentInParent<WorkerDwarfAI>();
                if (ai == null) continue;
                var nv = ai.GetComponent<ZNetView>();
                if (nv == null || !nv.IsValid()) continue;
                var zdo = nv.GetZDO();
                if (zdo == null || !zdo.GetBool(WorkerDwarfAI.KEY_IS_WORKER)) continue;
                var storedHome = new Vector3(zdo.GetFloat(WorkerDwarfAI.KEY_HOME_X), zdo.GetFloat(WorkerDwarfAI.KEY_HOME_Y), zdo.GetFloat(WorkerDwarfAI.KEY_HOME_Z));
                if (Vector3.Distance(storedHome, myPos) < 1f) seen.Add(zdo.m_uid);
            }
            return seen.Count;
        }

        private void SpawnWorker(int index)
        {
            var prefabs = new[] { "Greydwarf", "Greydwarf", "Greydwarf", "Greydwarf_Elite", "Greydwarf_Shaman" };
            var prefab = ZNetScene.instance?.GetPrefab(prefabs[index % prefabs.Length]);
            if (prefab == null) return;
            var circle = Random.insideUnitCircle * 4f;
            var spawnPos = transform.position + new Vector3(circle.x, 0f, circle.y);
            var go = Object.Instantiate(prefab, spawnPos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            var worker = go.GetComponent<WorkerDwarfAI>() ?? go.AddComponent<WorkerDwarfAI>();
            worker.InitializeAsWorker(transform.position);
        }

        private void DispatchCollectionRound()
        {
            if (!_nview.IsValid() || !_nview.IsOwner()) return;
            var chest = FindOrCreateChest();
            if (chest == null) return;

            var targets = GatherCollectionTargets();
            if (targets.Count == 0) return;

            List<ItemDrop.ItemData> accumulatedItems = new List<ItemDrop.ItemData>();
            foreach (var target in targets)
            {
                var items = target.Collect();
                if (items != null) accumulatedItems.AddRange(items);
            }

            if (accumulatedItems.Count > 0) DepositToChest(chest, accumulatedItems);
        }

        private List<CollectionTarget> GatherCollectionTargets()
        {
            var result = new List<CollectionTarget>();
            var origin = transform.position;
            var colliders = Physics.OverlapSphere(origin, Plugin.BerrySearchRadius.Value);
            var seen = new HashSet<int>();

            foreach (var col in colliders)
            {
                if (col == null) continue;
                int id = col.transform.root.gameObject.GetInstanceID();
                if (seen.Contains(id)) continue;

                string name = col.transform.root.gameObject.name.ToLowerInvariant();

                // CORREÇÃO: Alterado .Exists() para .FieldExists() para validar o status da planta do Plant Everything corretamente
                var plantComponent = col.GetComponent<Plant>() ?? col.GetComponentInParent<Plant>();
                if (plantComponent != null && (name.Contains("blueberry") || name.Contains("raspberry") || name.Contains("mirtilo")))
                {
                    var m_statField = Traverse.Create(plantComponent).Field("m_status");
                    if (m_statField.FieldExists() && (int)m_statField.GetValue() == 2)
                    {
                        var growMethod = Traverse.Create(plantComponent).Method("Grow");
                        if (growMethod.MethodExists()) growMethod.GetValue();
                    }
                }

                var pickable = col.GetComponent<Pickable>() ?? col.GetComponentInParent<Pickable>();
                if (pickable != null)
                {
                    var pnview = pickable.GetComponent<ZNetView>();
                    if (pnview != null && pnview.IsValid() && pickable.CanBePicked())
                    {
                        if (name.Contains("blueberry") || name.Contains("blueberries") ||
                            name.Contains("raspberry") || name.Contains("raspberries") ||
                            name.Contains("mushroom") || name.Contains("thistle") ||
                            name.Contains("stone") || name.Contains("branch"))
                        {
                            seen.Add(id);
                            result.Add(new PickableTarget(pickable, pnview));
                            continue;
                        }
                    }
                }

                var itemDrop = col.GetComponent<ItemDrop>() ?? col.GetComponentInParent<ItemDrop>();
                if (itemDrop != null && itemDrop.GetComponent<Piece>() == null)
                {
                    var inview = itemDrop.GetComponent<ZNetView>();
                    if (inview != null && inview.IsValid())
                    {
                        string dropName = GetPrefabName(itemDrop.gameObject);
                        if (AllowedItemDrops.Contains(dropName))
                        {
                            seen.Add(id);
                            result.Add(new ItemDropTarget(itemDrop, inview));
                        }
                    }
                }
            }
            return result;
        }

        private Container? FindOrCreateChest()
        {
            var chest = FindNearestChest();
            if (chest != null) return chest;
            return SpawnChest();
        }

        private Container? FindNearestChest()
        {
            var colliders = Physics.OverlapSphere(transform.position, Plugin.ChestSearchRadius.Value);
            Container? best = null;
            float bestDist = float.MaxValue;
            foreach (var col in colliders)
            {
                if (col == null) continue;
                var c = col.GetComponent<Container>() ?? col.GetComponentInParent<Container>();
                if (c == null || c.GetComponent<Piece>() == null) continue;
                var name = GetPrefabName(c.gameObject).ToLowerInvariant();
                if (name.Contains("ship") || name.Contains("boat")) continue;
                var cnview = c.GetComponent<ZNetView>();
                if (cnview == null || !cnview.IsValid()) continue;
                float dist = Vector3.Distance(transform.position, c.transform.position);
                if (dist < bestDist) { bestDist = dist; best = c; }
            }
            return best;
        }

        private Container? SpawnChest()
        {
            var prefab = ZNetScene.instance?.GetPrefab(ChestPrefabName);
            if (prefab == null) return null;
            var spawnPos = transform.position + transform.forward * 2f;
            if (Physics.Raycast(spawnPos + Vector3.up * 5f, Vector3.down, out var hit, 10f)) spawnPos = hit.point;
            var go = Object.Instantiate(prefab, spawnPos, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            return go.GetComponent<Container>();
        }

        private void DepositToChest(Container chest, List<ItemDrop.ItemData> items)
        {
            var cnview = chest.GetComponent<ZNetView>();
            if (cnview == null || !cnview.IsValid()) return;
            cnview.ClaimOwnership();
            var inv = chest.GetInventory();
            bool dirty = false;
            foreach (var item in items)
            {
                if (inv.AddItem(item)) dirty = true;
            }
            if (dirty)
            {
                var save = Traverse.Create(chest).Method("Save");
                if (save.MethodExists()) save.GetValue();
            }
        }

        private static string GetPrefabName(GameObject go)
        {
            var n = go.name;
            var idx = n.IndexOf('(');
            return idx > 0 ? n.Substring(0, idx).TrimEnd() : n;
        }

        private abstract class CollectionTarget
        {
            public abstract List<ItemDrop.ItemData> Collect();
        }

        private class PickableTarget : CollectionTarget
        {
            private readonly Pickable _p;
            private readonly ZNetView _nv;
            public PickableTarget(Pickable p, ZNetView nv) { _p = p; _nv = nv; }
            public override List<ItemDrop.ItemData> Collect()
            {
                var result = new List<ItemDrop.ItemData>();
                if (_p == null || !_nv.IsValid() || !_p.CanBePicked()) return result;
                var itemPrefab = Traverse.Create(_p).Field<GameObject>("m_itemPrefab").Value;
                if (itemPrefab == null) return result;
                var itemDrop = itemPrefab.GetComponent<ItemDrop>();
                if (itemDrop == null) return result;
                int amount = Traverse.Create(_p).Field<int>("m_amount").Value;
                if (amount <= 0) return result;

                _nv.ClaimOwnership();
                var zdo = _nv.GetZDO();
                zdo.Set("picked".GetStableHashCode(), true);
                zdo.Set("pickedTime".GetStableHashCode(), (float)ZNet.instance.GetTimeSeconds());
                _nv.InvokeRPC(ZNetView.Everybody, "SetPicked", true);

                var data = itemDrop.m_itemData.Clone();
                data.m_stack = amount;
                result.Add(data);
                return result;
            }
        }

        private class ItemDropTarget : CollectionTarget
        {
            private readonly ItemDrop _item;
            private readonly ZNetView _nv;
            public ItemDropTarget(ItemDrop item, ZNetView nv) { _item = item; _nv = nv; }
            public override List<ItemDrop.ItemData> Collect()
            {
                var result = new List<ItemDrop.ItemData>();
                if (_item == null || !_nv.IsValid()) return result;
                _nv.ClaimOwnership();
                var data = _item.m_itemData.Clone();
                result.Add(data);
                ZNetScene.instance.Destroy(_item.gameObject);
                return result;
            }
        }
    }
}