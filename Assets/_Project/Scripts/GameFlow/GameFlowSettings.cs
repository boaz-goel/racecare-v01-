using UnityEngine;
using RacingProject.Data;

namespace RacingProject.GameFlow
{
    /// <summary>Scene names + vehicle presets for menu → garage → race flow.</summary>
    [CreateAssetMenu(fileName = "GameFlowSettings", menuName = "RacingProject/Game Flow Settings")]
    public class GameFlowSettings : ScriptableObject
    {
        [Header("Scenes (must be in Build Settings)")]
        public string bootScene = "Boot";
        public string loadingScene = "Loading";
        public string mainMenuScene = "MainMenu";
        public string garageScene = "Garage";
        public string raceScene = "Prototype";

        [Header("Loading")]
        public Texture2D loadingSplash;
        [Min(0.5f)] public float loadingMinSeconds = 1.6f;

        [Header("Vehicles")]
        public VehicleData apexSpeedster;
        public VehicleData corneringSpecialist;
        public VehicleData gtHybrid;
        public VehicleData realisticTuning;

        private static GameFlowSettings _cached;

        public static GameFlowSettings Instance
        {
            get
            {
                if (_cached != null) return _cached;
                _cached = Resources.Load<GameFlowSettings>("GameFlowSettings");
                return _cached;
            }
        }

        public VehicleData GetVehicleData(VehicleArchetype archetype) => archetype switch
        {
            VehicleArchetype.ApexSpeedster => apexSpeedster != null ? apexSpeedster : gtHybrid,
            VehicleArchetype.CorneringSpecialist => corneringSpecialist != null ? corneringSpecialist : gtHybrid,
            _ => gtHybrid != null ? gtHybrid : apexSpeedster
        };

        public string DisplayName(VehicleArchetype archetype) => archetype switch
        {
            VehicleArchetype.ApexSpeedster => "Apex Speedster",
            VehicleArchetype.CorneringSpecialist => "Cornering Specialist",
            _ => "GT Hybrid"
        };

        public string Tagline(VehicleArchetype archetype) => archetype switch
        {
            VehicleArchetype.ApexSpeedster => "Straights · raw speed",
            VehicleArchetype.CorneringSpecialist => "Grip · tight lines",
            _ => "Balanced · all-round"
        };
    }
}
