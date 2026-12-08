// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_DataChain
{
    /// <summary>
    /// Trap coin spawned by <see cref="SpawnFakeCoinsPunisher"/> after a cheating attempt; on contact it removes points via <see cref="CoinManager.RemoveCoin"/> instead of adding them.
    /// </summary>
    /// <seealso cref="Coin"/>
    /// <seealso cref="CoinManager"/>
    /// <seealso cref="SpawnFakeCoinsPunisher"/>
    public class FakeCoin : MonoBehaviour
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
                this.coinManager.RemoveCoin();

                this.transform.position = new Vector3(Random.Range(-10, 10), Random.Range(1, 3), 0);
            }
        }
    }
}