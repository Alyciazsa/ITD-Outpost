using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2CppDRS.Database.ShelterStations;
using Il2CppDRS.Game.Character;
using Il2CppDRS.Game.Character.Operating;
using Il2CppDRS.Game.Environment.Interactable.Module.AssignmentModule;
using Il2CppDRS.Game.Environment.Interactable.Module.ShelterStationProviderModule;
using Il2CppDRS.Game.Environment.Interactable;
using Il2CppDRS.Game.Inventory;
using Il2CppDRS.Game.Location;
using Il2CppDRS.Game.ShelterStations;
using Il2CppDRS.Game.Survivor;
using Il2CppInterop.Runtime;
using FlowManager = Il2CppPikPok.TreeFlowManager.FlowManager;
using SerializableGuid = Il2CppDRS.SerializableGuid.SerializableGuid;

namespace ITDOutpost
{
    /// <summary>
    /// The garden, rain collector and distillery of an outpost, used from the map table. It is the game's own station with the game's own window, recipes and traits;
    /// only its seats and what grows in it are those that are saved with the other shelter.
    /// </summary>
    static unsafe partial class Outpost
    {
        sealed class Remote { internal SerializableGuid Place; internal Facility Facility; internal InteractableAssignmentModule Module; internal DelayedCraftingStation Station; }
        static readonly List<Remote> remotes = new(); static IntPtr remotesAt;

        static void PatchWork(HarmonyLib.Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(InteractableAssignmentModule), nameof(InteractableAssignmentModule.AssignCharacterInternal)), Mine(nameof(StartsPrefix)));
            h.Patch(AccessTools.Method(typeof(ShelterStationManager), nameof(ShelterStationManager.TryUnassignAndRefundCharacter)), new HarmonyMethod(AccessTools.Method(typeof(Outpost), nameof(CalledPrefix)), Priority.Last));
            h.Patch(AccessTools.Method(typeof(InteractableManager), nameof(InteractableManager.ProgressCycle)), null, Mine(nameof(CycleDonePostfix))); // behind it the jobs begin to count from zero again
            h.Patch(AccessTools.Method(typeof(LocationsManager), nameof(LocationsManager.MoveShelter)), Mine(nameof(MovePrefix)), Mine(nameof(MovePostfix)));
        }

        /// The station of this facility at the map table that is there now.
        static Remote RemoteOf(SerializableGuid place, Facility f)
        {
            if (TableThing() is not { } thing) return null; if (remotesAt != thing.Pointer) { remotes.Clear(); remotesAt = thing.Pointer; }
            if (remotes.Find(r => Same(r.Place, place) && r.Facility.Kind == f.Kind) is { } have) return have;
            var definition = game.m_balancingData.m_shelterStationsBalancingData.GetShelterStationDefinitionForId(f.Station)?.TryCast<DelayedCraftingStationDefinition>(); if (definition == null) { OutpostMod.Log.Error("The game has no " + f.Kind); return null; }
            var seats = SeatsOf(place, f, true); var craft = CraftOf(place, f, true); var own = TableSeats; if (seats == null || craft == null || own == null) return null;
            var made = new Remote { Place = place, Facility = f }; var models = thing.m_model.m_moduleModels; var parts = thing.m_modules; var key = Il2CppType.Of<IInteractableAssignmentModule>();
            var ownSeats = models[Seats]; var ownPart = parts[key];
            try
            {   // both look at the table for the list of seats: for this moment it shows them the outpost's
                models[Seats] = seats; made.Module = new InteractableAssignmentModule(own.m_data, thing, game);
                parts[key] = made.Module.Cast<Il2CppDRS.Game.Environment.Interactable.Module.IInteractableModule>();
                made.Station = new DelayedCraftingStation(thing, craft, definition, game, thing.m_stationModule.Cast<ShelterStationProviderModule>().m_shelterStationSpawnSceneData);
            }
            finally { models[Seats] = ownSeats; parts[key] = ownPart; }
            var all = game.m_shelterStationManager.m_shelterStations; for (int i = all.Count - 1; i >= 0; i--) if (all[i]?.Pointer == made.Station.Pointer) all.RemoveAt(i); // it is no station of this shelter
            made.Station.UpdateLevelDefinition(); made.Station.Initialize(); remotes.Add(made);
            return made;
        }

        // ---------- the window ----------

        /// The game's own window of that facility. Who uses it is the survivor at the table.
        internal static bool Open(SerializableGuid place, Facility f)
        {
            FindPosts(); if (!IsPost(place) || Selected == null || RemoteOf(place, f) is not { } r) return false; openAt = place;
            r.Station.OnInteract(); return FlowManager.Instance.TriggerWithContext("DelayedCraftingSlots", r.Station.UiContext, false, null);
        }

        /// Somebody begins to plant or to brew there: they leave what they did until now, and nobody else is at that outpost.
        static void StartsPrefix(InteractableAssignmentModule __instance, CharacterRoot __0)
        {
            if (posts.Count == 0) return;
            try
            {
                if (SurvivorOf(__0) is not { } who) return; Remote r = null; foreach (var x in remotes) if (x.Module.Pointer == __instance.Pointer) r = x;
                if (r == null) { if (PostOf(who, out var left, out var thing) && AtTask) CallBack(who, __0, left, thing); return; } // other work at home
                if (WorkerAt(r.Place) is { } other && !Same(other.m_guid, who.m_guid) && PostOf(other, out var p, out var f)) CallBack(other, BodyOf(other), p, f);
                if (PostOf(who, out var from, out var old) && !(Same(from, r.Place) && old == r.Facility)) CallBack(who, __0, from, old); // from the other outpost, or from the other thing here
                if (!Nothing(who.m_model.m_operationId)) if (game.m_shelterStationManager.TryUnassignAndRefundCharacter(who)) OutpostMod.Log.Msg($"{ITDShared.Tools.NameOf(who)} leaves their work for {PlaceName(r.Place)}."); // else they were only looking out of the window
            }
            catch (Exception e) { OutpostMod.Complain("Beginning at the outpost: " + e); }
        }

        /// Back from the outpost before the work is done. What they took along comes back too.
        static bool CallBack(Survivor who, CharacterRoot body, SerializableGuid place, Facility f)
        {
            if (body == null || RemoteOf(place, f) is not { } r) return false; bool did = r.Station.TryUnassignCharacter(body, who);
            OutpostMod.Log.Msg($"{ITDShared.Tools.NameOf(who)} {(did ? "comes back from" : "can't come back from")} {PlaceName(place)}."); return did;
        }

        /// Somebody is taken off their work. The game looks for them at the map table's own seats, and those at an outpost do not sit there.
        static bool CalledPrefix(Survivor __0, ref bool __result, bool __runOriginal)
        {
            if (!__runOriginal) return false; // another mod said no
            try { if (!PostOf(__0, out var place, out var f)) return true; __result = CallBack(__0, BodyOf(__0), place, f); return false; }
            catch (Exception e) { OutpostMod.Complain("Taken off the outpost: " + e); return true; }
        }

        /// Gives up everything at one facility, the way the game's own cancel button does it.
        static void EmptyAll(SerializableGuid place, Facility f)
        {
            if (CraftOf(place, f) is not { } craft || RemoteOf(place, f) is not { } r) return;
            foreach (var s in Workers()) if (PostOf(s, out var p, out var at) && Same(p, place) && at.Kind == f.Kind) CallBack(s, BodyOf(s), p, at);
            for (int i = 0; i < craft.m_selectedExchangeGuids.Count; i++) if (GrowsIn(craft, i) != null) r.Station.StopCrafting(i, 0);
        }

        // ---------- time goes by ----------

        /// What grows in this slot and has not been brought in.
        static ExchangeOperation GrowsIn(Il2CppDRS.Model.Environment.Interactables.DelayedCraftingModuleModel craft, int slot)
        {
            var ids = craft?.m_selectedOperationGuids; if (ids == null || slot >= ids.Count || Nothing(ids[slot])) return null;
            return game.m_operationsManager.m_operationsDict.TryGetValue(ids[slot], out var o) && o?.TryCast<ExchangeOperation>() is { m_model: { m_hasProduced: false } } x ? x : null;
        }

        /// The game has just done the work of the last half day at every station of the shelter. Now the outposts.
        static void CycleDonePostfix()
        {
            if (Guest) return; // the host's world decides
            try { FindPosts(); foreach (var p in posts.ToArray()) foreach (var f in FacilitiesOf(p)) if (CraftOf(p, f) != null) try { CycleOf(p, f); } catch (Exception e) { OutpostMod.Log.Error($"{f.Kind} of {PlaceName(p)}: {e}"); } }
            catch (Exception e) { OutpostMod.Log.Error("Outposts: " + e); }
        }

        static void CycleOf(SerializableGuid place, Facility f)
        {
            var craft = CraftOf(place, f); var seats = SeatsOf(place, f); bool any = false;
            for (int i = 0; seats != null && i < seats.m_operationsSlots.Count; i++) any |= !Nothing(seats.m_operationsSlots[i]);
            if (any)
            {
                if (RemoteOf(place, f) is not { } r) { OutpostMod.Log.Warning("No map table, the work waits."); return; }
                Lost(r);
                r.Station.ProcessWork();
                for (int i = 0; i < craft.m_selectedOperationGuids.Count; i++)
                    if (GrowsIn(craft, i) is { } x && !Same(x.m_model.m_originShelterGuid, place)) { x.m_model.m_originShelterGuid = place; OutpostMod.Log.Msg($"{PlaceName(place)}: {f.Kind} {i + 1} is ready in {LeftOf(x)} half days."); }
            }
            if (IsDay) Harvest(place, f, craft);
        }

        static int LeftOf(ExchangeOperation x) => Math.Max(0, x.m_model.m_cyclesRequired - x.m_model.m_assignedCyclesPassed);

        /// Somebody died or left before the work was done: as at every other station, what they took along comes back.
        static void Lost(Remote r)
        {
            var jobs = r.Module.m_model.m_operationsSlots; var ops = game.m_operationsManager;
            for (int i = 0; i < jobs.Count; i++)
            {
                if (Nothing(jobs[i])) continue; bool there = false;
                if (ops.m_operationsDict.TryGetValue(jobs[i], out var o) && o?.TryCast<InteractableOperation>()?.m_interactableOperationModel?.m_assignedSurvivorIds is { } ids) for (int k = 0; k < ids.Count; k++) there |= !Nothing(ids[k]);
                if (there) continue; ops.TryRemoveOperation(jobs[i]); jobs[i] = default; r.Station.OnOperationSlotCleared(i);
            }
        }

        /// The day begins: what is ready is brought to where you live, by the game's own way of doing it, so it is on the card with the results of the night.
        static void Harvest(SerializableGuid place, Facility f, Il2CppDRS.Model.Environment.Interactables.DelayedCraftingModuleModel craft)
        {
            for (int i = 0; i < craft.m_selectedOperationGuids.Count; i++)
            {
                if (GrowsIn(craft, i) is not { } x || LeftOf(x) > 0) continue;
                x.m_model.m_originShelterGuid = Places.CurrentShelterLocationGuid; x.Cast<IOperation>().OnCyclesProgressed();
                if (!x.m_model.m_hasProduced) { x.m_model.m_originShelterGuid = place; OutpostMod.Log.Error($"{f.Kind} {i + 1} of {PlaceName(place)} gave nothing."); continue; }
                craft.m_selectedOperationGuids[i] = default; if (i < craft.m_selectedExchangeGuids.Count) craft.m_selectedExchangeGuids[i] = default; if (i < craft.m_selectedExchangeDataGuids.Count) craft.m_selectedExchangeDataGuids[i] = default; if (i < craft.m_usedItems.Count) craft.m_usedItems[i]?.Clear();
                OutpostMod.Log.Msg($"The harvest of {f.Kind} {i + 1} of {PlaceName(place)} is home.");
            }
        }

        // ---------- moving to another shelter ----------

        static ShelterLocation movesFrom;
        static void MovePrefix() { if (Guest) return; try { FindPosts(); foreach (var s in Workers()) if (PostOf(s, out var p, out var f)) CallBack(s, BodyOf(s), p, f); movesFrom = game.m_locationsManager.CurrentShelterLocation; } catch (Exception e) { OutpostMod.Complain("Moving: " + e); } }

        /// Seeds and water for what grows at the outposts are kept where you live until the harvest. They move along.
        static void MovePostfix()
        {
            try
            {
                var from = movesFrom; movesFrom = null; if (Guest) return; var to = game.m_locationsManager.CurrentShelterLocation; if (from == null || to == null || Same(from.Guid, to.Guid)) return;
                foreach (var p in posts) foreach (var f in FacilitiesOf(p)) for (int i = 0; CraftOf(p, f) is { } craft && i < craft.m_selectedOperationGuids.Count; i++)
                    if (GrowsIn(craft, i) is { } x && game.m_balancingData.m_shelterStationsBalancingData.GetRecipeDefinitionForId<DelayedRecipeDefinition>(x.m_model.m_exchangeRecipeDefinitionGuid) is { } recipe && recipe.GetExchangeDataForGuid(x.m_model.m_exchangeDataGuid, out _)?.m_inputs is { } inputs)
                        for (int k = 0; k < inputs.Count; k++) if (inputs[k]?.TryCast<Il2CppDRS.Database.Items.ItemExchangeData>()?.m_items is { } items) for (int n = 0; n < items.Count; n++) Bring(from.m_reserveInventory, to.m_reserveInventory, items[n].ItemDefinitionGuid, items[n].ItemCount);
                FindPosts();
            }
            catch (Exception e) { OutpostMod.Log.Error("Moving: " + e); }
        }

        static void Bring(Inventory from, Inventory to, SerializableGuid item, int count)
        {
            int had = to.CountTotal(item); if (!from.TransferDegradableItemAmountsToOther(item, count, to, false, false) || to.CountTotal(item) < had + count) from.TransferAmountToOther(to, item, had + count - to.CountTotal(item), -1f, false);
        }
    }
}
