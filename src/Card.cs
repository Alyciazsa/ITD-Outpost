using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using Il2CppDRS.Presentation.UI.Components;
using Il2CppDRS.Presentation.UI.Screens.Map;
using Il2CppInterop.Runtime;
using Il2CppPikPok.UI;
using ITDShared;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using LocationInfo = Il2CppDRS.Presentation.UI.Screens.Map.LocationInfo;
using SerializableGuid = Il2CppDRS.SerializableGuid.SerializableGuid;

namespace ITDOutpost
{
    /// <summary>The third tab on the card of a shelter, next to Scavenge and Shelter.</summary>
    static unsafe partial class Outpost
    {
        const float CardWide = 530f, Left0 = 40f, TextWide = 450f;

        static LocationInfo card; static AnimatedToggle tab; static RectTransform page; static LayoutElement pageSize; static ASmartText title, body; static GameObject nursery; static SerializableGuid opened;
        sealed class Row { internal RectTransform At; internal Image Icon; internal ASmartText Name, State; }
        static readonly List<Row> rows = new(); static readonly List<Button> buttons = new(); static readonly Action[] does = new Action[4];

        static void PatchCard(HarmonyLib.Harmony h) => h.Patch(AccessTools.Method(typeof(LocationInfo), nameof(LocationInfo.RefreshActiveTabContent)), null, Mine(nameof(CardPostfix)));

        /// The game has just shown the page of Scavenge or of Shelter. When the third tab is on, neither of them stays.
        static void CardPostfix(LocationInfo __instance) { try { ShowCard(__instance); } catch (Exception e) { OutpostMod.Complain("The card: " + e); } }

        static void ShowCard(LocationInfo info)
        {
            if (game == null || info == null || info.m_shelterTab == null) return; FindPosts(); if (card == null || card.Pointer != info.Pointer || tab == null || page == null) MakeCard(info);
            var place = info.m_locationId; bool may = ShelterOf(place) != null && !Same(place, home); if (tab.gameObject.activeSelf != may) tab.gameObject.SetActive(may);
            if (!Same(place, opened)) { opened = place; if (may && IsPost(place)) OpenTab(info); }
            bool mine = may && tab.m_IsOn; if (may && tab.gameObject.activeInHierarchy) tab.Refresh(); page.gameObject.SetActive(mine); foreach (var b in buttons) if (!mine) b.gameObject.SetActive(false); if (!mine) return;
            if (info.m_scavengeGroup != null) info.m_scavengeGroup.SetActive(false); if (info.m_moveShelterInfo != null) info.m_moveShelterInfo.gameObject.SetActive(false); if (info.m_moveShelterButton != null) info.m_moveShelterButton.gameObject.SetActive(false); info.ToggleScavengeButtons(false, false);
            FillPage(place);
        }

        /// An outpost shows its own tab first. The game has just chosen Shelter or Scavenge.
        static void OpenTab(LocationInfo info)
        {
            tab.SetIsOnWithoutNotify(true); if (info.m_locationTabGroup is { } g && g != null) g._FirstToggle_k__BackingField = tab; // a group that wakes up later turns on its first tab
            foreach (var x in new[] { info.m_scavengeTab, info.m_shelterTab }) if (x != null) { x.SetIsOnWithoutNotify(false); if (x.gameObject.activeInHierarchy) x.Refresh(); }
        }

        /// The card without tabs is another place: the game doesn't ask for a page then.
        static void UpdateCard()
        {
            bool open = page != null && card != null && page.gameObject.activeInHierarchy; UpdateKeys(open); UpdateList();
            if (card != null && (!card.gameObject.activeInHierarchy || card.m_locationTabGroup is { } t && t != null && !t.gameObject.activeSelf)) opened = default; // the next one is another place
            if (page == null || card == null || !page.gameObject.activeSelf) return;
            if (card.m_locationTabGroup is { } g && g != null && !g.gameObject.activeSelf) { page.gameObject.SetActive(false); foreach (var b in buttons) b.gameObject.SetActive(false); }
        }

        // ---------- making it ----------

        /// A copy that has not woken up yet: that comes when it gets its place.
        static GameObject Nursery(GameObject of, string name)
        {
            if (nursery == null) { nursery = new GameObject("Outpost nursery"); UnityEngine.Object.DontDestroyOnLoad(nursery); nursery.SetActive(false); }
            var go = UnityEngine.Object.Instantiate(of.Cast<UnityEngine.Object>(), nursery.transform, false).Cast<GameObject>(); go.name = name; return go;
        }

        /// A copy without the parts that would write the old text back or press it a second time.
        static GameObject Copy(GameObject of, string name)
        {
            var go = Nursery(of, name);
            foreach (var c in go.GetComponentsInChildren(Il2CppType.Of<MonoBehaviour>(), true)) if (c != null && c.GetIl2CppType().Name is var n && (n.StartsWith("Localise", StringComparison.Ordinal) || n == "SubmitResponseOnInputAction")) UnityEngine.Object.DestroyImmediate(c);
            return go;
        }

        static void Write(GameObject on, string text) { foreach (var x in on.GetComponentsInChildren(Il2CppType.Of<ASmartText>(), true)) x.Cast<ASmartText>().text = text; }

        static void MakeCard(LocationInfo info)
        {
            card = info; rows.Clear(); buttons.Clear();
            var t = Copy(info.m_shelterTab.gameObject, "OutpostTab"); tab = t.GetComponent(Il2CppType.Of<AnimatedToggle>()).Cast<AnimatedToggle>();
            tab.SetIsOnWithoutNotify(false); tab.m_onClick = new UnityEvent(); tab.m_onClick.AddListener((Action)(() => { try { if (card != null) card.RefreshActiveTabContent(false); } catch (Exception e) { OutpostMod.Complain("The tab: " + e); } }));
            void Label() => Write(t, Tongue.T("Outpost")); Label(); var parent = info.m_shelterTab.transform.parent; int at = info.m_shelterTab.transform.GetSiblingIndex(); t.transform.SetParent(parent, false); t.transform.SetSiblingIndex(at + 1); t.SetActive(true);
            foreach (var x in t.GetComponentsInChildren(Il2CppType.Of<ASmartText>(), true)) { Ui.Later(x.Cast<ASmartText>(), Label); break; }

            Ui.Letters(); page = Ui.Place(info.m_moveShelterInfo.transform.parent, "OutpostPage", 0f, 0f, CardWide, 200f); page.SetSiblingIndex(info.m_moveShelterInfo.transform.GetSiblingIndex() + 1);
            pageSize = page.gameObject.AddComponent(Il2CppType.Of<LayoutElement>()).Cast<LayoutElement>(); pageSize.preferredWidth = CardWide;
            title = Ui.Words(page, Left0, 14f, TextWide, 30f, 24, TextAnchor.MiddleLeft, Ui.Gold); body = Ui.Words(page, Left0, 50f, TextWide, 30f, 20, TextAnchor.UpperLeft, Ui.Paper); body.horizontalOverflow = Il2CppPikPok.UI.HorizontalWrapMode.Wrap;
            for (int i = 0; i < 2; i++)
            {
                var r = Ui.Place(page, "Facility", Left0, 0f, TextWide, 48f); var icon = Ui.Fill(Ui.Place(r, "Icon", 0f, 4f, 40f, 40f), Color.white); icon.preserveAspect = true;
                rows.Add(new Row { At = r, Icon = icon, Name = Ui.Words(r, 54f, 0f, TextWide - 54f, 25f, 21, TextAnchor.MiddleLeft, Ui.Paper), State = Ui.Words(r, 54f, 24f, TextWide - 54f, 22f, 18, TextAnchor.MiddleLeft, Ui.Faint) });
            }
            int behind = info.m_moveShelterButton.transform.GetSiblingIndex();
            for (int i = 0; i < does.Length; i++)
            {
                int me = i; var g = KeyButton(info.m_moveShelterButton.gameObject, "OutpostButton " + i, i); g.SetActive(false); var b = g.GetComponent(Il2CppType.Of<Button>()).Cast<Button>(); b.onClick = new Button.ButtonClickedEvent();
                b.onClick.AddListener((Action)(() => { try { does[me]?.Invoke(); } catch (Exception e) { OutpostMod.Complain("A button of the card: " + e); } })); g.transform.SetParent(info.m_moveShelterButton.transform.parent, false); g.transform.SetSiblingIndex(behind + 1 + i); buttons.Add(b);
            }
        }

        // ---------- what is on it ----------

        internal static string FacilityName(Facility f)
        {
            try { if (game.m_visualsData.m_shelterStationVisualDatabase.m_presentationData.TryGetValue(f.Station, out var p) && p != null) return new Il2CppPikPok.Localisation.LocalisedValue(p.m_displayNameKey).ToString(); } catch { }
            return f.Kind.ToString();
        }
        static Sprite FacilityIcon(Facility f) { try { return game.m_visualsData.m_shelterStationVisualDatabase.m_presentationData.TryGetValue(f.Station, out var p) && p != null ? p.m_icon : null; } catch { return null; } }

        /// What grows there, in one line.
        static string FacilityState(SerializableGuid place, Facility f)
        {
            var craft = CraftOf(place, f); int busy = 0, now = 0, next = int.MaxValue;
            for (int i = 0; craft != null && i < craft.m_selectedOperationGuids.Count; i++) if (GrowsIn(craft, i) is { } x) { busy++; next = Math.Min(next, LeftOf(x)); } else if (Nothing(craft.m_selectedOperationGuids[i]) && i < craft.m_selectedExchangeGuids.Count && !Nothing(craft.m_selectedExchangeGuids[i])) now++;
            if (busy == 0) return now > 0 ? "The work begins in this phase." : "Empty"; if (next <= 0) return "Ready. It comes home at the start of the next day.";
            return busy == 1 ? next == 1 ? "1 in work. Ready after the next phase." : $"1 in work. Ready in {next} phases." : next == 1 ? $"{busy} in work. The first is ready after the next phase." : $"{busy} in work. The first is ready in {next} phases.";
        }

        /// As in the game's own windows: the costs come back only as long as the work has not begun.
        static string WhatIsLost(SerializableGuid place, string worker)
        {
            bool grows = FacilitiesOf(place).Any(f => CraftOf(place, f) is { } c && Enumerable.Range(0, c.m_selectedOperationGuids.Count).Any(i => GrowsIn(c, i) != null));
            return (worker.Length > 0 ? $"{worker} comes back, and the costs are refunded.\n" : "") + (grows ? "What is already in work there is lost, and its costs are not refunded.\n" : "");
        }

        static void FillPage(SerializableGuid place)
        {
            var all = FacilitiesOf(place); var no = WhyNot(place); bool post = no == No.Already; string head, say; var todo = new List<(string Text, Action Do)>(); var who = post ? WorkerAt(place) : null; var me = Selected; bool guest = Guest;
            string has = string.Join(", ", all.Select(FacilityName));
            if (post)
            {
                head = "Your outpost"; string name = who == null ? "" : Tools.NameOf(who);
                say = who != null ? $"{name} works here until the next phase." : all.Length == 0 ? "The places around it are in reach." : "Send one survivor from the map table. They need no scavenger place.";
                if (who == null || me != null && Same(who.m_guid, me.m_guid)) foreach (var f in all) { var it = f; todo.Add((FacilityName(it), () => OpenFromCard(place, it))); }
                if (who != null && !guest) todo.Add(($"Call {name} back", () => { if (WorkerAt(place) is { } w && PostOf(w, out var p, out var f)) CallBack(w, BodyOf(w), p, f); DrawMapAgain(place); }));
                if (who != null && guest && cAsleep().Any(x => Same(x, who.m_guid))) todo.Add(($"Call {name} back", () => Send(Mail.Back, w => Write(w, who.m_guid))));
                if (!guest) todo.Add(("Remove outpost", () => Popup.Ask("Remove outpost", WhatIsLost(place, name) + "The house stays empty, and it can be your outpost again.", "Remove", "Keep", () => { GiveUp(place); DrawMapAgain(place); })));
            }
            else
            {
                head = no is No.Nothing && !guest ? "Can be an outpost" : "Outpost";
                say = guest ? "Only the host sets up outposts." : no switch
                {
                    No.Nothing => all.Length > 0 ? "One survivor can work here from your map table, and the places around it come into reach." : "The places around it come into reach. There is nothing to work with here.",
                    No.Full => Most == 1 ? "You already have an outpost. A better map table allows a second one." : "You already have two outposts.",
                    _ => "Clear this place first, the same as for moving in.",
                };
                if (no == No.Nothing && !guest && RoomOf(place) is > 0 and var more) say += $"\nIt adds {more} to the survivor limit of your shelter.";
                if (no == No.Nothing && !guest) todo.Add(("Set as outpost", () => { Found(place); DrawMapAgain(place); }));
            }
            Ui.Fit(title, head, 24, TextWide); void Say() => body.text = string.Join("\n", say.Split('\n').Select(Tongue.T)); Say(); Ui.Later(body, Say); float y = 50f + Math.Max(24f, body.preferredHeight) + 14f; body.rectTransform.sizeDelta = new Vector2(TextWide, y - 64f);
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i]; r.At.gameObject.SetActive(i < all.Length); if (i >= all.Length) continue; r.At.anchoredPosition = new Vector2(Left0, -y); y += 56f;
                r.Icon.sprite = FacilityIcon(all[i]); r.Icon.enabled = r.Icon.sprite != null; r.Name.text = FacilityName(all[i]); Ui.Fit(r.State, post ? FacilityState(place, all[i]) : "Not in use", 18, TextWide - 54f);
            }
            pageSize.minHeight = pageSize.preferredHeight = y + 10f;
            for (int i = 0; i < buttons.Count; i++) { bool on = i < todo.Count; does[i] = on ? todo[i].Do : null; buttons[i].gameObject.SetActive(on); if (on) Label(i, Tongue.T(todo[i].Text)); }
            LayoutRebuilder.MarkLayoutForRebuild(card.transform.Cast<RectTransform>());
        }

        static void OpenFromCard(SerializableGuid place, Facility f) { if (!Open(place, f)) OutpostMod.Log.Warning($"The {f.Kind} of {PlaceName(place)} did not open."); }

    }
}
