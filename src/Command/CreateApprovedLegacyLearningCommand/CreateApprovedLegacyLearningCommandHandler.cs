using Microsoft.Extensions.Logging;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Factories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Configuration;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateApprovedLegacyLearningCommand;

public class CreateApprovedLegacyLearningCommandHandler : ICommandHandler<CreateApprovedLegacyLearningCommand>
{
    private const int NoFundingBandMaximum = 0;

    private readonly ILearningFactory _learningFactory;
    private readonly ILearningRepository _learningRepository;
    private readonly ISystemClockService _systemClock;
    private readonly EmployerHiringGrantConfiguration _hiringGrantConfiguration;
    private readonly ILogger<CreateApprovedLegacyLearningCommandHandler> _logger;

    public CreateApprovedLegacyLearningCommandHandler(
        ILearningFactory learningFactory,
        ILearningRepository learningRepository,
        ISystemClockService systemClock,
        EmployerHiringGrantConfiguration hiringGrantConfiguration,
        ILogger<CreateApprovedLegacyLearningCommandHandler> logger)
    {
        _learningFactory = learningFactory;
        _learningRepository = learningRepository;
        _systemClock = systemClock;
        _hiringGrantConfiguration = hiringGrantConfiguration;
        _logger = logger;
    }

    /// <summary>
    /// Stores an approved apprenticeship that has come straight from Approvals, with no earnings other than the employer hiring grant.
    /// </summary>
    public async Task Handle(CreateApprovedLegacyLearningCommand command, CancellationToken cancellationToken = default)
    {
        if (await _learningRepository.GetApprenticeshipLearning(command.LearningKey) != null)
        {
            _logger.LogInformation("Legacy learning {LearningKey} is already stored, nothing to do", command.LearningKey);
            return;
        }

        var learning = _learningFactory.CreateNewUnapprovedApprenticeship(BuildRequest(command), NoFundingBandMaximum, FundingPlatform.SLD);

        learning.GetEpisode(command.EpisodeKey).CreateBlankEarningsProfile(isApproved: false);
        learning.GenerateHiringGrant(command.EpisodeKey, _hiringGrantConfiguration.StartDate, _systemClock);
        learning.Approve(command.EpisodeKey, command.EmployerAccountId, command.FundingAccountId, command.LearnerKey, command.LearnerRef);

        await _learningRepository.Add(learning);

        _logger.LogInformation("Stored legacy learning {LearningKey} without on-programme earnings", command.LearningKey);
    }

    private static CreateUnapprovedApprenticeshipLearningRequest BuildRequest(CreateApprovedLegacyLearningCommand command) => new()
    {
        LearningKey = command.LearningKey,
        EpisodeKey = command.EpisodeKey,
        ApprovalsApprenticeshipId = command.ApprovalsApprenticeshipId,
        Learner = new DraftApprenticeshipLearner
        {
            Uln = command.Uln,
            DateOfBirth = command.DateOfBirth,
            Care = new DraftCare
            {
                HasEHCP = command.HasEHCP,
                IsCareLeaver = command.IsCareLeaver,
                CareLeaverEmployerConsentGiven = command.CareLeaverEmployerConsentGiven
            }
        },
        OnProgramme = new DraftApprenticeshipOnProgramme
        {
            Ukprn = command.Ukprn,
            TrainingCode = command.TrainingCode,
            EmployerAccountId = command.EmployerAccountId,
            FundingEmployerAccountId = command.FundingAccountId,
            LegalEntityName = command.LegalEntityName,
            EmployerType = command.EmployerType
        },
        Prices = command.Prices,
        PeriodsInLearning = BuildPeriodsInLearning(command),
        WithdrawalDate = command.WithdrawalDate,
        CompletionDate = command.CompletionDate,
        AchievementDate = command.AchievementDate,
        PauseDate = command.PauseDate
    };

    private static List<ApprenticeshipPeriodInLearningItem> BuildPeriodsInLearning(CreateApprovedLegacyLearningCommand command)
    {
        // The factory rejects this with a clear error
        if (command.Prices.Count == 0) return [];

        var periods = new List<ApprenticeshipPeriodInLearningItem>();
        var startDate = command.Prices.Min(x => x.StartDate);

        foreach (var breakInLearning in command.BreaksInLearning.OrderBy(x => x.StartDate))
        {
            periods.Add(new ApprenticeshipPeriodInLearningItem
            {
                StartDate = startDate,
                EndDate = breakInLearning.StartDate.AddDays(-1),
                OriginalExpectedEndDate = breakInLearning.PriorPeriodExpectedEndDate
            });

            startDate = breakInLearning.EndDate.AddDays(1);
        }

        periods.Add(new ApprenticeshipPeriodInLearningItem
        {
            StartDate = startDate,
            EndDate = command.PauseDate ?? command.WithdrawalDate ?? command.CompletionDate,
            OriginalExpectedEndDate = command.Prices.Max(x => x.EndDate)
        });

        return periods;
    }
}
