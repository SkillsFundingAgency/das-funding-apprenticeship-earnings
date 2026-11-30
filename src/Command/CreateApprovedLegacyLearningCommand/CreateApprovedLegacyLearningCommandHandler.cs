using Microsoft.Extensions.Logging;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Factories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Configuration;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateApprovedLegacyLearningCommand;

/// <summary>
/// For an approved apprenticeship that Earnings has not seen before (the "legacy" route) only the employer hiring grant is
/// calculated and released to Payments. No on-programme or other earnings are calculated yet.
/// </summary>
public class CreateApprovedLegacyLearningCommandHandler : ICommandHandler<CreateApprovedLegacyLearningCommand>
{
    private readonly ILearningRepository _learningRepository;
    private readonly ILearningFactory _learningFactory;
    private readonly ISystemClockService _systemClock;
    private readonly EmployerHiringGrantConfiguration _hiringGrantConfiguration;
    private readonly IApprenticeshipCalculateGrowthAndSkillsPaymentsEventBuilder _eventBuilder;
    private readonly IMessageSession _messageSession;
    private readonly PaymentsConfiguration _paymentsConfiguration;
    private readonly ILogger<CreateApprovedLegacyLearningCommandHandler> _logger;

    public CreateApprovedLegacyLearningCommandHandler(
        ILearningRepository learningRepository,
        ILearningFactory learningFactory,
        ISystemClockService systemClock,
        EmployerHiringGrantConfiguration hiringGrantConfiguration,
        IApprenticeshipCalculateGrowthAndSkillsPaymentsEventBuilder eventBuilder,
        IMessageSession messageSession,
        PaymentsConfiguration paymentsConfiguration,
        ILogger<CreateApprovedLegacyLearningCommandHandler> logger)
    {
        _learningRepository = learningRepository;
        _learningFactory = learningFactory;
        _systemClock = systemClock;
        _hiringGrantConfiguration = hiringGrantConfiguration;
        _eventBuilder = eventBuilder;
        _messageSession = messageSession;
        _paymentsConfiguration = paymentsConfiguration;
        _logger = logger;
    }

    public async Task Handle(CreateApprovedLegacyLearningCommand command, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("{HandlerName} - Started for LearningKey: {LearningKey}", nameof(CreateApprovedLegacyLearningCommandHandler), command.LearningKey);

        if (await _learningRepository.GetApprenticeshipLearning(command.LearningKey) != null)
        {
            _logger.LogInformation("{HandlerName} - Skipped for LearningKey: {LearningKey} as Earnings already has it", nameof(CreateApprovedLegacyLearningCommandHandler), command.LearningKey);
            return;
        }

        var request = new CreateUnapprovedApprenticeshipLearningRequest
        {
            LearningKey = command.LearningKey,
            EpisodeKey = command.EpisodeKey,
            ApprovalsApprenticeshipId = command.ApprovalsApprenticeshipId,
            Learner = new DraftApprenticeshipLearner
            {
                Uln = command.Uln,
                DateOfBirth = command.DateOfBirth,
                Care = new DraftCare()
            },
            OnProgramme = new DraftApprenticeshipOnProgramme
            {
                TrainingCode = command.TrainingCode,
                Ukprn = command.Ukprn,
                EmployerAccountId = command.EmployerAccountId,
                FundingEmployerAccountId = command.FundingAccountId,
                LegalEntityName = command.LegalEntityName,
                EmployerType = command.EmployerType
            },
            Prices = command.Prices,
            IsNewApprenticeshipLearner = true
        };

        // TODO: No earnings are calculated, so no funding band maximum is needed - hopefully this is ok because we don't have one, confirm this, it comes from the outer for normal learners
        var learning = _learningFactory.CreateNewUnapprovedApprenticeship(request, fundingBandMaximum: 0, FundingPlatform.SLD);

        var episode = learning.GetEpisode(command.EpisodeKey);
        episode.CreateBlankEarningsProfile(isApproved: false);
        learning.GenerateHiringGrant(command.EpisodeKey, _hiringGrantConfiguration.StartDate, _systemClock);

        // TODO: legacy learners have no learner ref, so the usual approval flow would not release anything to Payments, we do it manually below but learner ref will be blank. need to fix this
        learning.Approve(command.EpisodeKey, command.EmployerAccountId, command.FundingAccountId, command.LearnerKey, command.LearnerRef);

        await _learningRepository.Add(learning);

        var paymentEvent = _eventBuilder.BuildHiringGrantOnly(
            episode,
            learning,
            command.EmployerAccountId,
            command.FundingAccountId,
            command.LearnerKey,
            command.LearnerRef);

        if (paymentEvent == null)
        {
            _logger.LogInformation("{HandlerName} - No hiring grant to release for LearningKey: {LearningKey}", nameof(CreateApprovedLegacyLearningCommandHandler), command.LearningKey);
            return;
        }

        var options = new SendOptions();
        options.DoNotEnforceBestPractices();
        options.SetDestination(_paymentsConfiguration.PaymentsEndpoint);
        await _messageSession.Send(paymentEvent, options, cancellationToken);

        await _messageSession.Publish(new GrowthAndSkillsPaymentsRecalculatedEvent { Command = paymentEvent }, cancellationToken: cancellationToken);

        _logger.LogInformation("{HandlerName} - Released hiring grant for LearningKey: {LearningKey}", nameof(CreateApprovedLegacyLearningCommandHandler), command.LearningKey);
    }
}
