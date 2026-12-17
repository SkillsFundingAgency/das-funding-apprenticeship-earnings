namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.OptOutProviderCommand;

public class OptOutProviderCommand(long ukprn) : ICommand
{
    public long Ukprn { get; } = ukprn;
}

public class OptOutProviderResult
{
    /// <summary>Earnings for delivery periods starting on or after this date are removed.</summary>
    public DateTime EarningsCutOffDate { get; set; }
}
