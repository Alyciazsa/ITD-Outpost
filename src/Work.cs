using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2CppDRS.Database.ShelterStations;
using Il2CppDRS.Game.Character;
using Il2CppDRS.Database.Environment.Interactables;
using Il2CppDRS.Database.Environment.Interactables.Module;
using Il2CppDRS.Database.Environment.Interactables.Module.Assignment;
using Il2CppDRS.Database.Environment.Interactables.Module.ShelterStations;
using Il2CppDRS.Database.SceneData;
using Il2CppDRS.Game.Character.Operating;
using Il2CppDRS.Game.Environment.Interactable.Module.CharacterLocatorModule;
using Il2CppDRS.Game.Environment.Interactable.Module.QuickInteract;
using Il2CppDRS.Game.Environment.Interactable.Module.AnimProviderModule;
using Il2CppDRS.Game.Environment.Interactable.Module.AssignmentModule;
using Il2CppDRS.Game.Environment.Interactable.Module.ShelterStationProviderModule;
using Il2CppDRS.Game.Environment.Interactable;
using Il2CppDRS.Game.Inventory;
using Il2CppDRS.Game.Location;
using Il2CppDRS.Game.ShelterStations;
using Il2CppDRS.Game.Survivor;
using Il2CppDRS.Model.Location;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Interactable = Il2CppDRS.Game.Environment.Interactable.Interactable;
using FlowManager = Il2CppPikPok.TreeFlowManager.FlowManager;
using SerializableGuid = Il2CppDRS.SerializableGuid.SerializableGuid;

namespace ITDOutpost
{
    /// <summary>
    /// The garden, rain collector and distillery of an outpost, used from the map table. The game gets them as places to work of the shelter you live in, the same way it gets everything else that appears while it runs.
    /// From then on it does all of it by itself: the window, recipes and traits, the work of the half day, calling somebody back with the materials, growing, and bringing the harvest home.
    /// Its seats and what is in work there are those that are saved with the other shelter.
    /// </summary>
    static unsafe partial class Outpost
    {
        sealed class Remote { internal SerializableGuid Place; internal Facility Facility; internal Interactable Thing; internal InteractableAssignmentModule Module; internal DelayedCraftingStation Station; }
        static readonly List<Remote> remotes = new();

        static void PatchWork(HarmonyLib.Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(PlayableCharacterManager), nameof(PlayableCharacterManager.SpawnSurvivors)), Mine(nameof(ShelterReadyPrefix))); // all things of the shelter are there, the survivors come next
            h.Patch(AccessTools.Method(typeof(InteractableAssignmentModule), nameof(InteractableAssignmentModule.AssignCharacterInternal)), Mine(nameof(StartsPrefix)));
            h.Patch(AccessTools.Method(typeof(ShelterStationManager), nameof(ShelterStationManager.GoToStationWheel)), Mine(nameof(WheelPrefix)), null, null, Mine(nameof(WheelFinalizer)), null);
            h.Patch(AccessTools.Method(typeof(LocationsManager), nameof(LocationsManager.MoveShelter)), Mine(nameof(MovePrefix)), Mine(nameof(MovePostfix)));
        }

        // ---------- places to work of your shelter ----------

        /// The game has loaded a place and all its things. In the shelter you live in, the outposts' things come before the survivors, so everybody finds their work again.
        static void ShelterReadyPrefix() { try { FindPosts(); BringThings(); } catch (Exception e) { OutpostMod.Log.Error("Loading the shelter: " + e); } }

        static void BringThings() { if (TableThing() != null) foreach (var p in posts) foreach (var f in FacilitiesOf(p)) try { RemoteOf(p, f); } catch (Exception e) { OutpostMod.Log.Error($"{f.Kind} of {PlaceName(p)}: {e}"); } }

        static bool IsThere(Remote r) => game?.m_interactableManager?.m_interactables is { } all && all.TryGetValue(r.Facility.Thing, out var t) && t?.Pointer == r.Thing.Pointer;

        static Remote RemoteOf(SerializableGuid place, Facility f)
        {
            remotes.RemoveAll(r => !IsThere(r)); return remotes.Find(r => Same(r.Place, place) && r.Facility.Kind == f.Kind) ?? Register(place, f);
        }

        /// Gives the game this facility as one more place to work here. It stands at the map table: whoever works there sits where the table has a place.
        static Remote Register(SerializableGuid place, Facility f)
        {
            if (TableThing() is not { } at || TableSeats is not { } own || Same(place, home) || ThingOf(place, f, true) is not { } model) return null; var all = game.m_interactableManager;
            if (all.m_interactables.ContainsKey(f.Thing)) { OutpostMod.Log.Warning($"The {f.Kind} of {PlaceName(place)} is here already."); return null; }
            var go = new GameObject("Outpost " + f.Kind); var spot = at.m_interactableObject.transform; go.transform.SetParent(spot.parent, false); go.transform.position = spot.position;
            var scene = go.AddComponent(Il2CppType.Of<ShelterStationSpawnSceneData>()).Cast<ShelterStationSpawnSceneData>(); scene.m_defaultLevel = Math.Max(0, f.Level - 1);
            var thing = go.AddComponent(Il2CppType.Of<InteractableObject>()).Cast<InteractableObject>(); thing.m_guid = f.Thing; thing.m_startingStateId = model.m_activeStateId; thing.m_definition = Definition(f, model.m_activeStateId, own.m_data, scene);
            var made = all.RegisterInteractableObject(thing, f.Thing, model, null, null);
            foreach (var part in new[] { Il2CppType.Of<ICharacterLocatorModule>(), Il2CppType.Of<IInteractableQuickInteractModule>(), Il2CppType.Of<IAnimProviderModule>(), Il2CppType.Of<ICharacterAnimProviderModule>() })
                if (at.m_modules.TryGetValue(part, out var table)) made.m_modules[part] = table; // where they sit and how they look is the table's
            made.DRS_Utils_Framework_IPostInitializable_PostInitialize();
            var r = new Remote { Place = place, Facility = f, Thing = made, Module = made.m_assignmentModule?.TryCast<InteractableAssignmentModule>(), Station = made.m_stationModule?.TryCast<ShelterStationProviderModule>()?.m_shelterStation?.TryCast<DelayedCraftingStation>() };
            if (r.Module == null || r.Station == null) { OutpostMod.Log.Error($"The game did not take the {f.Kind} of {PlaceName(place)}."); all.DRS_Game_Environment_Interactable_IInteractableRegister_DeregisterInteractable(f.Thing); return null; }
            remotes.Add(r); Settle(r); LookAgain();
            return r;
        }

        /// What the game needs to know about it. The rest (pictures, sounds, what happens at a click) belongs to the thing in the other house.
        static InteractableData Definition(Facility f, SerializableGuid state, InteractableAssignmentData seats, ShelterStationSpawnSceneData scene)
        {
            var station = ScriptableObject.CreateInstance(Il2CppType.Of<ShelterStationModuleData>()).Cast<ShelterStationModuleData>(); station.name = "Outpost " + f.Kind; station.m_guid = f.Module; station.m_definitionId = f.Station;
            var there = station.m_shelterStationSceneDataRef; there.defaultValue = scene; station.m_shelterStationSceneDataRef = there;
            var d = ScriptableObject.CreateInstance(Il2CppType.Of<InteractableData>()).Cast<InteractableData>(); d.name = "Outpost " + f.Kind; d.m_guid = f.Thing; // not that of a garden: the game's own questions "is there a garden here" mean this house
            d.m_modules = new Il2CppReferenceArray<AInteractableModuleData>(new AInteractableModuleData[] { seats, station });
            d.m_states = new Il2CppReferenceArray<InteractableStateData>(new[] { new InteractableStateData { m_guid = state, m_initialStateResponses = new(0), m_modeDataSets = new(0), m_onStateEnterResponses = new(0), m_whileInteractingResponses = new(0), m_interactabilityConditions = new(0) } });
            station.hideFlags = d.hideFlags = HideFlags.DontUnloadUnusedAsset; return d;
        }

        /// Saved games of Outpost 1.0.2 and older: the worker belonged to the map table, and what grows to the other shelter. The same for what you planted there while you lived there.
        static void Settle(Remote r)
        {
            var jobs = r.Module.m_model.m_operationsSlots; var ops = game.m_operationsManager.m_operationsDict;
            for (int i = 0; i < jobs.Count; i++) if (!Nothing(jobs[i]) && ops.TryGetValue(jobs[i], out var o) && o?.TryCast<InteractableOperation>()?.m_interactableOperationModel is { } job && !Same(job.m_interactableId, r.Facility.Thing)) job.m_interactableId = r.Facility.Thing;
            var craft = CraftOf(r.Place, r.Facility); for (int i = 0; craft != null && i < craft.m_selectedOperationGuids.Count; i++) if (GrowsIn(craft, i) is { } x && !Same(x.m_model.m_originShelterGuid, home)) GrowsFor(x, r.Place, home);
        }

        /// What grows is brought to this shelter. The game keeps its seeds and water there until the harvest.
        static void GrowsFor(ExchangeOperation x, SerializableGuid from, SerializableGuid to)
        {
            x.m_model.m_originShelterGuid = to; if (HouseOf(from)?.m_reserveInventory is not { } old || HouseOf(to)?.m_reserveInventory is not { } now || old.Pointer == now.Pointer) return;
            if (game.m_balancingData.m_shelterStationsBalancingData.GetRecipeDefinitionForId<DelayedRecipeDefinition>(x.m_model.m_exchangeRecipeDefinitionGuid)?.GetExchangeDataForGuid(x.m_model.m_exchangeDataGuid, out _)?.m_inputs is not { } inputs) return;
            for (int k = 0; k < inputs.Count; k++) if (inputs[k]?.TryCast<Il2CppDRS.Database.Items.ItemExchangeData>()?.m_items is { } items) for (int n = 0; n < items.Count; n++) Bring(old, now, items[n].ItemDefinitionGuid, items[n].ItemCount);
        }
        static ShelterLocation HouseOf(SerializableGuid place) => game.m_locationsManager.m_locationidToLocation.TryGetValue(place, out var l) ? l?.TryCast<ShelterLocation>() : null;

        static void TakeAway(Facility f)
        {
            if (remotes.Find(r => r.Facility == f) is not { } gone || !IsThere(gone)) return; game.m_interactableManager.DRS_Game_Environment_Interactable_IInteractableRegister_DeregisterInteractable(f.Thing); remotes.Remove(gone); LookAgain();
        }

        /// The wheel with the stations of this house stays as it is.
        static void WheelPrefix(ShelterStationManager __instance) { try { foreach (var r in remotes) if (IsThere(r)) __instance.m_shelterStations.Remove(r.Station); } catch (Exception e) { OutpostMod.Complain("The wheel: " + e); } }
        static void WheelFinalizer(ShelterStationManager __instance) { try { foreach (var r in remotes) if (IsThere(r)) __instance.m_shelterStations.Add(r.Station); } catch (Exception e) { OutpostMod.Complain("The wheel: " + e); } }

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
                if (!AtTask || SurvivorOf(__0) is not { } who) return; var r = remotes.Find(x => x.Module.Pointer == __instance.Pointer); bool away = PostOf(who, out var from, out var old);
                if (r == null) { if (away) CallBack(who, __0, from, old); return; } // other work at home
                if (WorkerAt(r.Place) is { } other && !Same(other.m_guid, who.m_guid) && PostOf(other, out var p, out var f)) CallBack(other, BodyOf(other), p, f);
                if (away) CallBack(who, __0, from, old); // from the other outpost, or from the other thing here
                else if (!Nothing(who.m_model.m_operationId)) if (game.m_shelterStationManager.TryUnassignAndRefundCharacter(who)) OutpostMod.Log.Msg($"{ITDShared.Tools.NameOf(who)} leaves their work for {PlaceName(r.Place)}."); // else they were only looking out of the window
            }
            catch (Exception e) { OutpostMod.Complain("Beginning at the outpost: " + e); }
        }

        /// Back from the outpost before the work is done. What they took along comes back too.
        static bool CallBack(Survivor who, CharacterRoot body, SerializableGuid place, Facility f)
        {
            if (body == null || RemoteOf(place, f) is not { } r) return false; bool did = r.Station.TryUnassignCharacter(body, who);
            OutpostMod.Log.Msg($"{ITDShared.Tools.NameOf(who)} {(did ? "comes back from" : "can't come back from")} {PlaceName(place)}."); return did;
        }

        /// Gives up everything at one facility, the way the game's own cancel button does it.
        static void EmptyAll(SerializableGuid place, Facility f)
        {
            if (CraftOf(place, f) is not { } craft || RemoteOf(place, f) is not { } r) return;
            foreach (var s in Workers()) if (PostOf(s, out var p, out var at) && Same(p, place) && at.Kind == f.Kind) CallBack(s, BodyOf(s), p, at);
            for (int i = 0; i < craft.m_selectedExchangeGuids.Count; i++) if (GrowsIn(craft, i) != null) r.Station.StopCrafting(i, 0);
        }

        // ---------- what grows ----------

        /// What grows in this slot. After the harvest the game leaves only its number there.
        static ExchangeOperation GrowsIn(Il2CppDRS.Model.Environment.Interactables.DelayedCraftingModuleModel craft, int slot)
        {
            var ids = craft?.m_selectedOperationGuids; if (ids == null || slot >= ids.Count || Nothing(ids[slot])) return null;
            return game.m_operationsManager.m_operationsDict.TryGetValue(ids[slot], out var o) && o?.TryCast<ExchangeOperation>() is { m_model: { m_hasProduced: false } } x ? x : null;
        }

        /// Planned for this slot in this phase, and not begun.
        static bool PlannedIn(Il2CppDRS.Model.Environment.Interactables.DelayedCraftingModuleModel craft, int slot) => craft?.m_selectedExchangeGuids is { } ids && slot < ids.Count && !Nothing(ids[slot]) && GrowsIn(craft, slot) == null;

        static int LeftOf(ExchangeOperation x) => Math.Max(0, x.m_model.m_cyclesRequired - x.m_model.m_assignedCyclesPassed);

        // ---------- moving to another shelter ----------

        static SerializableGuid movesFrom; static SerializableGuid[] movesWith;
        static void MovePrefix() { try { FindPosts(); movesFrom = home; movesWith = posts.ToArray(); } catch (Exception e) { OutpostMod.Complain("Moving: " + e); } }

        /// The game has called everybody back. What grows at the outposts belongs to the new shelter now, also if that was an outpost itself.
        static void MovePostfix()
        {
            try
            {
                var with = movesWith; movesWith = null; var to = Places.CurrentShelterLocationGuid; if (with == null || Same(movesFrom, to)) return;
                foreach (var p in with) foreach (var f in FacilitiesOf(p)) for (int i = 0; CraftOf(p, f) is { } craft && i < craft.m_selectedOperationGuids.Count; i++) if (GrowsIn(craft, i) is { } x && Same(x.m_model.m_originShelterGuid, movesFrom)) GrowsFor(x, movesFrom, to);
                FindPosts();
            }
            catch (Exception e) { OutpostMod.Log.Error("Moving: " + e); }
        }

        static void Bring(Inventory from, Inventory to, SerializableGuid item, int count)
        {
            count = Math.Min(count, from.CountTotal(item)); if (count <= 0) return; int had = to.CountTotal(item); if (!from.TransferDegradableItemAmountsToOther(item, count, to, false, false) || to.CountTotal(item) < had + count) from.TransferAmountToOther(to, item, had + count - to.CountTotal(item), -1f, false);
        }
    }
}
