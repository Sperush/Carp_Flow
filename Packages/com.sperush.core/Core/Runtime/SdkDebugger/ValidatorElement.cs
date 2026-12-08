using UnityEngine;
using UnityEngine.UI;

namespace Sperush
{
    class ValidatorElement : MonoBehaviour
    {
        [SerializeField] private Text txtName;
        [SerializeField] private Text txtStatus;

        private static readonly Color ValidColor = Color.green;
        private static readonly Color InvalidColor = Color.red;
        private static readonly Color WarningColor = Color.yellow;
        private static readonly Color NoneColor = Color.white;

        internal void Set(IValidator validator)
        {
            if (validator == null) return;

            txtName.text = validator.Name;
            SetStatusDisplay(validator);
        }

        private void SetStatusDisplay(IValidator validator)
        {
            if (validator.IsValid)
            {
                SetStatus("Valid", ValidColor);
            }
            else
            {
                SetStatus("Invalid", GetColorForLevel(validator.Level));
            }
        }

        private void SetStatus(string status, Color color)
        {
            txtStatus.text = status;
            txtStatus.color = color;
        }

        private Color GetColorForLevel(EValidatorLevel level)
        {
            return level switch
            {
                EValidatorLevel.None => NoneColor,
                EValidatorLevel.Warning => WarningColor,
                EValidatorLevel.Error => InvalidColor,
                _ => InvalidColor
            };
        }
    }
}