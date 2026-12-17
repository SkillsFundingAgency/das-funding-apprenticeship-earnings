namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.CompleteProviderOptOutCommand;

public class CompleteProviderOptOutCommand(long ukprn) : ICommand
{
    public long Ukprn { get; } = ukprn;
}
