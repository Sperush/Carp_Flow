using UnityEngine;
using UnityEngine.UI;

namespace Sperush
{
    class DialogStringInfo : MonoBehaviour
    {
        [SerializeField] private Text txtTitle, txtMessage;
        
        public void Show(string title, string message)
        {
            txtTitle.text = title;
            txtMessage.text = message;
            gameObject.SetActive(true);
        }
    }
}