using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// A racer's name tag. The cast (STORY_WORLD §3) rides on the bot cars so every
    /// standings row reads "Dana 'Apex' Ruiz", never "RACER 7" — beating a character
    /// feels better than beating a number. Applied at runtime by TournamentDirector;
    /// harmless when absent (HUDs fall back to their old labels).
    /// </summary>
    public class RacerIdentity : MonoBehaviour
    {
        [SerializeField] private string _displayName;
        [SerializeField] private string _resultLine;

        public string DisplayName => _displayName;
        /// <summary>One in-voice line for the standings screen (persona, STORY_WORLD §3).</summary>
        public string ResultLine => _resultLine;

        public void Set(string displayName, string resultLine)
        {
            _displayName = displayName;
            _resultLine = resultLine;
        }

        /// <summary>Display name for a car, falling back to the given label when untagged.</summary>
        public static string NameFor(Component car, string fallback)
        {
            if (car == null) return fallback;
            var id = car.GetComponent<RacerIdentity>();
            return id != null && !string.IsNullOrEmpty(id.DisplayName) ? id.DisplayName : fallback;
        }
    }
}
