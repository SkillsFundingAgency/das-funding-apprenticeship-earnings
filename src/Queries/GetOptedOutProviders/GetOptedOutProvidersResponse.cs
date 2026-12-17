namespace SFA.DAS.Funding.ApprenticeshipEarnings.Queries.GetOptedOutProviders;

public class GetOptedOutProvidersResponse(List<long> ukprns)
{
    public List<long> Ukprns { get; set; } = ukprns;
}
