using System;
using System.Linq;
using static ITDShared.Tongue;
using Il2CppDRS.Database.Visuals.TextProviders;
using Il2CppDRS.FlowContext;
using Il2CppDRS.Presentation.UI.Screens;
using Il2CppPikPok.UI;
using UnityEngine;
using AutoBack = Il2CppDRS.FlowContext.IConfirmationPopupContext.AutoBackEnum;
using FlowManager = Il2CppPikPok.TreeFlowManager.FlowManager;

namespace ITDOutpost
{
    /// <summary>A yes/no question in the game's own window.</summary>
    static class Popup
    {
        static string head, body, yes, no; static Action onYes, onNo; static int answer; static bool open; static float goneSince, next; static ConfirmationPopupScreen window;
        static object context; // kept here so the buttons of the window stay alive
        static bool mustAnswer;

        internal static bool Busy => head != null;

        /// must: a question that comes back when the pause key closed its window. Else closing it means no.
        internal static void Ask(string head, string body, string yes, string no, Action onYes, Action onNo = null, bool must = false)
        {
            Popup.head = T(head); Popup.body = string.Join("\n", body.Split('\n').Select(T)); Popup.yes = T(yes); Popup.no = T(no); Popup.onYes = onYes; Popup.onNo = onNo; mustAnswer = must; answer = 0; open = false; goneSince = next = 0f; window = null;
        }

        internal static void Forget() { head = null; context = null; window = null; open = false; }

        internal static void Update()
        {
            if (head == null || FlowManager.Instance is not { } flow) return;
            float now = Time.realtimeSinceStartup;
            if (!open)
            {
                if (now < next || flow.IsTransitioning) return;
                next = now + .25f;
                var keys = new ConfirmationPopupTextKeys { m_headerKey = head, m_bodyKey = body, m_footerKey = "", m_yesKey = yes, m_noKey = no };
                var c = new ConfirmationPopupContext((Action)(() => answer = 1), (Action)(() => answer = 2), keys.Cast<IConfirmationPopupLocalisedTextProvider>(), AutoBack.All);
                Allow(flow); if (!flow.TriggerWithContext("ConfirmationPopup", c, false, null)) return;
                context = c; open = true; OutpostMod.Log.Msg("Asking: " + head); return;
            }
            if (answer == 0)
            {
                if (flow.IsTransitioning || flow.ActiveState?.name == "ConfirmationPopup") goneSince = 0f;
                else if (goneSince == 0f) goneSince = now;
                else if (now - goneSince > .5f && flow.ActiveState?.name is not ("ScavengeMenu" or "ShelterMenu" or "OptionsMenu")) { if (mustAnswer) { open = false; window = null; goneSince = 0f; } else Forget(); return; }
                if (window == null) window = UnityEngine.Object.FindAnyObjectByType(Il2CppInterop.Runtime.Il2CppType.Of<ConfirmationPopupScreen>())?.TryCast<ConfirmationPopupScreen>();
                if (window != null && !(Shows(window.m_header, head) && Shows(window.m_body, body) && Shows(window.m_yesText, yes) && Shows(window.m_noText, no)))
                { window.m_header.Value = head; window.m_body.Value = body; window.m_yesText.Value = yes; window.m_noText.Value = no; } // the game looks these texts up in its word list
                return;
            }
            if (flow.IsTransitioning) return; // the window is still closing
            var done = answer == 1 ? onYes : onNo; OutpostMod.Log.Msg("Answer: " + (answer == 1 ? yes : no)); Forget();
            try { done?.Invoke(); } catch (Exception e) { OutpostMod.Complain("The answer: " + e); }
        }

        /// The game opens this window only from its menus. Now also while walking around.
        static void Allow(FlowManager flow)
        {
            for (var s = flow.ActiveState; s != null; s = s.Parent)
            {
                if (s.GetTrigger("ConfirmationPopup") != null) return;
                if (s.name is not ("ScavengeHud" or "ShelterHud")) continue;
                s.m_triggers.Add(new Il2CppPikPok.TreeFlowManager.FlowTrigger { m_name = "ConfirmationPopup", m_targetState = s.GetTrigger("GenericPopup")?.m_targetState ?? "" }); return;
            }
        }

        static bool Shows(Component c, string text) => c.GetComponent(Il2CppInterop.Runtime.Il2CppType.Of<ASmartText>())?.TryCast<ASmartText>() is not { } t || t.text == text;
    }
}
