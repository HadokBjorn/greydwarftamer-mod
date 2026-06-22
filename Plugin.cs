using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Jotunn.Managers;

namespace GreyDwarfTamer
{
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGUID = "com.modder.greyDwarfTamer";
        public const string PluginName = "GreyDwarfTamer";
        public const string PluginVersion = "2.0.0";

        internal static ManualLogSource Log = null!;

        public static ConfigEntry<int> DwarfsPerTotem = null!;
        public static ConfigEntry<float> CollectionInterval = null!;
        public static ConfigEntry<float> BerrySearchRadius = null!;
        public static ConfigEntry<float> ChestSearchRadius = null!;

        private readonly Harmony harmony = new Harmony(PluginGUID);

        private void Awake()
        {
            Log = Logger;

            DwarfsPerTotem = Config.Bind(
                "Totem",
                "DwarfsPerTotem",
                5,
                "Número de anões por totem");

            // ATUALIZADO: Intervalo de 3 minutos (180 segundos)
            CollectionInterval = Config.Bind(
                "Collection",
                "CollectionInterval",
                180f,
                "Intervalo entre coletas (em segundos)");

            BerrySearchRadius = Config.Bind(
                "Collection",
                "BerrySearchRadius",
                60f,
                "Raio de busca de frutas e drops");

            ChestSearchRadius = Config.Bind(
                "Collection",
                "ChestSearchRadius",
                80f,
                "Raio de busca de baús");

            harmony.PatchAll();

            PrefabManager.OnVanillaPrefabsAvailable += PieceRegistrar.RegisterTotem;

            Log.LogInfo($"{PluginName} carregado com foco em recursos da floresta!");
        }

        private void OnDestroy()
        {
            harmony.UnpatchSelf();
        }
    }
}