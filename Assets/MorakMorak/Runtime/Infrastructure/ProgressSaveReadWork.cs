using System;
using MorakMorak.Contracts;
using static MorakMorak.Infrastructure.PolicyProfileJson;

namespace MorakMorak.Infrastructure
{
    internal sealed class ProgressSaveReadWork
    {
        private readonly NumericBudget _singleBatch;
        private readonly ProgressSaveValidationWork _work;
        private readonly bool _ownsWork;

        internal ProgressSaveReadWork(ProgressSaveValidationWork work = null)
        {
            _work = work ?? new ProgressSaveValidationWork();
            _ownsWork = work == null;
        }

        internal ProgressSaveReadWork(NumericBudget budget)
        {
            _singleBatch = budget ?? throw new ArgumentNullException(nameof(budget));
        }

        // A persisted queue can span multiple numeric batches. Count every operation across them.
        internal NumericBudget Take(string path)
        {
            if (_singleBatch != null)
            {
                return _singleBatch;
            }

            try
            {
                return _work.TakeNumericBatch(path);
            }
            catch (ProgressSaveValidationWork.LimitExceeded error) when (_ownsWork)
            {
                throw new InvalidField(error.Diagnostic.Code, error.Diagnostic.Field);
            }
        }
    }
}
