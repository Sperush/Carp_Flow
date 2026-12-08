using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sperush.Element
{
    public class DebuggerElementField : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private Text title;
        [SerializeField] private Text value;

        private string _title;
        private string _value;


        public void Set(string title, string value)
        {
            _title = title;
            _value = value;

            this.title.text = title;
            this.value.text = _value == null ? "NULL" : _value.Length > 30 ? "Click to show!" : value;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            SdkDebugger.ShowStringInfo(_title, _value);
        }
    }
}