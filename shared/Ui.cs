using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppPikPok.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ITDShared
{
    /// <summary>
    /// Parts for windows that the game has nothing to copy for: a dark sheet over the screen, buttons and texts in the game's letters.
    /// Places are counted from the top left corner of the part they lie in, on a screen of 1920 x 1080.
    /// </summary>
    static class Ui
    {
        internal static readonly Color Gold = new(.91f, .64f, .23f), Paper = new(.93f, .91f, .87f), Faint = new(.62f, .59f, .55f), Sheet = new(.085f, .075f, .085f), Plate = new(.15f, .14f, .15f), Shade = new(0f, 0f, 0f, .72f), Good = new(.55f, .8f, .35f), Bad = new(.87f, .36f, .28f), Warn = new(.95f, .56f, .26f);

        internal static RectTransform Place(Transform parent, string name, float x, float y, float wide, float high)
        {
            var r = new GameObject(name).AddComponent(Il2CppType.Of<RectTransform>()).Cast<RectTransform>(); r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(wide, high); return r;
        }

        internal static Image Fill(RectTransform r, Color color, Sprite shape = null, bool stops = false)
        {
            var i = r.gameObject.AddComponent(Il2CppType.Of<Image>()).Cast<Image>(); i.color = color; i.raycastTarget = stops; if (shape != null) { i.sprite = shape; i.type = Image.Type.Sliced; } return i;
        }

        // ---------- the game's letters ----------

        static ASmartText like; static string letters; static float letterNext; static GameObject likeHome;

        /// Which letters the main menu writes in: straight ones. Every session begins there. Every frame until they are known.
        internal static void LearnLetters()
        {
            if (letters != null || Time.realtimeSinceStartup < letterNext) return; letterNext = Time.realtimeSinceStartup + 1f;
            foreach (var x in OnScreen()) for (var up = x.transform.parent; up != null; up = up.parent) if (up.name == "WhatsNew") { letters = FontOf(x); return; }
        }

        static string FontOf(ASmartText t) => t.TryCast<SmartText>() is { } s ? !string.IsNullOrEmpty(s.globalFont) ? s.globalFont : s.font?.name : null;
        static IEnumerable<ASmartText> OnScreen() => Tools.All<ASmartText>().Where(x => x != null && x.gameObject.scene.IsValid() && x.name != "inlineImages" && !x.transform.root.name.StartsWith("ITD"));

        /// Finds a text of the game to make copies of. It has to be one that is there now: when the game leaves a scene it unloads what the texts of that scene are made of.
        internal static bool Letters()
        {
            LearnLetters(); if (likeHome == null) { likeHome = new GameObject("ITD letters"); UnityEngine.Object.DontDestroyOnLoad(likeHome); likeHome.SetActive(false); }
            foreach (var x in OnScreen().OrderBy(x => letters != null && FontOf(x) == letters ? 0 : 1).ThenBy(x => x.GetComponents(Il2CppType.Of<Component>()).Length + x.transform.childCount).Take(12))
            {
                GameObject go = null;
                try
                {
                    go = UnityEngine.Object.Instantiate(x.gameObject.Cast<UnityEngine.Object>(), likeHome.transform, false).Cast<GameObject>(); go.name = "Words"; var t = go.GetComponent(Il2CppType.Of<ASmartText>())?.TryCast<ASmartText>(); if (t is null) { UnityEngine.Object.Destroy(go); continue; }
                    foreach (var c in go.GetComponents(Il2CppType.Of<MonoBehaviour>())) if (c is not null && c.Pointer != t.Pointer) UnityEngine.Object.DestroyImmediate(c);
                    for (int i = go.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(go.transform.GetChild(i).gameObject);
                    t.enabled = true; go.SetActive(true); if (like != null) UnityEngine.Object.Destroy(like.gameObject); like = t; return true;
                }
                catch (Exception e) { if (go != null) UnityEngine.Object.Destroy(go); Tools.Log("No letters from " + x.name + ": " + e.Message); }
            }
            return false;
        }


        internal static ASmartText Words(Transform parent, float x, float y, float wide, float high, int size, TextAnchor at, Color color, string text = "")
        {
            var go = UnityEngine.Object.Instantiate(like.gameObject.Cast<UnityEngine.Object>(), parent, false).Cast<GameObject>(); go.name = "Words"; var t = go.GetComponent(Il2CppType.Of<ASmartText>()).Cast<ASmartText>();
            t.raycastTarget = false; t.alignment = at; t.fontSize = size; t.fontStyle = FontStyle.Normal; t.resizeTextForBestFit = false; t.lineSpacing = 1f; t.alignByGeometry = false; t.color = color; t.horizontalOverflow = Il2CppPikPok.UI.HorizontalWrapMode.Overflow; t.verticalOverflow = UnityEngine.VerticalWrapMode.Overflow; t.text = Tongue.T(text); if (text.Length > 0) Later(t, () => t.text = Tongue.T(text));
            var r = t.transform.Cast<RectTransform>(); r.localScale = Vector3.one; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(wide, high); return t;
        }

        static readonly Dictionary<IntPtr, (ASmartText Text, Action Write)> later = new(); static int turnSeen;
        /// How this text is written again when the game changes to another language.
        internal static void Later(ASmartText t, Action write) { if (later.Count > 1500) foreach (var k in later.Where(x => x.Value.Text == null).Select(x => x.Key).ToArray()) later.Remove(k); later[t.Pointer] = (t, write); }

        /// Every frame: another language, or another translation file, writes every text again that is still there.
        internal static void KeepLanguage()
        {
            _ = Tongue.Now; if (turnSeen == Tongue.Turn) return; turnSeen = Tongue.Turn;
            foreach (var (k, x) in later.ToArray()) if (x.Text == null) later.Remove(k); else try { x.Write(); } catch (Exception e) { later.Remove(k); Tools.Complain("A text in another language: " + e.Message); }
        }

        /// Writes a text smaller when it is too long for its place.
        internal static void Fit(ASmartText t, string text, int size, float wide = 0f)
        {
            string en = text; text = Tongue.T(text); if (t.text == text) return; Later(t, () => Fit(t, en, size, wide)); if (wide <= 0f) wide = t.rectTransform.rect.width; t.fontSize = size; t.text = text; float need = t.preferredWidth; if (need > wide) t.fontSize = Math.Max(12, (int)(size * wide / need));
        }

        // ---------- windows and buttons ----------

        /// A window over everything on this screen. The sheet behind it keeps the mouse away from what is below.
        internal static RectTransform Window(Transform screen, string name, float wide, float high, out RectTransform sheet)
        {
            sheet = new GameObject(name).AddComponent(Il2CppType.Of<RectTransform>()).Cast<RectTransform>(); sheet.SetParent(screen, false); sheet.SetAsLastSibling();
            sheet.anchorMin = Vector2.zero; sheet.anchorMax = Vector2.one; sheet.offsetMin = sheet.offsetMax = Vector2.zero; Fill(sheet, Shade, null, true);
            var w = Place(sheet, "Window", 0f, 0f, wide, high); w.anchorMin = w.anchorMax = w.pivot = new Vector2(.5f, .5f); w.anchoredPosition = Vector2.zero;
            Fill(w, Sheet, Round(false), true); var edge = Place(w, "Edge", 0f, 0f, wide, high); Fill(edge, new Color(.91f, .64f, .23f, .45f), Round(true)); return w;
        }

        static readonly Dictionary<IntPtr, ASmartText> pressText = new();

        /// A button: a dark plate with a thin line around it, gold while it is marked.
        internal static Button Press(Transform parent, string name, float x, float y, float wide, float high, string text, Action click, int size = 26)
        {
            var r = Place(parent, "ITDCoop " + name, x, y, wide, high); Fill(r, Plate, Round(false), true); var line = Fill(Place(r, "Line", 0f, 0f, wide, high), Color.white, Round(true));
            var b = r.gameObject.AddComponent(Il2CppType.Of<Button>()).Cast<Button>(); b.targetGraphic = line; Tint(b, new Color(.55f, .52f, .48f, .8f), Gold); b.onClick.AddListener(click);
            pressText[b.Pointer] = Words(r, 14f, 0f, wide - 28f, high, size, TextAnchor.MiddleCenter, Paper, text); return b;
        }

        internal static void Tint(Selectable b, Color calm, Color marked) { b.transition = Selectable.Transition.ColorTint; b.colors = new ColorBlock { normalColor = calm, highlightedColor = marked, selectedColor = marked, pressedColor = Color.white, disabledColor = new Color(.35f, .33f, .31f, .6f), colorMultiplier = 1f, fadeDuration = .08f }; }
        internal static void Say(Button b, string text) { string en = text; text = Tongue.T(text); if (pressText.TryGetValue(b.Pointer, out var t) && t.text != text) { t.text = text; Later(t, () => t.text = Tongue.T(en)); } }
        internal static ASmartText TextOf(Button b) => pressText[b.Pointer];
        internal static void Forget(Button b) => pressText.Remove(b.Pointer);

        internal static void Lead(Button b, Button up, Button down, Button left = null, Button right = null) => b.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
        internal static bool Marked(Selectable b) => b != null && EventSystem.current?.currentSelectedGameObject is { } g && g != null && g.Pointer == b.gameObject.Pointer;

        // ---------- small pictures, drawn here ----------

        static Sprite roundFull, roundLine;

        internal static Sprite Shape(int wide, int high, float edge, Func<float, float, float> cover)
        {
            var px = new Il2CppStructArray<Color32>(wide * high); for (int y = 0; y < high; y++) for (int x = 0; x < wide; x++) px[y * wide + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(cover(x + .5f, y + .5f)));
            var tex = new Texture2D(wide, high, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; tex.SetPixels32(px); tex.Apply(false, false);
            var s = Sprite.Create(tex, new Rect(0f, 0f, wide, high), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(edge, edge, edge, edge)); s.hideFlags = HideFlags.HideAndDontSave; return s;
        }

        /// How far a point is inside a rounded square of this size.
        static float Inside(float x, float y, float size, float round)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(x - size / 2f) - (size / 2f - round)), dy = Mathf.Max(0f, Mathf.Abs(y - size / 2f) - (size / 2f - round)); return round - Mathf.Sqrt(dx * dx + dy * dy);
        }

        internal static Sprite Round(bool line)
        {
            if (roundFull == null) roundFull = Shape(32, 32, 12f, (x, y) => Inside(x, y, 32f, 10f) + .5f);
            if (roundLine == null) roundLine = Shape(32, 32, 12f, (x, y) => { float d = Inside(x, y, 32f, 10f); return Mathf.Min(d + .5f, 2.2f - d); });
            return line ? roundLine : roundFull;
        }

        // ---------- only this window hears the keys ----------

        static readonly List<InputAction> muted = new(), woken = new(); static bool open, movesMuted;

        /// While a window is open the game only hears the mouse and the arrows, with moves only the mouse. On a trip the game does not listen to the mouse at all, so that is switched on.
        internal static void Mute(bool moves)
        {
            if (open && moves == movesMuted) return; Unmute(); open = true; movesMuted = moves; Tools.Typing = true; var keep = new HashSet<IntPtr>();
            if (EventSystem.current?.currentInputModule?.TryCast<InputSystemUIInputModule>() is { } ui)
            {
                void Keep(InputActionReference r) { if (r == null || r.action is not { } a || !keep.Add(a.Pointer) || a.enabled) return; a.Enable(); woken.Add(a); }
                Keep(ui.m_PointAction); Keep(ui.m_LeftClickAction); Keep(ui.m_ScrollWheelAction); if (!moves) { Keep(ui.m_MoveAction); Keep(ui.m_SubmitAction); }
            }
            foreach (var set in Resources.FindObjectsOfTypeAll(Il2CppType.Of<InputActionAsset>())) foreach (var map in set.Cast<InputActionAsset>().m_ActionMaps ?? new(0))
                foreach (var a in map?.m_Actions ?? new(0)) if (a != null && a.enabled && !keep.Contains(a.Pointer)) { a.Disable(); muted.Add(a); }
        }

        internal static void Unmute()
        {
            if (!open) return; open = false; Tools.Typing = false;
            foreach (var a in muted) try { a.Enable(); } catch (Exception e) { Tools.Complain("Keys after a window: " + e.Message); } foreach (var a in woken) try { a.Disable(); } catch (Exception e) { Tools.Complain("Mouse after a window: " + e.Message); }
            muted.Clear(); woken.Clear();
        }
    }
}
