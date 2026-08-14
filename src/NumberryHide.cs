// NumberryHide - companion plugin for the "Numberry" (stamina numbers) mod.
// When installed on a remote player's machine, any stamina/bonus number shown
// for a character that is NOT the local player is replaced with a funny text,
// and affliction numbers are hidden.
// Give this DLL to your friend; keep the original Numberry on your own machine
// so you can still see their real numbers.
// ASCII-only source (the funny text uses \\uXXXX escapes).
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;

namespace NumberryHide
{
    [BepInPlugin("com.peak.numberryhide", "NumberryHide", "1.0.0")]
    public class NumberryHidePlugin : BaseUnityPlugin
    {
        // "\u770B\u4EC0\u4E48\u770B\uFF0C\u8BA9\u4F60\u770B\u4E86\u5417\u4F60\u5C31\u770B"
        // = "看什么看，让你看了吗你就看"
        private static readonly string FUNNY =
            "\u770B\u4EC0\u4E48\u770B\uFF0C\u8BA9\u4F60\u770B\u4E86\u5417\u4F60\u5C31\u770B";

        private static bool remoteBar;
        private static ManualLogSource log;
        private static PropertyInfo observedProp;
        private static FieldInfo barTextsField;

        private void Awake()
        {
            log = Logger;
            observedProp = AccessTools.Property(typeof(Character), "observedCharacter");
            barTextsField = AccessTools.Field(typeof(Numberry.Plugin), "BarTexts");

            Harmony harmony = new Harmony("com.peak.numberryhide");

            MethodInfo updateAll = AccessTools.Method(typeof(Numberry.Plugin), "UpdateAllTexts");
            if (updateAll == null)
            {
                log.LogWarning("NumberryHide: Numberry.Plugin.UpdateAllTexts not found - mod may not be installed");
                return;
            }
            harmony.Patch(updateAll,
                new HarmonyMethod(typeof(NumberryHidePlugin).GetMethod("OnUpdateAllPrefix", BindingFlags.Static | BindingFlags.Public)),
                new HarmonyMethod(typeof(NumberryHidePlugin).GetMethod("OnUpdateAllPostfix", BindingFlags.Static | BindingFlags.Public)));

            MethodInfo updateText = AccessTools.Method(typeof(Numberry.Plugin), "UpdateText");
            if (updateText == null)
            {
                log.LogWarning("NumberryHide: Numberry.Plugin.UpdateText not found");
                return;
            }
            harmony.Patch(updateText,
                new HarmonyMethod(typeof(NumberryHidePlugin).GetMethod("OnUpdateTextPrefix", BindingFlags.Static | BindingFlags.Public)));

            log.LogInfo("NumberryHide loaded: remote stamina numbers replaced");
        }

        public static void OnUpdateAllPrefix(StaminaBar __instance)
        {
            remoteBar = false;
            Character observed = GetObserved();
            Character local = Character.localCharacter;
            if (observed == null || local == null) return;
            remoteBar = (observed != local);
        }

        public static void OnUpdateAllPostfix(StaminaBar __instance)
        {
            remoteBar = false;
        }

        public static bool OnUpdateTextPrefix(string key, float rawValue, bool showDecimal)
        {
            if (!remoteBar) return true;

            Dictionary<string, TextMeshProUGUI> texts = GetBarTexts();
            if (texts == null) return true;

            TextMeshProUGUI tmp;
            if (texts.TryGetValue(key, out tmp))
            {
                if (key.StartsWith("Stamina_") || key.StartsWith("BonusStamina_"))
                {
                    tmp.text = FUNNY;
                    tmp.gameObject.SetActive(true);
                    return false; // skip the original number render
                }
                if (key.StartsWith("Affliction_"))
                {
                    tmp.text = "";
                    tmp.gameObject.SetActive(false);
                    return false;
                }
            }
            return true;
        }

        private static Character GetObserved()
        {
            if (observedProp == null) return null;
            try
            {
                return observedProp.GetValue(null, null) as Character;
            }
            catch (Exception ex)
            {
                log.LogWarning("NumberryHide: observedCharacter read failed: " + ex.Message);
                return null;
            }
        }

        private static Dictionary<string, TextMeshProUGUI> GetBarTexts()
        {
            if (barTextsField == null) return null;
            try
            {
                return barTextsField.GetValue(null) as Dictionary<string, TextMeshProUGUI>;
            }
            catch (Exception ex)
            {
                log.LogWarning("NumberryHide: BarTexts read failed: " + ex.Message);
                return null;
            }
        }
    }
}
