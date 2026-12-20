using System;

namespace MorakMorak.Contracts
{
    // A caller shares one work budget across the phases of a single save validation.
    public sealed class ProgressSaveValidationWork
    {
        public const int MaximumVisits = 1048576;
        public const int MaximumNumericOperations = 65536;
        private NumericBudget _batch = new NumericBudget();

        public int Visits { get; private set; }
        public int NumericOperations { get; private set; }

        public void Visit(string field, int count = 1)
        {
            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            if (count > MaximumVisits - Visits)
            {
                throw new LimitExceeded(field, "maxStructuralAndReferenceVisits");
            }

            Visits += count;
        }

        // Reserve one primitive operation, then execute it using the returned batch.
        public NumericBudget TakeNumericBatch(string field)
        {
            if (NumericOperations >= MaximumNumericOperations)
            {
                throw new LimitExceeded(field, "maxNumericPrimitiveOperationsAcrossBatches");
            }

            if (_batch.Operations == NumericBudget.MaximumOperations)
            {
                _batch = new NumericBudget();
            }

            NumericOperations++;
            return _batch;
        }

        public sealed class LimitExceeded : Exception
        {
            internal LimitExceeded(string field, string limit)
            {
                Diagnostic = new FeatureDiagnostic("SaveValidationBudgetExceeded", field, details: limit);
            }

            public FeatureDiagnostic Diagnostic { get; }
        }
    }
}
