// 灰风研究门槛桥接。

using System;
using System.Collections.Generic;
using System.Reflection;
using RimWorld;
using Verse;

namespace LocalMods.ResearchLoops
{
    internal static class GrayWindBridge
    {
        private static readonly string[] PackageIds =
        {
            "liaoqingshan.graywind",
            "liaoqingshan.graywindcolonist",
        };

        private const string UnlockTypeName = "GrayWindColonist.GameComponent_GrayWindColonist";
        private const string UnlockPropertyName = "ResearchUnlocked";
        private const string ContractVersionField = "Version";

        private static bool presenceResolved;
        private static bool present;
        private static Func<bool> unlockReader;
        private static bool reportedUnreadable;
        private static bool contractChecked;

        public static bool Present
        {
            get
            {
                if (presenceResolved) return present;

                List<ModContentPack> mods = LoadedModManager.RunningModsListForReading;
                if (mods == null || mods.Count == 0) return false;

                for (int i = 0; i < mods.Count && !present; i++)
                {
                    ModContentPack pack = mods[i];
                    if (pack == null) continue;
                    for (int j = 0; j < PackageIds.Length; j++)
                    {
                        if (IdMatches(pack.PackageId, PackageIds[j]))
                        {
                            present = true;
                            break;
                        }
                    }
                }

                presenceResolved = true;
                return present;
            }
        }

        public static bool Unlocked
        {
            get
            {
                Func<bool> reader = ResolveReader();
                if (reader == null) return false;
                try
                {
                    return reader();
                }
                catch (Exception ex)
                {
                    if (!reportedUnreadable)
                    {
                        reportedUnreadable = true;
                        Log.Error("[ResearchLoops] reading 灰风's " + UnlockTypeName + "." +
                                  UnlockPropertyName + " threw; the loop page stays locked. " + ex);
                    }
                    return false;
                }
            }
        }

        private static bool IdMatches(string packageId, string wanted)
        {
            if (string.IsNullOrEmpty(packageId)) return false;
            if (string.Equals(packageId, wanted, StringComparison.OrdinalIgnoreCase)) return true;
            return string.Equals(packageId, wanted + "_steam", StringComparison.OrdinalIgnoreCase);
        }

        private static Func<bool> ResolveReader()
        {
            if (unlockReader != null) return unlockReader;

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type type = assemblies[i].GetType(UnlockTypeName, false);
                if (type == null) continue;

                PropertyInfo property = type.GetProperty(UnlockPropertyName,
                    BindingFlags.Public | BindingFlags.Static);
                if (property == null || property.PropertyType != typeof(bool)) continue;

                MethodInfo getter = property.GetGetMethod();
                if (getter == null) continue;

                unlockReader = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), getter);
                CheckContractVersion();
                return unlockReader;
            }

            if (!reportedUnreadable)
            {
                reportedUnreadable = true;
                Log.Error("[ResearchLoops] 灰风 is enabled but " + UnlockTypeName + "." +
                          UnlockPropertyName + " (public static bool) was not found in any loaded assembly. " +
                          "The loop page stays locked until 灰风 exposes it again.");
            }
            return null;
        }

        private static void CheckContractVersion()
        {
            if (contractChecked) return;
            contractChecked = true;
            try
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    Type type = assemblies[i].GetType(BridgeContract.HostTypeName, false);
                    if (type == null) continue;

                    FieldInfo field = type.GetField(ContractVersionField,
                        BindingFlags.Public | BindingFlags.Static);
                    if (field == null) return;

                    object raw = field.GetRawConstantValue();
                    int host = raw is int ? (int)raw : -1;
                    if (host != BridgeContract.Version)
                    {
                        Log.Warning("[ResearchLoops] 灰风 跨包契约版本不一致：host=" + host +
                                    ", loops=" + BridgeContract.Version +
                                    "。联动可能不生效，请把两个 mod 一起更新。");
                    }
                    return;
                }
            }
            catch (Exception) {  }
        }
    }
}
