using Microsoft.EntityFrameworkCore;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;

/// <summary>FLP-2287 (option 2): providers that have opted out of the earnings calculation.</summary>
public interface IProviderOptOutRepository
{
    /// <summary>
    /// Records the opt-out, with the cut-off date it is given. If the provider has already opted out the existing record is
    /// returned unchanged, so the cut-off date never moves when an opt-out is repeated.
    /// </summary>
    Task<ProviderOptOutEntity> GetOrAdd(long ukprn, DateTime earningsCutOffDate, DateTime now);

    /// <summary>Marks the opt-out as fully processed. Does nothing if the provider has not opted out.</summary>
    Task MarkCompleted(long ukprn, DateTime now);
}

public class ProviderOptOutRepository(Lazy<ApprenticeshipEarningsDataContext> lazyContext) : IProviderOptOutRepository
{
    private ApprenticeshipEarningsDataContext DbContext => lazyContext.Value;

    public async Task<ProviderOptOutEntity> GetOrAdd(long ukprn, DateTime earningsCutOffDate, DateTime now)
    {
        var existing = await DbContext.ProviderOptOuts.SingleOrDefaultAsync(x => x.Ukprn == ukprn);
        if (existing != null) return existing;

        var optOut = new ProviderOptOutEntity { Ukprn = ukprn, EarningsCutOffDate = earningsCutOffDate.Date, OptedOutOn = now };
        await DbContext.ProviderOptOuts.AddAsync(optOut);
        await DbContext.SaveChangesAsync();
        return optOut;
    }

    public async Task MarkCompleted(long ukprn, DateTime now)
    {
        var optOut = await DbContext.ProviderOptOuts.SingleOrDefaultAsync(x => x.Ukprn == ukprn);
        if (optOut == null || optOut.CompletedOn.HasValue) return;

        optOut.CompletedOn = now;
        await DbContext.SaveChangesAsync();
    }
}
