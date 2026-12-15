using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Engine.Impl.Services;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Pathologic2ExtraPollen
{
    // The glowing motes above steppe herbs are a particle system called "Pollen" inside every herb model
    // (BrownTwyre, BloodTwyre, BlackTwyre, Swevery, WhiteWhip, Ashen_Swish; street and indoor variants).
    // HerbWind on the herb root drives it: within 25 m of the player it picks a random wind every 3 s and sets
    // emission.rateOverTime = Lerp(-1, 5, |wind|) particles per second in HerbWind.UpdateParticles, every frame.
    // The mod multiplies that rate in a postfix, so the next frame without the mod is vanilla again.
    //
    // The same "Pollen" effect is also used without HerbWind (constant 10 particles per second): above the save-point
    // grandfather clocks, in the earth-healing prototype and on the Ravenstone ambush trigger. Those are scaled only
    // with AlsoOtherPollen, on scene load.
    //
    // Distances: three vanilla limits keep the motes near the player.
    //  - HerbWind emits only within maxPlayerDistance = 25 m (serialized, the same in all 12 herb models).
    //    A prefix on HerbWind.Update sets it to PollenDistance.
    //  - Steppe herbs exist only within 30 m: SteppeHerbContainer.Update (const spawnRadius = 30, inlined as ldc.r4 30)
    //    spawns a herb entity when the player comes closer and disposes it further away. A transpiler replaces both
    //    30s with HerbDistance, raised to PollenDistance when smaller (no herb, no pollen).
    //    In-town herbs come from the street crowds and are not affected.
    //  - Pollen is on layer 31 (TriggerInteract), which the camera culls at 150 m (CameraCullDistances default).
    //    Beyond 150 m the mod moves it to layer 20 (Key Building, culled at 2000 m) instead of touching the camera,
    //    so it does not fight World Tuner. Pollen has no colliders, so the layer only matters for rendering.
    [BepInPlugin(Guid, Name, Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "pathologic2.extrapollen";
        public const string Name = "Pathologic 2 Extra Pollen";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<float> Multiplier;
        internal static ConfigEntry<bool> AlsoOtherPollen;
        internal static ConfigEntry<float> PollenDistance;
        internal static ConfigEntry<float> HerbDistance;
        internal static ConfigEntry<KeyboardShortcut> ToggleKey;
        internal static ConfigEntry<bool> ShowMessages;

        private static string osdText;
        private static float osdUntil;
        private static GUIStyle osdStyle;

        // Pollen systems without HerbWind -> their original emission rate.
        private static readonly Dictionary<ParticleSystem, float> otherPollen = new Dictionary<ParticleSystem, float>();

        internal static float HerbFactor => Enabled.Value ? Multiplier.Value : 1f;
        private const float VanillaEmitDistance = 25f;
        private const float VanillaSpawnRadius = 30f;
        private const float VanillaLayerCull = 150f;
        private const int PollenLayer = 31;
        private const int FarLayer = 20; // Key Building, culled at 2000 m

        private static float EmitDistance => Enabled.Value ? Math.Max(VanillaEmitDistance, PollenDistance.Value) : VanillaEmitDistance;

        // Herbs must exist wherever they are supposed to give off pollen, so the spawn radius is never below PollenDistance.
        public static float SpawnRadius() => Enabled.Value
            ? Math.Max(VanillaSpawnRadius, Math.Max(HerbDistance.Value, PollenDistance.Value))
            : VanillaSpawnRadius;
        private static float OtherFactor => Enabled.Value && AlsoOtherPollen.Value ? Multiplier.Value : 1f;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true, "true: more glowing motes above herbs. false: vanilla.");
            Multiplier = Config.Bind("General", "Multiplier", 10f,
                new ConfigDescription("How many times more particles herbs emit (vanilla: 0-5 per second, depending on the wind). High values (hundreds) cost CPU: each herb within 25 m keeps up to rate x 3 s particles alive.",
                    new AcceptableValueRange<float>(0f, 1000f)));
            AlsoOtherPollen = Config.Bind("General", "AlsoOtherPollen", false,
                "Also multiply the same effect where it is not a herb: above the save-point grandfather clocks, " +
                "in the earth-healing prototype and on the Ravenstone ambush trigger. Applied when a scene loads and when toggling.");
            PollenDistance = Config.Bind("General", "PollenDistance", 150f,
                new ConfigDescription("Herbs give off motes this far from the player, in metres (vanilla: 25). Beyond 150 m the motes " +
                    "are drawn on another layer so the camera does not cull them. Steppe herbs are spawned at least this far " +
                    "(see HerbDistance).",
                    new AcceptableValueRange<float>(25f, 1000f)));
            HerbDistance = Config.Bind("General", "HerbDistance", 150f,
                new ConfigDescription("Steppe herbs are spawned this far from the player, in metres (vanilla: 30). If it is smaller " +
                    "than PollenDistance, PollenDistance is used. A 150 m radius holds up to ~85 herbs, 200 m up to ~120, instead of ~20. " +
                    "Herbs in town come with the street crowds and are not affected.",
                    new AcceptableValueRange<float>(30f, 1000f)));
            ToggleKey = Config.Bind("General", "ToggleKey", new KeyboardShortcut(KeyCode.KeypadMultiply),
                "Key to toggle the mod in game. Modifiers are supported, e.g. KeypadMultiply + LeftControl.");
            ShowMessages = Config.Bind("General", "ShowMessages", true, "Show an on-screen message when toggling.");

            var harmony = new Harmony(Guid);
            var updateParticles = AccessTools.Method(typeof(HerbWind), "UpdateParticles");
            var herbWindUpdate = AccessTools.Method(typeof(HerbWind), "Update");
            if (updateParticles == null || herbWindUpdate == null)
            {
                Log.LogError("HerbWind.UpdateParticles/Update not found (game update?), mod disabled.");
                enabled = false;
                return;
            }
            try
            {
                harmony.Patch(updateParticles, postfix: new HarmonyMethod(typeof(Plugin), nameof(UpdateParticlesPostfix)));
                harmony.Patch(herbWindUpdate, prefix: new HarmonyMethod(typeof(Plugin), nameof(HerbWindUpdatePrefix)));
            }
            catch (Exception e)
            {
                Log.LogError("Failed to patch HerbWind, mod disabled: " + e);
                harmony.UnpatchSelf();
                enabled = false;
                return;
            }
            try
            {
                var containerUpdate = AccessTools.Method(typeof(SteppeHerbContainer), "Update", new[] { typeof(Vector3) });
                harmony.Patch(containerUpdate, transpiler: new HarmonyMethod(typeof(Plugin), nameof(SpawnRadiusTranspiler)));
            }
            catch (Exception e)
            {
                Log.LogError("Failed to patch SteppeHerbContainer.Update, steppe herbs keep the 30 m spawn radius: " + e);
            }

            SceneManager.sceneLoaded += OnSceneLoaded;
            Enabled.SettingChanged += (s, a) => ApplyOtherPollen();
            Multiplier.SettingChanged += (s, a) => ApplyOtherPollen();
            AlsoOtherPollen.SettingChanged += (s, a) => ApplyOtherPollen();
            Log.LogInfo($"{Name} {Version}: Enabled={Enabled.Value}, Multiplier={Multiplier.Value}, " +
                        $"AlsoOtherPollen={AlsoOtherPollen.Value}, PollenDistance={PollenDistance.Value}, HerbDistance={HerbDistance.Value} (spawn radius {SpawnRadius()}), ToggleKey={ToggleKey.Value}");
        }

        private static void HerbWindUpdatePrefix(ref float ___maxPlayerDistance, ParticleSystem ___particles)
        {
            float distance = EmitDistance;
            ___maxPlayerDistance = distance;
            if (___particles != null)
            {
                GameObject go = ___particles.gameObject;
                int layer = distance > VanillaLayerCull ? FarLayer : PollenLayer;
                if (go.layer != layer)
                {
                    go.layer = layer;
                }
            }
        }

        private static IEnumerable<CodeInstruction> SpawnRadiusTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo getter = AccessTools.Method(typeof(Plugin), nameof(SpawnRadius));
            int replaced = 0;
            foreach (CodeInstruction ins in instructions)
            {
                if (ins.opcode == OpCodes.Ldc_R4 && ins.operand is float f && f == VanillaSpawnRadius)
                {
                    replaced++;
                    yield return new CodeInstruction(OpCodes.Call, getter).MoveLabelsFrom(ins);
                }
                else
                {
                    yield return ins;
                }
            }
            if (replaced != 2)
            {
                Log.LogWarning($"SteppeHerbContainer.Update: expected 2 spawn radius constants, replaced {replaced}.");
            }
        }

        private static void UpdateParticlesPostfix(ParticleSystem ___particles)
        {
            if (___particles == null)
            {
                return;
            }
            float factor = HerbFactor;
            if (factor == 1f)
            {
                return;
            }
            ParticleSystem.EmissionModule emission = ___particles.emission;
            float rate = emission.rateOverTimeMultiplier * factor;
            emission.rateOverTimeMultiplier = rate;
            EnsureCapacity(___particles, rate);
        }

        // Vanilla limit is 1000 particles; with lifetime 3 s it is only reached at ~330 particles per second.
        private static void EnsureCapacity(ParticleSystem ps, float rate)
        {
            ParticleSystem.MainModule main = ps.main;
            int needed = Mathf.CeilToInt(rate * main.startLifetimeMultiplier * 1.25f);
            if (needed > main.maxParticles)
            {
                main.maxParticles = needed;
            }
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try
            {
                bool found = false;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        if (!ps.name.StartsWith("Pollen", StringComparison.Ordinal) || otherPollen.ContainsKey(ps)
                            || ps.GetComponentInParent<HerbWind>(true) != null)
                        {
                            continue;
                        }
                        otherPollen[ps] = ps.emission.rateOverTimeMultiplier;
                        found = true;
                    }
                }
                if (found)
                {
                    ApplyOtherPollen();
                }
            }
            catch (Exception e)
            {
                Log.LogWarning($"Scene {scene.name}: {e.Message}");
            }
        }

        private static void ApplyOtherPollen()
        {
            float factor = OtherFactor;
            var dead = new List<ParticleSystem>();
            foreach (KeyValuePair<ParticleSystem, float> pair in otherPollen)
            {
                if (pair.Key == null)
                {
                    dead.Add(pair.Key);
                    continue;
                }
                ParticleSystem.EmissionModule emission = pair.Key.emission;
                float rate = pair.Value * factor;
                emission.rateOverTimeMultiplier = rate;
                EnsureCapacity(pair.Key, rate);
            }
            foreach (ParticleSystem ps in dead)
            {
                otherPollen.Remove(ps);
            }
        }

        private void Update()
        {
            if (IsPressed(ToggleKey.Value))
            {
                Enabled.Value = !Enabled.Value; // SettingChanged reapplies the non-herb pollen
                string text = Enabled.Value ? $"Extra pollen: x{Multiplier.Value:0.##}, pollen {EmitDistance:0} m, herbs {SpawnRadius():0} m" : "Extra pollen: vanilla";
                Log.LogInfo(text);
                ShowMessage(text);
            }
        }

        // BepInEx's KeyboardShortcut.IsDown() does not fire while any unrelated key is held (WASD, Shift while running).
        private static bool IsPressed(KeyboardShortcut shortcut)
        {
            if (shortcut.MainKey == KeyCode.None || !Input.GetKeyDown(shortcut.MainKey))
            {
                return false;
            }
            foreach (KeyCode modifier in shortcut.Modifiers)
            {
                if (!Input.GetKey(modifier))
                {
                    return false;
                }
            }
            return true;
        }

        private void OnGUI()
        {
            if (osdText == null || Time.unscaledTime > osdUntil || !ShowMessages.Value)
            {
                return;
            }
            GUI.depth = -1000;
            if (osdStyle == null)
            {
                osdStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
            }
            var rect = new Rect(24, 64, 900, 40);
            var shadow = new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height);
            osdStyle.normal.textColor = Color.black;
            GUI.Label(shadow, osdText, osdStyle);
            osdStyle.normal.textColor = Color.white;
            GUI.Label(rect, osdText, osdStyle);
        }

        private static void ShowMessage(string text)
        {
            osdText = text;
            osdUntil = Time.unscaledTime + 2.5f;
        }
    }
}
