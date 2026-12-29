using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2CppDRS.Database.Character.CharacterData.ShelterCharacter.Traits.TraitDefinitions;
using Il2CppDRS.Game;
using Il2CppDRS.Game.Character;
using Il2CppDRS.Game.Character.States;
using Il2CppDRS.Game.Public;
using Il2CppDRS.Game.Survivor;
using Il2CppDRS.Input.Glyph.KeyboardGlyphGenerator;
using Il2CppDRS.Static;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ITDShared
{
    /// What both mods need to look into the game. Each mod says once where its log is.
    static unsafe class Tools
    {
        internal static Action<string> Log, Complain;

        internal static T[] All<T>() where T : Il2CppSystem.Object => Resources.FindObjectsOfTypeAll(Il2CppType.Of<T>()).Select(x => x.TryCast<T>()).Where(x => x != null).ToArray();
        internal static string Kind(Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase o) => o == null ? "-" : System.Runtime.InteropServices.Marshal.PtrToStringAnsi(IL2CPP.il2cpp_class_get_name(IL2CPP.il2cpp_object_get_class(o.Pointer)));
        /// Somebody writes in the chat: no key of either mod counts.
        internal static bool Typing { get => AppDomain.CurrentDomain.GetData("ITD.Typing") != null; set => AppDomain.CurrentDomain.SetData("ITD.Typing", value ? "yes" : null); }
        /// Only a map that the other player left is tidied up, nobody comes home from that. It counts for both mods.
        internal static bool OnlyMap { get => AppDomain.CurrentDomain.GetData("ITD.OnlyMap") != null; set => AppDomain.CurrentDomain.SetData("ITD.OnlyMap", value ? "yes" : null); }
        internal static SurvivorManager People; internal static Il2CppDRS.Game.Inventory.InventoryManager Items; // each mod sets it, it knows the running game
        /// The name as the player reads it: the game's own word for it in the language it is set to.
        internal static string NameOf(Survivor s) => s?.m_data == null ? "?" : Tongue.Now is not ("" or "english") && LocalName(s) is { Length: > 0 } t ? t : RawName(s);
        internal static string RawName(Survivor s) => s?.m_data == null ? "?" : s.m_data.name.Replace("Survivor_", "").Replace('_', ' ');
        static readonly Dictionary<(IntPtr, string), string> localNames = new(); static Il2CppDRS.Database.Visuals.Survivors.SurvivorsPresentationDatabase people;
        static string LocalName(Survivor s)
        {
            var key = (s.m_data.Pointer, Tongue.Now); if (localNames.TryGetValue(key, out var n)) return n;
            try
            {
                if (people == null) { var all = Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<Il2CppDRS.Database.Visuals.Survivors.SurvivorsPresentationDatabase>()); if (all.Length == 0) return null; people = all[0].Cast<Il2CppDRS.Database.Visuals.Survivors.SurvivorsPresentationDatabase>(); }
                n = people.TryGetValue(s.m_data.Guid, out var p) && p != null && !string.IsNullOrEmpty(p.m_nameKey) ? new Il2CppPikPok.Localisation.LocalisedValue(p.m_nameKey).ToString() : null;
            }
            catch (Exception e) { Complain("Name: " + e.Message); n = null; }
            return localNames[key] = n;
        }
        internal static MotorControls Controls(CharacterRoot r) => r.m_stateMachine?.TryCast<CharacterStateMachine>()?.m_motorControls;
        internal static string Moves(CharacterRoot r)
        {
            string o = ""; var x = r.m_stateMachine?.m_topLevelContainer?.TryCast<ACharacterState>();
            for (int i = 0; x != null && i < 8; i++, x = x.m_currentChildState?.TryCast<ACharacterState>()) o += "/" + Kind(x).Replace("State", "");
            return o;
        }
        internal static UnityEngine.InputSystem.Key KeyOf(MelonLoader.MelonPreferences_Entry<string> e) => Enum.TryParse<UnityEngine.InputSystem.Key>(e.Value, true, out var k) && k != UnityEngine.InputSystem.Key.None ? k : Enum.Parse<UnityEngine.InputSystem.Key>(e.DefaultValue);
        internal static float Speed(CharacterRoot r) => r?.Motor == null ? 0f : r.Motor.Velocity.magnitude;
    }
}
