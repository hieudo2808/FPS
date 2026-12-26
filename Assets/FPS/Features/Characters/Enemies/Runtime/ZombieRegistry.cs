using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
    public class ZombieRegistry : MonoBehaviour
    {
        public static ZombieRegistry Instance { get; private set; }
        
        [Header("Normal Zombies")]
        [SerializeField] private List<ZombieData> zombieTypes = new List<ZombieData>();
        
        private int totalWeight;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                CalculateTotalWeight();
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void CalculateTotalWeight()
        {
            totalWeight = 0;
            foreach (var zombie in zombieTypes)
            {
                totalWeight += zombie.spawnWeight;
            }
        }

        internal float ExpectedSpeed
        {
            get
            {
                float sum = 0;
                foreach (var type in zombieTypes) sum += type.baseSpeed * type.spawnWeight;
                return totalWeight > 0 ? sum / totalWeight : 5f;
            }
        }

        public ZombieData GetRandomZombie()
        {
            if (zombieTypes.Count == 0) return null;
            
            int random = Random.Range(0, totalWeight);
            int cumulative = 0;
            
            foreach (var zombie in zombieTypes)
            {
                cumulative += zombie.spawnWeight;
                if (random < cumulative)
                    return zombie;
            }
            
            return zombieTypes[0];
        }

    }

    [System.Serializable]
    public class ZombieData
    {
        public string displayName = "Zombie";
        public GameObject prefab;
        public float baseHP = 100f;
        public float baseSpeed = 3.5f;
        public float baseDamage = 10f;
        public float attackRate = 1.5f;
        [Range(1, 100)]
        public int spawnWeight = 10;
    }
}

