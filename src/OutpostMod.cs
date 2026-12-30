using System;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(ITDOutpost.OutpostMod), "Outpost", "1.0.1", "AlyciaX")]
[assembly: MelonGame("PikPok", "IntoTheDeadOurDarkestDays")]
[assembly: HarmonyDontPatchAll]
[assembly: System.Reflection.AssemblyMetadata("DeadTogether", "own")] // it keeps the two PCs the same by itself

namespace ITDOutpost
{
    /// <summary>
    /// A second shelter that you don't live in. You clear it like any other shelter, then one survivor works in its garden, rain collector
    /// or distillery from your map table, and the places around it can be visited as if you lived there.
    /// </summary>
    public sealed class OutpostMod : MelonMod
    {
        internal const string Version = "1.0.1";
        internal static MelonLogger.Instance Log;
        static float nextError;

        public override void OnInitializeMelon()
        {
            Log = LoggerInstance; ITDShared.Tools.Log = s => Log.Msg(s); ITDShared.Tools.Complain = Complain;
            ITDShared.Tongue.Start(System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.ModsDirectory, "Outpost"));
            Outpost.Patch(HarmonyInstance); Log.Msg("Outpost " + Version);
        }

        public override void OnUpdate() { try { Outpost.Update(); } catch (Exception e) { Complain("Update: " + e); } }

        internal static void Complain(string what)
        {
            if (Time.realtimeSinceStartup < nextError) return;
            nextError = Time.realtimeSinceStartup + 5f; Log.Error(what);
        }
    }
}
