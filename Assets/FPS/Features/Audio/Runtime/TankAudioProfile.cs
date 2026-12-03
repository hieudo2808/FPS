using UnityEngine;

namespace FPS
{
    [CreateAssetMenu(menuName = "FPS/Audio/Tank Audio Profile")]
    public sealed class TankAudioProfile : ScriptableObject
    {
        [SerializeField] private SoundEvent attackWindup;
        [SerializeField] private SoundEvent slamImpact;
        [SerializeField] private SoundEvent stagger;
        [SerializeField] private SoundEvent death;

        public SoundEvent AttackWindup => attackWindup;
        public SoundEvent SlamImpact => slamImpact;
        public SoundEvent Stagger => stagger;
        public SoundEvent Death => death;
    }
}
