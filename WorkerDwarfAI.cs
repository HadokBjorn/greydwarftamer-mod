using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace GreyDwarfTamer
{
    /// <summary>
    /// Componente adicionado aos anões trabalhadores.
    /// Responsável apenas por:
    ///   1. Persistir dados no ZDO (é trabalhador, home, nome)
    ///   2. Restaurar estado após reload de chunk
    ///   3. Executar animação visual de caminhada até um alvo (roda em TODOS os clientes)
    ///
    /// A lógica de "o que coletar / onde depositar" fica no TotemPiece (host-only).
    /// O visual de caminhada é puramente local — não depende de ownership.
    /// </summary>
    public class WorkerDwarfAI : MonoBehaviour
    {
        // ── Chaves ZDO ────────────────────────────────────────────────────────
        internal static readonly int KEY_IS_WORKER = "gdtWorker".GetStableHashCode();
        internal static readonly int KEY_HOME_X = "gdtHomeX".GetStableHashCode();
        internal static readonly int KEY_HOME_Y = "gdtHomeY".GetStableHashCode();
        internal static readonly int KEY_HOME_Z = "gdtHomeZ".GetStableHashCode();
        internal static readonly int KEY_WORKER_NAME = "gdtWorkerName".GetStableHashCode();

        // ── Estado local (não sincronizado — apenas visual) ───────────────────
        private ZNetView _nview = null!;
        private bool _initialized = false;
        private bool _isWorker = false;
        private Vector3 _homePos;

        // Alvo de caminhada visual — definido pelo TotemPiece via SetWalkTarget()
        private Vector3 _walkTargetPos;
        private bool _isWalking = false;
        private const float WalkSpeed = 2.5f;
        private const float ArrivalDist = 1.2f;

        // ── Unity lifecycle ───────────────────────────────────────────────────

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
        }

        private void Start()
        {
            Invoke(nameof(DelayedStart), 2f);
        }

        private void DelayedStart()
        {
            if (_nview == null || !_nview.IsValid()) return;
            ReadWorkerState();
        }

        private void Update()
        {
            // Animação de caminhada visual — roda em todos os clientes independente de ownership
            if (!_isWalking) return;

            var pos = transform.position;
            float dist = Vector3.Distance(pos, _walkTargetPos);

            if (dist <= ArrivalDist)
            {
                _isWalking = false;
                SetAnimatorState("idle");
                return;
            }

            // Move localmente (visual only)
            var dir = (_walkTargetPos - pos).normalized;
            dir.y = 0f; // Mantém o vetor de movimento plano

            transform.position += dir * WalkSpeed * Time.deltaTime;

            if (dir != Vector3.zero)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation,
                                        Quaternion.LookRotation(dir), 10f * Time.deltaTime);
            }
            SetAnimatorState("walk");
        }

        // ── API pública chamada pelo TotemPiece ───────────────────────────────

        /// <summary>
        /// Faz o anão caminhar visualmente até a coordenada de destino.
        /// Chamado em todos os clientes via RPC broadcast do TotemPiece.
        /// </summary>
        public void SetWalkTarget(Vector3 targetPos)
        {
            _walkTargetPos = targetPos;
            _isWalking = true;
        }

        /// <summary>
        /// Para a caminhada e volta ao idle.
        /// </summary>
        public void StopWalking()
        {
            _isWalking = false;
            SetAnimatorState("idle");
        }

        // ── Inicialização e persistência ──────────────────────────────────────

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

                // Restaura nome após reload
                var savedName = zdo.GetString(KEY_WORKER_NAME);
                if (!string.IsNullOrEmpty(savedName))
                    ApplyName(savedName);

                ApplyWorkerBehavior();
            }
            _initialized = true;
        }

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

            _homePos = homePos;
            _isWorker = true;
            _initialized = true;

            var workerName = GetWorkerName(GetPrefabName(gameObject));
            zdo.Set(KEY_WORKER_NAME, workerName);
            ApplyName(workerName);
            ApplyWorkerBehavior();
        }

        private void ApplyWorkerBehavior()
        {
            var tameable = GetComponent<Tameable>();
            if (tameable != null)
            {
                Traverse.Create(tameable).Field("m_tamed").SetValue(true);
                Traverse.Create(tameable).Field("m_commandable").SetValue(false);
            }

            var character = GetComponent<Character>();
            if (character != null)
                Traverse.Create(character).Field("m_faction").SetValue(Character.Faction.Players);

            var monsterAI = GetComponent<MonsterAI>();
            if (monsterAI != null)
            {
                Traverse.Create(monsterAI).Field("m_attackPlayerObjects").SetValue(false);
                monsterAI.ResetPatrolPoint();
                Traverse.Create(monsterAI).Field("m_targetCreature").SetValue(null);
                Traverse.Create(monsterAI).Field("m_targetStatic").SetValue(null);
            }
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private void ApplyName(string name)
        {
            var character = GetComponent<Character>();
            if (character != null)
                Traverse.Create(character).Field("m_name").SetValue(name);
        }

        private void SetAnimatorState(string state)
        {
            var anim = GetComponentInChildren<Animator>();
            if (anim == null) return;
            // Greydwarfs usam parâmetro "Speed" para walk/idle
            anim.SetFloat("Speed", state == "walk" ? 1f : 0f);
        }

        private static string GetWorkerName(string prefabName)
        {
            switch (prefabName)
            {
                case "Greydwarf_Elite": return "Servo Guardião";
                case "Greydwarf_Shaman": return "Servo Xamã";
                default: return "Servo Anão";
            }
        }

        private static string GetPrefabName(GameObject go)
        {
            var n = go.name;
            var idx = n.IndexOf('(');
            return idx > 0 ? n.Substring(0, idx).TrimEnd() : n;
        }
    }
}