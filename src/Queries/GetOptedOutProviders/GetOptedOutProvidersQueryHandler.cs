using Microsoft.EntityFrameworkCore;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Configuration;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Queries;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Queries.GetOptedOutProviders;

/// <summary>
/// FLP-2287 spike: providers that have earnings stored but are no longer in the opt-in configuration, i.e. providers that have
/// opted out since their earnings were generated. Earnings are generated for earnings opted-in providers (payments opt-in is a subset of that list).
/// </summary>
public class GetOptedOutProvidersQueryHandler(
    ApprenticeshipEarningsDataContext dbContext,
    ApprenticeshipOptInConfiguration optInConfiguration)
    : IQueryHandler<GetOptedOutProvidersRequest, GetOptedOutProvidersResponse>
{
    public async Task<GetOptedOutProvidersResponse> Handle(GetOptedOutProvidersRequest query, CancellationToken cancellationToken = default)
    {
        var optedIn = optInConfiguration.EarningsOptedInProviders.Union(optInConfiguration.PaymentsOptedInProviders).ToList();

        var ukprns = await dbContext.ApprenticeshipEpisodes
            .AsNoTracking()
            .Select(e => e.Ukprn)
            .Distinct()
            .Where(u => !optedIn.Contains(u))
            .ToListAsync(cancellationToken);

        return new GetOptedOutProvidersResponse(ukprns);
    }
}
