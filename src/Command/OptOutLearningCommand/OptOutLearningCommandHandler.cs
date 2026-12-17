using Microsoft.Extensions.Logging;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.ReleaseEarningsCommand;
using ReleaseEarnings = SFA.DAS.Funding.ApprenticeshipEarnings.Command.ReleaseEarningsCommand.ReleaseEarningsCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.OptOutLearningCommand;

/// <summary>
/// FLP-2287 spike (option 1): a provider has opted out, so all earnings for its learning are removed - past, present and future -
/// on the assumption that the legacy calculator (OPA) will recalculate them.
/// Payments are told that all earnings have been removed (via the same path as a removed learner) and the learning is then hard deleted.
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

        // TODO (FLP-2287): a learning can hold episodes for more than one provider (e.g. a learner who moved provider).
        // Deleting the learning would delete the other provider's earnings too, so for now this is refused. Needs a decision on
        // whether only the opted-out provider's episodes should be removed.
        if (learning.Episodes.Any(e => e.UKPRN != request.Ukprn))
        {
            throw new InvalidOperationException($"Learning {command.LearningKey} has episodes for providers other than {request.Ukprn}, so cannot be opted out as a whole");
        }

        // TODO (FLP-2287): hiring grant. Opted-out providers must still have the employer hiring grant paid, so when the hiring grant
        // work is merged into this branch the grant must be kept here (not removed by Remove, not deleted by the hard delete, and still sent to Payments).

        var hasEarningsToRemove = learning.Episodes.Any(e => !e.IsRemoved);
        if (hasEarningsToRemove)
        {
            learning.Remove(_systemClock);
            await _learningRepository.Update(learning);

            // TODO (FLP-2287): check with Payments that telling them the earnings have been removed (an empty earnings message) makes
            // them claw back what has already been paid. This is assumed for now. Episodes not on the DAS funding platform are skipped by the release.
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
        }

        // TODO (FLP-2287): do we want to soft delete for auditing purposes rather than hard delete?
        await _learningRepository.HardDeleteApprenticeshipLearning(command.LearningKey);

        _logger.LogInformation("Opted out and deleted earnings for LearningKey: {LearningKey}", command.LearningKey);
    }
}
