using UnityEngine;

namespace PsyCurio.ExposureLab
{
    /// <summary>
    /// Editable settings for the graded exposure suggestions (Assets/ExposureLab/Settings/ExposureRules.asset).
    /// PLACEHOLDER DEFAULTS for the prototype, not clinically validated.
    /// </summary>
    [CreateAssetMenu(menuName = "PsyCurio/Exposure Rules", fileName = "ExposureRules")]
    public class ExposureRules : ScriptableObject
    {
        [Tooltip("Placeholder, not clinically validated. Ratings below this count as low.")]
        [Range(0, 100)] public int lowThreshold = 30;
        [Tooltip("Placeholder, not clinically validated. Any single rating above this suggests a step down at once.")]
        [Range(0, 100)] public int highThreshold = 70;
        [Tooltip("How many ratings below the low threshold at the current level are needed before a step up is suggested.")]
        [Min(1)] public int window = 3;
        [Tooltip("Intensity ladder, lowest first.")]
        public LadderStep[] ladder = SuggestionRules.DefaultLadder();

        public SuggestionRules ToRules() => new SuggestionRules(lowThreshold, highThreshold, window, ladder);
    }
}
