using System;

namespace Sperush
{
    /// <summary>
    /// Game gán từ IAP (ví dụ <c>Awake</c>): <c>DebuggerIapBridge.OnPurchaseButtonClick = () => IAPControl.instance.PurchaseButtonClick();</c>
    /// Nút debugger trong SDK sẽ gọi callback này. Nếu chưa gán, Adjust debugger có thể fallback reflection tới type <c>IAPControl</c>.
    /// </summary>
    public static class DebuggerIapBridge
    {
        public static Action OnPurchaseButtonClick { get; set; }
    }
}
