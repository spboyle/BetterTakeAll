using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace BetterTakeAll
{
    [BepInPlugin(pluginGUID, pluginName, pluginVersion)]
    public class BetterTakeAllPlugin : BaseUnityPlugin
    {
        private const string pluginGUID = "spboyle7.BetterTakeAll";
        private const string pluginName = "Better Take All";
        private const string pluginVersion = "0.1.0";

        public static ManualLogSource logger = BepInEx.Logging.Logger.CreateLogSource(pluginName);

        public void Awake()
        {
            Harmony.CreateAndPatchAll(Assembly.GetExecutingAssembly());
        }

        [HarmonyPatch(typeof(Inventory), "MoveAll")]
        public static class MoveAll_Patch
        {
            // Replace only the first pass. Valheim owns retries, removal and change notifications.
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var code = new List<CodeInstruction>(instructions);
                var addAtPosition = AccessTools.Method(typeof(Inventory), "AddItem", new[]
                {
                    typeof(ItemDrop.ItemData), typeof(int), typeof(int), typeof(int), typeof(bool)
                });
                var calls = code.FindAll(instruction => addAtPosition != null && instruction.Calls(addAtPosition));
                if (calls.Count != 1)
                {
                    logger.LogWarning("Unexpected Inventory.MoveAll implementation. Leaving Take All unchanged.");
                    return code;
                }

                calls[0].opcode = OpCodes.Call;
                calls[0].operand = AccessTools.Method(typeof(MoveAll_Patch), "AddStackFirst");
                return code;
            }

            // Match the original call's stack, including the destination inventory.
            private static bool AddStackFirst(Inventory destination, ItemDrop.ItemData item,
                int amount, int x, int y, bool skipValidPositionCheck)
            {
                // The vector overload does not check bounds. Defer oversized chest slots to the retry pass.
                if (x < 0 || y < 0 || x >= destination.GetWidth() || y >= destination.GetHeight())
                    return false;

                return destination.AddItem(item, new Vector2i(x, y));
            }
        }
    }
}
