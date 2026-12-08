// System
using System.Collections;

// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Protected
{    
    /// <summary>
    /// Spawns a random <see cref="Asteroid"/> prefab at a configurable interval at the top of the play field.
    /// </summary>
    /// <seealso cref="Asteroid"/>
    public class AsteroidSpawner : MonoBehaviour
    {
        /// <summary>
        /// Pool of asteroid prefabs the spawner picks from.
        /// </summary>
        public GameObject[] Asteroids;

        /// <summary>
        /// Spawn interval in seconds.
        /// </summary>
        public float SpawnRate = 1f;

        private void Start()
        {
            this.StartCoroutine(this.Spawn());
        }

        /// <summary>
        /// Infinite spawn loop driven by <see cref="SpawnRate"/>.
        /// </summary>
        /// <returns>The coroutine enumerator.</returns>
        private IEnumerator Spawn()
        {
            while (true)
            {
                yield return new WaitForSeconds(this.SpawnRate);

                GameObject asteroid = this.Asteroids[Random.Range(0, this.Asteroids.Length)];

                Vector3 position = new Vector3(Random.Range(-8, 8), 6, 2);

                Instantiate(asteroid, position, Quaternion.identity);
            }
        }
    }
}
