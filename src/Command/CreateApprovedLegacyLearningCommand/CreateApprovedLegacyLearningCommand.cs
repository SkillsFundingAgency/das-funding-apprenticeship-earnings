using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using SFA.DAS.Learning.Types;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateApprovedLegacyLearningCommand;

public class CreateApprovedLegacyLearningCommand : ICommand
{
    public CreateApprovedLegacyLearningCommand(
        Guid learningKey,
        Guid episodeKey,
        long approvalsApprenticeshipId,
        Guid learnerKey,
        string learnerRef,
        string uln,
        DateTime dateOfBirth,
        long ukprn,
        string trainingCode,
        long employerAccountId,
        long fundingAccountId,
        string legalEntityName,
        EmployerType employerType,
        List<LearningEpisodePrice> prices)
    {
        LearningKey = learningKey;
        EpisodeKey = episodeKey;
        ApprovalsApprenticeshipId = approvalsApprenticeshipId;
        LearnerKey = learnerKey;
        LearnerRef = learnerRef;
        Uln = uln;
        DateOfBirth = dateOfBirth;
        Ukprn = ukprn;
        TrainingCode = trainingCode;
        EmployerAccountId = employerAccountId;
        FundingAccountId = fundingAccountId;
        LegalEntityName = legalEntityName;
        EmployerType = employerType;
        Prices = prices;
    }

    public Guid LearningKey { get; }
    public Guid EpisodeKey { get; }
    public long ApprovalsApprenticeshipId { get; }
    public Guid LearnerKey { get; }
    public string LearnerRef { get; }
    public string Uln { get; }
    public DateTime DateOfBirth { get; }
    public long Ukprn { get; }
    public string TrainingCode { get; }
    public long EmployerAccountId { get; }
    public long FundingAccountId { get; }
    public string LegalEntityName { get; }
    public EmployerType EmployerType { get; }
    public List<LearningEpisodePrice> Prices { get; }
}
