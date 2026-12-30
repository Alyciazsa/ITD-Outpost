using System;
using Il2CppDRS.Database.Levels;
using Il2CppDRS.Database.Levels.Map;
using SerializableGuid = Il2CppDRS.SerializableGuid.SerializableGuid;

namespace ITDOutpost
{
    /// <summary>
    /// Every shelter has two numbers of survivors: from the first on it is cramped, from the second on it is too full. The game's events compare them with how many you are, and the map shows the second one ("Fits 8 survivors").
    /// The numbers of your outposts are added to those of the shelter you live in. That is never saved: they are put back when you move, remove an outpost or leave the game.
    /// </summary>
    static unsafe partial class Outpost
    {
        static ShelterLocationData roomy; static int ownCramped, ownCrowded, moreCramped, moreCrowded;

        static ShelterLocationData DataOf(SerializableGuid place) => MapOf(place)?.TryCast<MapLocationData>()?.LocationData?.TryCast<ShelterLocationData>();
        static int RoomOf(SerializableGuid place) => DataOf(place) is { } d && d != null ? d.m_shelterCrowdedThreshold : 0;

        static void MakeRoom()
        {
            try
            {
                var data = DataOf(home); if (data == null || roomy != null && roomy.Pointer != data.Pointer) NoRoom(); if (data == null) return;
                int cramped = 0, crowded = 0; foreach (var p in posts) if (DataOf(p) is { } d && d != null) { cramped += d.m_shelterCrampedThreshold; crowded += d.m_shelterCrowdedThreshold; }
                if (roomy == null) { if (cramped == 0 && crowded == 0) return; roomy = data; ownCramped = data.m_shelterCrampedThreshold; ownCrowded = data.m_shelterCrowdedThreshold; moreCramped = moreCrowded = 0; }
                if (cramped == moreCramped && crowded == moreCrowded) return; moreCramped = cramped; moreCrowded = crowded;
                data.m_shelterCrampedThreshold = ownCramped + cramped; data.m_shelterCrowdedThreshold = ownCrowded + crowded; OutpostMod.Log.Msg($"Your shelter fits {ownCrowded + crowded} survivors now ({ownCrowded} of its own), and is cramped from {ownCramped + cramped} on ({ownCramped}).");
            }
            catch (Exception e) { OutpostMod.Complain("Room for survivors: " + e); }
        }

        static void NoRoom()
        {
            if (roomy != null) { roomy.m_shelterCrampedThreshold = ownCramped; roomy.m_shelterCrowdedThreshold = ownCrowded; }
            roomy = null; moreCramped = moreCrowded = 0;
        }
    }
}
