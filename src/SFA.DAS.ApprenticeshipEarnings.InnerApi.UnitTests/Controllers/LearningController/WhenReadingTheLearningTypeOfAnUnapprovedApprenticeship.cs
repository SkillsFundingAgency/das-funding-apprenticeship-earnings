using System.Text.Json;
using FluentAssertions;
using NUnit.Framework;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.InnerApi.UnitTests.Controllers.LearningController;

[TestFixture]
public class WhenReadingTheLearningTypeOfAnUnapprovedApprenticeship
{
    // The same defaults used to bind request bodies in the inner API
    private static readonly JsonSerializerOptions WebOptions = new(JsonSerializerDefaults.Web);

    [TestCase("0", LearningType.Apprenticeship)]
    [TestCase("1", LearningType.FoundationApprenticeship)]
    [TestCase("\"Apprenticeship\"", LearningType.Apprenticeship)]
    [TestCase("\"FoundationApprenticeship\"", LearningType.FoundationApprenticeship)]
    public void Then_It_Is_Read_From_A_Number_Or_A_Name(string learningType, LearningType expected)
    {
        var request = JsonSerializer.Deserialize<CreateUnapprovedApprenticeshipLearningRequest>(
            $"{{\"onProgramme\":{{\"trainingCode\":\"123\",\"learningType\":{learningType}}}}}", WebOptions);

        request!.OnProgramme.LearningType.Should().Be(expected);
    }

    [Test]
    public void Then_It_Defaults_To_Apprenticeship_When_Not_Sent()
    {
        var request = JsonSerializer.Deserialize<CreateUnapprovedApprenticeshipLearningRequest>(
            "{\"onProgramme\":{\"trainingCode\":\"123\"}}", WebOptions);

        request!.OnProgramme.LearningType.Should().Be(LearningType.Apprenticeship);
    }
}
