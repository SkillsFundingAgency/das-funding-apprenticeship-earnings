namespace SFA.DAS.Funding.ApprenticeshipEarnings.Types;

/// <summary>
/// The type of learning an apprenticeship episode is for. Values match the LearningType sent by the Learner Data outer API and held by Learning.
/// </summary>
public enum LearningType
{
    Apprenticeship = 0,
    FoundationApprenticeship = 1,
    ApprenticeshipUnit = 2
}
