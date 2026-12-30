using System;
using System.Collections.Generic;
using System.Linq;
using ITDShared;
using HarmonyLib;
using Il2CppDRS.Database.Levels.Map;
using Il2CppDRS.Game.GamePhase.PhaseOperation;
using Il2CppDRS.Presentation.UI.Screens.Map;
using Il2CppInterop.Runtime;
using UnityEngine;
using SerializableGuid = Il2CppDRS.SerializableGuid.SerializableGuid;

namespace ITDOutpost
{
    /// <summary>The second circle: what an outpost can reach, you can reach too.</summary>
    static unsafe partial class Outpost
    {
        static void PatchReach(HarmonyLib.Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(MapShelterLocationData), nameof(MapShelterLocationData.IsReachable)), null, Mine(nameof(ReachPostfix)));
            h.Patch(AccessTools.Method(typeof(MapWorld), nameof(MapWorld.PopulateIcons)), null, Mine(nameof(IconsPostfix)));
            h.Patch(AccessTools.Method(typeof(MapWorld), nameof(MapWorld.Cleanup)), Mine(nameof(IconsGonePrefix)));
        }

        /// The game asks this only about the shelter you live in.
        static void ReachPostfix(MapShelterLocationData __instance, SerializableGuid __0, ref bool __result)
        {
            if (__result || __instance == null) return;
            try
            {
                if (game == null || Places is not { } now || now.Pointer != postsOf || !Same(now.CurrentShelterLocationGuid, home)) FindPosts(); // the game asks this while it loads, too
                if (posts.Count == 0 || !Same(__instance.LocationReference, home)) return;
                foreach (var p in posts) if (Same(p, __0) || MapOf(p) is { } from && from.IsReachable(__0)) { __result = true; return; }
            }
            catch (Exception e) { OutpostMod.Complain("Reach: " + e); }
        }

        /// The places around an outpost are found, the same as when you move in there. Those that nobody knew yet get their zombies and their loot now, not only on the next day.
        static void OpenPlacesAround(SerializableGuid place)
        {
            var lm = game.m_locationsManager; var known = new HashSet<Guid>(); foreach (var kv in lm.m_locationidToLocation) known.Add(G(kv.Key)); // unlocked places out of reach are not there either
            lm.InitialiseAccessibleLocations(place); var fresh = new List<SerializableGuid>(); foreach (var kv in lm.m_locationidToLocation) if (!known.Contains(G(kv.Key))) fresh.Add(kv.Key);
            foreach (var g in fresh)
            {
                if (!lm.m_locationidToLocation.TryGetValue(g, out var l) || l == null) continue;
                UpdateMapPhaseOperation.PopulateLocation(l, game.m_npcSpawnPopulator, game.m_balancingData.m_worldDifficultyData, game.m_gameSaveSettingsController, Model.m_gameCycle.DaysPassed, true);
                UpdateMapPhaseOperation.UpdateLoot(l, game.m_lootManager, game.m_itemDegradationManager);
            }
            if (fresh.Count > 0) OutpostMod.Log.Msg("New places: " + string.Join(", ", fresh.Select(PlaceName)));
        }

        // ---------- the circle on the map ----------

        static readonly List<GameObject> circles = new();
        static void NoCircles() { foreach (var c in circles) if (c != null) UnityEngine.Object.Destroy(c); circles.Clear(); }
        static void IconsGonePrefix() { try { NoCircles(); } catch (Exception e) { OutpostMod.Complain("Circles: " + e); } }

        /// The map is dark outside of the circle, by a sheet with a hole. With outposts it needs one sheet with several holes, else every circle would darken the others:
        /// the holes are put into each other, and the sheet and the lines around the circles into the innermost.
        static void IconsPostfix(MapWorld __instance)
        {
            try
            {
                NoCircles(); Tongue.Look(); FindPosts(); ShowList(__instance); RectTransform like = null; foreach (var x in __instance.m_mapObjectUIs) if (x?.TryCast<MapIconCurrentShelterUI>() is { } mine) like = mine.m_radius;
                if (like == null) { if (posts.Count > 0) OutpostMod.Log.Warning("The map has no circle to copy."); return; }
                like.gameObject.SetActive(true); if (posts.Count == 0 || MapOf(home) is not { } from) return; // the game uses this sign again the next time
                var parent = __instance.m_mapIconsParent; var big = like.lossyScale; var small = parent.lossyScale; var holes = new List<RectTransform>(); Vector2 last = default;
                foreach (var d in posts.Select(MapOf).Prepend(from))
                {
                    if (d == null) continue; var r = Nursery(like.gameObject, "Outpost circle").transform.Cast<RectTransform>(); r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.localScale = Vector3.one; var at = new Vector2(d.MapPosition.x, d.MapPosition.y);
                    float grow = d.m_scavengeRadius / from.m_scavengeRadius; r.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, like.rect.width * grow); r.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, like.rect.height * grow);
                    if (holes.Count > 0) { r.SetParent(holes[^1], false); r.localPosition = at - last; for (int i = r.childCount - 1; i >= 0; i--) if (r.GetChild(i).name == "TintOverlay") UnityEngine.Object.DestroyImmediate(r.GetChild(i).gameObject); }
                    holes.Add(r); last = at;
                }
                foreach (var h in holes) if (h.Find("HoleOutline")?.GetComponent(Il2CppType.Of<UnityEngine.UI.Image>())?.TryCast<UnityEngine.UI.Image>() is { } line) line.enabled = false; // the game's own mask hides it too, but only after a moment
                var inner = holes[^1]; foreach (var h in holes) if (h != inner) for (int i = h.childCount - 1; i >= 0; i--) if (h.GetChild(i) is var c && !holes.Any(x => x.Pointer == c.Pointer)) c.SetParent(inner, true);
                var top = holes[0]; top.gameObject.SetActive(false); /* the masks measure themselves when they wake up: not before all is in place */ top.SetParent(parent, false); top.localScale = new Vector3(big.x / small.x, big.y / small.y, 1f); top.localPosition = new Vector3(from.MapPosition.x, from.MapPosition.y, 0f); top.SetAsFirstSibling(); like.gameObject.SetActive(false); top.gameObject.SetActive(true); circles.Add(top.gameObject);
            }
            catch (Exception e) { OutpostMod.Complain("Circles: " + e); }
        }

        /// The open map again, with what is new.
        static void DrawMapAgain(SerializableGuid show)
        {
            var world = UnityEngine.Object.FindAnyObjectByType(Il2CppType.Of<MapWorld>())?.TryCast<MapWorld>(); if (world == null) return;
            world.Cleanup(); world.PopulateIcons(); if (world.m_mapHud is { } hud && MapOf(show) is { } d && PlaceOf(show) is { } m) hud.PopulateLocationInfo(d, m);
            foreach (var x in world.m_mapObjectUIs) if (x?.MapLocationData is { } at && Same(at.Guid, show) && x.Selectable is { } sign && sign != null) { sign.Select(); break; } // the old sign was marked, and the gamepad needs one that is
        }
    }
}
