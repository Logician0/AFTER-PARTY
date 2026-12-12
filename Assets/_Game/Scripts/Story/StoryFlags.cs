namespace Game.Story
{
    /// <summary>
    /// Persistent story flags named after the master spec's state contract (section 6). Missions read and write
    /// these; nothing infers progress from a video having played.
    /// </summary>
    public static class StoryFlags
    {
        // Chapter 1 and 2: opening and the morning after
        public const string OpeningDone = "opening_done";            // CS_001 to CS_006 committed
        public const string BedroomReady = "bedroomReady";           // CS_007 committed, player in control
        public const string JacketMissingNoticed = "jacketMissingNoticed";
        public const string BloodInspected = "bloodInspected";
        public const string BedroomDoorUnlocked = "bedroomDoorUnlocked";
        public const string FlashlightTaken = "flashlightTaken";
        public const string FirstEncounterStarted = "firstEncounterStarted"; // CS_008
        public const string FirstEncounterResolved = "firstEncounterResolved";
        public const string SecurityRoomReached = "securityRoomReached";
        // Chapter 3: CCTV
        public const string CctvSeen = "cctvSeen";                   // CS_009
        public const string TitleShown = "titleShown";               // CS_010
        // Chapter 4: armed and alone
        public const string GuardSpoken = "guardSpoken";             // CS_011
        public const string RadioTaken = "radioTaken";
        public const string AccessCardTaken = "accessCardTaken";
        public const string CabinetKeyTaken = "cabinetKeyTaken";
        public const string WeaponUnlocked = "weaponUnlocked";       // CS_012
        public const string AirfieldKnown = "airfieldKnown";         // CS_013
        // Chapter 5: ten pieces of freedom
        public const string SuvInspected = "suvInspected";           // CS_014
        public const string MarcusPhoneFound = "marcusPhoneFound";   // CS_015
        public const string SuvRepaired = "suvRepaired";
        public const string EngineStarted = "engineStarted";         // CS_016
        public const string EstateGateOpen = "estateGateOpen";
        public const string EstateExitCrossed = "estateExitCrossed"; // CS_017
        public const string IslandUnlocked = "islandUnlocked";
        // Chapter 6 and 7: the casino
        public const string CasinoMarked = "casinoMarked";           // CS_019
        public const string CasinoReached = "casinoReached";
        public const string CasinoCleared = "casinoCleared";
        public const string VipPowerOn = "vipPowerOn";
        public const string VipCardTaken = "vipCardTaken";
        public const string MarcusJoined = "marcusJoined";           // CS_020
        // Chapter 8: the hotel
        public const string SurvivorsMet = "survivorsMet";           // CS_021
        public const string HotelSecured = "hotelSecured";
        public const string FoodFound = "hotelFoodFound";
        public const string WaterFound = "hotelWaterFound";
        public const string MedicineFound = "hotelMedicineFound";
        public const string HotelSupplied = "hotelSupplied";
        public const string HotelSafehouseReady = "hotelSafehouseReady"; // CS_022
        // Later chapters (flags referenced by the manifest; missions arrive with milestone 5)
        public const string PowerOn = "powerOn";
        public const string WaterSafe = "waterSafe";
        public const string ConfessionMaya = "confessionMaya";
        public const string MarcusBiteKnown = "marcusBiteKnown";
        public const string TreatmentGiven = "treatmentGiven";
        public const string CheckpointReady = "checkpointReady";     // M10: the northern checkpoint opens

        /// <summary>Flag set when a one time pickup has been taken (stops duplicates after a reload).</summary>
        public static string Taken(string pickupId) => "taken:" + pickupId;
    }
}
