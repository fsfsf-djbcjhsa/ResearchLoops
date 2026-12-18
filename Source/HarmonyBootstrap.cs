// Harmony 反射初始化。

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Verse;

namespace LocalMods.ResearchLoops
{
    internal static class HarmonyBootstrap
    {
        public static object Instance;
        public static bool Ready;

        public static bool TryInitialize()
        {
            try
            {
                Assembly harmonyAssembly = FindHarmonyAssembly();
                if (harmonyAssembly == null)
                {
                    Log.Error("[ResearchLoops] 0Harmony is not loaded and could not be located; Harmony patches are disabled.");
                    return false;
                }

                Type harmonyType = harmonyAssembly.GetType("HarmonyLib.Harmony", false);
                if (harmonyType == null)
                {
                    Log.Error("[ResearchLoops] 0Harmony at " + SafeLocation(harmonyAssembly) +
                              " does not expose HarmonyLib.Harmony; Harmony patches are disabled.");
                    return false;
                }

                object harmony = Activator.CreateInstance(harmonyType, ResearchLoopsIds.HarmonyId);
                MethodInfo patchAll = harmonyType.GetMethod(
                    "PatchAll",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    new[] { typeof(Assembly) },
                    null);
                if (patchAll == null)
                {
                    Log.Error("[ResearchLoops] HarmonyLib.Harmony has no PatchAll(Assembly); Harmony patches are disabled.");
                    return false;
                }

                patchAll.Invoke(harmony, new object[] { Assembly.GetExecutingAssembly() });
                Instance = harmony;
                Ready = true;
                Log.Message("[ResearchLoops] Harmony ready: " + harmonyAssembly.FullName + " @ " + SafeLocation(harmonyAssembly));
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("[ResearchLoops] Harmony initialization failed; patches are disabled but the mod will still load.\n" + ex);
                return false;
            }
        }

        private static Assembly FindHarmonyAssembly()
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetName().Name == "0Harmony") return assembly;
            }

            try
            {
                Assembly loaded = Assembly.Load("0Harmony");
                if (loaded != null) return loaded;
            }
            catch
            {
            }

            ModContentPack harmonyMod = LoadedModManager.RunningModsListForReading
                .FirstOrDefault(mod => mod.PackageId == "brrainz.harmony");
            if (harmonyMod == null) return null;

            if (harmonyMod.assemblies?.loadedAssemblies != null)
            {
                foreach (Assembly assembly in harmonyMod.assemblies.loadedAssemblies)
                {
                    if (assembly.GetName().Name == "0Harmony") return assembly;
                }
            }

            string path = Path.Combine(harmonyMod.RootDir, "1.7", "Assemblies", "0Harmony.dll");
            if (!File.Exists(path)) path = Path.Combine(harmonyMod.RootDir, "Assemblies", "0Harmony.dll");
            if (!File.Exists(path)) path = Path.Combine(harmonyMod.RootDir, "1.6", "Assemblies", "0Harmony.dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        }

        private static string SafeLocation(Assembly assembly)
        {
            try { return assembly.Location; }
            catch { return "<in-memory>"; }
        }
    }
}
