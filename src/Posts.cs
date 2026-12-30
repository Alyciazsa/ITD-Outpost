using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppDRS.Database.Levels.Map;
using Il2CppDRS.Game;
using Il2CppDRS.Game.Survivor;
using Il2CppDRS.Model;
using Il2CppDRS.Model.Environment.Interactables;
using Il2CppDRS.Model.Location;
using Il2CppInterop.Runtime;
using UnityEngine;
using StationShown = Il2CppDRS.Database.Visuals.Locations.ShelterLocationPresentationData.ShelterLocationStationPresentationData;
using SerializableGuid = Il2CppDRS.SerializableGuid.SerializableGuid;

namespace ITDOutpost
{
    /// <summary>Which shelters are outposts, and what they have. An outpost is marked in the saved game with a number of this mod, in the list of things that happened at that place.</summary>
    static unsafe partial class Outpost
    {
        internal enum Kind { Garden, Water, Distillery }

        /// A garden, rain collector or distillery that stands in a shelter.
        internal sealed class Facility
        {
            internal Kind Kind; internal int Level; internal SerializableGuid Thing;
            internal SerializableGuid Station => Id(Kind switch { Kind.Garden => "569019ecdfd6380ab72b7084b1b82b06", Kind.Water => "0de4996c41c9354aef3da0d29f9147ac", _ => "a04fa6dd48c5aa79fc9b9697306cf6e5" });
            internal SerializableGuid Definition => Id(Kind switch { Kind.Garden => "d72ad754dabf9fa38120afb33539a00c", Kind.Water => "c25cbd65b9fef1b8d85a8415ed2857ae", _ => "e9b927abb45eaa46b7650393a96ac8f2" });
            internal SerializableGuid Module => Id(Kind switch { Kind.Garden => "b840ca5b388e89760beb78cd1330d99a", Kind.Water => "8fe9f683780af6815bb440b81ab3a8bf", _ => "9e0325f647a01f79f5876fc4887d609b" });
        }

        static readonly SerializableGuid Seats = Id("69d54c2be496e2b1f58490f670b1cf34"), Beginning = Id("5fdff06e095435b4386a306a8d318520"), Mark = Id("4f7574706f7374204d6f64206f662041"), Day = Id("9b8baece477cab638a358a60f7bf0454");

        static readonly Dictionary<Guid, Facility[]> facilities = new(); static IntPtr facilitiesOf;

        /// What the game itself shows as "Shelter Features" on the map.
        internal static Facility[] FacilitiesOf(SerializableGuid place)
        {
            if (Places is not { } all) return Array.Empty<Facility>(); if (facilitiesOf != all.Pointer) { facilities.Clear(); facilitiesOf = all.Pointer; }
            if (facilities.TryGetValue(G(place), out var known)) return known; if (game.m_visualsData?.m_locationPresentationDatabase is not { } shown) return Array.Empty<Facility>();
            var made = new List<Facility>();
            if (shown.TryGetShelterStationLevels(place, out var levels) && levels?.TryCast<Il2CppSystem.Collections.Generic.List<StationShown>>() is { } list)
                foreach (var l in list) foreach (var k in new[] { Kind.Garden, Kind.Water, Kind.Distillery }) { var f = new Facility { Kind = k }; if (Same(l.StationGuid, f.Station)) { f.Level = l.DisplayLevel; made.Add(f); } }
            made.Sort((a, b) => a.Kind.CompareTo(b.Kind)); var found = made.ToArray(); foreach (var f in found) f.Thing = NumberOf(place, f); facilities[G(place)] = found; return found;
        }

        /// The numbers of these things in the houses, read out of the scenes (game version 0.20.1). The game has them only while the house is loaded, and with them the plants are still in the garden after moving in.
        /// It does not say which shelter has what: that is what FacilitiesOf reads. For a house that is not in this list the mod makes a number of its own.
        static readonly Dictionary<Guid, (Kind Kind, string Thing)[]> numbers = new()
        {
            [G("7527354a744bf0abd388d016bcbd58ad")] = new[] { (Kind.Water, "0fd1911573e85847592a936ac0553c44") },                                                          // Galaxy Zone Arcade
            [G("c1aff3fa274e03709d0269b974d0d54c")] = new[] { (Kind.Distillery, "d2c2cfb236010605b3c06d5b359bdf80") },                                                     // Kinski Foundation Gallery
            [G("192a6becaccd00657693083a214613e8")] = new[] { (Kind.Garden, "da550d0afceb4d3e2f88ca727fc73327") },                                                         // Aunty Mae's Diner
            [G("959252f093361bfb4163fb75974ea9c0")] = new[] { (Kind.Garden, "e4e972f80d32bdcf74bf459c9834f46a"), (Kind.Distillery, "129b5d7eae5d5262ff10ca580f732cb7") }, // Thirty Ought Six Bar
            [G("db7836b492a058044109040c1b2b20b3")] = new[] { (Kind.Garden, "c8086968e6eea02eb348dac52ea3559f") },                                                         // Texway Gas
            [G("8afa138657669c1adf6df936530852f9")] = new[] { (Kind.Water, "ff35999485e82436fc85e4fa5c0e73ad") },                                                          // Ashby Hoarder's House
            [G("f09922c40ac5758017850b67ee23b4de")] = new[] { (Kind.Garden, "24317d421cceccc35a4095330d07e647"), (Kind.Water, "e935e5c072df84a9d6cd965a4fdea9a8") },      // Texas Sport Supply
            [G("49f47e7039d650f9bfd553566fd2bc23")] = new[] { (Kind.Garden, "82829590c4065ff5dfc6003adc234d11"), (Kind.Water, "a972c9e0f7ffca2bc0e32093be0273b6") },      // Stanton & Sons Meats
            [G("d40ca60d9c50fba3eeadc19ee80ee114")] = new[] { (Kind.Garden, "46ed26a05679f723bd09c0d0d9a0a3ee"), (Kind.Water, "e41c7d7ecd9a899d16d1f7b2cf73f32a") },      // Fitzgerald House
            [G("bc3e2ff30041e0040252ae7f4ec3c3f0")] = new[] { (Kind.Garden, "d1a3658774a55e2a55b5a030d33bf4f0"), (Kind.Water, "7678fd9af7ba1423fdee434c8e1369c9") },      // 14 Everton Avenue
        };

        static SerializableGuid NumberOf(SerializableGuid place, Facility f)
        {
            if (numbers.TryGetValue(G(place), out var known)) foreach (var x in known) if (x.Kind == f.Kind) return Id(x.Thing);
            byte[] a = G(place).ToByteArray(), b = G(f.Definition).ToByteArray(); for (int i = 0; i < a.Length; i++) a[i] ^= b[i]; return Id(new Guid(a));
        }

        static Guid G(string hex) => new(Convert.FromHexString(hex));
        static Guid G(SerializableGuid g) => *(Guid*)&g;
        static SerializableGuid Id(string hex) { var g = G(hex); return *(SerializableGuid*)&g; }
        static SerializableGuid Id(Guid g) => *(SerializableGuid*)&g;
        static bool Same(SerializableGuid a, SerializableGuid b) => *(Guid*)&a == *(Guid*)&b;
        static bool Nothing(SerializableGuid a) => *(Guid*)&a == Guid.Empty;

        // ---------- the running game ----------

        static GameMain game;
        static GameModel Model => game?.m_gameSave == null ? null : game.GameModel; // while a game loads there is none
        static LocationsModel Places => Model?.m_locations;
        static bool IsDay => Model?.m_gameCycle is { } c && Same(c.CurrentCycleGuid, Day);

        static LocationModel PlaceOf(SerializableGuid id) => Places?.m_locationModels is { } all && all.TryGetValue(id, out var m) ? m?.TryCast<LocationModel>() : null;
        static ShelterLocationModel ShelterOf(SerializableGuid id) => PlaceOf(id)?.TryCast<ShelterLocationModel>();
        static MapShelterLocationData MapOf(SerializableGuid id) => game?.m_mapData?.m_mapLocationsDictionary is { } all && all.TryGetValue(id, out var d) ? d?.TryCast<MapShelterLocationData>() : null;
        static Survivor Selected => Model is { } m && !Nothing(m.SelectedSurvivorId) ? game.m_survivorManager?.GetSurvivorById(m.SelectedSurvivorId) : null;

        internal static string PlaceName(SerializableGuid place)
        {
            try { if (game.m_visualsData.m_locationPresentationDatabase.TryGetLocationTexts(place, out var t) && t != null) return new Il2CppPikPok.Localisation.LocalisedValue(t.m_displayNameKey).ToString(); } catch { }
            return "?";
        }

        // ---------- the outposts ----------

        static readonly List<SerializableGuid> posts = new();
        static IntPtr postsOf; static float nextPosts; static int lookedForGame;
        static SerializableGuid home;

        static bool IsPost(SerializableGuid place) { foreach (var p in posts) if (Same(p, place)) return true; return false; }

        /// Reads them out of the running game. A shelter that you moved into is no outpost any more.
        static void FindPosts()
        {
            if (game == null && lookedForGame != Time.frameCount) { lookedForGame = Time.frameCount; game = UnityEngine.Object.FindAnyObjectByType(Il2CppType.Of<GameMain>())?.TryCast<GameMain>(); } // a loaded game asks before the next look
            nextPosts = Time.unscaledTime + .5f; posts.Clear();
            if (Places is not { } all || all.m_locationModels == null) { postsOf = IntPtr.Zero; NoRoom(); return; }
            postsOf = all.Pointer; home = all.CurrentShelterLocationGuid; if (Nothing(home)) { NoRoom(); return; }
            foreach (var kv in all.m_locationModels)
            {
                if (kv.Value?.TryCast<LocationModel>()?.m_persistedEvents is not { } marks || marks.Count == 0 || !marks.Contains(Mark)) continue;
                if (Same(kv.Key, home)) { marks.Remove(Mark); OutpostMod.Log.Msg($"You live in {PlaceName(kv.Key)} now, it is no outpost any more."); }
                else posts.Add(kv.Key);
            }
            posts.Sort((a, b) => G(a).CompareTo(G(b))); MakeRoom(); QuietAfterLoading();
        }

        /// One outpost, two with the better map table.
        internal static int Most => Math.Max(1, Table()?.StationLevel + 1 ?? 1) is var n && n > 2 ? 2 : n;

        enum No { Nothing, Home, Already, NotCleared, NotThere, Full }

        static No WhyNot(SerializableGuid place)
        {
            if (Same(place, home)) return No.Home; if (IsPost(place)) return No.Already;
            if (ShelterOf(place) is not { } m || !Places.IsLocationUnlocked(place) || m.Unavailable) return No.NotThere;
            if (!m.Cleared || !m.Discovered) return No.NotCleared; // the same as for moving in
            return posts.Count >= Most ? No.Full : No.Nothing;
        }

        internal static bool Found(SerializableGuid place)
        {
            FindPosts(); if (WhyNot(place) is var no && no != No.Nothing) { OutpostMod.Log.Msg($"{PlaceName(place)} can't be an outpost: {no}"); return false; }
            ShelterOf(place).m_persistedEvents.Add(Mark); FindPosts(); BringThings(); OutpostMod.Log.Msg($"{PlaceName(place)} is an outpost now ({posts.Count} of {Most}).");
            OpenPlacesAround(place); return true;
        }

        /// Whoever is there comes back with the materials. What grows there already is lost, the same as when the player cancels it in the game's own window.
        internal static void GiveUp(SerializableGuid place)
        {
            FindPosts(); if (!IsPost(place)) return;
            foreach (var f in FacilitiesOf(place)) { EmptyAll(place, f); TakeAway(f); }
            ShelterOf(place).m_persistedEvents.Remove(Mark); FindPosts(); OutpostMod.Log.Msg($"{PlaceName(place)} is no outpost any more.");
        }

        // ---------- what is saved about a facility ----------

        static InteractableModel ThingOf(SerializableGuid place, Facility f, bool make)
        {
            if (PlaceOf(place) is not { m_interactables: { } all } m) return null; if (all.TryGetValue(f.Thing, out var t) && t != null) return t; if (!make) return null;
            m.TryGetOrCreateInteractableModelWithId(f.Thing, f.Definition, out t); t.m_activeStateId = Beginning; return t; // the same as when the game loads the shelter for the first time
        }

        static InteractableMultiAssignmentModel SeatsOf(SerializableGuid place, Facility f, bool make = false)
        {
            if (ThingOf(place, f, make)?.m_moduleModels is not { } parts) return null; if (parts.TryGetValue(Seats, out var p) && p?.TryCast<InteractableMultiAssignmentModel>() is { } s) return s; if (!make) return null;
            var n = new InteractableMultiAssignmentModel(Seats, 1); parts[Seats] = n; return n;
        }

        static DelayedCraftingModuleModel CraftOf(SerializableGuid place, Facility f, bool make = false)
        {
            if (ThingOf(place, f, make)?.m_moduleModels is not { } parts) return null; if (parts.TryGetValue(f.Module, out var p) && p?.TryCast<DelayedCraftingModuleModel>() is { } c) return c; if (!make) return null;
            var n = new DelayedCraftingModuleModel(f.Module); parts[f.Module] = n; return n;
        }

        /// Who works at an outpost, by the job in the saved game.
        static bool PostOf(Survivor s, out SerializableGuid place, out Facility facility)
        {
            place = default; facility = null; if (s?.m_model is not { } m || posts.Count == 0) return false; var job = m.m_operationId; if (Nothing(job)) return false;
            foreach (var p in posts) foreach (var f in FacilitiesOf(p)) if (SeatsOf(p, f)?.m_operationsSlots is { } jobs) for (int i = 0; i < jobs.Count; i++) if (Same(jobs[i], job)) { place = p; facility = f; return true; }
            return false;
        }
        static bool WorksAway(Survivor s) => PostOf(s, out _, out _);

        static Survivor WorkerAt(SerializableGuid place)
        {
            if (game?.m_survivorManager?.m_idToCharacter is not { } people) return null;
            foreach (var kv in people) if (PostOf(kv.Value, out var p, out _) && Same(p, place)) return kv.Value;
            return null;
        }

        static List<Survivor> Workers()
        {
            var all = new List<Survivor>(); if (posts.Count > 0 && game?.m_survivorManager?.m_idToCharacter is { } people) foreach (var kv in people) if (WorksAway(kv.Value)) all.Add(kv.Value);
            all.Sort((a, b) => G(a.m_guid).CompareTo(G(b.m_guid))); return all;
        }
        static bool SomewhereFree() { foreach (var p in posts) if (FacilitiesOf(p).Length > 0 && WorkerAt(p) == null) return true; return false; }

        // ---------- every frame ----------

        /// The part of the phase in which the player gives out the work. Not while a saved game puts everybody back to theirs.
        static bool AtTask => game?.m_gameCycleManager?.m_currentCycle?.m_currentPhase?.GetIl2CppType().Name == "GamePhaseShelterTask";

        internal static void Update()
        {
            if (game == null) { posts.Clear(); NoRoom(); if (Time.frameCount % 60 == 0) game = UnityEngine.Object.FindAnyObjectByType(Il2CppType.Of<GameMain>())?.TryCast<GameMain>(); return; }
            if (Time.unscaledTime >= nextPosts || (Places?.Pointer ?? IntPtr.Zero) != postsOf) FindPosts();
            try { UpdateCoop(); } catch (Exception e) { OutpostMod.Complain("Co-op: " + e); } Popup.Update(); UpdateCard(); ITDShared.Ui.KeepLanguage();
        }
    }
}
