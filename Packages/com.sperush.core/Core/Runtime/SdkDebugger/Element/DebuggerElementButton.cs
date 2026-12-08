using System;
using UnityEngine;
using UnityEngine.UI;

namespace Sperush.Element
{
    public class DebuggerElementButton : MonoBehaviour
    {
        [SerializeField] private InputField inputField;

        [SerializeField] private Text buttonText;
        [SerializeField] private Button button;

        private string _title;
        Action _onClick;

        public void Set(string title, Action onClick)
        {
            _title = title;
            _onClick = onClick;
        }
    }
}