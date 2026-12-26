using UnityEngine;

namespace FPS
{
    [CreateAssetMenu(menuName = "FPS/Survival Catalog")]
    public sealed class SurvivalCatalog : ScriptableObject
    {
        public GameObject fragEffect;
        public GameObject fireEffect;
        public GameObject fireBurstEffect;
        public GameObject medicalEffect;
        public GameObject scorchEffect;
        public AudioClip explosionClip;
        public AudioClip completionClip;
        public AudioClip fireClip;
        public AudioClip[] pickupClips = new AudioClip[4];
        private static SurvivalCatalog cached;
        public static SurvivalCatalog Load() => cached != null ? cached : cached = Resources.Load<SurvivalCatalog>("SurvivalCatalog");
    }
}
