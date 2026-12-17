namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.OptOutLearningCommand;

public class OptOutLearningCommand(Guid learningKey, OptOutLearningRequest request) : ICommand
{
    public Guid LearningKey { get; } = learningKey;
    public OptOutLearningRequest Request { get; } = request;
}
