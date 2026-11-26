namespace MorakMorak.Contracts
{
    // One instance belongs to one candidate transition, shared by all its policy calls.
    public sealed class NumericBudget
    {
        public const int MaximumOperations = 1024;
        public int Operations
        {
            get;
            private set;
        }

        public void Consume()
        {
            if (Operations >= MaximumOperations)
            {
                throw new PolicyException("OperationBudgetExceeded");
            }

            Operations++;
        }
    }
}
