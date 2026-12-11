using System.Collections.Generic;
using Game.Story;

namespace Game.Cutscenes
{
    /// <summary>External video (V) or real-time sequence (R), master spec section 7.</summary>
    public enum CutsceneKind { Video, RealTime }

    /// <summary>One row of the master spec's cutscene timeline (docs/AFTER_THE_PARTY_MASTER_SPEC.md, section 7).</summary>
    public sealed class ManifestEntry
    {
        public string Id;
        public CutsceneKind Kind;
        public int Chapter;
        public string Title;
        public string Video;      // path under StreamingAssets/Cutscenes/, null for real-time scenes
        public string Synopsis;   // fallback card: what happens (spec text)
        public string[] Lines;    // fallback captions: dialogue from the spec, may be empty
        public string[] Commit;   // story flags set when the scene completes (normal end, skip or fallback alike)
        public string Then;       // scene that follows at once, or null
        public bool Blocking = true; // false: radio style overlay, gameplay keeps running
        public bool Optional;
        public float CardSeconds;  // fixed seconds per caption card; 0 = reading time
    }

    /// <summary>
    /// The 57 cutscene ids, types, files and state commits of the master spec (D-143). Ids are never renumbered.
    /// Text is the Owner's (spec section 3, 4 and 7); the game plays every entry without any video present.
    /// </summary>
    public static class CutsceneManifest
    {
        public const int k_SchemaVersion = 1;

        static ManifestEntry V(string id, int chapter, string title, string video, string synopsis, string[] lines = null,
            string[] commit = null, string then = null, bool optional = false) => new ManifestEntry
        {
            Id = id, Kind = CutsceneKind.Video, Chapter = chapter, Title = title, Video = video, Synopsis = synopsis,
            Lines = lines ?? new string[0], Commit = commit ?? new string[0], Then = then, Optional = optional,
        };

        static ManifestEntry R(string id, int chapter, string title, string synopsis, string[] lines = null, string[] commit = null,
            bool blocking = true, bool optional = false) => new ManifestEntry
        {
            Id = id, Kind = CutsceneKind.RealTime, Chapter = chapter, Title = title, Video = null, Synopsis = synopsis,
            Lines = lines ?? new string[0], Commit = commit ?? new string[0], Blocking = blocking, Optional = optional,
        };

        const string A1 = "Act_01_The_Last_Party/", A2 = "Act_02_Escape_The_Mansion/", A3 = "Act_03_Paradise_Is_Dead/",
            A4 = "Act_04_The_Truth/", A5 = "Act_05_Infection_Evolves/", A6 = "Act_06_Final_Journey/", A7 = "Act_07_Endings/",
            AO = "Optional_Animal_Cutscenes/";

        /// <summary>Every entry in id order.</summary>
        public static readonly IReadOnlyList<ManifestEntry> All = new List<ManifestEntry>
        {
            V("CS_001", 1, "The Experiment", A1 + "CS_001_The_Experiment.mp4",
                "Dr. Adrian Carter works with a substance found beneath the Antarctic ice. He opens a refrigerated container of sample vials marked EXTREME BIOLOGICAL HAZARD. While he takes one sample, another slips into his open jacket pocket. He does not notice.",
                then: "CS_002"),
            V("CS_002", 1, "Leaving the Laboratory", A1 + "CS_002_Leaving_The_Lab.mp4",
                "Adrian leaves the laboratory, walks onto the rooftop and boards his private helicopter.", then: "CS_003"),
            V("CS_003", 1, "The Forgotten Sample", A1 + "CS_003_The_Forgotten_Sample.mp4",
                "During the flight Adrian reaches into his jacket to put away his phone and finds the vial. His phone rings.",
                new[] { "Marcus: Bro, where are you? Everyone's waiting for you!", "Adrian: I'm on my way. I'll be there soon.",
                    "Adrian: It's sealed. It'll be fine." }, then: "CS_004"),
            V("CS_004", 1, "Welcome to Paradise", A1 + "CS_004_Welcome_To_Paradise.mp4",
                "The helicopter approaches the island: mansions, pools, villas, yachts, supercars and helipads. Adrian lands at the central mansion and his friends welcome him.",
                then: "CS_005"),
            V("CS_005", 1, "The Party", A1 + "CS_005_The_Party.mp4",
                "Hundreds of wealthy guests drink, dance and swim. The music gets louder as sunset turns to night.", then: "CS_006"),
            V("CS_006", 1, "The Jacket", A1 + "CS_006_The_Jacket.mp4",
                "Late at night Adrian drinks beer with Marcus beside the pool. He hangs his jacket on his chair, goes upstairs and falls asleep. The camera stays on the jacket. Fade to black.",
                new[] { "Adrian: Man, I'm exhausted. I'm going upstairs.", "Marcus: Already? The night's just getting started!" },
                then: "CS_007"),
            V("CS_007", 2, "Waking Up", A1 + "CS_007_Waking_Up.mp4",
                "Adrian wakes at about 8 AM with a headache. Everything is silent. The jacket is gone. The door is locked from inside and dried blood has seeped underneath it.",
                new[] { "Adrian: Where the hell is my jacket?", "Adrian: What the hell happened last night?" },
                commit: new[] { StoryFlags.BedroomReady }),
            R("CS_008", 2, "The First Zombie",
                "A woman in a bikini sits crying in the hallway with her back to Adrian. She turns and attacks. Push her away and grab something to defend yourself.",
                new[] { "Adrian: Hey... are you alright?" }, new[] { StoryFlags.FirstEncounterStarted }),
            V("CS_009", 3, "The CCTV Footage", A1 + "CS_009_CCTV_Footage.mp4",
                "The recordings show Marcus asleep by the table. Elena puts on the abandoned jacket. A friend pushes her into the pool and jumps in after her. The vial breaks. Guests collapse, then attack the people helping them. The party turns to chaos.",
                commit: new[] { StoryFlags.CctvSeen }, then: "CS_010"),
            V("CS_010", 3, "The Realization", A1 + "CS_010_The_Realization.mp4",
                "Adrian zooms in on his jacket floating in the pool. He understands that he caused the outbreak. ONE NIGHT CHANGED EVERYTHING. AFTER THE PARTY. Day 01: Ground Zero.",
                new[] { "Adrian: No... no, no, no." }, new[] { StoryFlags.TitleShown }),
            R("CS_011", 4, "The Security Guard", "An injured guard lies behind the desk, barely alive.",
                new[] { "Guard: Don't go outside... they're everywhere.", "Adrian: What about the helicopters?",
                    "Guard: North airfield... emergency evacuation..." }, new[] { StoryFlags.GuardSpoken }),
            R("CS_012", 4, "The First Gun", "The weapons cabinet opens. A handgun with limited ammunition.",
                commit: new[] { StoryFlags.WeaponUnlocked }),
            V("CS_013", 4, "No Escape", A2 + "CS_013_No_Escape.mp4",
                "The private helicopter on the mansion helipad is wrecked and the pilot is missing. The island map shows an emergency airfield at the far north of the island.",
                commit: new[] { StoryFlags.AirfieldKnown }),
            R("CS_014", 5, "The SUV", "In the underground garage most cars are wrecked or blocked in. A black luxury SUV can be repaired with ten missing parts.",
                commit: new[] { StoryFlags.SuvInspected }),
            R("CS_015", 5, "A Friend's Message", "An abandoned phone holds a message from Marcus.",
                new[] { "Marcus (message): Adrian, if you're alive, I'm heading towards the casino." }, new[] { StoryFlags.MarcusPhoneFound }),
            R("CS_016", 5, "Engine Started", "The engine roars to life. The noise echoes through the garage and the infected come running. Open the gate and drive out.",
                commit: new[] { StoryFlags.EngineStarted }),
            V("CS_017", 5, "Breaking Free", A2 + "CS_017_Breaking_Free.mp4",
                "The SUV crashes through the estate gate onto the main road. The whole island opens up.", commit: new[] { StoryFlags.EstateExitCrossed, StoryFlags.IslandUnlocked },
                then: "CS_018"),
            V("CS_018", 6, "Paradise Destroyed", A3 + "CS_018_Paradise_Destroyed.mp4",
                "Sunshine, palm trees and a beautiful ocean, and streets full of abandoned supercars, emergency vehicles and infected guests. It was alive only a few hours ago."),
            R("CS_019", 6, "Marcus Is Alive", "A weak radio transmission.",
                new[] { "Marcus (radio): Anyone receiving this? I'm inside the casino. Please... someone.", "Adrian: Marcus! Stay where you are. I'm coming." },
                new[] { StoryFlags.CasinoMarked }, blocking: false),
            V("CS_020", 7, "The Reunion", A3 + "CS_020_The_Reunion.mp4", "Adrian finds Marcus in the locked VIP lounge.",
                new[] { "Marcus: You look like shit.", "Adrian: Have you seen yourself?" }, new[] { StoryFlags.MarcusJoined }),
            V("CS_021", 8, "Not Everyone Is Dead", A3 + "CS_021_Not_Everyone_Is_Dead.mp4",
                "Survivors have barricaded an upper floor of the hotel: Isabelle, a doctor, a mechanic and resort staff."),
            V("CS_022", 8, "A New Home", A3 + "CS_022_A_New_Home.mp4", "The hotel becomes a safe house.", commit: new[] { StoryFlags.HotelSafehouseReady }),
            V("CS_023", 9, "Hidden Research", A4 + "CS_023_Hidden_Research.mp4",
                "In Victor's archive: records showing Victor funded the Antarctic research, and messages with Dr. Kellerman about secret projects."),
            V("CS_024", 9, "The Confrontation", A4 + "CS_024_The_Confrontation.mp4", "Victor appears on a security monitor.",
                new[] { "Victor: You brought it here, Adrian. Whatever happens now is on you.", "Adrian: You knew what was inside those containers.",
                    "Victor: And you still carried one into a party." }),
            R("CS_025", 10, "Power Restored", "The emergency grid comes back online.", commit: new[] { StoryFlags.PowerOn }),
            R("CS_026", 10, "Water Supply Secured", "Contaminated water is isolated from the island supply.", commit: new[] { StoryFlags.WaterSafe }),
            V("CS_027", 10, "Contact with Maya", A4 + "CS_027_Contact_With_Maya.mp4", "Adrian reaches Maya and confesses.",
                new[] { "Maya: Adrian? Where are you? We've been trying to reach you since last night.", "Adrian: Maya... I took one of the samples.",
                    "Maya: Tell me you're joking." }, new[] { StoryFlags.ConfessionMaya }, then: "CS_028"),
            V("CS_028", 10, "Quarantine", A4 + "CS_028_Quarantine.mp4",
                "Authorities prepare to quarantine the island. The only way out is the northern emergency airfield."),
            V("CS_029", 11, "Something Has Changed", A5 + "CS_029_Something_Has_Changed.mp4", "Day 02. As night falls the infected begin to change."),
            V("CS_030", 11, "The Bite", A5 + "CS_030_The_Bite.mp4", "In the forest lodge Adrian finds a bite under Marcus's bandage.",
                new[] { "Adrian: You told me it was broken glass.", "Marcus: What was I supposed to tell you?", "Adrian: How long?", "Marcus: Since last night." },
                new[] { StoryFlags.MarcusBiteKnown }),
            V("CS_031", 12, "The Secret Facility", A5 + "CS_031_The_Secret_Facility.mp4", "Archives in the restricted research complex reveal experiments from before the party."),
            R("CS_032", 12, "Containment Failure", "Emergency power fails and a large mutated creature breaks free."),
            V("CS_033", 12, "Saving Marcus", A5 + "CS_033_Saving_Marcus.mp4", "Adrian gives Marcus the experimental treatment.",
                new[] { "Marcus: You could've just left me, you know.", "Adrian: I'm not losing you because of my mistake." }, new[] { StoryFlags.TreatmentGiven }),
            V("CS_034", 13, "The Gates Open", A6 + "CS_034_The_Gates_Open.mp4", "The northern security gates open."),
            R("CS_035", 13, "The Broken Bridge", "The bridge ahead has collapsed. Find another way across."),
            R("CS_036", 13, "The Pilot's Signal", "A radio transmission from Captain Daniel.",
                new[] { "Daniel (radio): I've got one aircraft that can still fly. But I can't get to the hangar. If you're coming, make it quick." }, blocking: false),
            V("CS_037", 14, "The Northern Airfield", A6 + "CS_037_The_Northern_Airfield.mp4", "The northern airfield at sunset: hangars, jets, a control tower and hundreds of infected."),
            V("CS_038", 14, "The Last Pilot", A6 + "CS_038_The_Last_Pilot.mp4", "Captain Daniel is alive in the control tower."),
            V("CS_039", 14, "Victor's Last Chance", A6 + "CS_039_Victors_Last_Chance.mp4", "Victor hides in the underground bunker and begs for help.",
                new[] { "Victor: Whatever happened, we can fix it. Just get me off this island.", "Adrian: That's what you said about the research." }),
            V("CS_040", 15, "The Final Horde", A6 + "CS_040_The_Final_Horde.mp4", "The airfield alarms draw infected from all around."),
            V("CS_041", 15, "Marcus Collapses", A6 + "CS_041_Marcus_Collapses.mp4", "At the landing pad Marcus collapses as the treatment wears off.",
                new[] { "Marcus: Adrian... I don't think I'm making it.", "Adrian: We're getting out of here. Both of us." }, then: "CS_042"),
            R("CS_042", 15, "The Final Monster", "A massive mutated infected bursts out of the hangar."),
            V("CS_043", 15, "The Final Decision", A6 + "CS_043_The_Final_Decision.mp4", "The helicopter is ready. Marcus has very little strength left."),
            V("CS_044", 15, "Redemption", A7 + "CS_044_Redemption.mp4", "Adrian carries Marcus aboard. The helicopter flies into the sunrise. Weeks later he accepts responsibility.",
                new[] { "Adrian: I have the research. And I have someone who needs your help.", "Maya: We're ready for you. Follow the evacuation instructions." }),
            V("CS_045", 15, "The Last Friend", A7 + "CS_045_The_Last_Friend.mp4", "Marcus gives up his place. Adrian leaves without him and listens again to the opening phone call."),
            V("CS_046", 15, "Survival at Any Cost", A7 + "CS_046_Survival_At_Any_Cost.mp4", "Adrian escapes and hides his part in it. An unknown caller knows what he did."),
            V("CS_047", 15, "Post-Credit Scene", A7 + "CS_047_Post_Credit_Scene.mp4", "Months later a quarantined island camera reconnects. A figure moves in the dark."),
            R("CS_048", 0, "Rescuing the German Shepherd", "A German Shepherd is locked in a storage room.", optional: true),
            R("CS_049", 0, "The dog begins trusting Adrian", "The dog trusts Adrian now.", optional: true),
            R("CS_050", 0, "First encounter with infected dogs", "A pack of infected dogs.", blocking: false, optional: true),
            V("CS_051", 0, "Discovering the horse stables", AO + "CS_051_Discovering_The_Horse_Stables.mp4", "Healthy horses are trapped in the stables.", optional: true),
            R("CS_052", 0, "Riding a horse for the first time", "Adrian mounts a horse.", optional: true),
            R("CS_053", 0, "Discovering an infected deer", "A deer stands unnaturally still.", blocking: false, optional: true),
            R("CS_054", 0, "Encounter with the infected black stallion", "A black stallion, infected and powerful.", blocking: false, optional: true),
            R("CS_055", 0, "Rescuing animals from the farm", "The farm animals are free.", optional: true),
            V("CS_056", 0, "Establishing the animal sanctuary", AO + "CS_056_Establishing_The_Animal_Sanctuary.mp4", "A protected shelter for rescued animals.", optional: true),
            R("CS_057", 0, "Dog companion reunion at the safe house", "The dog waits at the safe house.", optional: true),
        };

        /// <summary>Entry by id, or null.</summary>
        public static ManifestEntry Find(string id)
        {
            foreach (ManifestEntry e in All)
                if (e.Id == id) return e;
            return null;
        }

        /// <summary>Problems with the manifest (empty when valid): ids, counts, unique video paths, chain targets.</summary>
        public static List<string> Validate()
        {
            var problems = new List<string>();
            var ids = new HashSet<string>();
            var videos = new HashSet<string>();
            int v = 0, r = 0;
            for (int i = 0; i < All.Count; i++)
            {
                ManifestEntry e = All[i];
                string expected = $"CS_{i + 1:000}";
                if (e.Id != expected) problems.Add($"entry {i} is {e.Id}, expected {expected}");
                if (!ids.Add(e.Id)) problems.Add("duplicate id " + e.Id);
                if (e.Kind == CutsceneKind.Video)
                {
                    v++;
                    if (string.IsNullOrEmpty(e.Video) || !e.Video.EndsWith(".mp4")) problems.Add(e.Id + " has no video path");
                    else if (!videos.Add(e.Video)) problems.Add("duplicate video " + e.Video);
                }
                else
                {
                    r++;
                    if (e.Video != null) problems.Add(e.Id + " is real-time but has a video");
                }
                if (string.IsNullOrEmpty(e.Synopsis)) problems.Add(e.Id + " has no fallback synopsis");
                if (e.Then != null && Find(e.Then) == null) problems.Add(e.Id + " chains to unknown " + e.Then);
            }
            if (All.Count != 57) problems.Add($"{All.Count} entries, expected 57");
            if (v != 36 || r != 21) problems.Add($"{v} video and {r} real-time, expected 36 and 21");
            return problems;
        }
    }
}
