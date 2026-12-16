using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;

public interface IPaymentsReconciliationRepository
{
    Task Add(PaymentsReconciliationMessageEntity item);
}

public class PaymentsReconciliationRepository(Lazy<ApprenticeshipEarningsDataContext> lazyContext) : IPaymentsReconciliationRepository
{
    private ApprenticeshipEarningsDataContext DbContext => lazyContext.Value;

    public async Task Add(PaymentsReconciliationMessageEntity item)
    {
        await DbContext.PaymentsReconciliationMessages.AddAsync(item);
        await DbContext.SaveChangesAsync();
    }
}
