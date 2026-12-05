namespace MorakMorak.Contracts
{
    public sealed class PurchaseAutomationCommand
    {
        public GameplayStamp Expected { get; }
        public string AutomationId { get; }
        public ExactValue Quantity { get; }

        public PurchaseAutomationCommand(GameplayStamp expected, string automationId, ExactValue quantity)
        {
            Expected = expected;
            AutomationId = automationId;
            Quantity = quantity;
        }
    }
}
