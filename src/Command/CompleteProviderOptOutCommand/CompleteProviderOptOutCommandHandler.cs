using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.CompleteProviderOptOutCommand;

/// <summary>
/// FLP-2287 (option 2): marks a provider's opt-out as fully processed, so it stops being reported as outstanding.
/// </summary>
public class CompleteProviderOptOutCommandHandler(IProviderOptOutRepository providerOptOutRepository, ISystemClockService systemClock)
    : ICommandHandler<CompleteProviderOptOutCommand>
{
    public Task Handle(CompleteProviderOptOutCommand command, CancellationToken cancellationToken = default)
        => providerOptOutRepository.MarkCompleted(command.Ukprn, systemClock.UtcNow.UtcDateTime);
}
