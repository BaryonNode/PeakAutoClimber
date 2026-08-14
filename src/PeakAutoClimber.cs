// PeakAutoClimber v3 - BepInEx 5 plugin for PEAK (Steam AppID 3527290)
// v3 adds:
//  - F11: aim at a friend, press to spawn a zombie that chases them; press again to destroy.
//  - F12: spawn a Panacea item into your hand (tries candidate prefab names, cycles on repeat).
//  - F10 short: clear negative statuses; F10 long-press (0.6s): spawn a rope gun.
//  - U / I / O: petrify / carry-and-drop / thorn your aimed friend (toggle).
// Hotkeys: F6 auto-climb, F9 stamina lock (fake sync), F7 dump, F8 interact.
// Compiled with C# 5 (csc.exe) - ASCII source only.
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PeakAutoClimber
{
    [BepInPlugin("com.peak.autoclimber", "PeakAutoClimber", "3.0.0")]
    public class AutoClimberPlugin : BaseUnityPlugin
    {
        // ---- shared state ----
        private static bool autoClimbEnabled;
        private static bool staminaLocked;
        private static int climbStamTier; // 0=off, 1=x0.7, 2=x0.5, 3=x0.3
        private static int speedTier;     // 0=x1, 1=x1.2, 2=x3, 3=x6
        private static bool jetpackFuelInfinite;
        private static bool forceMoveUp;
        private static bool forceInteract;
        private static bool forceJump;

        private static float fakeStam = 1f;
        private static float lastFakeUpdate;
        private static float lastF5Log;
        private static float jetpackForceBase;

        // zombie state
        private static MushroomZombie zombieInstance;
        private static Character zombieTarget;
        private static MethodInfo setCurrentTargetMethod;
        private static float zombieRetargetTimer;

        // F10 long-press state
        private static bool f10Down;
        private static float f10DownTime;

        private float interactTimer;
        private float wallTimer;

        private static ManualLogSource log;
        private static MethodInfo tryToStartWallClimbMethod;
        private static MethodInfo releaseWebsMethod;
        private static MethodInfo releaseFlyTrapMethod;
        private static MethodInfo unPassOutMethod;

        private void Awake()
        {
            log = Logger;
            Harmony harmony = new Harmony("com.peak.autoclimber");

            tryToStartWallClimbMethod = AccessTools.Method(typeof(CharacterClimbing), "TryToStartWallClimb");
            releaseWebsMethod = AccessTools.Method(typeof(CharacterAfflictions), "ReleaseFromWebs");
            releaseFlyTrapMethod = AccessTools.Method(typeof(CharacterAfflictions), "ReleaseFromFlyTrap");
            unPassOutMethod = AccessTools.Method(typeof(Character), "RPCA_UnPassOut");
            setCurrentTargetMethod = AccessTools.Method(typeof(MushroomZombie), "SetCurrentTarget");

            MethodInfo sample = AccessTools.Method(typeof(CharacterInput), "Sample");
            if (sample != null)
            {
                harmony.Patch(sample, null, new HarmonyMethod(
                    typeof(AutoClimberPlugin).GetMethod("OnSamplePostfix", BindingFlags.Static | BindingFlags.Public)));
            }

            MethodInfo useStam = AccessTools.Method(typeof(Character), "UseStamina");
            if (useStam != null)
            {
                harmony.Patch(useStam,
                    new HarmonyMethod(typeof(AutoClimberPlugin).GetMethod("OnUseStaminaPrefix", BindingFlags.Static | BindingFlags.Public)),
                    new HarmonyMethod(typeof(AutoClimberPlugin).GetMethod("OnUseStaminaPostfix", BindingFlags.Static | BindingFlags.Public)));
            }

            MethodInfo updFixed = AccessTools.Method(typeof(Character), "UpdateVariablesFixed");
            if (updFixed != null)
            {
                harmony.Patch(updFixed, null, new HarmonyMethod(
                    typeof(AutoClimberPlugin).GetMethod("OnUpdateVarsFixedPostfix", BindingFlags.Static | BindingFlags.Public)));
            }

            MethodInfo getData = AccessTools.Method(typeof(CharacterSyncer), "GetDataToWrite");
            if (getData != null)
            {
                harmony.Patch(getData, null, new HarmonyMethod(
                    typeof(AutoClimberPlugin).GetMethod("OnGetDataPostfix", BindingFlags.Static | BindingFlags.Public)));
            }

            MethodInfo tryJetpack = AccessTools.Method(typeof(CharacterMovement), "TryJetpack");
            if (tryJetpack != null)
            {
                harmony.Patch(tryJetpack, new HarmonyMethod(
                    typeof(AutoClimberPlugin).GetMethod("OnTryJetpackPrefix", BindingFlags.Static | BindingFlags.Public)));
            }

            // speed multiplier: walk force + jetpack rise force
            MethodInfo getMoveForce = AccessTools.Method(typeof(CharacterMovement), "GetMovementForce");
            if (getMoveForce != null)
            {
                harmony.Patch(getMoveForce, null, new HarmonyMethod(
                    typeof(AutoClimberPlugin).GetMethod("OnGetMovementForcePostfix", BindingFlags.Static | BindingFlags.Public)));
            }
            MethodInfo jetpackRpc = AccessTools.Method(typeof(CharacterMovement), "JetpackRPC");
            if (jetpackRpc != null)
            {
                harmony.Patch(jetpackRpc,
                    new HarmonyMethod(typeof(AutoClimberPlugin).GetMethod("OnJetpackRPCPrefix", BindingFlags.Static | BindingFlags.Public)),
                    new HarmonyMethod(typeof(AutoClimberPlugin).GetMethod("OnJetpackRPCPostfix", BindingFlags.Static | BindingFlags.Public)));
            }

            log.LogInfo("[PeakAutoClimber] v11 loaded. F4=effigy F5=stam-use(0.7/0.5/0.3) F6=climb F9=stamina F10=clear|long=hook F11=zombie F12=panacea F8=jetpack Y=speed(1.2/3/6) P=warpfungus U=petrify I=carry/launch O=thorns F7=dump");
        }

        // ================= Harmony patches =================

        public static void OnSamplePostfix(CharacterInput __instance)
        {
            if (forceInteract)
            {
                __instance.interactWasPressed = true;
                forceInteract = false;
            }
            if (forceJump)
            {
                __instance.jumpWasPressed = true;
                forceJump = false;
            }
            if (!autoClimbEnabled) return;
            if (forceMoveUp)
            {
                __instance.movementInput = new Vector2(0f, 1f);
            }
            Character c = Character.localCharacter;
            if (c != null && c.data != null)
            {
                c.data.sincePressClimb = 0f;
            }
        }

        // Stamina: F9 = lock (never drains). F5 = reduced drain for ALL
        // stamina-consuming actions, implemented as a POSTFIX REFUND (game consumes
        // normally, we give back the saved portion).
        public static bool OnUseStaminaPrefix(float usage, bool useBonusStamina, bool ignoreAscents, ref bool __result)
        {
            if (staminaLocked)
            {
                if (usage <= 0f)
                {
                    __result = false;
                    return false;
                }
                __result = true;
                return false;
            }
            return true; // run original
        }

        public static void OnUseStaminaPostfix(Character __instance, float usage, bool useBonusStamina, bool ignoreAscents, bool __result)
        {
            if (!__result) return;
            if (climbStamTier <= 0) return;
            if (usage <= 0f) return;
            if (!__instance.IsLocal) return;
            float factor = 0.7f;
            if (climbStamTier == 2) factor = 0.5f;
            if (climbStamTier == 3) factor = 0.3f;
            if (Time.time - lastF5Log > 5f)
            {
                lastF5Log = Time.time;
                log.LogInfo("[PeakAutoClimber] F5 diag: tier=" + climbStamTier
                    + " usage=" + usage.ToString("F4")
                    + " factor=" + factor.ToString("F2"));
            }
            float refund = usage * (1f - factor);
            if (refund <= 0f) return;
            CharacterData d = __instance.data;
            if (d == null) return;
            float cur = d.currentStamina + refund;
            if (cur > 1f) cur = 1f;
            d.currentStamina = cur;
        }

        // ===== speed multiplier (Y key): walk force + jetpack rise =====

        private static float WalkMult()
        {
            if (speedTier == 1) return 1.2f;
            if (speedTier == 2) return 3f;
            if (speedTier == 3) return 6f;
            return 1f;
        }

        private static float JetpackMult()
        {
            if (speedTier == 1) return 5f;
            if (speedTier == 2) return 10f;
            if (speedTier == 3) return 20f;
            return 1f;
        }

        public static void OnGetMovementForcePostfix(ref float __result)
        {
            if (speedTier > 0)
            {
                __result *= WalkMult();
            }
        }

        // Scale the jetpack thrust field while the RPC applies the impulse.
        public static void OnJetpackRPCPrefix(CharacterMovement __instance)
        {
            if (speedTier > 0)
            {
                jetpackForceBase = __instance.jetpackForce;
                __instance.jetpackForce = jetpackForceBase * JetpackMult();
            }
        }

        public static void OnJetpackRPCPostfix(CharacterMovement __instance)
        {
            if (speedTier > 0)
            {
                __instance.jetpackForce = jetpackForceBase;
            }
        }

        private static bool IsClimbingSomething()
        {
            Character c = Character.localCharacter;
            if (c == null || c.data == null) return false;
            return c.data.isClimbing || c.data.isRopeClimbing || c.data.isVineClimbing;
        }

        public static void OnUpdateVarsFixedPostfix(Character __instance)
        {
            if (!staminaLocked) return;
            CharacterData d = __instance.data;
            if (d == null) return;
            float cur = d.currentStamina;
            if (cur < 0f) d.currentStamina = 0f;
            else if (cur > 1f) d.currentStamina = 1f;
            // extra stamina (food bonus bar) legitimately stacks above 1 -
            // only guard against unbounded growth, keep stacking intact.
            if (d.extraStamina < 0f) d.extraStamina = 0f;
            else if (d.extraStamina > 5f) d.extraStamina = 5f;
        }

        public static void OnGetDataPostfix(ref CharacterSyncData __result)
        {
            if (!staminaLocked) return;
            __result.stammina = fakeStam;
            __result.extraStammina = 0f;
        }

        // Infinite jetpack fuel: refill the fuel data entry right before the
        // game checks/consumes it in TryJetpack.
        public static bool OnTryJetpackPrefix(ref bool __result)
        {
            if (!jetpackFuelInfinite) return true;
            Character c = Character.localCharacter;
            if (c == null) return true;
            try
            {
                Player p = c.player;
                if (p == null || p.backpackSlot == null) return true;
                ItemInstanceData data = p.backpackSlot.data;
                if (data == null) return true;
                FloatItemData fuel;
                if (data.TryGetDataEntry<FloatItemData>((DataEntryKey)10, out fuel))
                {
                    if (fuel.Value < 500f)
                    {
                        fuel.Value = 500f;
                    }
                }
            }
            catch (Exception ex)
            {
                log.LogWarning("[PeakAutoClimber] jetpack refill failed: " + ex.Message);
            }
            return true;
        }

        // ================= plugin loop =================

        private void Update()
        {
            HandleHotkeys();

            Character c = GetLocalCharacter();
            if (c == null)
            {
                forceMoveUp = false;
                return;
            }

            bool wantLock = staminaLocked || autoClimbEnabled;
            if (wantLock)
            {
                TickFakeStamina(c);
            }

            TickZombie();

            if (!autoClimbEnabled)
            {
                forceMoveUp = false;
                return;
            }

            TickAutoClimb(c);
        }

        private void TickFakeStamina(Character c)
        {
            CharacterData d = c.data;
            if (d == null) return;
            float dt = Time.deltaTime;
            lastFakeUpdate += dt;
            if (lastFakeUpdate < 0.05f) return;
            lastFakeUpdate = 0f;

            bool active = d.isSprinting || d.isClimbing || d.isRopeClimbing || d.isVineClimbing || d.isJumping || d.chargingJump;
            if (active)
            {
                fakeStam -= dt * 0.35f;
            }
            else
            {
                fakeStam += dt * 0.14f;
            }
            fakeStam = Mathf.Clamp01(fakeStam);
        }

        private void HandleHotkeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.f4Key.wasPressedThisFrame)
            {
                GiveScoutStatue();
            }
            if (kb.f5Key.wasPressedThisFrame)
            {
                climbStamTier = (climbStamTier + 1) % 4;
                string label = "OFF";
                if (climbStamTier == 1) label = "x0.7";
                if (climbStamTier == 2) label = "x0.5";
                if (climbStamTier == 3) label = "x0.3";
                log.LogInfo("[PeakAutoClimber] Stamina use reduction: " + label + " (all stamina actions)");
            }
            if (kb.yKey.wasPressedThisFrame)
            {
                speedTier = (speedTier + 1) % 4;
                string label = "x1";
                if (speedTier == 1) label = "x1.2";
                if (speedTier == 2) label = "x3";
                if (speedTier == 3) label = "x6";
                log.LogInfo("[PeakAutoClimber] Speed: walk " + label + ", jetpack x" + JetpackMult().ToString("F0"));
            }
            if (kb.pKey.wasPressedThisFrame)
            {
                GiveWarpFungus();
            }
            if (kb.f6Key.wasPressedThisFrame)
            {
                autoClimbEnabled = !autoClimbEnabled;
                log.LogInfo("[PeakAutoClimber] Auto climb: " + (autoClimbEnabled ? "ON" : "OFF"));
            }
            if (kb.f9Key.wasPressedThisFrame)
            {
                staminaLocked = !staminaLocked;
                log.LogInfo("[PeakAutoClimber] Stamina lock: " + (staminaLocked ? "ON" : "OFF"));
            }
            // F10: short = clear statuses, long = rope gun
            if (kb.f10Key.wasPressedThisFrame)
            {
                f10Down = true;
                f10DownTime = Time.time;
            }
            if (kb.f10Key.wasReleasedThisFrame && f10Down)
            {
                f10Down = false;
                if (Time.time - f10DownTime >= 0.6f)
                {
                    GiveRescueHook();
                }
                else
                {
                    ClearNegativeStatuses();
                }
            }
            if (kb.f11Key.wasPressedThisFrame)
            {
                ToggleZombie();
            }
            if (kb.f12Key.wasPressedThisFrame)
            {
                GivePanacea();
            }
            if (kb.uKey.wasPressedThisFrame)
            {
                TogglePetrifyFriend();
            }
            if (kb.iKey.wasPressedThisFrame)
            {
                ToggleCarryFriend();
            }
            if (kb.oKey.wasPressedThisFrame)
            {
                ToggleThornsFriend();
            }
            if (kb.f7Key.wasPressedThisFrame)
            {
                DumpState();
            }
            if (kb.f8Key.wasPressedThisFrame)
            {
                GiveJetpack();
            }
        }

        // ================= on-screen state HUD =================

        private void OnGUI()
        {
            string s = "";
            if (autoClimbEnabled) s += "AutoClimb ON\n";
            if (staminaLocked) s += "StaminaLock ON\n";
            if (climbStamTier > 0)
            {
                string f = "0.7";
                if (climbStamTier == 2) f = "0.5";
                if (climbStamTier == 3) f = "0.3";
                s += "StamUse x" + f + (staminaLocked ? " (locked)" : "") + "\n";
            }
            if (speedTier > 0)
            {
                string wl = "x1.2";
                if (speedTier == 2) wl = "x3";
                if (speedTier == 3) wl = "x6";
                s += "Speed " + wl + " (jet x" + JetpackMult().ToString("F0") + ")\n";
            }
            if (jetpackFuelInfinite) s += "Jetpack Fuel INF\n";
            if (zombieInstance != null)
            {
                s += "Zombie -> " + (zombieTarget != null ? zombieTarget.characterName : "?") + "\n";
            }
            if (s.Length == 0) return;

            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.fontSize = 14;
            style.fontStyle = FontStyle.Bold;
            style.normal.textColor = Color.white;

            GUIStyle box = new GUIStyle(GUI.skin.box);
            box.normal.background = MakeTex(2, 2, new Color(0f, 0f, 0f, 0.55f));

            GUILayout.BeginArea(new Rect(12f, 12f, 260f, 140f));
            GUILayout.BeginVertical(box);
            GUILayout.Label("PeakAutoClimber", style);
            GUILayout.Label(s.TrimEnd('\n'), style);
            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        private static Texture2D MakeTex(int w, int h, Color col)
        {
            Texture2D tex = new Texture2D(w, h);
            Color[] px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = col;
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        // ================= zombie (F11) =================

        private void ToggleZombie()
        {
            if (zombieInstance != null)
            {
                if (zombieInstance.gameObject != null)
                {
                    PhotonNetwork.Destroy(zombieInstance.gameObject);
                }
                zombieInstance = null;
                zombieTarget = null;
                log.LogInfo("[PeakAutoClimber] F11: zombie destroyed");
                return;
            }
            Character friend = GetAimedFriend();
            if (friend == null)
            {
                log.LogInfo("[PeakAutoClimber] F11: aim at a friend first");
                return;
            }
            Vector3 spawnPos = friend.Center + Vector3.up * 1.5f - friend.transform.forward * 3f;
            GameObject go = PhotonNetwork.Instantiate("MushroomZombie_Player", spawnPos, Quaternion.identity, 0, null);
            if (go == null)
            {
                log.LogWarning("[PeakAutoClimber] F11: zombie spawn failed");
                return;
            }
            zombieInstance = go.GetComponent<MushroomZombie>();
            zombieTarget = friend;
            // NOTE: do NOT call RPC_Arise here - it treats the passed character as the
            // zombie's source and executes FinishZombifying() on them (kills them!).
            // Forcing the chase state directly is enough to wake and steer the zombie.
            ForceZombieChase();
            log.LogInfo("[PeakAutoClimber] F11: zombie spawned, chasing " + friend.characterName);
        }

        private void ForceZombieChase()
        {
            if (zombieInstance == null || zombieTarget == null) return;
            try
            {
                if (setCurrentTargetMethod != null)
                {
                    setCurrentTargetMethod.Invoke(zombieInstance, new object[] { zombieTarget, 15f });
                }
                zombieInstance.currentState = MushroomZombie.State.Chasing;
            }
            catch (Exception ex)
            {
                log.LogWarning("[PeakAutoClimber] zombie force failed: " + ex.Message);
            }
        }

        private void TickZombie()
        {
            if (zombieInstance == null) return;
            if (zombieInstance.gameObject == null)
            {
                zombieInstance = null;
                zombieTarget = null;
                return;
            }
            if (zombieTarget == null || zombieTarget.gameObject == null)
            {
                PhotonNetwork.Destroy(zombieInstance.gameObject);
                zombieInstance = null;
                return;
            }
            zombieRetargetTimer += Time.deltaTime;
            if (zombieRetargetTimer >= 2f)
            {
                zombieRetargetTimer = 0f;
                ForceZombieChase();
            }
        }

        // ================= items (F12 / F10 long / F8) =================
        // Uses the game's own ItemDatabase debug spawner: spawns "0_Items/<name>"
        // at the camera aim point and picks it up into the hand.

        private void GiveJetpack()
        {
            Character me = GetLocalCharacter();
            if (me == null)
            {
                log.LogInfo("[PeakAutoClimber] F8: no local character");
                return;
            }
            ItemDatabase db = GetItemDatabase();
            if (db == null)
            {
                log.LogWarning("[PeakAutoClimber] F8: item database not found");
                return;
            }
            Item item = FindItemWithComponent<JetpackItem>(db);
            if (item == null) item = FindItemByName(db, "Jetpack");
            if (item == null)
            {
                log.LogWarning("[PeakAutoClimber] F8: jetpack item not found - dumping item names");
                DumpItemNames();
                return;
            }
            ItemDatabase.Add(item);
            jetpackFuelInfinite = true;
            log.LogInfo("[PeakAutoClimber] F8: jetpack spawned (" + item.name + "), infinite fuel ON");
        }

        private static ItemDatabase GetItemDatabase()
        {
            ItemDatabase[] dbs = Resources.FindObjectsOfTypeAll<ItemDatabase>();
            if (dbs == null || dbs.Length == 0) return null;
            return dbs[0];
        }

        private static Item FindItemByName(ItemDatabase db, string namePart)
        {
            if (db == null || db.itemLookup == null) return null;
            foreach (Item it in db.itemLookup.Values)
            {
                if (it == null) continue;
                if (it.name.IndexOf(namePart, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return it;
                }
            }
            return null;
        }

        private static Item FindItemWithComponent<T>(ItemDatabase db) where T : Component
        {
            if (db == null || db.itemLookup == null) return null;
            foreach (Item it in db.itemLookup.Values)
            {
                if (it == null) continue;
                if (it.GetComponent<T>() != null)
                {
                    return it;
                }
            }
            return null;
        }

        private void DumpItemNames()
        {
            ItemDatabase db = GetItemDatabase();
            if (db == null || db.itemLookup == null)
            {
                log.LogInfo("[PeakAutoClimber] no item database");
                return;
            }
            log.LogInfo("[PeakAutoClimber] === ITEMS (" + db.itemLookup.Count + ") ===");
            foreach (Item it in db.itemLookup.Values)
            {
                if (it != null)
                {
                    log.LogInfo("[PeakAutoClimber]   item: " + it.name);
                }
            }
        }

        private void GivePanacea()
        {
            Character me = GetLocalCharacter();
            if (me == null)
            {
                log.LogInfo("[PeakAutoClimber] F12: no local character");
                return;
            }
            ItemDatabase db = GetItemDatabase();
            if (db == null)
            {
                log.LogWarning("[PeakAutoClimber] F12: item database not found");
                return;
            }
            Item item = FindItemByName(db, "Panacea");
            if (item == null) item = FindItemByName(db, "Elixir");
            if (item == null) item = FindItemByName(db, "Cure");
            if (item == null)
            {
                log.LogWarning("[PeakAutoClimber] F12: Panacea item not found - dumping item names");
                DumpItemNames();
                return;
            }
            ItemDatabase.Add(item);
            log.LogInfo("[PeakAutoClimber] F12: spawned " + item.name);
        }

        private void GiveRescueHook()
        {
            Character me = GetLocalCharacter();
            if (me == null)
            {
                log.LogInfo("[PeakAutoClimber] hook: no local character");
                return;
            }
            ItemDatabase db = GetItemDatabase();
            if (db == null)
            {
                log.LogWarning("[PeakAutoClimber] hook: item database not found");
                return;
            }
            // The infinite-rescue-hook is a grappling-hook style mobility item.
            Item item = FindItemByName(db, "RescueHook_Infinite");
            if (item == null) item = FindItemByName(db, "RescueHook");
            if (item == null) item = FindItemWithComponent<RopeShooter>(db);
            if (item == null) item = FindItemByName(db, "Rope");
            if (item == null)
            {
                log.LogWarning("[PeakAutoClimber] hook: not found - dumping item names");
                DumpItemNames();
                return;
            }
            ItemDatabase.Add(item);
            log.LogInfo("[PeakAutoClimber] hook: spawned " + item.name);
        }

        private void GiveWarpFungus()
        {
            Character me = GetLocalCharacter();
            if (me == null)
            {
                log.LogInfo("[PeakAutoClimber] P: no local character");
                return;
            }
            ItemDatabase db = GetItemDatabase();
            if (db == null)
            {
                log.LogWarning("[PeakAutoClimber] P: item database not found");
                return;
            }
            Item item = FindItemByName(db, "WarpFungus");
            if (item == null) item = FindItemByName(db, "Fungus");
            if (item == null)
            {
                log.LogWarning("[PeakAutoClimber] P: WarpFungus not found - dumping item names");
                DumpItemNames();
                return;
            }
            ItemDatabase.Add(item);
            log.LogInfo("[PeakAutoClimber] P: spawned " + item.name);
        }

        private void GiveScoutStatue()
        {
            Character me = GetLocalCharacter();
            if (me == null)
            {
                log.LogInfo("[PeakAutoClimber] F4: no local character");
                return;
            }
            Vector3 spawnPos = me.Center + Vector3.up * 1f;
            Camera cam = null;
            try
            {
                if (MainCamera.instance != null) cam = MainCamera.instance.GetComponent<Camera>();
            }
            catch (Exception)
            {
                cam = null;
            }
            if (cam == null) cam = Camera.main;
            if (cam != null)
            {
                RaycastHit hit;
                if (Physics.Raycast(cam.transform.position, cam.transform.forward, out hit, 30f))
                {
                    spawnPos = hit.point + Vector3.up * 0.3f;
                }
            }

            // 1) Item database - the revive statue item is "ScoutEffigy".
            ItemDatabase db = GetItemDatabase();
            if (db != null)
            {
                Item item = FindItemByName(db, "ScoutEffigy");
                if (item == null) item = FindItemByName(db, "Effigy");
                if (item == null) item = FindItemByName(db, "ScoutStatue");
                if (item == null) item = FindItemByName(db, "Statue");
                if (item != null)
                {
                    ItemDatabase.Add(item);
                    log.LogInfo("[PeakAutoClimber] F4: spawned item " + item.name);
                    return;
                }
            }

            // 2) The statue is likely a level PROP (not an item) - clone a loaded prefab.
            try
            {
                Peak.ScoutStatue[] statues = Resources.FindObjectsOfTypeAll<Peak.ScoutStatue>();
                if (statues != null && statues.Length > 0)
                {
                    GameObject prefabGo = null;
                    for (int i = 0; i < statues.Length; i++)
                    {
                        if (statues[i] != null && statues[i].gameObject != null)
                        {
                            prefabGo = statues[i].gameObject;
                            break;
                        }
                    }
                    if (prefabGo != null)
                    {
                        GameObject clone = UnityEngine.Object.Instantiate(prefabGo, spawnPos, Quaternion.identity);
                        if (clone != null)
                        {
                            log.LogInfo("[PeakAutoClimber] F4: statue cloned at aim point");
                            return;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                log.LogWarning("[PeakAutoClimber] F4 statue clone failed: " + ex.Message);
            }

            log.LogWarning("[PeakAutoClimber] F4: ScoutStatue not found anywhere - dumping item names (press F7 for the list too)");
            DumpItemNames();
        }

        // ================= pranks (U / I / O) =================

        private Character GetAimedFriend()
        {
            // Use the game's own camera singleton TRANSFORM for the raycast -
            // the Camera component is NOT on MainCamera.instance's GameObject
            // (and the camera is not tagged MainCamera), so GetComponent<Camera>()
            // and Camera.main both fail here.
            Transform t = null;
            try
            {
                if (MainCamera.instance != null)
                {
                    t = MainCamera.instance.transform;
                }
            }
            catch (Exception)
            {
                t = null;
            }
            if (t == null && Camera.main != null)
            {
                t = Camera.main.transform;
            }
            if (t == null) return null;
            RaycastHit hit;
            if (Physics.Raycast(t.position, t.forward, out hit, 30f))
            {
                Character ch = hit.transform.GetComponentInParent<Character>();
                if (ch != null && !ch.IsLocal && ch.IsPlayerControlled)
                {
                    return ch;
                }
            }
            return null;
        }

        // Push a status array so it applies on the friend's machine.
        // The game's RPC_ApplyStatusesFromFloatArray requires the SENDER to be the
        // Master Client - so this only works when YOU host the room.
        private void PushStatusesMaster(Character friend, float[] statuses)
        {
            try
            {
                // apply on our local mirror first (instant visual feedback)
                CharacterAfflictions aff = friend.refs.afflictions;
                if (aff != null)
                {
                    aff.ApplyStatusesFromFloatArray(statuses);
                }
                friend.photonView.RPC("RPC_ApplyStatusesFromFloatArray", RpcTarget.All, statuses);
            }
            catch (Exception ex)
            {
                log.LogWarning("[PeakAutoClimber] status push failed: " + ex.Message);
            }
        }

        private void ApplyStatusArray(Character friend, int index, float value)
        {
            CharacterAfflictions aff = friend.refs.afflictions;
            if (aff == null || aff.currentStatuses == null) return;
            float[] arr = (float[])aff.currentStatuses.Clone();
            arr[index] = value;
            PushStatusesMaster(friend, arr);
        }

        private void TogglePetrifyFriend()
        {
            Character friend = GetAimedFriend();
            if (friend == null)
            {
                log.LogInfo("[PeakAutoClimber] U: aim at a friend first");
                return;
            }
            bool petrified = friend.data.petrifyAmount > 0;
            int amount = petrified ? 0 : 100;
            // RPC_SyncPetrify has no ownership/master guards - works in any lobby.
            friend.photonView.RPC("RPC_SyncPetrify", RpcTarget.All, amount);
            log.LogInfo("[PeakAutoClimber] U: " + (petrified ? "unpetrified" : "petrified") + " " + friend.characterName);
        }

        private void ToggleCarryFriend()
        {
            Character me = GetLocalCharacter();
            Character friend = GetAimedFriend();
            if (me == null || friend == null)
            {
                log.LogInfo("[PeakAutoClimber] I: aim at a friend first");
                return;
            }
            CharacterData fd = friend.data;
            bool downed = fd != null && (fd.fullyPassedOut || fd.dead);
            if (downed)
            {
                // Rescue carry (the game only allows carrying downed players)
                Character carried = me.data.carriedPlayer;
                if (carried != null && carried == friend)
                {
                    me.photonView.RPC("RPCA_Drop", RpcTarget.All, friend.photonView);
                    log.LogInfo("[PeakAutoClimber] I: dropped " + friend.characterName);
                }
                else
                {
                    me.photonView.RPC("RPCA_StartCarry", RpcTarget.All, friend.photonView);
                    log.LogInfo("[PeakAutoClimber] I: carrying " + friend.characterName);
                }
            }
            else
            {
                // Conscious friend: the carry system rejects live players, so launch
                // them into the sky instead (WarpPlayerRPC has no guards).
                LaunchFriend(friend);
            }
        }

        private void LaunchFriend(Character friend)
        {
            Vector3 target = friend.Center + Vector3.up * 10f;
            Camera cam = null;
            try
            {
                if (MainCamera.instance != null) cam = MainCamera.instance.GetComponent<Camera>();
            }
            catch (Exception)
            {
                cam = null;
            }
            if (cam == null) cam = Camera.main;
            if (cam != null)
            {
                RaycastHit hit;
                if (Physics.Raycast(cam.transform.position, cam.transform.forward, out hit, 30f))
                {
                    target = hit.point + Vector3.up * 4f;
                }
            }
            friend.photonView.RPC("WarpPlayerRPC", RpcTarget.All, target, true);
            log.LogInfo("[PeakAutoClimber] I: launched " + friend.characterName + " to " + target.ToString("F1"));
        }

        private void ToggleThornsFriend()
        {
            Character friend = GetAimedFriend();
            if (friend == null || friend.refs == null || friend.refs.afflictions == null)
            {
                log.LogInfo("[PeakAutoClimber] O: aim at a friend first");
                return;
            }
            CharacterAfflictions aff = friend.refs.afflictions;
            bool has = aff.physicalThorns != null && aff.physicalThorns.Count > 0;
            if (has)
            {
                ApplyStatusArray(friend, 9, 0f);
                ApplyStatusArray(friend, 11, 0f);
                log.LogInfo("[PeakAutoClimber] O: thorns removed from " + friend.characterName);
            }
            else
            {
                float[] arr = (float[])aff.currentStatuses.Clone();
                arr[9] = 0.6f;  // Thorns
                arr[11] = 0.8f; // Web
                PushStatusesMaster(friend, arr);
                log.LogInfo("[PeakAutoClimber] O: thorned " + friend.characterName + " (status push needs YOU as host)");
            }
        }

        // ================= F10: clear negative statuses =================

        private void ClearNegativeStatuses()
        {
            Character c = GetLocalCharacter();
            if (c == null)
            {
                log.LogInfo("[PeakAutoClimber] F10: no local character");
                return;
            }
            CharacterData d = c.data;
            Character.CharacterRefs refs = c.refs;
            if (d == null || refs == null)
            {
                log.LogInfo("[PeakAutoClimber] F10: no data/refs");
                return;
            }

            try
            {
                CharacterAfflictions aff = refs.afflictions;
                if (aff != null)
                {
                    // Clear all statuses EXCEPT Curse (5) and Weight (7) - a missing
                    // curse or a changed weight would be obvious to friends.
                    // Petrify (index 13) IS cleared - explicit requirement.
                    for (int i = 0; i < 15; i++)
                    {
                        if (i == 5 || i == 7) continue; // Curse, Weight - keep them
                        aff.SetStatus((CharacterAfflictions.STATUSTYPE)i, 0f, true);
                    }
                    // Remove affliction objects, but keep curse-related ones and
                    // invincibility ones (AfflictionType 14 = invincibility, 16 = milk).
                    List<Peak.Afflictions.Affliction> list = new List<Peak.Afflictions.Affliction>(aff.afflictionList);
                    for (int i = 0; i < list.Count; i++)
                    {
                        Peak.Afflictions.Affliction a = list[i];
                        try
                        {
                            Peak.Afflictions.Affliction.AfflictionType at = a.GetAfflictionType();
                            if (at == (Peak.Afflictions.Affliction.AfflictionType)14
                                || at == (Peak.Afflictions.Affliction.AfflictionType)16)
                            {
                                continue; // invincibility - keep it
                            }
                        }
                        catch (Exception)
                        {
                        }
                        if (a is Peak.Afflictions.Affliction_AdjustStatus
                            && ((Peak.Afflictions.Affliction_AdjustStatus)a).statusType == CharacterAfflictions.STATUSTYPE.Curse)
                        {
                            continue; // curse - keep it
                        }
                        aff.RemoveAffliction(a, false, true);
                    }
                    try
                    {
                        if (releaseWebsMethod != null) releaseWebsMethod.Invoke(aff, null);
                        if (releaseFlyTrapMethod != null) releaseFlyTrapMethod.Invoke(aff, null);
                    }
                    catch (Exception ex)
                    {
                        log.LogWarning("[PeakAutoClimber] web release failed: " + ex.Message);
                    }
                    int guard = 0;
                    while (aff.physicalThorns.Count > 0 && guard < 20)
                    {
                        aff.RemoveThornRPC(0, true);
                        guard++;
                    }
                }
                d.SetPetrify(0);
                d.currentStamina = 1f;
                // extraStamina (food bonus bar) intentionally NOT touched.
                if (d.fullyPassedOut && unPassOutMethod != null)
                {
                    try
                    {
                        unPassOutMethod.Invoke(c, null);
                    }
                    catch (Exception ex)
                    {
                        log.LogWarning("[PeakAutoClimber] UnPassOut failed: " + ex.Message);
                    }
                }
                log.LogInfo("[PeakAutoClimber] F10: statuses cleared");
            }
            catch (Exception ex)
            {
                log.LogWarning("[PeakAutoClimber] F10 error: " + ex.Message);
            }
        }

        // ================= auto climb =================

        private static Character GetLocalCharacter()
        {
            Character c = Character.localCharacter;
            if (c == null) return null;
            if (!c.IsLocal) return null;
            return c;
        }

        private void TickAutoClimb(Character c)
        {
            CharacterData data = c.data;
            Character.CharacterRefs refs = c.refs;
            if (data == null || refs == null) return;

            forceMoveUp = false;

            if (data.isClimbing)
            {
                forceMoveUp = true;
                return;
            }
            if (data.isRopeClimbing)
            {
                if (data.ropePercent >= 0.97f) forceJump = true;
                else forceMoveUp = true;
                return;
            }
            if (data.isVineClimbing)
            {
                if (data.vinePercent >= 0.97f) forceJump = true;
                else forceMoveUp = true;
                return;
            }

            interactTimer += Time.deltaTime;
            wallTimer += Time.deltaTime;

            Vector3 center = c.Center;
            Vector3 look = data.lookDirection_Flat;
            look.y = 0f;
            if (look.sqrMagnitude < 0.0001f)
            {
                look = c.transform.forward;
            }
            look.Normalize();

            Rope rope = FindNearest<Rope>(center, 3.5f, look);
            if (rope != null && rope.isClimbable)
            {
                TryInteract();
                forceMoveUp = true;
                return;
            }

            JungleVine vine = FindNearest<JungleVine>(center, 3.5f, look);
            if (vine != null)
            {
                TryInteract();
                forceMoveUp = true;
                return;
            }

            ClimbHandle handle = FindNearest<ClimbHandle>(center, 3.5f, look);
            if (handle != null)
            {
                TryInteract();
                forceMoveUp = true;
                return;
            }

            if (wallTimer > 0.3f)
            {
                wallTimer = 0f;
                CharacterClimbing climbing = refs.climbing;
                if (climbing != null && tryToStartWallClimbMethod != null && climbing.CanClimb())
                {
                    try
                    {
                        tryToStartWallClimbMethod.Invoke(climbing, new object[] { true, look, true, 2.5f });
                    }
                    catch (Exception ex)
                    {
                        log.LogWarning("[PeakAutoClimber] TryToStartWallClimb failed: " + ex.Message);
                    }
                }
            }

            RaycastHit hit;
            if (Physics.Raycast(center, look, out hit, 3f))
            {
                forceMoveUp = true;
            }
        }

        private void TryInteract()
        {
            if (interactTimer > 0.45f)
            {
                interactTimer = 0f;
                forceInteract = true;
            }
        }

        private static T FindNearest<T>(Vector3 center, float radius, Vector3 lookDir) where T : Component
        {
            T best = null;
            float bestScore = float.MaxValue;
            Collider[] cols = Physics.OverlapSphere(center, radius);
            if (cols == null) return null;
            for (int i = 0; i < cols.Length; i++)
            {
                T comp = cols[i].GetComponentInParent<T>();
                if (comp == null) continue;
                Vector3 delta = comp.transform.position - center;
                float dist = delta.magnitude;
                if (dist > radius) continue;
                Vector3 dir = delta / dist;
                float dot = Vector3.Dot(dir, lookDir);
                if (dot < 0.15f) continue;
                float score = dist - dot * 2f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = comp;
                }
            }
            return best;
        }

        private void DumpState()
        {
            Character c = GetLocalCharacter();
            if (c == null)
            {
                log.LogInfo("[PeakAutoClimber] no local character");
                return;
            }
            CharacterData d = c.data;
            if (d == null)
            {
                log.LogInfo("[PeakAutoClimber] no character data");
                return;
            }
            log.LogInfo("[PeakAutoClimber] === STATE ===");
            log.LogInfo("[PeakAutoClimber] pos=" + c.Center.ToString("F2")
                + " climb=" + d.isClimbing
                + " rope=" + d.isRopeClimbing
                + " vine=" + d.isVineClimbing);
            log.LogInfo("[PeakAutoClimber] stam=" + d.currentStamina.ToString("F3")
                + " extra=" + d.extraStamina.ToString("F3")
                + " fakeStam=" + fakeStam.ToString("F3")
                + " locked=" + staminaLocked
                + " climbStamTier=" + climbStamTier);
            log.LogInfo("[PeakAutoClimber] zombieActive=" + (zombieInstance != null)
                + " zombieTarget=" + (zombieTarget != null ? zombieTarget.characterName : "-"));
            Item item = d.currentItem;
            if (item != null)
            {
                log.LogInfo("[PeakAutoClimber] heldItem=" + item.gameObject.name);
            }
            DumpItemNames();
            CharacterInput input = c.input;
            CharacterClimbing climbing = (c.refs != null) ? c.refs.climbing : null;
            if (input != null)
            {
                log.LogInfo("[PeakAutoClimber] movementInput=" + input.movementInput.ToString("F2"));
            }
            if (climbing != null)
            {
                log.LogInfo("[PeakAutoClimber] playerSlide=" + climbing.playerSlide.ToString("F2"));
            }
        }
    }
}
