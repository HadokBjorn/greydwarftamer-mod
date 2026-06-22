using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace GreyDwarfTamer
{
    [HarmonyPatch]
    internal static class PieceRegistrar
    {
        internal static GameObject? TotemPrefab;

        private static readonly string[] GreydwarfVariants =
        {
            "Greydwarf",
            "Greydwarf_Elite",
            "Greydwarf_Shaman"
        };

        public static void RegisterTotem()
        {
            if (TotemPrefab != null)
                return;

            Plugin.Log.LogInfo("[GreyDwarfTamer] Registrando Totem...");

            var config = new PieceConfig
            {
                Name = "Totem dos Anões",
                Description = "Invoca anões cinzentos domesticados para coletar recursos da Floresta Negra.",
                PieceTable = "Hammer",
                Category = "Misc",
                Requirements = new[]
                {
                    new RequirementConfig { Item = "FineWood",  Amount = 10, Recover = true },
                    new RequirementConfig { Item = "TrollHide", Amount = 15, Recover = true },
                }
            };

            var customPiece = new CustomPiece("GreydwarfTotem", "piece_banner05", config);

            foreach (var renderer in customPiece.PiecePrefab.GetComponentsInChildren<Renderer>())
            {
                foreach (var mat in renderer.materials)
                {
                    if (mat.HasProperty("_Color"))
                        mat.color = new Color(0.2f, 0.6f, 0.2f, 1f);
                }
            }

            if (customPiece.PiecePrefab.GetComponent<TotemPiece>() == null)
                customPiece.PiecePrefab.AddComponent<TotemPiece>();

            PieceManager.Instance.AddPiece(customPiece);
            TotemPrefab = customPiece.PiecePrefab;

            Plugin.Log.LogInfo("[GreyDwarfTamer] Totem registrado com sucesso!");
        }

        [HarmonyPatch(typeof(ZNetScene), "Awake")]
        [HarmonyPostfix]
        private static void AddWorkerAI(ZNetScene __instance)
        {
            foreach (var variant in GreydwarfVariants)
            {
                var prefab = __instance.GetPrefab(variant);
                if (prefab == null) continue;

                if (prefab.GetComponent<WorkerDwarfAI>() == null)
                    prefab.AddComponent<WorkerDwarfAI>();
            }
        }

        // Modifica o tempo dos arbustos selvagens que encontrares pelo mundo
        [HarmonyPatch(typeof(Pickable), "Awake")]
        [HarmonyPostfix]
        private static void SpeedUpBerriesGrowth(Pickable __instance)
        {
            string name = __instance.gameObject.name.ToLowerInvariant();

            if (name.Contains("blueberry") || name.Contains("blueberries") ||
                name.Contains("raspberry") || name.Contains("raspberries"))
            {
                var traverse = Traverse.Create(__instance);

                var fieldMinuts = traverse.Field("m_respawnMinuts");
                if (fieldMinuts.FieldExists()) fieldMinuts.SetValue(20);

                var fieldMinutes = traverse.Field("m_respawnMinutes");
                if (fieldMinutes.FieldExists()) fieldMinutes.SetValue(20);
            }
        }
    }
}