using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.ApprenticeshipFunding;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Interfaces;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using SFA.DAS.Learning.Types;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UpdateOnProgrammeCommand;

public class UpdateOnProgrammeRequest
{
    public Guid ApprenticeshipEpisodeKey { get; set; }
    public DateTime? CompletionDate { get; set; }
    public DateTime? WithdrawalDate { get; set; }
    public DateTime? PauseDate { get; set; }
    public DateTime? AchievementDate { get; set; }
    public DateTime DateOfBirth { get; set; }
    public int? FundingBandMaximum { get; set; }
    public bool IncludesFundingBandMaximumUpdate { get; set; }
    public List<LearningEpisodePrice> Prices { get; set; } = [];
    public List<PeriodInLearningItem> PeriodsInLearning { get; set; } = [];
    public Care Care { get; set; }
    public List<LearningSupportItem> LearningSupport { get; set; } = [];
    public bool FurtherApprovalRequired { get; set; }
    public ApprovedLearningDetails? ApprovedLearningDetails { get; set; }
}

public class ApprovedLearningDetails
{
    public long ApprovalsApprenticeshipId { get; set; }
    public string Uln { get; set; } = string.Empty;
    public long Ukprn { get; set; }
    public string TrainingCode { get; set; } = string.Empty;
    public long EmployerAccountId { get; set; }
    public long FundingAccountId { get; set; }
    public EmployerType EmployerType { get; set; }
}

public class PeriodInLearningItem : IPeriodInLearning
{
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public DateTime OriginalExpectedEndDate { get; set; }
    public DateTime EffectiveEndDate => EndDate ?? OriginalExpectedEndDate;
}

public class Care
{
    public bool HasEHCP { get; set; }
    public bool IsCareLeaver { get; set; }
    public bool CareLeaverEmployerConsentGiven { get; set; }
}

public static class UpdateOnProgrammeRequestExtensions
{
    public static List<ApprenticeshipPeriodInLearning> ToEpisodePeriodsInLearning(this UpdateOnProgrammeRequest request)
    {
        return request.PeriodsInLearning
            .Select(b => new ApprenticeshipPeriodInLearning(request.ApprenticeshipEpisodeKey, b.StartDate, b.EndDate, b.OriginalExpectedEndDate))
            .ToList();
    }
}