namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.OptOutLearningCommand;

public class OptOutLearningRequest
{
    /// <summary>The provider that has opted out. Only this provider's learning is removed.</summary>
    public long Ukprn { get; set; }
    public Guid LearnerKey { get; set; }
    public string LearnerRef { get; set; } = string.Empty;
}
