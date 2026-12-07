using Microsoft.Extensions.Logging;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Calculations;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Factories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Configuration;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using System.Text.Json;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UpdateOnProgrammeCommand;

public record UpdateOnProgrammeResult(bool HasNewEarningsProfileVersionBeenGenerated);

public class UpdateOnProgrammeCommandHandler : ICommandHandler<UpdateOnProgrammeCommand, UpdateOnProgrammeResult>
{
    private readonly ILogger<UpdateOnProgrammeCommandHandler> _logger;
    private readonly ILearningRepository _learningRepository;
    private readonly ILearningFactory _learningFactory;
    private readonly ISystemClockService _systemClock;
    private readonly EmployerHiringGrantConfiguration _hiringGrantConfiguration;

    public UpdateOnProgrammeCommandHandler(
        ILogger<UpdateOnProgrammeCommandHandler> logger,
        ILearningRepository learningRepository,
        ILearningFactory learningFactory,
        ISystemClockService systemClock,
        EmployerHiringGrantConfiguration hiringGrantConfiguration)
    {
        _logger = logger;
        _learningRepository = learningRepository;
        _learningFactory = learningFactory;
        _systemClock = systemClock;
        _hiringGrantConfiguration = hiringGrantConfiguration;
    }

    public async Task<UpdateOnProgrammeResult> Handle(UpdateOnProgrammeCommand command, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Handling UpdateOnProgrammeCommand for LearningKey: {LearningKey}", command.LearningKey);
        
        var learningDomainModel = await _learningRepository.GetApprenticeshipLearning(command.LearningKey);

        if (learningDomainModel == null)
        {
            if (command.Request.ApprovedLearningDetails is null)
            {
                _logger.LogWarning(
                    "LearningKey {LearningKey} is not held in Earnings and no approved learning details were supplied, so the on-programme update is skipped",
                    command.LearningKey);
                return new UpdateOnProgrammeResult(false);
            }

            return await CreateLearningWithHiringGrantOnly(command);
        }

        var episode = learningDomainModel.GetEpisode(command.Request.ApprenticeshipEpisodeKey);
        var request = command.Request;
        var withdrawalDateChanged = episode.WithdrawalDate != request.WithdrawalDate;

        ExecuteAndLog(() => learningDomainModel.UpdateDateOfBirth(request.DateOfBirth), "update DateOfBirth");
        ExecuteAndLog(() => episode.UpdatePause(request.PauseDate), "update Pause");
        ExecuteAndLog(() => episode.UpdatePeriodsInLearning(request.ToEpisodePeriodsInLearning()), "update Periods in learning");
        ExecuteAndLog(() => episode.UpdateCompletion(request.CompletionDate), "update Completion");
        ExecuteAndLog(() => episode.UpdateAchievementDate(request.AchievementDate), "update Achievement");
        ExecuteAndLog(() => episode.UpdateWithdrawalDate(request.WithdrawalDate, _systemClock), "update Withdrawal");
        ExecuteAndLog(() => episode.UpdateFurtherApprovalNeeded(learningDomainModel, request.FurtherApprovalRequired), "update FurtherApprovalNeeded");

        if (request.IncludesFundingBandMaximumUpdate)
        {
            ExecuteAndLog(() => episode.UpdateFundingBandMaximum(request.FundingBandMaximum!.Value), "update FundingBandMaximum");
            ExecuteAndLog(() => episode.UpdatePrices(request.Prices), "update Prices");
            episode.UpdateAgeAtStart(learningDomainModel.DateOfBirth);
        }

        ExecuteAndLog(() => learningDomainModel.UpdateCareDetails(request.Care.HasEHCP, request.Care.IsCareLeaver, request.Care.CareLeaverEmployerConsentGiven, _systemClock), "update Care Details");

        if (episode.UsingEarnAndPayCalc)
        {
            ExecuteAndLog(() => learningDomainModel.Calculate(_systemClock, JsonSerializer.Serialize(command.Request)), "calculate on-programme earnings");
        }
        else
        {
            ExecuteAndLog(episode.Reinstate, "reinstate without calculating on-programme earnings - not UsingEarnAndPayCalc");
        }

        if (episode.IsApproved)
        {
            ExecuteAndLog(() => episode.GenerateHiringGrant(_hiringGrantConfiguration.StartDate, _systemClock), "generate hiring grant");
        }

        ExecuteAndLog(() => UpdateLearningSupport(episode, request), "update Learning Support");

        if (withdrawalDateChanged)
        {
            ExecuteAndLog(() => episode.GenerateNewEarningsProfileVersion(_systemClock), "generate new earnings profile version for Withdrawal");
        }

        _logger.LogInformation("Updating LearningKey: {LearningKey} in repository", command.LearningKey);
        await _learningRepository.Update(learningDomainModel);

        _logger.LogInformation("Completed handling UpdateOnProgrammeCommand for LearningKey: {LearningKey}", command.LearningKey);

        return new UpdateOnProgrammeResult(episode.HasEarningsProfileVersionUpdate);
    }

    private async Task<UpdateOnProgrammeResult> CreateLearningWithHiringGrantOnly(UpdateOnProgrammeCommand command)
    {
        var request = command.Request;
        var details = request.ApprovedLearningDetails!;

        var learning = _learningFactory.CreateNewUnapprovedApprenticeship(
            BuildCreateRequest(command.LearningKey, request, details),
            request.FundingBandMaximum ?? 0,
            Types.FundingPlatform.SLD);

        learning.CalculateHiringGrantOnly(request.ApprenticeshipEpisodeKey, _hiringGrantConfiguration.StartDate, _systemClock);

        var episode = learning.GetEpisode(request.ApprenticeshipEpisodeKey);

        if (!episode.EarningsProfile!.AdditionalPayments.Any(x => x.AdditionalPaymentType == InstalmentTypes.EmployerHiringGrant))
        {
            _logger.LogInformation(
                "LearningKey {LearningKey} is not held in Earnings and has no hiring grant, so it is not created",
                command.LearningKey);
            return new UpdateOnProgrammeResult(false);
        }

        _logger.LogWarning(
            "LearningKey {LearningKey} is not held in Earnings, so it is being created from the on-programme update with only the hiring grant",
            command.LearningKey);

        UpdateLearningSupport(episode, request);

        learning.ApproveWithoutReleasing(request.ApprenticeshipEpisodeKey, details.EmployerAccountId, details.FundingAccountId);

        await _learningRepository.Add(learning);

        return new UpdateOnProgrammeResult(episode.HasEarningsProfileVersionUpdate);
    }

    private static CreateUnapprovedApprenticeshipLearningRequest BuildCreateRequest(Guid learningKey, UpdateOnProgrammeRequest request, ApprovedLearningDetails details) => new()
    {
        LearningKey = learningKey,
        EpisodeKey = request.ApprenticeshipEpisodeKey,
        ApprovalsApprenticeshipId = details.ApprovalsApprenticeshipId,
        Learner = new DraftApprenticeshipLearner
        {
            Uln = details.Uln,
            DateOfBirth = request.DateOfBirth,
            Care = new DraftCare
            {
                HasEHCP = request.Care.HasEHCP,
                IsCareLeaver = request.Care.IsCareLeaver,
                CareLeaverEmployerConsentGiven = request.Care.CareLeaverEmployerConsentGiven
            }
        },
        OnProgramme = new DraftApprenticeshipOnProgramme
        {
            Ukprn = details.Ukprn,
            TrainingCode = details.TrainingCode,
            EmployerAccountId = details.EmployerAccountId,
            FundingEmployerAccountId = details.FundingAccountId,
            LegalEntityName = string.Empty,
            EmployerType = details.EmployerType
        },
        Prices = request.Prices,
        PeriodsInLearning = request.PeriodsInLearning.Select(x => new ApprenticeshipPeriodInLearningItem
        {
            StartDate = x.StartDate,
            EndDate = x.EndDate,
            OriginalExpectedEndDate = x.OriginalExpectedEndDate
        }).ToList(),
        WithdrawalDate = request.WithdrawalDate,
        CompletionDate = request.CompletionDate,
        AchievementDate = request.AchievementDate,
        PauseDate = request.PauseDate
    };

    private void UpdateLearningSupport(ApprenticeshipEpisode episode, UpdateOnProgrammeRequest request)
    {
        var learningSupportPayments = request.LearningSupport
            .SelectMany(x => episode.UsingEarnAndPayCalc
                ? LearningSupportPayments.GenerateLearningSupportPayments(x.StartDate, x.EndDate)
                : LearningSupportPayments.GenerateLearningSupportPaymentsWithoutEarnings(x.StartDate, x.EndDate))
            .DistinctBy(x => new { x.AcademicYear, x.DeliveryPeriod, x.DueDate })
            .ToList();

        episode.AddAdditionalEarnings(learningSupportPayments, InstalmentTypes.LearningSupport, _systemClock);
    }

    private void ExecuteAndLog(Action action, string actionDescription)
    {
        _logger.LogInformation("Starting {action}", actionDescription);

        try
        {
            action();
            _logger.LogInformation("Completed {action}", actionDescription);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during {action}", actionDescription);
            throw;
        }
    }
}