// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_DataChain
{
    /// <summary>
    /// Collectible coin that grants points through <see cref="CoinManager.AddCoin"/> when the player enters its trigger, then respawns at a random position.
    /// </summary>
    /// <seealso cref="CoinManager"/>
    /// <seealso cref="FakeCoin"/>
    public class Coin : MonoBehaviour
    {
        /// <summary>
        /// Cached reference to the scene's <see cref="CoinManager"/>, resolved in <see cref="Awake"/>.
        /// </summary>
        private CoinManager coinManager;

        private void Awake()
        {
#if UNITY_2023_1_OR_NEWER
            this.coinManager = FindFirstObjectByType<CoinManager>(FindObjectsInactive.Include);
#else
            this.coinManager = GameObject.FindObjectOfType<CoinManager>();
#endif
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                this.coinManager.AddCoin();

                this.transform.position = new Vector3(Random.Range(-10, 10), Random.Range(1, 3), 0);
            }
        }
    }
}