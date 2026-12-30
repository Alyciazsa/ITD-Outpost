using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppDRS.Game.Character;
using Il2CppDRS.Game.Environment.Interactable;
using Il2CppDRS.Game.Environment.Interactable.Module.AssignmentModule;
using Il2CppDRS.Game.Environment.Interactable.Module.CharacterLocatorModule;
using Il2CppDRS.Game.Environment.Interactable.Module.ShelterStationProviderModule;
using Il2CppDRS.Game.ShelterStations;
using Il2CppDRS.Game.Survivor;
using Il2CppDRS.Presentation.UI.Screens.Map;
using UnityEngine;
using Interactable = Il2CppDRS.Game.Environment.Interactable.Interactable;
using SerializableGuid = Il2CppDRS.SerializableGuid.SerializableGuid;

namespace ITDOutpost
{
    /// <summary>
    /// Who works at an outpost sits at the map table. Their job belongs to the table, but it is not in the table's own list, so it takes no place from the scavengers.
    /// </summary>
    static unsafe partial class Outpost
    {
        static HarmonyMethod Mine(string name) => new(AccessTools.Method(typeof(Outpost), name));

        internal static void Patch(HarmonyLib.Harmony h)
        {
            harmony = h; PatchReach(h); PatchQuiet(h); PatchCard(h); PatchWork(h);
            h.Patch(AccessTools.Method(typeof(InteractableAssignmentModule), nameof(InteractableAssignmentModule.DRS_Game_Environment_Interactable_Module_AssignmentModule_IInteractableAssignmentModule_CanInteract)), null, Mine(nameof(CanUsePostfix)));
            h.Patch(AccessTools.Method(typeof(SlotCharacterLocatorModule), nameof(SlotCharacterLocatorModule.DRS_Game_Environment_Interactable_Module_CharacterLocatorModule_ICharacterLocatorModule_GetOperatingLocator)), null, Mine(nameof(StandsPostfix)));
            h.Patch(AccessTools.Method(typeof(MapStation), nameof(MapStation.TryUnassignCharacter)), Mine(nameof(LeavesPrefix)));
            h.Patch(AccessTools.Method(typeof(MapStation), nameof(MapStation.UnassignAllCharacters)), Mine(nameof(AllLeavePrefix)));
            h.Patch(AccessTools.Method(typeof(MapStation), nameof(MapStation.AssignScavengerCallback)), Mine(nameof(ScavengesPrefix)));
        }
        static HarmonyLib.Harmony harmony;

        // ---------- the map table ----------

        static Interactable tableThing; static MapStation table;
        static MapStation StationOf(Interactable i) => i?.m_stationModule?.TryCast<ShelterStationProviderModule>()?.m_shelterStation?.TryCast<MapStation>();

        /// The table of the shelter that is loaded now, else null.
        static Interactable TableThing()
        {
            var all = game?.m_interactableManager?.m_allInteractables; if (all == null) { tableThing = null; table = null; return null; }
            if (tableThing != null) { for (int i = 0; i < all.Count; i++) if (all[i]?.Pointer == tableThing.Pointer) return tableThing; tableThing = null; table = null; }
            for (int i = 0; i < all.Count; i++) if (StationOf(all[i]) is { } s) { tableThing = all[i]; table = s; return tableThing; }
            return null;
        }
        static MapStation Table() => TableThing() == null ? null : table;
        static InteractableAssignmentModule TableSeats => Table()?.m_assignmentModule?.TryCast<InteractableAssignmentModule>();

        static CharacterRoot BodyOf(Survivor s) => s != null && game.m_playableCharacterManager.m_survivorIdToCharacterRoots is { } all && all.TryGetValue(s.m_guid, out var r) && r is { m_isDisposed: false } ? r : null;
        static Survivor SurvivorOf(CharacterRoot r)
        {
            if (r != null && game?.m_playableCharacterManager?.m_survivorIdToCharacterRoots is { } all) foreach (var kv in all) if (kv.Value?.Pointer == r.Pointer) return game.m_survivorManager.GetSurvivorById(kv.Key);
            return null;
        }

        static bool ScavengerSeatFree => Table()?.GetFirstAvailableStationSlot() >= 0;
        static bool Scavenges(Survivor s) { var all = game?.m_scavengingSurvivorsManager?.m_model?.m_scavengingSurvivorIds; for (int i = 0; s != null && all != null && i < all.Count; i++) if (Same(all[i], s.m_guid)) return true; return false; }

        /// With every scavenger place taken the table still takes somebody for an outpost.
        static void CanUsePostfix(InteractableAssignmentModule __instance, CharacterRoot __0, ref bool __result)
        {
            if (__result || posts.Count == 0 || __0 == null || game == null) return;
            try
            {
                if (__instance.m_parent is not { } parent || StationOf(parent) == null || !game.m_playableCharacterManager.IsSelectedCharacter(__0)) return;
                __result = SomewhereFree() || WorksAway(SurvivorOf(__0));
            }
            catch (Exception e) { OutpostMod.Complain("The map table: " + e); }
        }

        /// Where they sit: the table's last place that no scavenger has.
        static void StandsPostfix(SlotCharacterLocatorModule __instance, CharacterRoot __0, ref Transform __result)
        {
            if (__result != null || posts.Count == 0 || __0 == null || game == null) return;
            try
            {
                if (__instance.m_slotAssignmentModule?.TryCast<InteractableAssignmentModule>() is not { } seats || StationOf(seats.m_parent) == null || SurvivorOf(__0) is not { } who || !WorksAway(who)) return;
                var spots = __instance.m_operateTransforms; if (spots == null || spots.Length == 0) return; var taken = seats.m_model?.m_operationsSlots; int nth = Workers().FindIndex(w => w.Pointer == who.Pointer || Same(w.m_guid, who.m_guid));
                for (int i = spots.Length - 1; i >= 0; i--) if (spots[i] != null && !(taken != null && i < taken.Count && !Nothing(taken[i])) && nth-- <= 0) { __result = spots[i]; return; }
                __result = spots[spots.Length - 1];
            }
            catch (Exception e) { OutpostMod.Complain("A place at the table: " + e); }
        }

        /// The game takes somebody away from the table: it would look only in the table's own list.
        static bool LeavesPrefix(CharacterRoot __0, Survivor __1, ref bool __result)
        {
            try { if (!PostOf(__1, out var place, out var f)) return true; __result = CallBack(__1, __0, place, f); return false; }
            catch (Exception e) { OutpostMod.Complain("Leaving the outpost: " + e); return true; }
        }

        static void AllLeavePrefix() { try { foreach (var s in Workers()) if (PostOf(s, out var p, out var f)) CallBack(s, BodyOf(s), p, f); } catch (Exception e) { OutpostMod.Complain("Everybody leaves: " + e); } }

        /// Somebody who works at an outpost goes scavenging instead.
        static void ScavengesPrefix(SerializableGuid __0) { try { if (game.m_survivorManager.GetSurvivorById(__0) is { } s && PostOf(s, out var p, out var f)) CallBack(s, BodyOf(s), p, f); } catch (Exception e) { OutpostMod.Complain("Scavenging instead: " + e); } }

        // ---------- the follower of AI Friend ----------

        static bool lookedForOthers;
        /// For that mod everybody at the map table without a trip is a follower. Those at an outpost are none.
        static void FindOthers()
        {
            if (lookedForOthers) return; lookedForOthers = true;
            try
            {
                var friend = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "ITDFriend")?.GetType("ITDFriend.Friend"); if (friend == null) return;
                var works = friend.GetMethod("WorksAt", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public) ?? throw new MissingMethodException("WorksAt");
                harmony.Patch(works, null, Mine(nameof(IsFollowerPostfix))); OutpostMod.Log.Msg("Works together with AI Friend.");
            }
            catch (Exception e) { OutpostMod.Log.Error("This AI Friend is not known. It may take somebody at an outpost for a follower: " + e.Message); }
        }
        static void IsFollowerPostfix(Survivor __0, ref bool __result) { try { if (__result && WorksAway(__0)) __result = false; } catch (Exception e) { OutpostMod.Complain("Follower: " + e); } }
    }
}
