using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sperush
{
    public class LoadNextScene : MonoBehaviour
    {
        private void Start()
        {
            StartCoroutine(LoadNextSceneCoroutine());
        }

        private IEnumerator LoadNextSceneCoroutine()
        {
            yield return null;
            SceneManager.LoadScene(1);
            // Debug.LogError(AntiCheat.IsCheater);
            Destroy(this);
        }
    }
}