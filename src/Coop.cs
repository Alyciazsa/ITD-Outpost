using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ITDShared;
using Il2CppDRS.Game.Character.Operating;
using Il2CppDRS.Game.Character;
using Il2CppDRS.Game.ShelterStations;
using Il2CppDRS.Game.Survivor;
using UnityEngine;
using FlowManager = Il2CppPikPok.TreeFlowManager.FlowManager;
using SerializableGuid = Il2CppDRS.SerializableGuid.SerializableGuid;

namespace ITDOutpost
{
    /// <summary>
    /// Two players with the co-op mod "Dead Together". This mod does not need it and only talks to it when it is there.
    /// The host has the outposts. Player 2 plays in a copy of the host's world, sees them there, and can send the survivor they play:
    /// they plan it in their copy, and when they close the window the host's game does the same for real, or says why not.
    /// Whatever changes at an outpost is told to player 2. Time only goes by on the host's PC.
    /// </summary>
    static unsafe partial class Outpost
    {
        const byte Letter = 241; // Dead Together leaves numbers it does not know alone. 240 is AI Friend
        enum Mail : byte { Ask, State, Use, Answer, Back }

        static bool lookedForCoop; static Type online;
        static FieldInfo cLink, cRole;
        static AccessTools.FieldRef<bool> cTrip, cLive, cWatching, cForced; static AccessTools.FieldRef<int> cWorld; static AccessTools.FieldRef<float> cNextRoster, cNextRefusal;
        static AccessTools.FieldRef<SerializableGuid> cGuest; static AccessTools.FieldRef<List<SerializableGuid>> cAsleep; static AccessTools.FieldRef<Dictionary<string, SerializableGuid>> cBedOf;
        static Action cRelease; static Action<SerializableGuid> cTake; static Func<bool> cInShelter; static Func<SerializableGuid, bool> cWake; static Action<string> cSay;

        static object Link => online == null ? null : cLink.GetValue(null);
        static int Role => Link == null ? 0 : Convert.ToInt32(cRole.GetValue(null));
        /// Playing in the copy of somebody else's world.
        static bool Guest => Role == 2;
        static bool Meeting => Link != null && cLive() && !cTrip() && cInShelter() && AtTask;

        static void FindCoop()
        {
            if (lookedForCoop) return; lookedForCoop = true;
            var t = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "ITDCoop")?.GetType("ITDCoop.Online"); if (t == null) return;
            const BindingFlags All = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            try
            {
                FieldInfo Field(string name) => t.GetField(name, All) ?? throw new MissingFieldException(name);
                AccessTools.FieldRef<T> Ref<T>(string name) => AccessTools.StaticFieldRefAccess<T>(Field(name));
                MethodInfo Find(string name, int inputs) => t.GetMethods(All).FirstOrDefault(m => m.Name == name && !m.IsGenericMethod && m.GetParameters().Length == inputs) ?? throw new MissingMethodException(name);
                T Call<T>(string name, int inputs) where T : Delegate => (T)Find(name, inputs).CreateDelegate(typeof(T));
                cLink = Field("link"); cRole = Field("role"); cTrip = Ref<bool>("trip"); cLive = Ref<bool>("worldLive"); cWatching = Ref<bool>("watching"); cForced = Ref<bool>("forced"); cWorld = Ref<int>("worldId");
                cNextRoster = Ref<float>("nextRoster"); cNextRefusal = Ref<float>("nextRefusal"); cGuest = Ref<SerializableGuid>("guestSurvivor"); cAsleep = Ref<List<SerializableGuid>>("asleep"); cBedOf = Ref<Dictionary<string, SerializableGuid>>("bedOf");
                cRelease = Call<Action>("ReleasePuppetOnly", 0); cTake = Call<Action<SerializableGuid>>("TakeOrWatch", 1); cInShelter = Call<Func<bool>>("InShelter", 0); cWake = Call<Func<SerializableGuid, bool>>("Wake", 1);
                var mod = t.Assembly.GetType("ITDCoop.CoopMod"); var say = mod.GetMethod("Say", All, null, new[] { typeof(string) }, null) ?? throw new MissingMethodException("Say"); cSay = (Action<string>)say.CreateDelegate(typeof(Action<string>));
                harmony.Patch(Find("Read", 2), Mine(nameof(ReadPrefix)));
                harmony.Patch(Find("PromptWords", 0), null, Mine(nameof(PromptPostfix)));
                harmony.Patch(say, Mine(nameof(SaysPrefix)));
                harmony.Patch(AccessTools.Method(typeof(DelayedCraftingStation), nameof(DelayedCraftingStation.StopCrafting)), Mine(nameof(StopsPrefix)));
                harmony.Patch(AccessTools.Method(typeof(ShelterStationManager), nameof(ShelterStationManager.TryUnassignAndRefundCharacter)), new HarmonyMethod(AccessTools.Method(typeof(Outpost), nameof(OwnPlanPrefix)), Priority.First), null, null, Mine(nameof(OwnPlanFinalizer)), null);
                online = t; OutpostMod.Log.Msg("Works together with Dead Together.");
            }
            catch (Exception e) { OutpostMod.Log.Error("This Dead Together is not known, outposts only work without co-op: " + e.Message); }
        }

        /// What Dead Together shows: it has a line of its own on the screen.
        static void Tell(string text) => cSay(Tongue.T(text));

        // ---------- letters ----------

        static void Send(Mail what, Action<BinaryWriter> more = null)
        {
            var link = Link; if (link == null) return; var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write(cWorld()); w.Write((byte)what); more?.Invoke(w);
            var send = link.GetType().GetMethod("Send"); send.Invoke(link, new[] { Enum.ToObject(send.GetParameters()[0].ParameterType, Letter), m.ToArray() });
        }
        static void Write(BinaryWriter w, SerializableGuid g) => w.Write(G(g).ToByteArray());
        static SerializableGuid ReadId(BinaryReader r) => Id(new Guid(r.ReadBytes(16)));

        static bool ReadPrefix(object[] __args)
        {
            if (Convert.ToByte(__args[0]) != Letter) return true;
            try { Hear(new BinaryReader(new MemoryStream((byte[])__args[1]))); } catch (Exception e) { OutpostMod.Complain("A letter: " + e); }
            return false;
        }

        static void Hear(BinaryReader r)
        {
            int world = r.ReadInt32(); var what = (Mail)r.ReadByte(); if (world != cWorld() || Link == null) return;
            if (Guest)
            {
                if (what == Mail.State) heard = r.ReadBytes(r.ReadInt32());
                else if (what == Mail.Answer) HearAnswer(ReadId(r), r.ReadString());
                return;
            }
            if (what == Mail.Ask) { otherHasIt = true; told = null; nextTell = 0f; return; }
            if (!Meeting) { if (what == Mail.Use) Send(Mail.Answer, w => { w.Write(new byte[16]); w.Write("That is not possible now."); }); return; }
            if (what == Mail.Use)
            {
                var who = ReadId(r); string no; try { no = LetGuestWork(who, ReadId(r), (Kind)r.ReadByte(), r.ReadByte(), ReadId(r), ReadId(r)); } catch (Exception e) { OutpostMod.Complain("Player 2 at the outpost: " + e); no = "That is not possible now."; }
                TellState(); Send(Mail.Answer, w => { Write(w, who); w.Write(no ?? ""); }); // first how it is now, then the answer
            }
            else if (what == Mail.Back)
            {
                var who = ReadId(r); if (!cAsleep().Any(x => Same(x, who)) || !WorksAway(game.m_survivorManager.GetSurvivorById(who))) return;
                cWake(who); cNextRoster() = 0f; TellState();
            }
        }

        // ---------- the host ----------

        static bool otherHasIt; static byte[] told; static float nextTell;
        static void TellState() { told = StateNow(); Send(Mail.State, w => { w.Write(told.Length); w.Write(told); }); }

        /// Player 2 planned something for their survivor. The host's game does it with that survivor. Null: done, else why not.
        static string LetGuestWork(SerializableGuid id, SerializableGuid place, Kind kind, int slot, SerializableGuid recipe, SerializableGuid exchange)
        {
            const string No = "That is not possible now."; FindPosts();
            if (!Same(id, cGuest()) || !IsPost(place) || FacilitiesOf(place).FirstOrDefault(x => x.Kind == kind) is not { } f || game.m_survivorManager.GetSurvivorById(id) is not { } who || BodyOf(who) is not { } body || RemoteOf(place, f) is not { } r) return No;
            if (WorkerAt(place) is { } other) return $"{Tools.NameOf(other)} already works there."; if (Same(openAt, place) && FlowManager.Instance?.ActiveState?.name?.StartsWith("DelayedCrafting") == true) return "The host is planning there right now. Try again in a moment.";
            var craft = CraftOf(place, f); if (slot >= craft.m_selectedOperationGuids.Count || !Nothing(craft.m_selectedOperationGuids[slot]) || !Nothing(craft.m_selectedExchangeGuids[slot])) return "Something else is in work there.";
            var what = new Il2CppDRS.Game.Public.RecipeAndExchangeId(recipe, exchange); if (!r.Station.IsRecipeCraftable(what)) return "The materials for it are gone.";
            // the game works with the survivor that is played, so for this moment that is player 2's. The station has to look who stands at it, else it knows none of its recipes (they ask for skills)
            var people = game.m_playableCharacterManager; var mine = people.m_selectedCharacterRootCache; cForced() = true;
            try
            {
                people.m_selectedCharacterRootCache = body; r.Station.UpdateStationContext(); r.Station.StartCrafting(slot, 0, what);
            }
            finally { people.m_selectedCharacterRootCache = mine; cForced() = false; }
            if (!WorksAway(who)) return No;
            // the same as when player 2 goes to bed: they watch or take somebody else, and may call this one back
            cRelease(); cAsleep().Add(id); cBedOf()[Convert.ToHexString(G(id).ToByteArray())] = who.m_model.m_operationId; cGuest() = default; cNextRoster() = 0f; cNextRefusal() = Time.realtimeSinceStartup + 1f;
            Tell($"Player 2 sent {Tools.NameOf(who)} to {PlaceName(place)}."); return null;
        }

        /// The outposts, who is there, and what is in every slot.
        static byte[] StateNow()
        {
            FindPosts(); var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write((byte)posts.Count);
            foreach (var p in posts)
            {
                Write(w, p); var who = WorkerAt(p); Facility at = null; if (who != null) PostOf(who, out _, out at); Write(w, who?.m_guid ?? default); w.Write((byte)(at?.Kind ?? 0)); w.Write((byte)(who == null ? 0 : SeatOf(p, at, who)));
                foreach (var f in FacilitiesOf(p))
                {
                    var c = CraftOf(p, f); int n = c?.m_selectedOperationGuids.Count ?? 0; w.Write((byte)n);
                    for (int i = 0; i < n; i++) { var x = GrowsIn(c, i); w.Write((byte)(x != null ? 1 + LeftOf(x) : 0)); Write(w, x?.m_model.m_exchangeRecipeDefinitionGuid ?? c.m_selectedExchangeGuids[i]); Write(w, x?.m_model.m_exchangeDataGuid ?? c.m_selectedExchangeDataGuids[i]); }
                }
            }
            return m.ToArray();
        }
        static int SeatOf(SerializableGuid place, Facility f, Survivor who) { var jobs = SeatsOf(place, f)?.m_operationsSlots; for (int i = 0; jobs != null && i < jobs.Count; i++) if (Same(jobs[i], who.m_model.m_operationId)) return i; return 0; }

        // ---------- player 2 ----------

        static byte[] heard; static int askedWorld = -1; static float waitTill; static SerializableGuid sent;
        static bool applying;
        static SerializableGuid openAt; // the outpost whose window was opened last

        static void UpdateCoop()
        {
            FindCoop(); if (online == null) return;
            if (Link == null) { otherHasIt = false; told = heard = null; askedWorld = -1; sent = default; return; }
            if (!Meeting) { told = null; if (Guest) { heard = null; askedWorld = -1; sent = default; } return; }
            if (!Guest) { if (!otherHasIt || Time.realtimeSinceStartup < nextTell) return; nextTell = Time.realtimeSinceStartup + .3f; if (told == null || !StateNow().AsSpan().SequenceEqual(told)) TellState(); return; }

            if (askedWorld != cWorld()) { askedWorld = cWorld(); heard = null; sent = default; Send(Mail.Ask); }
            string screen = FlowManager.Instance?.ActiveState?.name; bool map = screen == "Map"; if (screen != "ShelterHud" && !map) return; // they still plan
            if (!Nothing(sent)) { if (Time.realtimeSinceStartup > waitTill) HearAnswer(sent, "The host does not answer."); return; }
            if (!cWatching() && game.m_survivorManager.GetSurvivorById(cGuest()) is { } me && PostOf(me, out var place, out var f))
            {
                int slot = SeatOf(place, f, me); var c = CraftOf(place, f); sent = me.m_guid; waitTill = Time.realtimeSinceStartup + 8f;
                Send(Mail.Use, w => { Write(w, me.m_guid); Write(w, place); w.Write((byte)f.Kind); w.Write((byte)slot); Write(w, c.m_selectedExchangeGuids[slot]); Write(w, c.m_selectedExchangeDataGuids[slot]); }); return;
            }
            if (heard is not { } now) return; heard = null; applying = true;
            try { Apply(new BinaryReader(new MemoryStream(now))); } finally { applying = false; }
            if (map && card != null) DrawMapAgain(card.m_locationId);
        }

        /// The host's answer. Without a reason it is done there too.
        static void HearAnswer(SerializableGuid who, string no)
        {
            if (Nothing(sent) || !Nothing(who) && !Same(who, sent)) return; var s = game.m_survivorManager.GetSurvivorById(sent); sent = default; if (s == null) return;
            if (no.Length > 0) { if (PostOf(s, out var p, out var f)) CallBack(s, BodyOf(s), p, f); Tell(no); return; }
            PostOf(s, out var place, out _); cTake(default); Tell($"{Tools.NameOf(s)} works at {PlaceName(place)} now. You are watching. Pick another one with the switch keys.");
        }

        /// Makes the copy of player 2 like the host's world.
        static void Apply(BinaryReader r)
        {
            var all = new List<(SerializableGuid Place, SerializableGuid Who, Kind At, int Seat, (int Left, SerializableGuid Recipe, SerializableGuid Exchange)[][] Slots)>();
            for (int n = r.ReadByte(); n > 0; n--)
            {
                var p = ReadId(r); var who = ReadId(r); var at = (Kind)r.ReadByte(); int seat = r.ReadByte();
                all.Add((p, who, at, seat, FacilitiesOf(p).Select(_ => Enumerable.Range(0, r.ReadByte()).Select(_ => ((int)r.ReadByte(), ReadId(r), ReadId(r))).ToArray()).ToArray()));
            }
            FindPosts(); foreach (var p in posts.ToArray()) if (!all.Any(x => Same(x.Place, p))) GiveUp(p);
            foreach (var x in all) if (!IsPost(x.Place) && ShelterOf(x.Place) is { } m) { m.m_persistedEvents.Add(Mark); OpenPlacesAround(x.Place); }
            FindPosts();
            foreach (var x in all)
            {
                var things = FacilitiesOf(x.Place);
                if (WorkerAt(x.Place) is { } there && PostOf(there, out _, out var at))
                {
                    var c = CraftOf(x.Place, at); int seat = SeatOf(x.Place, at, there); var want = x.Slots[Array.IndexOf(things, at)]; bool same = Same(there.m_guid, x.Who) && at.Kind == x.At && seat == x.Seat && seat < want.Length && Same(want[seat].Recipe, c.m_selectedExchangeGuids[seat]) && Same(want[seat].Exchange, c.m_selectedExchangeDataGuids[seat]);
                    if (!same) CallBack(there, BodyOf(there), x.Place, at);
                }
                for (int i = 0; i < things.Length; i++)
                {
                    var c = CraftOf(x.Place, things[i]); for (int k = 0; c != null && k < c.m_selectedOperationGuids.Count; k++)
                    {
                        var want = k < x.Slots[i].Length ? x.Slots[i][k] : default; var g = GrowsIn(c, k);
                        if (g != null && (want.Left == 0 || !Same(want.Recipe, g.m_model.m_exchangeRecipeDefinitionGuid))) { RemoteOf(x.Place, things[i])?.Station.StopCrafting(k, 0); g = null; }
                        if (want.Left == 0) continue; g ??= Grow(x.Place, things[i], k, want.Recipe, want.Exchange); if (g != null) g.m_model.m_assignedCyclesPassed = g.m_model.m_cyclesRequired - (want.Left - 1);
                    }
                }
                if (Nothing(x.Who) || WorkerAt(x.Place) != null || things.FirstOrDefault(t => t.Kind == x.At) is not { } f || game.m_survivorManager.GetSurvivorById(x.Who) is not { } who || BodyOf(who) is not { } body || RemoteOf(x.Place, f) is not { } remote) continue;
                var slot = x.Slots[Array.IndexOf(things, f)][x.Seat]; remote.Module.Cast<Il2CppDRS.Game.Environment.Interactable.Module.AssignmentModule.IInteractableAssignmentModule>().AssignCharacter(body, x.Seat, 0);
                CraftOf(x.Place, f).SetSelectedExchange(slot.Recipe, slot.Exchange, x.Seat, new Il2CppSystem.Collections.Generic.List<Il2CppDRS.Model.Summary.ItemAndCountModel>().Cast<Il2CppSystem.Collections.Generic.IReadOnlyList<Il2CppDRS.Model.Summary.ItemAndCountModel>>()); // the materials are taken in the host's world
                OutpostMod.Log.Msg($"In the host's world {Tools.NameOf(who)} works at {PlaceName(x.Place)}.");
            }
        }

        /// Lets the same grow in the copy of player 2, made the way the station does it. The host's world is sent before the work of the half day is done.
        static ExchangeOperation Grow(SerializableGuid place, Facility f, int slot, SerializableGuid recipe, SerializableGuid exchange)
        {
            if (RemoteOf(place, f) is not { } r || CraftOf(place, f) is not { } craft || !Nothing(craft.m_selectedOperationGuids[slot]) || r.Station.m_shelterStationBalancing.GetRecipeDefinitionForId<Il2CppDRS.Database.ShelterStations.DelayedRecipeDefinition>(recipe) is not { } what) return null;
            var id = SerializableGuid.NewGuid(); var model = new Il2CppDRS.Model.Operation.ExchangeOperationModel(id, what.RequiredCycles, recipe, exchange, place);
            var made = new ExchangeOperation(model, r.Station.m_shelterStationBalancing, r.Station.m_cycleEventsResultsModel, r.Station.m_locationsManager); if (!game.m_operationsManager.TryAddNewOperation(made.Cast<IOperation>(), model)) return null;
            craft.SetSelectedOperation(id, slot); OutpostMod.Log.Msg($"In the host's world {f.Kind} {slot + 1} of {PlaceName(place)} is in work."); return made;
        }

        /// What grows at an outpost is given up only by the host.
        static bool StopsPrefix(DelayedCraftingStation __instance, int __0)
        {
            try
            {
                if (applying || !Guest || remotes.Find(x => x.Station.Pointer == __instance.Pointer) is not { } r || GrowsIn(CraftOf(r.Place, r.Facility), __0) == null) return true;
                Tell("Only the host can do that."); return false;
            }
            catch (Exception e) { OutpostMod.Complain("Stopping: " + e); return true; }
        }

        /// While the window is open player 2 may take their own plan back. Dead Together leaves everything else to the host.
        static void OwnPlanPrefix(Survivor __0, ref bool __state)
        {
            try { if (online == null || cForced() || !Guest || __0 == null || !Same(__0.m_guid, cGuest()) || !WorksAway(__0)) return; cForced() = __state = true; }
            catch (Exception e) { OutpostMod.Complain("Taking a plan back: " + e); }
        }
        static void OwnPlanFinalizer(bool __state) { if (__state) cForced() = false; }

        // ---------- words of Dead Together that only fit a bed ----------

        const string WakeUp = "Wake up and play ";
        static void PromptPostfix(ref string __result) { try { if (__result?.StartsWith(WakeUp, StringComparison.Ordinal) != true) return; string name = __result[WakeUp.Length..]; if (Workers().Any(w => Tools.NameOf(w) == name)) __result = Tongue.T("Call back and play " + name); } catch (Exception e) { OutpostMod.Complain("The prompt: " + e); } }
        static void SaysPrefix(ref string __0)
        {
            try { if (__0 == "This survivor is sleeping." && looked() is { } at && game.m_survivorManager.GetSurvivorById(at) is { } s && PostOf(s, out var p, out _)) __0 = Tongue.T($"{Tools.NameOf(s)} works at {PlaceName(p)}."); }
            catch (Exception e) { OutpostMod.Complain("Words: " + e); }
            static SerializableGuid? looked() => online?.GetField("looking", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(null) as SerializableGuid?;
        }
    }
}
