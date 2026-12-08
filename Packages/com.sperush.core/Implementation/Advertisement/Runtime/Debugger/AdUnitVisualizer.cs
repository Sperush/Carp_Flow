using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sperush.Advertisement
{
    class AdUnitVisualizer : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private Text txtId;
        [SerializeField] private Text txtState;
        [SerializeField] private Text txtRevenue;

        AdUnit _adUnit;
        Color _textColor;

        internal void SetAdUnit(AdUnit adUnit)
        {
            _adUnit = adUnit;
            txtId.text = adUnit.Identifier + "\n" + adUnit.AdId;
        }

        void Update()
        {
            if (_adUnit == null) return;
            var state = _adUnit.State;
            _textColor = Color.white;
            switch (state)
            {
                case EAdUnitState.None:
                    break;
                case EAdUnitState.Loading:
                    _textColor = Color.yellow;
                    break;
                case EAdUnitState.Loaded:
                    _textColor = Color.green;
                    break;
                case EAdUnitState.LoadFailed:
                    _textColor = Color.red;
                    break;
                case EAdUnitState.Displayed:
                    _textColor = Color.cyan;
                    break;
            }

            txtState.text = _adUnit.State.ToString();
            if (txtState.color != _textColor)
            {
                txtState.color = _textColor;
            }

            if (_adUnit.Ecpm != 0)
            {
                txtRevenue.text = "$" + _adUnit.Ecpm.ToString("F2");
            }
            else
            {
                txtRevenue.text = "";
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            switch (_adUnit.State)
            {
                case EAdUnitState.None:
                case EAdUnitState.LoadFailed:
                    _adUnit.Load();
                    break;
                case EAdUnitState.Loaded:
                    _adUnit.Show();
                    break;
            }
        }
    }
}