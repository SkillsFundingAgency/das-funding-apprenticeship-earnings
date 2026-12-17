using Microsoft.Extensions.Logging;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.ReleaseEarningsCommand;
using ReleaseEarnings = SFA.DAS.Funding.ApprenticeshipEarnings.Command.ReleaseEarningsCommand.ReleaseEarningsCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.OptOutLearningCommand;

/// <summary>
/// FLP-2287 (option 2): a provider has opted out, so the learning's earnings from the provider's cut-off date onwards are removed
/// (they are assumed to be calculated and paid by the legacy system). Earlier earnings are kept. Payments are told the earnings that remain,
/// and a learning with nothing left is deleted. The provider's opt-out must have been recorded first, which sets the cut-off date.
/// </summary>
public class OptOutLearningCommandHandler : ICommandHandler<OptOutLearningCommand>
{
    private readonly ILearningRepository _learningRepository;
    private readonly ICommandDispatcher _commandDispatcher;
    private readonly ISystemClockService _systemClock;
    private readonly ILogger<OptOutLearningCommandHandler> _logger;

    public OptOutLearningCommandHandler(
        ILearningRepository learningRepository,
        ICommandDispatcher commandDispatcher,
        ISystemClockService systemClock,
        ILogger<OptOutLearningCommandHandler> logger)
    {
        _learningRepository = learningRepository;
        _commandDispatcher = commandDispatcher;
        _systemClock = systemClock;
        _logger = logger;
    }

    public async Task Handle(OptOutLearningCommand command, CancellationToken cancellationToken = default)
    {
        var request = command.Request;
        _logger.LogInformation("Handling OptOutLearningCommand for LearningKey: {LearningKey}, Ukprn: {Ukprn}", command.LearningKey, request.Ukprn);

        var learning = await _learningRepository.GetApprenticeshipLearning(command.LearningKey);

        if (learning is null)
        {
            // Idempotent, so that an opt-out interrupted part way through can be re-run
            _logger.LogInformation("No earnings found for LearningKey: {LearningKey} - nothing to opt out", command.LearningKey);
            return;
        }

        // TODO (FLP-2287): a learning can hold episodes for more than one provider (e.g. a learner who moved provider). Only the
        // opted out provider's earnings should be cut off, and the learning must not be deleted for the other provider. Refused for now.
        if (learning.Episodes.Any(e => e.UKPRN != request.Ukprn))
        {
            throw new InvalidOperationException($"Learning {command.LearningKey} has episodes for providers other than {request.Ukprn}, so cannot be opted out as a whole");
        }

        if (learning.Episodes.Any(e => !e.EarningsCutOffDate.HasValue))
        {
            throw new InvalidOperationException($"Provider {request.Ukprn} has not been opted out, so learning {command.LearningKey} has no earnings cut-off date");
        }

        // TODO (FLP-2287): hiring grant. Opted out providers must still have the employer hiring grant paid, so when the hiring grant
        // work is merged into this branch it must be exempt from the cut-off (see EarningsCutOff) and still be sent to Payments.
        learning.ApplyEarningsCutOff(_systemClock);
        await _learningRepository.Update(learning);

        // TODO (FLP-2287): check with Payments that the earnings sent here replace everything they hold for the learning, so the removed
        // future earnings are dropped (and, for a learning with nothing left, that an empty earnings message does that). This is assumed for now.
        // Resent even if nothing changed, so that a run interrupted after the earnings were cut still tells Payments. Episodes not on the DAS
        // funding platform are skipped by the release.
        if (string.IsNullOrWhiteSpace(request.LearnerRef))
        {
            _logger.LogInformation("LearningKey: {LearningKey} has no LearnerRef so was never sent to Payments - release skipped", command.LearningKey);
        }
        else
        {
            await _commandDispatcher.Send(new ReleaseEarnings(command.LearningKey, new ReleaseEarningsRequest
            {
                LearnerKey = request.LearnerKey,
                LearnerRef = request.LearnerRef,
                ReleaseType = ReleaseType.All
            }));
        }

        if (learning.HasEarnings)
        {
            _logger.LogInformation("Cut off earnings for LearningKey: {LearningKey}, earlier earnings kept", command.LearningKey);
            return;
        }

        // Nothing left to keep, e.g. a learner who has not started, so there is no reason to hold the learning in Earnings.
        // TODO (FLP-2287): do we want to soft delete for auditing purposes rather than hard delete?
        await _learningRepository.HardDeleteApprenticeshipLearning(command.LearningKey);

        _logger.LogInformation("No earnings left for LearningKey: {LearningKey}, deleted", command.LearningKey);
    }
}
