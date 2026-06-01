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
                Description = "Invoca anões cinzentos domesticados para coletar recursos.",
                PieceTable = "Hammer",
                Category = "Misc",
                Requirements = new[]
                {
                    new RequirementConfig { Item = "Wood",       Amount = 1, Recover = true },
                    new RequirementConfig { Item = "TrollHide",  Amount = 2, Recover = true },
                }
            };

            var customPiece = new CustomPiece("GreydwarfTotem", "piece_banner05", config);

            // Tinge de verde para diferenciar visualmente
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
    }
}