using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using SFA.DAS.Learning.Types;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateApprovedLegacyLearningCommand;

public class CreateApprovedLegacyLearningCommand : ICommand
{
    public required Guid LearnerKey { get; init; }
    public required Guid LearningKey { get; init; }
    public required Guid EpisodeKey { get; init; }
    public required long ApprovalsApprenticeshipId { get; init; }
    public required string Uln { get; init; }
    public required DateTime DateOfBirth { get; init; }
    public required string LearnerRef { get; init; }
    public required long Ukprn { get; init; }
    public required string TrainingCode { get; init; }
    public required long EmployerAccountId { get; init; }
    public required long FundingAccountId { get; init; }
    public required string LegalEntityName { get; init; }
    public required EmployerType EmployerType { get; init; }
    public required List<LearningEpisodePrice> Prices { get; init; }
    public required DateTime? WithdrawalDate { get; init; }
    public required DateTime? CompletionDate { get; init; }
    public required DateTime? AchievementDate { get; init; }
    public required DateTime? PauseDate { get; init; }
    public required bool HasEHCP { get; init; }
    public required bool IsCareLeaver { get; init; }
    public required bool CareLeaverEmployerConsentGiven { get; init; }
    public required List<LearningEpisodeBreakInLearning> BreaksInLearning { get; init; }
}
