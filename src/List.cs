using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppDRS.Presentation.UI.Screens.Map;
using Il2CppInterop.Runtime;
using Il2CppPikPok.UI;
using ITDShared;
using UnityEngine;
using UnityEngine.UI;
using SerializableGuid = Il2CppDRS.SerializableGuid.SerializableGuid;

namespace ITDOutpost
{
    /// <summary>A card at the top left of the map with all your outposts. A click shows that shelter on the map and opens its tab.</summary>
    static unsafe partial class Outpost
    {
        const float ListWide = 400f, ListRow = 66f, ListHead = 52f;

        sealed class Entry { internal RectTransform At; internal Image Icon; internal ASmartText Name, State; internal SerializableGuid Place; }
        static RectTransform list; static MapWorld listMap; static ASmartText listRoom; static readonly List<Entry> entries = new(); static float nextList;

        /// The map has been drawn, with every sign on it.
        static void ShowList(MapWorld map)
        {
            listMap = map; if (map.m_mapHud is not { } hud || hud == null) return; if (list == null) { if (posts.Count == 0) return; MakeList(hud); }
            FillList();
        }

        static void MakeList(MapHud hud)
        {
            entries.Clear(); Ui.Letters(); list = Ui.Place(hud.transform, "OutpostList", 40f, 200f, ListWide, ListHead); Ui.Fill(list, new Color(Ui.Sheet.r, Ui.Sheet.g, Ui.Sheet.b, .88f), Ui.Round(false), true);
            if (hud.transform.Find("Header") is { } head && head != null) list.SetSiblingIndex(head.GetSiblingIndex() + 1); // below what the game lays over the whole map
            var title = Ui.Words(list, 20f, 10f, ListWide - 40f, 32f, 24, TextAnchor.MiddleLeft, Ui.Gold); Ui.Fit(title, "Your outposts", 24, ListWide - 40f);
            listRoom = Ui.Words(list, 20f, 0f, ListWide - 40f, 24f, 17, TextAnchor.MiddleLeft, Ui.Paper);
        }

        static Entry MakeEntry(int n)
        {
            var r = Ui.Place(list, "Outpost " + n, 10f, ListHead + n * ListRow, ListWide - 20f, ListRow - 8f); var e = new Entry { At = r }; float wide = ListWide - 20f, high = ListRow - 8f;
            Ui.Fill(r, Ui.Plate, Ui.Round(false), true); var line = Ui.Fill(Ui.Place(r, "Line", 0f, 0f, wide, high), Color.white, Ui.Round(true));
            var b = r.gameObject.AddComponent(Il2CppType.Of<Button>()).Cast<Button>(); b.targetGraphic = line; Ui.Tint(b, new Color(.55f, .52f, .48f, .8f), Ui.Gold); b.navigation = new Navigation { mode = Navigation.Mode.None }; // the gamepad goes from sign to sign on the map
            b.onClick.AddListener((Action)(() => { try { GoTo(e.Place); } catch (Exception x) { OutpostMod.Complain("The list: " + x); } }));
            e.Icon = Ui.Fill(Ui.Place(r, "Icon", 10f, 9f, 40f, 40f), new Color(.94f, .94f, .86f)); e.Icon.preserveAspect = true;
            e.Name = Ui.Words(r, 60f, 6f, wide - 72f, 26f, 21, TextAnchor.MiddleLeft, Ui.Paper); e.State = Ui.Words(r, 60f, 31f, wide - 72f, 22f, 17, TextAnchor.MiddleLeft, Ui.Faint); return e;
        }

        static AMapObjectUI SignOf(SerializableGuid place)
        {
            if (listMap == null || listMap.m_mapObjectUIs is not { } all) return null;
            foreach (var x in all) if (x != null && x.MapLocationData is { } at && Same(at.Guid, place)) return x;
            return null;
        }

        /// One line about a whole outpost: who is there, else what is ready first.
        static string PostState(SerializableGuid place)
        {
            if (WorkerAt(place) is { } who) return $"{Tools.NameOf(who)} works here until the next phase."; var all = FacilitiesOf(place); if (all.Length == 0) return "The places around it are in reach.";
            int first = int.MaxValue; var best = all[0]; foreach (var f in all) if (CraftOf(place, f) is { } c) for (int i = 0; i < c.m_selectedOperationGuids.Count; i++) if (GrowsIn(c, i) is { } x && LeftOf(x) is var left && left < first) { first = left; best = f; }
            var said = FacilityState(place, best); return said == "Empty" ? "Nothing in work." : said;
        }

        static void FillList()
        {
            if (list == null) return; bool any = posts.Count > 0; if (list.gameObject.activeSelf != any) list.gameObject.SetActive(any); if (!any) return;
            while (entries.Count < posts.Count) entries.Add(MakeEntry(entries.Count)); float end = ListHead + posts.Count * ListRow; bool room = moreCrowded > 0; if (listRoom.gameObject.activeSelf != room) listRoom.gameObject.SetActive(room);
            list.sizeDelta = new Vector2(ListWide, end + (room ? 34f : 2f)); if (room) { listRoom.rectTransform.anchoredPosition = new Vector2(20f, -end); Ui.Fit(listRoom, $"+{moreCrowded} to the survivor limit of your shelter", 17, ListWide - 40f); }
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i]; bool on = i < posts.Count; if (e.At.gameObject.activeSelf != on) e.At.gameObject.SetActive(on); if (!on) continue; e.Place = posts[i];
                var picture = SignOf(e.Place)?.TryCast<MapIconUI>()?.m_locationImage?.sprite; if (e.Icon.sprite != picture) e.Icon.sprite = picture; e.Icon.enabled = picture != null; // the game loads it a moment later
                float wide = ListWide - 92f; Ui.Fit(e.Name, PlaceName(e.Place), 21, wide); Ui.Fit(e.State, PostState(e.Place), 17, wide);
            }
        }

        /// The same as a click on its sign, and its tab is open.
        static void GoTo(SerializableGuid place) { if (SignOf(place) is not { } sign) return; opened = default; sign.MapIconSelected(); if (sign.Selectable is { } s && s != null) s.Select(); }

        static void UpdateList()
        {
            if (Time.unscaledTime < nextList) return; nextList = Time.unscaledTime + .3f;
            if (listMap != null && listMap.m_mapObjectUIs is { Count: > 0 } && listMap.m_mapHud is { } hud && hud != null && hud.gameObject.activeInHierarchy) ShowList(listMap);
        }
    }
}
