using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2CppDRS.Database.Levels.NpcSpawning;
using Il2CppDRS.Database.Levels.Scenarios;
using Il2CppDRS.Game.Location;
using Il2CppDRS.Game.NpcSpawning;
using Il2CppDRS.Model.NPC;
using Il2CppDRS.Utils.SerializableConditions;
using SerializableGuid = Il2CppDRS.SerializableGuid.SerializableGuid;

namespace ITDOutpost
{
    /// <summary>
    /// The game puts more zombies into every place when the days get harder, also into a shelter that you have cleared. Then nobody can move in before it is cleared again.
    /// An outpost stays empty: the game fills it by its own rules, and the new zombies are taken out right after that. Only whoever belongs to a mission stays.
    /// It is an ordinary shelter again as soon as you remove the outpost.
    /// </summary>
    static unsafe partial class Outpost
    {
        internal struct Before { internal bool Post, Clear; internal HashSet<Guid> Had; }

        static void PatchQuiet(HarmonyLib.Harmony h) => h.Patch(AccessTools.Method(typeof(NpcSpawnPopulator), nameof(NpcSpawnPopulator.TryPopulateLocation)), Mine(nameof(FillsPrefix)), Mine(nameof(FilledPostfix)));

        static void FillsPrefix(Location __0, out Before __state)
        {
            __state = default;
            try
            {
                if (__0?.m_model is not { m_persistedEvents: { } marks, m_npcSpawnLayoutModel: { } l } m || !marks.Contains(Mark) || Places is not { } all || Same(m.m_guid, all.CurrentShelterLocationGuid)) return;
                __state = new Before { Post = true, Clear = m.Cleared, Had = new() }; foreach (var g in l.m_populatedLayouts) __state.Had.Add(G(g));
            }
            catch (Exception e) { OutpostMod.Complain("Before the zombies: " + e); }
        }

        static void FilledPostfix(Location __0, Before __state)
        {
            try { if (__state.Post) Quiet(__0, __state.Clear, __state.Had); } catch (Exception e) { OutpostMod.Complain("After the zombies: " + e); }
        }

        static IntPtr quietIn;

        /// A saved game of an older version can have zombies in an outpost. They go when the game is loaded.
        static void QuietAfterLoading()
        {
            if (Places is not { } all || quietIn == all.Pointer || !AtTask) return; quietIn = all.Pointer;
            foreach (var p in posts) if (game.m_locationsManager.m_locationidToLocation.TryGetValue(p, out var l) && l != null) Quiet(l, false, null);
        }

        static void Quiet(Location place, bool wasClear, HashSet<Guid> had)
        {
            if (place.m_model is not { Cleared: false } m) return; var l = m.m_npcSpawnLayoutModel; var theirs = new List<UnityEngine.Vector3>(); bool mission = false;
            foreach (var x in MissionsAt(place.m_locationData?.m_scenario))
            {
                var g = G(x.m_guid); if (wasClear && had.Contains(g)) continue; bool here = false; foreach (var p in l.m_populatedLayouts) here |= G(p) == g; if (!here) continue; mission = true; // one that you have cleared already is over
                if (x.m_prioritisedSpawnGroups != null) foreach (var group in x.m_prioritisedSpawnGroups) if (group?.m_spawnPoints != null) foreach (var p in group.m_spawnPoints) theirs.Add(p.m_position);
            }
            var known = Model.m_idGlobalNpcDict.Cast<Il2CppSystem.Collections.Generic.IReadOnlyDictionary<SerializableGuid, NpcModel>>(); int n = 0;
            for (int i = l.m_npcsToSpawn.Count - 1; i >= 0; i--) // somebody with a name stays, also a survivor of yours who turned there
                if (l.m_npcsToSpawn[i] is { m_isGlobalNpc: false } s && l.TryGetNpcForGuid(s.m_npcGuid, out var z) && z is { IsDead: false } && !theirs.Exists(p => (p - s.m_spawnPosition).sqrMagnitude < .0001f)) { l.RemoveNpcSpawn(s); l.RemoveNpc(z); n++; }
            bool empty = l.AreAllSpawnsDead(known); if (empty) l.m_cleared.Value = true; else if (n == 0) return;
            if (empty && !mission) l.m_mapPresence = 0f; else l.UpdateMapPresence(game.m_npcSpawnPopulator.m_worldDifficultyData.MaxFinalDifficultyTier, known);
            OutpostMod.Log.Msg($"Your outpost {PlaceName(m.m_guid)}: {n} zombies stay away." + (empty ? "" : mission ? " Whoever is there now belongs to a mission." : " Somebody is there that you know."));
        }

        /// The groups of a place that a mission brings. What depends only on the days, on luck or on where you began is no mission.
        static List<NpcSpawnLayoutData> MissionsAt(LocationScenario s)
        {
            var all = new List<NpcSpawnLayoutData>(); if (s == null) return all;
            if (s.m_alternateNpcSpawnLayouts != null) foreach (var x in s.m_alternateNpcSpawnLayouts) if (x?.m_layout is { } l && ForMission(l, x.m_layoutConditions)) all.Add(l);
            if (s.m_additiveNpcSpawnLayouts != null) foreach (var x in s.m_additiveNpcSpawnLayouts) if (x?.m_layout is { } l && ForMission(l, x.m_layoutConditions)) all.Add(l);
            return all;
        }

        static bool ForMission(NpcSpawnLayoutData l, Il2CppSystem.Collections.Generic.List<ASerializableCondition> conditions)
        {
            if (conditions == null) return false; bool mission = false, days = false;
            void Ask(ASerializableCondition c)
            {
                if (c == null) return; Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<ASerializableCondition> inner = c.TryCast<AndCondition>()?.m_conditions ?? c.TryCast<OrCondition>()?.m_conditions;
                if (inner != null) { foreach (var x in inner) Ask(x); return; }
                switch (ITDShared.Tools.Kind(c))
                {
                    case "IsCycle": days = true; break;
                    case "IsLocationDifficulty": case "RandomChanceCondition": case "IsSpawnLayoutPopulated": case "IsFeatureFlagDefinedCondition": case "AlwaysTrueCondition": break;
                    case "HasAcquiredSharedKnowledge" when c.TryCast<Il2CppDRS.Game.Conditions.SharedKnowledge.HasAcquiredSharedKnowledge>()?.m_knowledgeId is { } k && k != null && k.name.Contains("StartingShelter"): break;
                    default: mission = true; break;
                }
            }
            foreach (var c in conditions) Ask(c); return mission && (!days || HasPeople(l)); // zombies that move in on day 30 whatever happened in the story are ordinary ones
        }

        static bool HasPeople(NpcSpawnLayoutData l)
        {
            var kinds = game.m_npcSpawnPopulator?.m_npcTypeConfigDatabase; if (l.m_prioritisedSpawnGroups == null) return false;
            foreach (var g in l.m_prioritisedSpawnGroups) if (g?.m_spawnPoints != null) foreach (var p in g.m_spawnPoints)
                if (p.m_useGlobalNpc || l.m_spawnableNpcList != null && l.m_spawnableNpcList.TryGetDefinitionForId(p.m_npcGuid, out var n) && n != null && kinds != null && kinds.TryGetDefinitionForId(n.m_configGuid, out var k) && k != null && k.m_isHuman) return true;
            return false;
        }
    }
}
