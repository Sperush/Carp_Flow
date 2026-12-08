// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Protected
{
    /// <summary>
    /// Falling, rotating asteroid with a randomized size and speed; bullets destroy it (handled by <see cref="Bullet"/>) while colliding with the player triggers <see cref="ScoreManager.DecreaseScore"/>.
    /// </summary>
    /// <seealso cref="AsteroidSpawner"/>
    /// <seealso cref="ScoreManager"/>
    public class Asteroid : MonoBehaviour
    {
        /// <summary>
        /// Cached score manager resolved in <see cref="Start"/>.
        /// </summary>
        private ScoreManager scoreManager;

        /// <summary>
        /// Downward speed in units per second.
        /// </summary>
        private float speed = 1f;

        /// <summary>
        /// Rotation speed in degrees per second.
        /// </summary>
        private float rotationSpeed = 1f;

        private void Awake()
        {
            float scale = Random.Range(0.4f, 0.6f);

            this.transform.localScale = new Vector3(scale, scale, scale);

            this.speed = Random.Range(0.5f, 1.5f);

            this.rotationSpeed = Random.Range(5f, 15f);
        }

        private void Start()
        {
            this.scoreManager = GameObject.Find("ScoreManager").GetComponent<ScoreManager>();
        }

        private void Update()
        {
            this.transform.position += Vector3.down * this.speed * UnityEngine.Time.deltaTime;

            this.transform.Rotate(Vector3.forward, this.rotationSpeed * UnityEngine.Time.deltaTime);

            // Despawn once the asteroid leaves the visible area.
            if (this.transform.position.y < -6f)
            {
                Destroy(this.gameObject);
            }
        }

        private void OnTriggerEnter(Collider collider)
        {
            if (collider.gameObject.name.StartsWith("Player"))
            {
                Destroy(this.gameObject);

                this.scoreManager.DecreaseScore();
            }
        }
    }
}
