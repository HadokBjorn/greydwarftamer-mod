using System.Collections.Generic;
using UnityEngine;

namespace GreyDwarfTamer
{
    /// <summary>
    /// Colocado na peça "Totem dos Anões".
    /// Ao ser colocado, spawna <see cref="Plugin.DwarfsPerTotem"/> anões trabalhadores
    /// e os mantém vivos — respawnando os que morrerem a cada 60 segundos.
    /// Anões são vinculados a ESTE totem via ZDO, então múltiplos totems
    /// na mesma base gerenciam seu próprio grupo independente.
    /// </summary>
    public class TotemPiece : MonoBehaviour
    {
        private const float WorkerSearchRadius = 80f;

        // Pool de prefabs: 3 normais, 1 elite, 1 xamã para variedade
        private static readonly string[] WorkerPrefabs =
            { "Greydwarf", "Greydwarf", "Greydwarf", "Greydwarf_Elite", "Greydwarf_Shaman" };

        private ZNetView _nview = null!;

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
        }

        private void Start()
        {
            // Se não há ZDO válido, este é o prefab-template — não faz nada
            if (_nview == null || !_nview.IsValid()) return;

            // Primeira checagem após 3s, depois a cada 60s
            InvokeRepeating(nameof(CheckAndMaintainWorkers), 3f, 60f);
        }

        private void CheckAndMaintainWorkers()
        {
            if (!_nview.IsValid() || !_nview.IsOwner()) return;

            int current = CountLivingWorkers();
            int target  = Plugin.DwarfsPerTotem.Value;

            for (int i = current; i < target; i++)
                SpawnWorker(i);
        }

        // ── Contagem de trabalhadores ────────────────────────────────────────

        private int CountLivingWorkers()
        {
            var myPos = transform.position;
            var seen  = new HashSet<int>();
            var cols  = Physics.OverlapSphere(myPos, WorkerSearchRadius);

            foreach (var col in cols)
            {
                if (col == null) continue;
                var ai = col.GetComponentInParent<WorkerDwarfAI>();
                if (ai == null) continue;

                var nv = ai.GetComponent<ZNetView>();
                if (nv == null || !nv.IsValid()) continue;

                var zdo = nv.GetZDO();
                if (zdo == null) continue;

                float storedX = zdo.GetFloat(WorkerDwarfAI.KEY_HOME_X);
                float storedY = zdo.GetFloat(WorkerDwarfAI.KEY_HOME_Y);
                float storedZ = zdo.GetFloat(WorkerDwarfAI.KEY_HOME_Z);
                var   storedHome = new Vector3(storedX, storedY, storedZ);

                if (Vector3.Distance(storedHome, myPos) < 1f)
                    seen.Add(ai.gameObject.GetInstanceID());
            }

            return seen.Count;
        }

        // ── Spawn ────────────────────────────────────────────────────────────

        private void SpawnWorker(int index)
        {
            var prefabName = WorkerPrefabs[index % WorkerPrefabs.Length];
            var prefab     = ZNetScene.instance?.GetPrefab(prefabName);
            if (prefab == null)
            {
                Plugin.Log.LogWarning($"[GreyDwarfTamer] Prefab não encontrado: {prefabName}");
                return;
            }

            var circle   = Random.insideUnitCircle * 3f;
            var spawnPos = transform.position + new Vector3(circle.x, 0f, circle.y);

            var go = Object.Instantiate(prefab, spawnPos,
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));

            var worker = go.GetComponent<WorkerDwarfAI>()
                      ?? go.AddComponent<WorkerDwarfAI>();

            worker.InitializeAsWorker(transform.position);

            Plugin.Log.LogInfo(
                $"[GreyDwarfTamer] Anão trabalhador #{index + 1} invocado ({prefabName}).");
        }
    }
}