// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Protected
{
    /// <summary>
    /// Bullet projectile fired by <see cref="PlayerShoot"/>; destroys colliding asteroids and grants score via <see cref="ScoreManager.IncreaseScore"/>.
    /// </summary>
    /// <seealso cref="ScoreManager"/>
    /// <seealso cref="Asteroid"/>
    public class Bullet : MonoBehaviour
    {
        /// <summary>
        /// Cached score manager resolved in <see cref="Start"/>.
        /// </summary>
        private ScoreManager scoreManager;

        /// <summary>
        /// Upward speed in units per second.
        /// </summary>
        private float speed = 3f;

        /// <summary>
        /// On start find the score manager.
        /// </summary>
        private void Start()
        {
            this.scoreManager = GameObject.Find("ScoreManager").GetComponent<ScoreManager>();
        }

        /// <summary>
        /// Move the bullet upwards and destroy it if it's out of the screen.
        /// </summary>
        private void Update()
        {
            this.transform.position += Vector3.up * this.speed * UnityEngine.Time.deltaTime;

            // Despawn once the bullet leaves the visible area.
            if (this.transform.position.y > 6f)
            {
                Destroy(this.gameObject);
            }
        }

        /// <summary>
        /// Destroy the bullet and the asteroid if they collide and increase the score.
        /// </summary>
        /// <param name="collider">The other collider.</param>
        private void OnTriggerEnter(Collider collider)
        {
            // If the bullet collides with an asteroid, destroy both the bullet and the asteroid.
            if (collider.gameObject.name.StartsWith("Asteroid"))
            {
                Destroy(collider.gameObject);
                Destroy(this.gameObject);

                this.scoreManager.IncreaseScore();
            }
        }
    }
}
