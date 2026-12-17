using Microsoft.EntityFrameworkCore;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Configuration;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Queries;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Queries.GetOptedOutProviders;

/// <summary>
/// FLP-2287 (option 2): providers that have earnings stored, are no longer in the opt-in configuration, and whose opt-out has not been
/// completed. A provider drops off once its opt-out is completed, even though its earlier earnings are kept.
/// </summary>
public class GetOptedOutProvidersQueryHandler(
    ApprenticeshipEarningsDataContext dbContext,
    ApprenticeshipOptInConfiguration optInConfiguration)
    : IQueryHandler<GetOptedOutProvidersRequest, GetOptedOutProvidersResponse>
{
    public async Task<GetOptedOutProvidersResponse> Handle(GetOptedOutProvidersRequest query, CancellationToken cancellationToken = default)
    {
        var optedIn = optInConfiguration.EarningsOptedInProviders.Union(optInConfiguration.PaymentsOptedInProviders).ToList();

        var completed = dbContext.ProviderOptOuts.Where(x => x.CompletedOn != null).Select(x => x.Ukprn);

        var ukprns = await dbContext.ApprenticeshipEpisodes
            .AsNoTracking()
            .Select(e => e.Ukprn)
            .Distinct()
            .Where(u => !optedIn.Contains(u) && !completed.Contains(u))
            .ToListAsync(cancellationToken);

        return new GetOptedOutProvidersResponse(ukprns);
    }
}
