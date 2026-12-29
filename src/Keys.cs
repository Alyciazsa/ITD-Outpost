using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppDRS.Input;
using Il2CppDRS.Input.Glyph.Localisation;
using Il2CppInterop.Runtime;
using Il2CppPikPok.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using FlowManager = Il2CppPikPok.TreeFlowManager.FlowManager;

namespace ITDOutpost
{
    /// <summary>
    /// The buttons of the tab have keys, like the game's own "R Move Shelter": the first has that same key, whatever the player has set it to.
    /// The game has no more keys on the map, so the others get their own, known to the game's own parts that show and press them.
    /// </summary>
    static unsafe partial class Outpost
    {
        static readonly (string Key, string Pad)[] moreKeys = { ("f", "buttonWest"), ("x", "rightShoulder"), ("c", "leftStickPress") };
        static InputActionAsset keySet; static InputActionMap keyMap; static bool keysOn;
        static readonly LocaliseGlyphSmartText[] keyPictures = new LocaliseGlyphSmartText[4]; static readonly ASmartText[] labels = new ASmartText[4]; static readonly string[] labelText = new string[4], labelShown = new string[4]; static float nextLabels;

        /// The key of the second, third and fourth button.
        static InputAction MoreKey(int n, InputAction like)
        {
            if (keySet == null)
            {
                string onKeys = "", onPad = ""; foreach (var b in like.m_ActionMap.m_Bindings) if (b.m_Action == like.name) { if (b.m_Path.StartsWith("<Keyboard>", StringComparison.Ordinal)) onKeys = b.m_Groups; else if (b.m_Path.StartsWith("<Gamepad>", StringComparison.Ordinal)) onPad = b.m_Groups; }
                string Bind(int i, string path, string group) => $"{{\"name\":\"\",\"id\":\"{Guid.NewGuid()}\",\"path\":\"{path}\",\"interactions\":\"\",\"processors\":\"\",\"groups\":\"{group}\",\"action\":\"Outpost{i}\",\"isComposite\":false,\"isPartOfComposite\":false}}";
                string acts = string.Join(",", moreKeys.Select((_, i) => $"{{\"name\":\"Outpost{i}\",\"type\":\"Button\",\"id\":\"{Guid.NewGuid()}\",\"expectedControlType\":\"Button\",\"processors\":\"\",\"interactions\":\"\"}}")), binds = string.Join(",", moreKeys.SelectMany((k, i) => new[] { Bind(i, "<Keyboard>/" + k.Key, onKeys), Bind(i, "<Gamepad>/" + k.Pad, onPad) }));
                keySet = InputActionAsset.FromJson($"{{\"name\":\"Outpost\",\"maps\":[{{\"name\":\"Outpost\",\"id\":\"{Guid.NewGuid()}\",\"actions\":[{acts}],\"bindings\":[{binds}]}}],\"controlSchemes\":[]}}"); keySet.hideFlags = HideFlags.HideAndDontSave; keyMap = keySet.m_ActionMaps[0];
            }
            return keyMap.m_Actions[n - 1];
        }

        /// A copy of the button "Move Shelter" with its own key and its own words. The picture of the key is still made by the game, in a second text that nobody sees.
        static GameObject KeyButton(GameObject of, string name, int n)
        {
            var go = Nursery(of, name);
            foreach (var c in go.GetComponents(Il2CppType.Of<SubmitResponseOnInputAction>()))
            {
                var press = c.Cast<SubmitResponseOnInputAction>(); var action = press.Action; if (n == 0 || action?.m_ActionMap?.name == "UI") continue;
                press.m_actionReference = new DRSInputActionReference { m_guidBytes = press.m_actionReference.m_guidBytes, m_action = MoreKey(n, action) };
            }
            var words = go.GetComponentInChildren(Il2CppType.Of<LocalisedInputGlyph>(), true).gameObject; var hidden = UnityEngine.Object.Instantiate(words.Cast<UnityEngine.Object>(), words.transform.parent, false).Cast<GameObject>(); hidden.name = "Key";
            hidden.GetComponent(Il2CppType.Of<ASmartText>()).Cast<ASmartText>().enabled = false; keyPictures[n] = hidden.GetComponent(Il2CppType.Of<LocaliseGlyphSmartText>()).Cast<LocaliseGlyphSmartText>();
            UnityEngine.Object.DestroyImmediate(words.GetComponent(Il2CppType.Of<LocalisedInputGlyph>())); UnityEngine.Object.DestroyImmediate(words.GetComponent(Il2CppType.Of<LocaliseGlyphSmartText>()));
            labels[n] = words.GetComponent(Il2CppType.Of<ASmartText>()).Cast<ASmartText>(); labelText[n] = labelShown[n] = null; return go;
        }

        static void Label(int n, string text) { labelText[n] = text; WriteLabel(n); }

        static void WriteLabel(int n)
        {
            if (labels[n] == null || labelText[n] == null) return; string key = keyPictures[n]?.m_glyphText, now = string.IsNullOrEmpty(key) ? labelText[n] : $"<s=0.75>{key}</s> {labelText[n]}";
            if (now != labelShown[n]) labels[n].text = labelShown[n] = now;
        }

        /// The keys only work while the tab is open and no question is in front of it. The pictures change when the player takes the gamepad.
        static void UpdateKeys(bool open)
        {
            bool on = open && FlowManager.Instance?.ActiveState?.name == "Map"; if (keyMap != null && on != keysOn) { keysOn = on; if (on) keyMap.Enable(); else keyMap.Disable(); }
            if (!open || Time.unscaledTime < nextLabels) return; nextLabels = Time.unscaledTime + .1f; for (int i = 0; i < labels.Length; i++) WriteLabel(i);
        }
    }
}
