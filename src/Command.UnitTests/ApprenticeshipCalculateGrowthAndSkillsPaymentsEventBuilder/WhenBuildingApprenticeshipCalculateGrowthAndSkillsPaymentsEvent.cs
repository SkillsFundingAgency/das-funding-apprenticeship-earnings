using AutoFixture;
using FluentAssertions;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.EnglishAndMaths;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using Moq;
using SFA.DAS.Payments.EarningEvents.Messages.External;
using EmployerType = SFA.DAS.Funding.ApprenticeshipEarnings.Types.EmployerType;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UnitTests.ApprenticeshipCalculateGrowthAndSkillsPaymentsEventBuilder;

[TestFixture]
public class WhenBuildingApprenticeshipCalculateGrowthAndSkillsPaymentsEvent
{
    private Fixture _fixture = null!;
    private Command.ApprenticeshipCalculateGrowthAndSkillsPaymentsEventBuilder _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new Fixture();
        _sut = new Command.ApprenticeshipCalculateGrowthAndSkillsPaymentsEventBuilder();
    }

    private (ApprenticeshipLearning learning, ApprenticeshipEpisode episode, Guid priceKey) BuildLearning(
        DateTime startDate,
        DateTime endDate,
        decimal agreedPrice,
        List<ApprenticeshipInstalmentEntity>? instalments = null,
        DateTime? withdrawalDate = null,
        DateTime? completionDate = null,
        DateTime? pauseDate = null,
        long employerAccountId = 0,
        long fundingEmployerAccountId = 0,
        EmployerType employerType = EmployerType.NonLevy,
        List<ApprenticeshipEpisodePriceEntity>? additionalPrices = null,
        Guid? priceKey = null,
        DateTime? dateOfBirth = null,
        List<ApprenticeshipAdditionalPaymentEntity>? additionalPayments = null,
        decimal? fundingBandMaximum = null,
        List<ApprenticeshipPeriodInLearningEntity>? periodsInLearning = null,
        Types.LearningType learningType = Types.LearningType.Apprenticeship)
    {
        var resolvedPriceKey = priceKey ?? Guid.NewGuid();
        var price = new ApprenticeshipEpisodePriceEntity
        {
            Key = resolvedPriceKey,
            StartDate = startDate,
            EndDate = endDate,
            AgreedPrice = agreedPrice
        };

        var prices = new List<ApprenticeshipEpisodePriceEntity> { price };
        if (additionalPrices != null)
            prices.AddRange(additionalPrices);

        var episodeEntity = _fixture.Build<ApprenticeshipEpisodeEntity>()
            .With(x => x.WithdrawalDate, withdrawalDate)
            .With(x => x.CompletionDate, completionDate)
            .With(x => x.AchievementDate, (DateTime?)null)
            .With(x => x.PauseDate, pauseDate)
            .With(x => x.EmployerAccountId, employerAccountId)
            .With(x => x.FundingEmployerAccountId, fundingEmployerAccountId)
            .With(x => x.EmployerType, employerType)
            .With(x => x.LearningType, learningType)
            .With(x => x.TrainingCode, "123-1")
            .With(x => x.Prices, prices)
            .With(x => x.PeriodsInLearning, periodsInLearning ??
            [
                new()
                {
                    Key = Guid.NewGuid(), StartDate = startDate, EndDate = endDate, OriginalExpectedEndDate = endDate
                }
            ])
            .With(x => x.FundingBandMaximum, fundingBandMaximum ?? _fixture.Create<decimal>())
            .With(x => x.EarningsProfile, _fixture.Build<ApprenticeshipEarningsProfileEntity>()
                .With(p => p.Instalments, instalments ?? [])
                .With(p => p.ApprenticeshipAdditionalPayments, additionalPayments ?? [])
                .With(p => p.EnglishAndMathsCourses, [])
                .Create())
            .Create();

        var learningEntity = _fixture.Build<ApprenticeshipLearningEntity>()
            .With(x => x.Uln, "1234567890")
            .With(x => x.DateOfBirth, dateOfBirth ?? startDate.AddYears(-18))
            .With(x => x.Episodes, [episodeEntity])
            .Create();

        var learning = ApprenticeshipLearning.Get(learningEntity);
        var episode = (ApprenticeshipEpisode)learning.GetEpisode(episodeEntity.Key);

        return (learning, episode, resolvedPriceKey);
    }

    [Test]
    public void Then_BasicInformationCorrectlySet()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var employerAccountId = _fixture.Create<long>();
        var fundingAccountId = _fixture.Create<long>();
        var learnerKey = _fixture.Create<Guid>();
        var learnerReference = _fixture.Create<string>();

        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m);

        var result = _sut.Build(episode, learning, employerAccountId, fundingAccountId, learnerKey, learnerReference);

        result.EarningsId.Should().Be(episode.EarningsProfile!.Version);
        result.UKPRN.Should().Be(episode.UKPRN);
        result.EmployerContribution.Should().Be(0);

        result.Learner.Should().NotBeNull();
        result.Learner.LearnerKey.Should().Be(learnerKey);
        result.Learner.ULN.Should().Be(1234567890);
        result.Learner.Reference.Should().Be(learnerReference);

        result.Training.Should().NotBeNull();
        result.Training.LearningKey.Should().Be(learning.LearningKey);
        result.Training.CourseType.Should().Be(CourseType.Apprenticeship);
        result.Training.LearningType.Should().Be(LearningType.Apprenticeship);
        result.Training.CourseCode.Should().Be("123-1");
        result.Training.CourseReference.Should().Be("ZPROG001");
        result.Training.AgeAtStartOfTraining.Should().Be((byte)episode.AgeAtStartOfApprenticeship);
        result.Training.StartDate.Should().Be(startDate);
        result.Training.PlannedEndDate.Should().Be(endDate);
    }

    [Test]
    public void WhenTheLearnerHasWithdrawn_ThenPlannedEndDateIsNotResetToTheWithdrawalDate()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var withdrawalDate = new DateTime(2024, 1, 15);

        var periodsInLearning = new List<ApprenticeshipPeriodInLearningEntity>
        {
            new() { Key = Guid.NewGuid(), StartDate = startDate, EndDate = withdrawalDate, OriginalExpectedEndDate = endDate }
        };

        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, withdrawalDate: withdrawalDate, periodsInLearning: periodsInLearning);

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Training.PlannedEndDate.Should().Be(endDate);
        result.Training.ActualEndDate.Should().Be(withdrawalDate);
        result.Training.TrainingStatus.Should().Be(TrainingStatus.Withdrawn);
    }

    [Test]
    public void WhenThereHasBeenABreakInLearning_ThenPlannedEndDateIsTakenFromTheLatestPeriodInLearning()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var returnDate = new DateTime(2024, 1, 1);
        var revisedEndDate = new DateTime(2024, 8, 31);

        var (_, _, priceKey) = BuildLearning(startDate, endDate, 15000m);

        var periodsInLearning = new List<ApprenticeshipPeriodInLearningEntity>
        {
            new() { Key = Guid.NewGuid(), StartDate = returnDate, EndDate = revisedEndDate, OriginalExpectedEndDate = revisedEndDate },
            new() { Key = Guid.NewGuid(), StartDate = startDate, EndDate = new DateTime(2023, 11, 30), OriginalExpectedEndDate = endDate }
        };

        var instalments = new List<ApprenticeshipInstalmentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 1, Amount = 1000m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 2, Amount = 1000m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey },

            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 7, Amount = 1666m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 8, Amount = 1666m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 9, Amount = 1666m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 10, Amount = 1666m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 11, Amount = 1666m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 12, Amount = 1666m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey },
        };

        var (learning, episode, _) = BuildLearning(startDate, endDate, instalments: instalments, agreedPrice: 15000m, priceKey: priceKey, periodsInLearning: periodsInLearning);

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Training.PlannedEndDate.Should().Be(revisedEndDate);
    }

    [TestCase(false, false, false, TrainingStatus.Continuing)]
    [TestCase(false, true, false, TrainingStatus.Completed)]
    [TestCase(true, false, false, TrainingStatus.Withdrawn)]
    [TestCase(false, false, true, TrainingStatus.BreakInLearning)]
    public void ThenTrainingStatusIsMappedCorrectly(bool withdrawn, bool completed, bool paused, TrainingStatus expected)
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);

        var (learning, episode, _) = BuildLearning(
            startDate, endDate, 15000m,
            withdrawalDate: withdrawn ? new DateTime(2024, 1, 1) : null,
            completionDate: completed ? new DateTime(2024, 5, 1) : null,
            pauseDate: paused ? new DateTime(2024, 5, 1) : null);

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Training.TrainingStatus.Should().Be(expected);
    }

    [Test]
    public void ThenAC1_InstalmentTypesMapToCorrectEarningTypes()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);

        var (_, _, priceKey) = BuildLearning(startDate, endDate, 15000m);

        var instalments = new List<ApprenticeshipInstalmentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 1, Amount = 500m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 12, Amount = 1000m, Type = nameof(InstalmentType.Completion), EpisodePriceKey = priceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 12, Amount = 250m, Type = nameof(InstalmentType.Balancing), EpisodePriceKey = priceKey }
        };

        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, instalments, priceKey: priceKey);

        var employerAccountId = _fixture.Create<long>();
        var fundingAccountId = _fixture.Create<long>();

        var result = _sut.Build(episode, learning, employerAccountId, fundingAccountId, _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Earnings.Should().HaveCount(1);
        var earning = result.Earnings.Single();
        earning.AcademicYear.Should().Be(2324);
        earning.PricePeriods.Should().HaveCount(1);

        var periods = earning.PricePeriods.Single().Periods.ToList();
        periods.Should().HaveCount(3);

        var learningPeriod = periods.Single(p => p.EarningType == EarningType.Learning);
        learningPeriod.Amount.Should().Be(500m);
        learningPeriod.DeliveryPeriod.Should().Be(1);
        learningPeriod.LearningId.Should().Be(learning.ApprovalsApprenticeshipId);
        learningPeriod.Employer.AccountId.Should().Be(employerAccountId);
        learningPeriod.Employer.FundingAccountId.Should().Be(fundingAccountId);

        var completionPeriod = periods.Single(p => p.EarningType == EarningType.Completion);
        completionPeriod.Amount.Should().Be(1000m);
        completionPeriod.DeliveryPeriod.Should().Be(12);

        var balancingPeriod = periods.Single(p => p.EarningType == EarningType.Balancing);
        balancingPeriod.Amount.Should().Be(250m);
        balancingPeriod.DeliveryPeriod.Should().Be(12);
    }

    [Test]
    public void WhenSomeInstalmentsAreZero_ThenOnlyNonZeroEarningsAreSent()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);

        var (_, _, priceKey) = BuildLearning(startDate, endDate, 15000m);
        var instalments = new List<ApprenticeshipInstalmentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 1, Amount = 0m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 2, Amount = 500m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey }
        };
        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, instalments, priceKey: priceKey);

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        var period = result.Earnings.Single().PricePeriods.Single().Periods.Single();
        period.DeliveryPeriod.Should().Be(2);
        period.Amount.Should().Be(500m);
    }

    [Test]
    public void WhenAllEarningsAreZero_ThenEarningsAreEmptyButMessageStillBuilds()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);

        var (_, _, priceKey) = BuildLearning(startDate, endDate, 0m);
        var instalments = new List<ApprenticeshipInstalmentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 1, Amount = 0m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey }
        };
        var additionalPayments = new List<ApprenticeshipAdditionalPaymentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 0m, DueDate = new DateTime(2023, 10, 31), AdditionalPaymentType = "LearningSupport" }
        };
        var (learning, episode, _) = BuildLearning(startDate, endDate, 0m, instalments, additionalPayments: additionalPayments, priceKey: priceKey);

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Earnings.Should().BeEmpty();
    }

    [Test]
    public void BuildForEnglishAndMaths_WhenInstalmentsAreZero_ThenZeroEarningsAreNotSent()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m);

        var courseEntity = _fixture.Build<EnglishAndMathsEntity>()
            .With(x => x.LearnAimRef, "ENG12345")
            .With(x => x.Amount, 0m)
            .With(x => x.StartDate, new DateTime(2023, 9, 1))
            .With(x => x.EndDate, new DateTime(2024, 7, 31))
            .With(x => x.WithdrawalDate, (DateTime?)null)
            .With(x => x.CompletionDate, (DateTime?)null)
            .With(x => x.PauseDate, (DateTime?)null)
            .With(x => x.Instalments, [
                new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 0m, Type = "Regular" },
                new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 4, Amount = 40m, Type = "Regular" }
            ])
            .With(x => x.AdditionalPayments,
            [
                new()
                {
                    Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 0m,
                    DueDate = new DateTime(2023, 10, 31), AdditionalPaymentType = "LearningSupport"
                }
            ])
            .With(x => x.PeriodsInLearning, [])
            .Create();

        var course = Domain.Models.EnglishAndMaths.EnglishAndMaths.Get(courseEntity);

        var result = _sut.BuildForEnglishAndMaths(episode, learning, course, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        var period = result.Earnings.Single().PricePeriods.Single().Periods.Single();
        period.DeliveryPeriod.Should().Be(4);
        period.Amount.Should().Be(40m);
    }

    [Test]
    public void ThenAC3_WhenFundingAccountIdDiffersFromEmployerAccountId_LevyTransferInformationReachesPayload()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var employerAccountId = 111L;
        var fundingAccountId = 222L; // levy transfer sender differs from receiving employer

        var (learning, episode, priceKey) = BuildLearning(startDate, endDate, 15000m);
        var instalments = new List<ApprenticeshipInstalmentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 1, Amount = 500m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey }
        };
        (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, instalments, employerAccountId: employerAccountId, fundingEmployerAccountId: fundingAccountId, priceKey: priceKey);

        var result = _sut.Build(episode, learning, employerAccountId, fundingAccountId, _fixture.Create<Guid>(), _fixture.Create<string>());

        var period = result.Earnings.Single().PricePeriods.Single().Periods.Single();
        period.Employer.AccountId.Should().Be(employerAccountId);
        period.Employer.FundingAccountId.Should().Be(fundingAccountId);
        period.Employer.AccountId.Should().NotBe(period.Employer.FundingAccountId);
    }

    [Test]
    public void ThenAC3_WhenNoLevyTransfer_EmployerAndFundingAccountIdsAreEqual()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var employerAccountId = 111L;

        var (learning, episode, priceKey) = BuildLearning(startDate, endDate, 15000m);
        var instalments = new List<ApprenticeshipInstalmentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 1, Amount = 500m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey }
        };
        (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, instalments, employerAccountId: employerAccountId, fundingEmployerAccountId: employerAccountId, priceKey: priceKey);

        var result = _sut.Build(episode, learning, employerAccountId, employerAccountId, _fixture.Create<Guid>(), _fixture.Create<string>());

        var period = result.Earnings.Single().PricePeriods.Single().Periods.Single();
        period.Employer.AccountId.Should().Be(employerAccountId);
        period.Employer.FundingAccountId.Should().Be(employerAccountId);
    }

    [Test]
    public void WhenUnknownInstalmentType_ThenThrowsArgumentException()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);

        var (_, _, priceKey) = BuildLearning(startDate, endDate, 15000m);
        var instalments = new List<ApprenticeshipInstalmentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 1, Amount = 500m, Type = "SomeUnknownType", EpisodePriceKey = priceKey }
        };

        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, instalments, priceKey: priceKey);

        var act = () => _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        act.Should().Throw<Exception>();
    }

    [Test]
    public void WhenMultiplePricePeriodsAcrossAcademicYears_ThenMapsToMultipleEarningsGroupsWithCorrectPrices()
    {
        var firstPriceStart = new DateTime(2023, 9, 1);
        var firstPriceEnd = new DateTime(2024, 7, 31);
        var secondPriceStart = new DateTime(2024, 8, 1);
        var secondPriceEnd = new DateTime(2025, 6, 30);

        var secondPriceKey = Guid.NewGuid();
        var secondPrice = new ApprenticeshipEpisodePriceEntity
        {
            Key = secondPriceKey,
            StartDate = secondPriceStart,
            EndDate = secondPriceEnd,
            AgreedPrice = 9000m
        };

        var (learningInit, _, firstPriceKey) = BuildLearning(firstPriceStart, firstPriceEnd, 8000m, additionalPrices:
            [secondPrice]);

        var instalments = new List<ApprenticeshipInstalmentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 11, Amount = 300m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = firstPriceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2425, DeliveryPeriod = 2, Amount = 700m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = secondPriceKey }
        };

        var (learning, episode, _) = BuildLearning(firstPriceStart, firstPriceEnd, 8000m, instalments, additionalPrices:
            [secondPrice], priceKey: firstPriceKey);

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Earnings.Should().HaveCount(2);

        var firstYearEarning = result.Earnings.Single(e => e.AcademicYear == 2324);
        var firstPricePeriod = firstYearEarning.PricePeriods.Single();
        firstPricePeriod.Price.Should().Be(8000m);
        firstPricePeriod.StartDate.Should().Be(firstPriceStart);
        firstPricePeriod.EndDate.Should().Be(firstPriceEnd);

        var secondYearEarning = result.Earnings.Single(e => e.AcademicYear == 2425);
        var secondPricePeriod = secondYearEarning.PricePeriods.Single();
        secondPricePeriod.Price.Should().Be(9000m);
        secondPricePeriod.StartDate.Should().Be(secondPriceStart);
        secondPricePeriod.EndDate.Should().Be(secondPriceEnd);
    }

    [Test]
    public void BuildForEnglishAndMaths_WhenLearningSupportPresent_ThenMappedToLearningSupportAlongsideInstalments()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m);

        var courseEntity = _fixture.Build<EnglishAndMathsEntity>()
            .With(x => x.LearnAimRef, "ENG12345")
            .With(x => x.Amount, 480m)
            .With(x => x.StartDate, new DateTime(2023, 9, 1))
            .With(x => x.EndDate, new DateTime(2024, 7, 31))
            .With(x => x.WithdrawalDate, (DateTime?)null)
            .With(x => x.CompletionDate, (DateTime?)null)
            .With(x => x.PauseDate, (DateTime?)null)
            .With(x => x.Instalments,
            [
                new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 40m, Type = "Regular" }
            ])
            .With(x => x.AdditionalPayments, [
                new()
                {
                    Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 150m,
                    DueDate = new DateTime(2023, 10, 31), AdditionalPaymentType = "LearningSupport"
                },
                new()
                {
                    Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 4, Amount = 150m,
                    DueDate = new DateTime(2023, 11, 30), AdditionalPaymentType = "LearningSupport"
                }
            ])
            .With(x => x.PeriodsInLearning, [])
            .Create();

        var course = Domain.Models.EnglishAndMaths.EnglishAndMaths.Get(courseEntity);

        var result = _sut.BuildForEnglishAndMaths(episode, learning, course, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        var periods = result.Earnings.Single().PricePeriods.Single().Periods.ToList();
        periods.Should().HaveCount(3);
        periods.Count(p => p.EarningType == EarningType.OnProgrammeMathsAndEnglish).Should().Be(1);
        var learningSupport = periods.Where(p => p.EarningType == EarningType.LearningSupport).ToList();
        learningSupport.Select(p => p.DeliveryPeriod).Should().BeEquivalentTo(new byte[] { 3, 4 });
        learningSupport.Should().OnlyContain(p => p.Amount == 150m);
    }

    [Test]
    public void BuildForEnglishAndMaths_WhenOnlyLearningSupportPresent_ThenLearningSupportStillSent()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m);

        var courseEntity = _fixture.Build<EnglishAndMathsEntity>()
            .With(x => x.LearnAimRef, "ENG12345")
            .With(x => x.StartDate, new DateTime(2023, 9, 1))
            .With(x => x.EndDate, new DateTime(2024, 7, 31))
            .With(x => x.WithdrawalDate, (DateTime?)null)
            .With(x => x.CompletionDate, (DateTime?)null)
            .With(x => x.PauseDate, (DateTime?)null)
            .With(x => x.Instalments, [])
            .With(x => x.AdditionalPayments,
            [
                new()
                {
                    Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 150m,
                    DueDate = new DateTime(2023, 10, 31), AdditionalPaymentType = "LearningSupport"
                }
            ])
            .With(x => x.PeriodsInLearning, [])
            .Create();

        var course = Domain.Models.EnglishAndMaths.EnglishAndMaths.Get(courseEntity);

        var result = _sut.BuildForEnglishAndMaths(episode, learning, course, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        var period = result.Earnings.Single().PricePeriods.Single().Periods.Single();
        period.EarningType.Should().Be(EarningType.LearningSupport);
        period.Amount.Should().Be(150m);
        period.DeliveryPeriod.Should().Be(3);
    }

    [Test]
    public void BuildForEnglishAndMaths_WhenNoLearningSupportPresent_ThenNoLearningSupportEarningsSent()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m);

        var courseEntity = _fixture.Build<EnglishAndMathsEntity>()
            .With(x => x.LearnAimRef, "ENG12345")
            .With(x => x.StartDate, new DateTime(2023, 9, 1))
            .With(x => x.EndDate, new DateTime(2024, 7, 31))
            .With(x => x.WithdrawalDate, (DateTime?)null)
            .With(x => x.CompletionDate, (DateTime?)null)
            .With(x => x.PauseDate, (DateTime?)null)
            .With(x => x.Instalments,
            [
                new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 40m, Type = "Regular" }
            ])
            .With(x => x.AdditionalPayments, [])
            .With(x => x.PeriodsInLearning, [])
            .Create();

        var course = Domain.Models.EnglishAndMaths.EnglishAndMaths.Get(courseEntity);

        var result = _sut.BuildForEnglishAndMaths(episode, learning, course, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Earnings.SelectMany(e => e.PricePeriods).SelectMany(p => p.Periods)
            .Should().NotContain(p => p.EarningType == EarningType.LearningSupport);
    }

    [Test]
    public void BuildForEnglishAndMaths_ThenBasicInformationCorrectlySet()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m);

        var courseEntity = _fixture.Build<EnglishAndMathsEntity>()
            .With(x => x.LearnAimRef, "ENG12345")
            .With(x => x.StartDate, new DateTime(2023, 9, 1))
            .With(x => x.EndDate, new DateTime(2024, 7, 31))
            .With(x => x.WithdrawalDate, (DateTime?)null)
            .With(x => x.CompletionDate, (DateTime?)null)
            .With(x => x.PauseDate, (DateTime?)null)
            .With(x => x.Instalments, [])
            .With(x => x.PeriodsInLearning, [])
            .Create();

        var course = Domain.Models.EnglishAndMaths.EnglishAndMaths.Get(courseEntity);

        var result = _sut.BuildForEnglishAndMaths(episode, learning, course, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.EarningsId.Should().Be(courseEntity.Version);
        result.EarningsId.Should().NotBe(episode.EarningsProfile!.Version);
        result.Training.CourseType.Should().Be(CourseType.FunctionalSkill);
        result.Training.LearningType.Should().Be(LearningType.MathsAndEnglish);
        result.Training.CourseCode.Should().Be("ENG12345");
        result.Training.CourseReference.Should().Be("ENG12345");
        result.Training.StartDate.Should().Be(courseEntity.StartDate);
        result.Training.PlannedEndDate.Should().Be(courseEntity.EndDate);
    }

    [Test]
    public void BuildForEnglishAndMaths_ThenLearnAimRefIsTrimmed()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m);

        var courseEntity = _fixture.Build<EnglishAndMathsEntity>()
            .With(x => x.LearnAimRef, "ENG12345   ") // learning stores this in a fixed-width column
            .With(x => x.StartDate, new DateTime(2023, 9, 1))
            .With(x => x.EndDate, new DateTime(2024, 7, 31))
            .With(x => x.WithdrawalDate, (DateTime?)null)
            .With(x => x.CompletionDate, (DateTime?)null)
            .With(x => x.PauseDate, (DateTime?)null)
            .With(x => x.Instalments, [])
            .With(x => x.PeriodsInLearning, [])
            .Create();

        var course = Domain.Models.EnglishAndMaths.EnglishAndMaths.Get(courseEntity);

        var result = _sut.BuildForEnglishAndMaths(episode, learning, course, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Training.CourseCode.Should().Be("ENG12345");
        result.Training.CourseReference.Should().Be("ENG12345");
    }

    [TestCase(false, false, TrainingStatus.Continuing)]
    [TestCase(false, true, TrainingStatus.Completed)]
    [TestCase(true, false, TrainingStatus.Withdrawn)]
    public void BuildForEnglishAndMaths_ThenTrainingStatusIsMappedCorrectly(bool withdrawn, bool completed, TrainingStatus expected)
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m);

        var courseEntity = _fixture.Build<EnglishAndMathsEntity>()
            .With(x => x.LearnAimRef, "ENG12345")
            .With(x => x.StartDate, new DateTime(2023, 9, 1))
            .With(x => x.EndDate, new DateTime(2024, 7, 31))
            .With(x => x.WithdrawalDate, withdrawn ? new DateTime(2024, 1, 1) : null)
            .With(x => x.CompletionDate, completed ? new DateTime(2024, 5, 1) : null)
            .With(x => x.PauseDate, (DateTime?)null)
            .With(x => x.Instalments, [])
            .With(x => x.PeriodsInLearning, [])
            .Create();

        var course = Domain.Models.EnglishAndMaths.EnglishAndMaths.Get(courseEntity);

        var result = _sut.BuildForEnglishAndMaths(episode, learning, course, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Training.TrainingStatus.Should().Be(expected);
    }

    [Test]
    public void BuildForEnglishAndMaths_WhenCourseHasNoInstalments_ThenEarningsAreEmptyButMessageStillBuilds()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m);

        var courseEntity = _fixture.Build<EnglishAndMathsEntity>()
            .With(x => x.LearnAimRef, "ENG12345")
            .With(x => x.StartDate, new DateTime(2023, 9, 1))
            .With(x => x.EndDate, new DateTime(2024, 7, 31))
            .With(x => x.WithdrawalDate, new DateTime(2023, 9, 15)) // withdrawn before qualifying period clears all instalments
            .With(x => x.CompletionDate, (DateTime?)null)
            .With(x => x.PauseDate, (DateTime?)null)
            .With(x => x.Instalments, [])
            .With(x => x.PeriodsInLearning, [])
            .Create();

        var course = Domain.Models.EnglishAndMaths.EnglishAndMaths.Get(courseEntity);

        var result = _sut.BuildForEnglishAndMaths(episode, learning, course, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Earnings.Should().BeEmpty();
    }

    [Test]
    public void BuildForEnglishAndMaths_WhenBalancingInstalmentPresent_ThenInstalmentAmountAndNumberOfInstalmentsOnlyUseRegularInstalments()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m);

        var courseEntity = _fixture.Build<EnglishAndMathsEntity>()
            .With(x => x.LearnAimRef, "ENG12345")
            .With(x => x.Amount, 480m)
            .With(x => x.StartDate, new DateTime(2023, 9, 1))
            .With(x => x.EndDate, new DateTime(2024, 7, 31))
            .With(x => x.WithdrawalDate, (DateTime?)null)
            .With(x => x.CompletionDate, new DateTime(2024, 1, 15))
            .With(x => x.PauseDate, (DateTime?)null)
            .With(x => x.Instalments, [
                new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 1, Amount = 40m, Type = "Regular" },
                new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 2, Amount = 40m, Type = "Regular" },
                new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 40m, Type = "Regular" },
                new()
                {
                    Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 6, Amount = 240m, Type = "Balancing"
                }
            ])
            .With(x => x.PeriodsInLearning, [])
            .Create();

        var course = Domain.Models.EnglishAndMaths.EnglishAndMaths.Get(courseEntity);

        var result = _sut.BuildForEnglishAndMaths(episode, learning, course, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        var pricePeriod = result.Earnings.Single().PricePeriods.Single();
        pricePeriod.InstalmentAmount.Should().Be(40m);
        pricePeriod.NumberOfInstalments.Should().Be(3);
        pricePeriod.CompletionAmount.Should().Be(0);
        pricePeriod.Periods.Should().Contain(p => p.EarningType == EarningType.BalancingMathsAndEnglish && p.Amount == 240m);
    }

    [TestCase("Regular", EarningType.OnProgrammeMathsAndEnglish)]
    [TestCase("Balancing", EarningType.BalancingMathsAndEnglish)]
    public void BuildForEnglishAndMaths_ThenInstalmentTypeMapsToCorrectEarningType(string instalmentType, EarningType expectedEarningType)
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m);

        var courseEntity = _fixture.Build<EnglishAndMathsEntity>()
            .With(x => x.LearnAimRef, "ENG12345")
            .With(x => x.Amount, 480m)
            .With(x => x.StartDate, new DateTime(2023, 9, 1))
            .With(x => x.EndDate, new DateTime(2024, 7, 31))
            .With(x => x.WithdrawalDate, (DateTime?)null)
            .With(x => x.CompletionDate, (DateTime?)null)
            .With(x => x.PauseDate, (DateTime?)null)
            .With(x => x.Instalments,
            [
                new()
                {
                    Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 40m, Type = instalmentType
                }
            ])
            .With(x => x.PeriodsInLearning, [])
            .Create();

        var course = Domain.Models.EnglishAndMaths.EnglishAndMaths.Get(courseEntity);

        var result = _sut.BuildForEnglishAndMaths(episode, learning, course, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Earnings.Should().HaveCount(1);
        var period = result.Earnings.Single().PricePeriods.Single().Periods.Single();
        period.EarningType.Should().Be(expectedEarningType);
        period.Amount.Should().Be(40m);
        period.DeliveryPeriod.Should().Be(3);
    }

    [Test]
    public void BuildForEnglishAndMaths_WhenInstalmentsSpanMultipleAcademicYears_ThenGroupedIntoSeparateEarnings()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m);

        var courseEntity = _fixture.Build<EnglishAndMathsEntity>()
            .With(x => x.LearnAimRef, "ENG12345")
            .With(x => x.Amount, 480m)
            .With(x => x.StartDate, new DateTime(2023, 9, 1))
            .With(x => x.EndDate, new DateTime(2024, 7, 31))
            .With(x => x.WithdrawalDate, (DateTime?)null)
            .With(x => x.CompletionDate, (DateTime?)null)
            .With(x => x.PauseDate, (DateTime?)null)
            .With(x => x.Instalments, [
                new()
                {
                    Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 11, Amount = 40m, Type = "Regular"
                },
                new() { Key = Guid.NewGuid(), AcademicYear = 2425, DeliveryPeriod = 2, Amount = 40m, Type = "Regular" }
            ])
            .With(x => x.PeriodsInLearning, [])
            .Create();

        var course = Domain.Models.EnglishAndMaths.EnglishAndMaths.Get(courseEntity);

        var result = _sut.BuildForEnglishAndMaths(episode, learning, course, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Earnings.Should().HaveCount(2);
        result.Earnings.Select(e => e.AcademicYear).Should().BeEquivalentTo(new short[] { 2324, 2425 });
    }

    [Test]
    public void ThenAC1_FLP2030_BothIncentiveMilestonesMapToCorrectEarningTypes()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);

        var (_, _, priceKey) = BuildLearning(startDate, endDate, 15000m);

        var additionalPayments = new List<ApprenticeshipAdditionalPaymentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 500m, DueDate = new DateTime(2023, 11, 29), AdditionalPaymentType = "ProviderIncentive" },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 500m, DueDate = new DateTime(2023, 11, 29), AdditionalPaymentType = "EmployerIncentive" },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 10, Amount = 500m, DueDate = new DateTime(2024, 6, 1), AdditionalPaymentType = "ProviderIncentive" },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 10, Amount = 500m, DueDate = new DateTime(2024, 6, 1), AdditionalPaymentType = "EmployerIncentive" }
        };

        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, additionalPayments: additionalPayments, priceKey: priceKey, dateOfBirth: startDate.AddYears(-18));

        var employerAccountId = _fixture.Create<long>();
        var fundingAccountId = _fixture.Create<long>();

        var result = _sut.Build(episode, learning, employerAccountId, fundingAccountId, _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Earnings.Should().HaveCount(1);
        var pricePeriod = result.Earnings.Single().PricePeriods.Single();
        pricePeriod.Periods.Should().HaveCount(4);

        var firstProvider = pricePeriod.Periods.Single(p => p.EarningType == EarningType.First16To18ProviderIncentive);
        firstProvider.Amount.Should().Be(500m);
        firstProvider.DeliveryPeriod.Should().Be(3);
        firstProvider.LearningId.Should().Be(learning.ApprovalsApprenticeshipId);
        firstProvider.Employer.AccountId.Should().Be(employerAccountId);
        firstProvider.Employer.FundingAccountId.Should().Be(fundingAccountId);

        var firstEmployer = pricePeriod.Periods.Single(p => p.EarningType == EarningType.First16To18EmployerIncentive);
        firstEmployer.Amount.Should().Be(500m);
        firstEmployer.DeliveryPeriod.Should().Be(3);

        var secondProvider = pricePeriod.Periods.Single(p => p.EarningType == EarningType.Second16To18ProviderIncentive);
        secondProvider.Amount.Should().Be(500m);
        secondProvider.DeliveryPeriod.Should().Be(10);

        var secondEmployer = pricePeriod.Periods.Single(p => p.EarningType == EarningType.Second16To18EmployerIncentive);
        secondEmployer.Amount.Should().Be(500m);
        secondEmployer.DeliveryPeriod.Should().Be(10);
    }

    private static List<ApprenticeshipAdditionalPaymentEntity> HiringGrantPayments() =>
    [
        new() { Key = Guid.NewGuid(), AcademicYear = 2627, DeliveryPeriod = 5, Amount = 1000m, DueDate = new DateTime(2026, 12, 29), AdditionalPaymentType = "EmployerHiringGrant" },
        new() { Key = Guid.NewGuid(), AcademicYear = 2728, DeliveryPeriod = 2, Amount = 1000m, DueDate = new DateTime(2027, 9, 30), AdditionalPaymentType = "EmployerHiringGrant" }
    ];

    [Test]
    public void ThenHiringGrant_BothInstalmentsAreSentAlongsideOtherEarnings()
    {
        var startDate = new DateTime(2026, 10, 1);
        var endDate = new DateTime(2027, 9, 30);
        var additionalPayments = HiringGrantPayments();
        additionalPayments.Add(new() { Key = Guid.NewGuid(), AcademicYear = 2627, DeliveryPeriod = 4, Amount = 150m, DueDate = new DateTime(2026, 11, 30), AdditionalPaymentType = "LearningSupport" });

        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, additionalPayments: additionalPayments, dateOfBirth: startDate.AddYears(-20));

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        var periods = result.Earnings.SelectMany(e => e.PricePeriods).SelectMany(p => p.Periods).ToList();
        periods.Should().Contain(p => p.EarningType == EarningType.LearningSupport);

        var first = periods.Single(p => p.EarningType == EarningType.FirstEmployerHiringPayment);
        first.Amount.Should().Be(1000m);
        first.DeliveryPeriod.Should().Be(5);

        var second = periods.Single(p => p.EarningType == EarningType.SecondEmployerHiringPayment);
        second.Amount.Should().Be(1000m);
        second.DeliveryPeriod.Should().Be(2);
        result.Earnings.Single(e => e.PricePeriods.SelectMany(p => p.Periods).Contains(second)).AcademicYear.Should().Be(2728);
    }

    [Test]
    public void ThenHiringGrantOnly_SendsOnlyTheHiringGrantEarnings()
    {
        var startDate = new DateTime(2026, 10, 1);
        var endDate = new DateTime(2027, 9, 30);
        var additionalPayments = HiringGrantPayments();
        additionalPayments.Add(new() { Key = Guid.NewGuid(), AcademicYear = 2627, DeliveryPeriod = 4, Amount = 150m, DueDate = new DateTime(2026, 11, 30), AdditionalPaymentType = "LearningSupport" });
        additionalPayments.Add(new() { Key = Guid.NewGuid(), AcademicYear = 2627, DeliveryPeriod = 5, Amount = 500m, DueDate = new DateTime(2026, 12, 29), AdditionalPaymentType = "EmployerIncentive" });

        var priceKey = Guid.NewGuid();
        var instalments = new List<ApprenticeshipInstalmentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2627, DeliveryPeriod = 3, Amount = 1000m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey }
        };
        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, instalments, additionalPayments: additionalPayments, priceKey: priceKey, dateOfBirth: startDate.AddYears(-17));

        var result = _sut.BuildHiringGrantOnly(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Should().NotBeNull();
        var earningTypes = result!.Earnings.SelectMany(e => e.PricePeriods).SelectMany(p => p.Periods).Select(p => p.EarningType).ToList();
        earningTypes.Should().BeEquivalentTo(new[] { EarningType.FirstEmployerHiringPayment, EarningType.SecondEmployerHiringPayment });
    }

    [TestCase(Types.LearningType.Apprenticeship, LearningType.Apprenticeship)]
    [TestCase(Types.LearningType.FoundationApprenticeship, LearningType.FoundationApprenticeship)]
    public void ThenTheLearningTypeIsTakenFromTheEpisode(Types.LearningType learningType, LearningType expected)
    {
        var startDate = new DateTime(2026, 10, 1);
        var (learning, episode, _) = BuildLearning(startDate, new DateTime(2027, 9, 30), 15000m, additionalPayments: HiringGrantPayments(), learningType: learningType);

        var full = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());
        var hiringGrantOnly = _sut.BuildHiringGrantOnly(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        full.Training.LearningType.Should().Be(expected);
        hiringGrantOnly.Training.LearningType.Should().Be(expected);
        full.Training.CourseType.Should().Be(CourseType.Apprenticeship);
        hiringGrantOnly.Training.CourseType.Should().Be(CourseType.Apprenticeship);
    }

    [Test]
    public void ThenEnglishAndMathsIsStillSentAsMathsAndEnglishForAFoundationApprenticeship()
    {
        var (learning, episode, _) = BuildLearning(new DateTime(2026, 10, 1), new DateTime(2027, 9, 30), 15000m, learningType: Types.LearningType.FoundationApprenticeship);
        var courseEntity = _fixture.Build<EnglishAndMathsEntity>()
            .With(x => x.LearnAimRef, "ENG12345")
            .With(x => x.WithdrawalDate, (DateTime?)null)
            .With(x => x.CompletionDate, (DateTime?)null)
            .With(x => x.PauseDate, (DateTime?)null)
            .With(x => x.Instalments, [])
            .With(x => x.PeriodsInLearning, [])
            .Create();

        var result = _sut.BuildForEnglishAndMaths(episode, learning, Domain.Models.EnglishAndMaths.EnglishAndMaths.Get(courseEntity), _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Training.LearningType.Should().Be(LearningType.MathsAndEnglish);
    }

    [Test]
    public void ThenHiringGrantOnly_InstalmentAndCompletionFiguresAreZero()
    {
        var startDate = new DateTime(2026, 10, 1);
        var endDate = new DateTime(2027, 9, 30);
        var priceKey = Guid.NewGuid();
        var instalments = new List<ApprenticeshipInstalmentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2627, DeliveryPeriod = 3, Amount = 1000m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2627, DeliveryPeriod = 4, Amount = 1000m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey }
        };
        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, instalments, additionalPayments: HiringGrantPayments(), priceKey: priceKey, dateOfBirth: startDate.AddYears(-17));

        var result = _sut.BuildHiringGrantOnly(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        var pricePeriods = result.Earnings.SelectMany(e => e.PricePeriods).ToList();
        pricePeriods.Should().NotBeEmpty();
        pricePeriods.Should().OnlyContain(p => p.NumberOfInstalments == 0 && p.InstalmentAmount == 0 && p.CompletionAmount == 0);
    }

    [Test]
    public void ThenHiringGrantOnly_WhenThereIsNoHiringGrant_ThenTheMessageIsStillBuiltWithNoEarnings()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);
        var additionalPayments = new List<ApprenticeshipAdditionalPaymentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 500m, DueDate = new DateTime(2023, 11, 29), AdditionalPaymentType = "EmployerIncentive" }
        };

        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, additionalPayments: additionalPayments);

        var result = _sut.BuildHiringGrantOnly(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Should().NotBeNull();
        result.Earnings.Should().BeEmpty();
    }

    [Test]
    public void ThenHiringGrant_WhenFundedByLevyTransfer_TheReceivingEmployerIsTheHiringEmployer()
    {
        var startDate = new DateTime(2026, 10, 1);
        var endDate = new DateTime(2027, 9, 30);
        var receivingEmployerAccountId = _fixture.Create<long>();
        var sendingEmployerAccountId = _fixture.Create<long>();

        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, additionalPayments: HiringGrantPayments(), employerType: EmployerType.NonLevy, dateOfBirth: startDate.AddYears(-20));

        var result = _sut.BuildHiringGrantOnly(episode, learning, receivingEmployerAccountId, sendingEmployerAccountId, _fixture.Create<Guid>(), _fixture.Create<string>());

        var employers = result!.Earnings.SelectMany(e => e.PricePeriods).SelectMany(p => p.Periods).Select(p => p.Employer).ToList();
        employers.Should().OnlyContain(e => e.AccountId == receivingEmployerAccountId
            && e.FundingAccountId == sendingEmployerAccountId
            && e.EmployerType == SFA.DAS.Payments.EarningEvents.Messages.External.EmployerType.NonLevy);
    }

    [Test]
    public void ThenAC1_FLP2030_OnlyFirstIncentiveMilestonePresent_MapsToFirstEarningTypesOnly()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);

        var (_, _, priceKey) = BuildLearning(startDate, endDate, 15000m);

        var additionalPayments = new List<ApprenticeshipAdditionalPaymentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 500m, DueDate = new DateTime(2023, 11, 29), AdditionalPaymentType = "ProviderIncentive" },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 500m, DueDate = new DateTime(2023, 11, 29), AdditionalPaymentType = "EmployerIncentive" }
        };

        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, additionalPayments: additionalPayments, priceKey: priceKey, dateOfBirth: startDate.AddYears(-18));

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        var periods = result.Earnings.Single().PricePeriods.Single().Periods;
        periods.Should().HaveCount(2);
        periods.Select(p => p.EarningType).Should().BeEquivalentTo([
            EarningType.First16To18ProviderIncentive,
            EarningType.First16To18EmployerIncentive
        ]);
    }

    [Test]
    public void WhenApprenticeIsAged19To24_ThenIncentivePaymentsStillMapToTheSame1618EarningTypes()
    {
        // Age 19-24 EHCP/care leaver incentives are persisted using the same ProviderIncentive/EmployerIncentive
        // additional payment types as 16-18 incentives (see IncentivePayments.Generate19To24IncentivePayments).
        // There's no separate PV2 earning type for that cohort, so these still map to the "16To18" types -
        // the mapping is not age-gated.
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);

        var (_, _, priceKey) = BuildLearning(startDate, endDate, 15000m);

        var additionalPayments = new List<ApprenticeshipAdditionalPaymentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 500m, DueDate = new DateTime(2023, 11, 29), AdditionalPaymentType = "ProviderIncentive" },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 500m, DueDate = new DateTime(2023, 11, 29), AdditionalPaymentType = "EmployerIncentive" }
        };

        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, additionalPayments: additionalPayments, priceKey: priceKey, dateOfBirth: startDate.AddYears(-20));

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        var periods = result.Earnings.Single().PricePeriods.Single().Periods;
        periods.Select(p => p.EarningType).Should().BeEquivalentTo([
            EarningType.First16To18ProviderIncentive,
            EarningType.First16To18EmployerIncentive
        ]);
    }

    [Test]
    public void WhenLearningSupportAdditionalPaymentPresent_ThenMappedToLearningSupportAlongsideIncentives()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);

        var (_, _, priceKey) = BuildLearning(startDate, endDate, 15000m);

        var additionalPayments = new List<ApprenticeshipAdditionalPaymentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 500m, DueDate = new DateTime(2023, 11, 29), AdditionalPaymentType = "ProviderIncentive" },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 5, Amount = 150m, DueDate = new DateTime(2024, 1, 1), AdditionalPaymentType = "LearningSupport" }
        };

        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, additionalPayments: additionalPayments, priceKey: priceKey, dateOfBirth: startDate.AddYears(-18));

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        var periods = result.Earnings.Single().PricePeriods.Single().Periods.ToList();
        periods.Should().HaveCount(2);
        periods.Single(p => p.EarningType == EarningType.First16To18ProviderIncentive).Amount.Should().Be(500m);
        var learningSupport = periods.Single(p => p.EarningType == EarningType.LearningSupport);
        learningSupport.Amount.Should().Be(150m);
        learningSupport.DeliveryPeriod.Should().Be(5);
    }

    [Test]
    public void WhenMultipleLearningSupportPaymentsPresent_ThenEachMapsToLearningSupport()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);

        var (_, _, priceKey) = BuildLearning(startDate, endDate, 15000m);

        var additionalPayments = new List<ApprenticeshipAdditionalPaymentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 150m, DueDate = new DateTime(2023, 10, 31), AdditionalPaymentType = "LearningSupport" },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 4, Amount = 150m, DueDate = new DateTime(2023, 11, 30), AdditionalPaymentType = "LearningSupport" },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 5, Amount = 150m, DueDate = new DateTime(2023, 12, 31), AdditionalPaymentType = "LearningSupport" }
        };

        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, additionalPayments: additionalPayments, priceKey: priceKey);

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        var periods = result.Earnings.Single().PricePeriods.Single().Periods
            .Where(p => p.EarningType == EarningType.LearningSupport).ToList();
        periods.Should().HaveCount(3);
        periods.Select(p => p.DeliveryPeriod).Should().BeEquivalentTo(new byte[] { 3, 4, 5 });
        periods.Should().OnlyContain(p => p.Amount == 150m);
    }

    [Test]
    public void WhenNoLearningSupportPaymentsPresent_ThenNoLearningSupportEarningsSent()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);

        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, additionalPayments: []);

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Earnings.SelectMany(e => e.PricePeriods).SelectMany(p => p.Periods)
            .Should().NotContain(p => p.EarningType == EarningType.LearningSupport);
    }

    [Test]
    public void WhenIncentiveDueDateFallsWithinASecondPricePeriod_ThenItIsMappedToThatPrice()
    {
        var firstPriceStart = new DateTime(2023, 9, 1);
        var firstPriceEnd = new DateTime(2024, 7, 31);
        var secondPriceStart = new DateTime(2024, 8, 1);
        var secondPriceEnd = new DateTime(2025, 6, 30);

        var secondPriceKey = Guid.NewGuid();
        var secondPrice = new ApprenticeshipEpisodePriceEntity
        {
            Key = secondPriceKey,
            StartDate = secondPriceStart,
            EndDate = secondPriceEnd,
            AgreedPrice = 9000m
        };

        var (_, _, firstPriceKey) = BuildLearning(firstPriceStart, firstPriceEnd, 8000m, additionalPrices:
            [secondPrice]);

        var additionalPayments = new List<ApprenticeshipAdditionalPaymentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2425, DeliveryPeriod = 2, Amount = 500m, DueDate = new DateTime(2024, 8, 30), AdditionalPaymentType = "ProviderIncentive" }
        };

        var (learning, episode, _) = BuildLearning(firstPriceStart, firstPriceEnd, 8000m, additionalPayments: additionalPayments,
            additionalPrices: [secondPrice], priceKey: firstPriceKey, dateOfBirth: firstPriceStart.AddYears(-18));

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Earnings.Should().HaveCount(1);
        var earning = result.Earnings.Single();
        earning.AcademicYear.Should().Be(2425);

        var pricePeriod = earning.PricePeriods.Single();
        pricePeriod.Price.Should().Be(9000m);
        pricePeriod.StartDate.Should().Be(secondPriceStart);
        pricePeriod.EndDate.Should().Be(secondPriceEnd);
        pricePeriod.Periods.Single().EarningType.Should().Be(EarningType.First16To18ProviderIncentive);
    }

    [Test]
    public void WhenPriceChangesPartWayThroughTheYear_ThenEachPricePeriodIsScopedToItsOwnPriceEpisode()
    {
        var firstPriceStart = new DateTime(2024, 8, 1);
        var firstPriceEnd = new DateTime(2025, 1, 31);
        var secondPriceStart = new DateTime(2025, 2, 1);
        var secondPriceEnd = new DateTime(2025, 7, 31);

        var secondPriceKey = Guid.NewGuid();
        var secondPrice = new ApprenticeshipEpisodePriceEntity
        {
            Key = secondPriceKey,
            StartDate = secondPriceStart,
            EndDate = secondPriceEnd,
            AgreedPrice = 18000m
        };

        var (_, _, firstPriceKey) = BuildLearning(firstPriceStart, firstPriceEnd, 15000m, additionalPrices:
            [secondPrice]);

        var instalments = new List<ApprenticeshipInstalmentEntity>();
        for (byte period = 1; period <= 6; period++)
            instalments.Add(new() { Key = Guid.NewGuid(), AcademicYear = 2425, DeliveryPeriod = period, Amount = 1000m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = firstPriceKey });
        for (byte period = 7; period <= 12; period++)
            instalments.Add(new() { Key = Guid.NewGuid(), AcademicYear = 2425, DeliveryPeriod = period, Amount = 1400m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = secondPriceKey });
        instalments.Add(new() { Key = Guid.NewGuid(), AcademicYear = 2425, DeliveryPeriod = 12, Amount = 3600m, Type = nameof(InstalmentType.Completion), EpisodePriceKey = secondPriceKey });

        var (learning, episode, _) = BuildLearning(firstPriceStart, firstPriceEnd, 15000m, instalments,
            additionalPrices: [secondPrice], priceKey: firstPriceKey, fundingBandMaximum: 20000m);

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        var earning = result.Earnings.Single();
        earning.PricePeriods.Should().HaveCount(2);

        var firstPricePeriod = earning.PricePeriods.Single(p => p.StartDate == firstPriceStart);
        firstPricePeriod.Price.Should().Be(15000m);
        firstPricePeriod.StartDate.Should().Be(firstPriceStart);
        firstPricePeriod.EndDate.Should().Be(firstPriceEnd);
        firstPricePeriod.InstalmentAmount.Should().Be(1000m);
        firstPricePeriod.NumberOfInstalments.Should().Be(6);
        firstPricePeriod.CompletionAmount.Should().Be(3000m);
        firstPricePeriod.Periods.Should().HaveCount(6);
        firstPricePeriod.Periods.Should().OnlyContain(p => p.EarningType == EarningType.Learning && p.Amount == 1000m && p.DeliveryPeriod >= 1 && p.DeliveryPeriod <= 6);

        var secondPricePeriod = earning.PricePeriods.Single(p => p.StartDate == secondPriceStart);
        secondPricePeriod.Price.Should().Be(18000m);
        secondPricePeriod.StartDate.Should().Be(secondPriceStart);
        secondPricePeriod.EndDate.Should().Be(secondPriceEnd);
        secondPricePeriod.InstalmentAmount.Should().Be(1400m);
        secondPricePeriod.NumberOfInstalments.Should().Be(6);
        secondPricePeriod.CompletionAmount.Should().Be(3600m);
        secondPricePeriod.Periods.Should().HaveCount(7);
        secondPricePeriod.Periods.Where(p => p.EarningType == EarningType.Learning)
            .Should().HaveCount(6).And.OnlyContain(p => p.Amount == 1400m && p.DeliveryPeriod >= 7 && p.DeliveryPeriod <= 12);
        secondPricePeriod.Periods.Single(p => p.EarningType == EarningType.Completion).Amount.Should().Be(3600m);
    }

    [Test]
    public void WhenSinglePriceSpansAcademicYears_ThenInstalmentCountReflectsTheWholePriceEpisode()
    {
        var startDate = new DateTime(2024, 6, 1);
        var endDate = new DateTime(2024, 9, 30);

        var (_, _, priceKey) = BuildLearning(startDate, endDate, 10000m);

        var instalments = new List<ApprenticeshipInstalmentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 11, Amount = 2000m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 12, Amount = 2000m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2425, DeliveryPeriod = 1, Amount = 2000m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2425, DeliveryPeriod = 2, Amount = 2000m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey }
        };

        var (learning, episode, _) = BuildLearning(startDate, endDate, 10000m, instalments, priceKey: priceKey, fundingBandMaximum: 20000m);

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Earnings.Should().HaveCount(2);
        result.Earnings.Should().OnlyContain(e => e.PricePeriods.Single().Periods.Count() == 2);
        result.Earnings.Select(e => e.PricePeriods.Single()).Should().OnlyContain(p =>
            p.NumberOfInstalments == 4 && p.InstalmentAmount == 2000m && p.CompletionAmount == 2000m);
    }

    [TestCase(false, false, false, null)]
    [TestCase(false, true, false, "2024-05-01")]
    [TestCase(true, false, false, "2024-01-01")]
    [TestCase(false, false, true, null)]
    [TestCase(true, false, true, "2024-01-01")]
    public void ThenActualEndDateIsWithdrawalOrCompletionDateAndIgnoresPauseDate(bool withdrawn, bool completed, bool paused, string? expected)
    {
        var (learning, episode, _) = BuildLearning(
            new DateTime(2023, 9, 1), new DateTime(2024, 6, 30), 15000m,
            withdrawalDate: withdrawn ? new DateTime(2024, 1, 1) : null,
            completionDate: completed ? new DateTime(2024, 5, 1) : null,
            pauseDate: paused ? new DateTime(2023, 12, 1) : null);

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Training.ActualEndDate.Should().Be(expected == null ? null : DateTime.Parse(expected));
    }

    [TestCase(false, false, false, null)]
    [TestCase(false, true, false, "2024-05-01")]
    [TestCase(true, false, false, "2024-01-01")]
    [TestCase(false, false, true, null)]
    [TestCase(true, false, true, "2024-01-01")]
    public void BuildForEnglishAndMaths_ThenActualEndDateIsWithdrawalOrCompletionDateAndIgnoresPauseDate(bool withdrawn, bool completed, bool paused, string? expected)
    {
        var (learning, episode, _) = BuildLearning(new DateTime(2023, 9, 1), new DateTime(2024, 6, 30), 15000m);

        var courseEntity = _fixture.Build<EnglishAndMathsEntity>()
            .With(x => x.LearnAimRef, "ENG12345")
            .With(x => x.StartDate, new DateTime(2023, 9, 1))
            .With(x => x.EndDate, new DateTime(2024, 7, 31))
            .With(x => x.WithdrawalDate, withdrawn ? new DateTime(2024, 1, 1) : null)
            .With(x => x.CompletionDate, completed ? new DateTime(2024, 5, 1) : null)
            .With(x => x.PauseDate, paused ? new DateTime(2023, 12, 1) : null)
            .With(x => x.Instalments, [])
            .With(x => x.PeriodsInLearning, [])
            .Create();

        var course = Domain.Models.EnglishAndMaths.EnglishAndMaths.Get(courseEntity);

        var result = _sut.BuildForEnglishAndMaths(episode, learning, course, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Training.ActualEndDate.Should().Be(expected == null ? null : DateTime.Parse(expected));
    }

    [Test]
    public void WhenPriceChangesWithDifferentInstalmentCounts_ThenEachPricePeriodHasItsOwnInstalmentCountAmountAndCompletionAmount()
    {
        var firstPriceStart = new DateTime(2024, 8, 1);
        var firstPriceEnd = new DateTime(2024, 11, 30);
        var secondPriceStart = new DateTime(2024, 12, 1);
        var secondPriceEnd = new DateTime(2025, 7, 31);

        var secondPriceKey = Guid.NewGuid();
        var secondPrice = new ApprenticeshipEpisodePriceEntity
        {
            Key = secondPriceKey,
            StartDate = secondPriceStart,
            EndDate = secondPriceEnd,
            AgreedPrice = 15000m
        };

        var (_, _, firstPriceKey) = BuildLearning(firstPriceStart, firstPriceEnd, 12000m, additionalPrices:
            [secondPrice]);

        var instalments = new List<ApprenticeshipInstalmentEntity>();
        for (byte period = 1; period <= 4; period++)
            instalments.Add(new() { Key = Guid.NewGuid(), AcademicYear = 2425, DeliveryPeriod = period, Amount = 800m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = firstPriceKey });
        for (byte period = 5; period <= 12; period++)
            instalments.Add(new() { Key = Guid.NewGuid(), AcademicYear = 2425, DeliveryPeriod = period, Amount = 1100m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = secondPriceKey });
        instalments.Add(new() { Key = Guid.NewGuid(), AcademicYear = 2425, DeliveryPeriod = 12, Amount = 3000m, Type = nameof(InstalmentType.Completion), EpisodePriceKey = secondPriceKey });

        var (learning, episode, _) = BuildLearning(firstPriceStart, firstPriceEnd, 12000m, instalments,
            additionalPrices: [secondPrice], priceKey: firstPriceKey, fundingBandMaximum: 20000m);

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        var pricePeriods = result.Earnings.Single().PricePeriods.ToList();
        pricePeriods.Should().HaveCount(2);

        var firstPricePeriod = pricePeriods[0];
        firstPricePeriod.Price.Should().Be(12000m);
        firstPricePeriod.StartDate.Should().Be(firstPriceStart);
        firstPricePeriod.EndDate.Should().Be(firstPriceEnd);
        firstPricePeriod.NumberOfInstalments.Should().Be(4);
        firstPricePeriod.InstalmentAmount.Should().Be(800m);
        firstPricePeriod.CompletionAmount.Should().Be(2400m);
        firstPricePeriod.Periods.Select(p => p.DeliveryPeriod).Should().BeEquivalentTo(new byte[] { 1, 2, 3, 4 });
        firstPricePeriod.Periods.Should().OnlyContain(p => p.EarningType == EarningType.Learning && p.Amount == 800m);

        var secondPricePeriod = pricePeriods[1];
        secondPricePeriod.Price.Should().Be(15000m);
        secondPricePeriod.StartDate.Should().Be(secondPriceStart);
        secondPricePeriod.EndDate.Should().Be(secondPriceEnd);
        secondPricePeriod.NumberOfInstalments.Should().Be(8);
        secondPricePeriod.InstalmentAmount.Should().Be(1100m);
        secondPricePeriod.CompletionAmount.Should().Be(3000m);
        secondPricePeriod.Periods.Where(p => p.EarningType == EarningType.Learning).Select(p => p.DeliveryPeriod)
            .Should().BeEquivalentTo(new byte[] { 5, 6, 7, 8, 9, 10, 11, 12 });
        secondPricePeriod.Periods.Where(p => p.EarningType == EarningType.Learning).Should().OnlyContain(p => p.Amount == 1100m);
        secondPricePeriod.Periods.Single(p => p.EarningType == EarningType.Completion).Amount.Should().Be(3000m);
    }

    [Test]
    public void WhenEarningsAreCalculatedForAPriceChange_ThenPricePeriodsAlignWithTheCalculatedPriceEpisodes()
    {
        var firstPrice = new ApprenticeshipEpisodePriceEntity { Key = Guid.NewGuid(), StartDate = new DateTime(2025, 1, 1), EndDate = new DateTime(2025, 4, 30), AgreedPrice = 12000m };
        var secondPrice = new ApprenticeshipEpisodePriceEntity { Key = Guid.NewGuid(), StartDate = new DateTime(2025, 5, 1), EndDate = new DateTime(2025, 12, 31), AgreedPrice = 15000m };

        var episodeEntity = _fixture.Build<ApprenticeshipEpisodeEntity>()
            .With(x => x.WithdrawalDate, (DateTime?)null)
            .With(x => x.CompletionDate, (DateTime?)null)
            .With(x => x.AchievementDate, (DateTime?)null)
            .With(x => x.PauseDate, (DateTime?)null)
            .With(x => x.TrainingCode, "123")
            .With(x => x.FundingBandMaximum, 20000m)
            .With(x => x.Prices, [firstPrice, secondPrice])
            .With(x => x.PeriodsInLearning,
            [
                new()
                {
                    Key = Guid.NewGuid(), StartDate = firstPrice.StartDate, EndDate = secondPrice.EndDate,
                    OriginalExpectedEndDate = secondPrice.EndDate
                }
            ])
            .Without(x => x.EarningsProfile)
            .Create();

        var learningEntity = _fixture.Build<ApprenticeshipLearningEntity>()
            .With(x => x.Uln, "1234567890")
            .With(x => x.DateOfBirth, new DateTime(2000, 1, 1))
            .With(x => x.Episodes, [episodeEntity])
            .Create();

        var learning = ApprenticeshipLearning.Get(learningEntity);
        var episode = learning.GetEpisode(episodeEntity.Key);
        var systemClock = new Mock<ISystemClockService>();
        systemClock.Setup(x => x.UtcNow).Returns(new DateTime(2025, 2, 1));
        episode.CalculateOnProgramme(learning, systemClock.Object, "{}");

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        // First price spans 2425 only, second price spans the 2425/2526 boundary so appears under both years
        var firstYear = result.Earnings.Single(e => e.AcademicYear == 2425).PricePeriods.ToList();
        var secondYear = result.Earnings.Single(e => e.AcademicYear == 2526).PricePeriods.ToList();
        firstYear.Should().HaveCount(2);
        secondYear.Should().HaveCount(1);

        var firstPricePeriod = firstYear.Single(p => p.StartDate == firstPrice.StartDate);
        firstPricePeriod.Price.Should().Be(12000m);
        firstPricePeriod.EndDate.Should().Be(firstPrice.EndDate);
        firstPricePeriod.NumberOfInstalments.Should().Be(4);
        firstPricePeriod.InstalmentAmount.Should().Be(800m);
        firstPricePeriod.CompletionAmount.Should().Be(2400m);
        firstPricePeriod.Periods.Select(p => p.DeliveryPeriod).Should().BeEquivalentTo(new byte[] { 6, 7, 8, 9 });

        foreach (var secondPricePeriod in new[] { firstYear.Single(p => p.StartDate == secondPrice.StartDate), secondYear.Single() })
        {
            secondPricePeriod.Price.Should().Be(15000m);
            secondPricePeriod.StartDate.Should().Be(secondPrice.StartDate);
            secondPricePeriod.EndDate.Should().Be(secondPrice.EndDate);
            secondPricePeriod.NumberOfInstalments.Should().Be(8);
            secondPricePeriod.InstalmentAmount.Should().Be(1100m);
            secondPricePeriod.CompletionAmount.Should().Be(3000m);
            secondPricePeriod.Periods.Should().OnlyContain(p => p.EarningType == EarningType.Learning && p.Amount == 1100m);
        }
        firstYear.Single(p => p.StartDate == secondPrice.StartDate).Periods.Select(p => p.DeliveryPeriod).Should().BeEquivalentTo(new byte[] { 10, 11, 12 });
        secondYear.Single().Periods.Select(p => p.DeliveryPeriod).Should().BeEquivalentTo(new byte[] { 1, 2, 3, 4, 5 });

        // Every calculated instalment is sent exactly once under the price period of its own price episode
        var sentLearningAmount = result.Earnings.SelectMany(e => e.PricePeriods).SelectMany(p => p.Periods)
            .Where(p => p.EarningType == EarningType.Learning).Sum(p => p.Amount);
        sentLearningAmount.Should().Be(episode.EarningsProfile!.Instalments.Sum(i => i.Amount));

        // Latest price's completion amount matches the stored profile value, earlier price's is recalculated
        episode.EarningsProfile.CompletionPayment.Should().Be(3000m);
    }

    [Test]
    public void WhenLearnerHasBeenRemoved_ThenNoEarningsAreSentUnderANewEarningsId()
    {
        var startDate = new DateTime(2023, 9, 1);
        var endDate = new DateTime(2024, 6, 30);

        var (_, _, priceKey) = BuildLearning(startDate, endDate, 15000m);

        var instalments = new List<ApprenticeshipInstalmentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 1, Amount = 500m, Type = nameof(InstalmentType.Regular), EpisodePriceKey = priceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 12, Amount = 1000m, Type = nameof(InstalmentType.Completion), EpisodePriceKey = priceKey }
        };
        var additionalPayments = new List<ApprenticeshipAdditionalPaymentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 500m, DueDate = new DateTime(2023, 11, 29), AdditionalPaymentType = "ProviderIncentive" },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 3, Amount = 500m, DueDate = new DateTime(2023, 11, 29), AdditionalPaymentType = "EmployerIncentive" },
            new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 5, Amount = 150m, DueDate = new DateTime(2024, 1, 1), AdditionalPaymentType = "LearningSupport" }
        };

        var (learning, episode, _) = BuildLearning(startDate, endDate, 15000m, instalments, additionalPayments: additionalPayments, priceKey: priceKey, dateOfBirth: startDate.AddYears(-18));
        var earningsIdBeforeRemoval = episode.EarningsProfile!.Version;

        var systemClock = new Mock<ISystemClockService>();
        systemClock.Setup(x => x.UtcNow).Returns(new DateTime(2024, 1, 15));
        learning.Remove(systemClock.Object);

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Earnings.Should().BeEmpty();
        result.EarningsId.Should().NotBe(earningsIdBeforeRemoval);
        result.EarningsId.Should().Be(episode.EarningsProfile.Version);
        result.Training.LearningKey.Should().Be(learning.LearningKey);
        result.Training.StartDate.Should().Be(startDate);
        result.Training.PlannedEndDate.Should().Be(endDate);
    }
    [Test]
    public void WhenThereHasBeenAReturnFromABreakInLearning_ThenEachPeriodInLearningIsSentAsItsOwnPricePeriod()
    {
        var startDate = new DateTime(2020, 8, 1);
        var endDate = new DateTime(2021, 10, 1);
        var breakStartDate = new DateTime(2020, 10, 14);
        var returnDate = new DateTime(2021, 1, 16);

        var periodsInLearning = new List<ApprenticeshipPeriodInLearningEntity>
        {
            new() { Key = Guid.NewGuid(), StartDate = returnDate, EndDate = endDate, OriginalExpectedEndDate = endDate },
            new() { Key = Guid.NewGuid(), StartDate = startDate, EndDate = breakStartDate, OriginalExpectedEndDate = endDate }
        };

        var (_, _, priceKey) = BuildLearning(startDate, endDate, 7000m);

        var instalments = new List<ApprenticeshipInstalmentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2021, DeliveryPeriod = 1, Amount = 400m, Type = InstalmentType.Regular.ToString(), EpisodePriceKey = priceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2021, DeliveryPeriod = 2, Amount = 400m, Type = InstalmentType.Regular.ToString(), EpisodePriceKey = priceKey }
        };
        for (byte period = 6; period <= 12; period++)
            instalments.Add(new() { Key = Guid.NewGuid(), AcademicYear = 2021, DeliveryPeriod = period, Amount = 533.33333m, Type = InstalmentType.Regular.ToString(), EpisodePriceKey = priceKey });
        for (byte period = 1; period <= 2; period++)
            instalments.Add(new() { Key = Guid.NewGuid(), AcademicYear = 2122, DeliveryPeriod = period, Amount = 533.33333m, Type = InstalmentType.Regular.ToString(), EpisodePriceKey = priceKey });
        instalments.Add(new() { Key = Guid.NewGuid(), AcademicYear = 2122, DeliveryPeriod = 3, Amount = 1400m, Type = InstalmentType.Completion.ToString(), EpisodePriceKey = priceKey });

        var (learning, episode, _) = BuildLearning(startDate, endDate, 7000m, instalments, priceKey: priceKey, fundingBandMaximum: 7000m, periodsInLearning: periodsInLearning);

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        result.Earnings.Should().HaveCount(2);

        var firstYear = result.Earnings.Single(e => e.AcademicYear == 2021);
        firstYear.PricePeriods.Should().HaveCount(2);

        var beforeBreak = firstYear.PricePeriods.First();
        beforeBreak.Price.Should().Be(7000m);
        beforeBreak.StartDate.Should().Be(startDate);
        beforeBreak.EndDate.Should().Be(breakStartDate);
        beforeBreak.InstalmentAmount.Should().Be(400m);
        beforeBreak.NumberOfInstalments.Should().Be(2);
        beforeBreak.CompletionAmount.Should().Be(1400m);
        beforeBreak.Periods.Select(p => p.DeliveryPeriod).Should().BeEquivalentTo(new byte[] { 1, 2 });

        var afterReturn = firstYear.PricePeriods.Last();
        afterReturn.Price.Should().Be(7000m);
        afterReturn.StartDate.Should().Be(returnDate);
        afterReturn.EndDate.Should().Be(endDate);
        afterReturn.InstalmentAmount.Should().Be(533.33333m);
        afterReturn.NumberOfInstalments.Should().Be(9);
        afterReturn.CompletionAmount.Should().Be(1400m);
        afterReturn.Periods.Select(p => p.DeliveryPeriod).Should().BeEquivalentTo(new byte[] { 6, 7, 8, 9, 10, 11, 12 });

        var secondYear = result.Earnings.Single(e => e.AcademicYear == 2122);
        var secondYearPricePeriod = secondYear.PricePeriods.Single();
        secondYearPricePeriod.StartDate.Should().Be(returnDate);
        secondYearPricePeriod.InstalmentAmount.Should().Be(533.33333m);
        secondYearPricePeriod.NumberOfInstalments.Should().Be(9);
        secondYearPricePeriod.Periods.Should().HaveCount(3);
        secondYearPricePeriod.Periods.Single(p => p.EarningType == EarningType.Completion).Amount.Should().Be(1400m);
    }

    [Test]
    public void WhenThereIsAnOpenBreakInLearning_ThenASinglePricePeriodIsSentWithThePlannedEndDate()
    {
        var startDate = new DateTime(2020, 8, 1);
        var endDate = new DateTime(2021, 10, 1);
        var pauseDate = new DateTime(2020, 10, 15);

        var periodsInLearning = new List<ApprenticeshipPeriodInLearningEntity>
        {
            new() { Key = Guid.NewGuid(), StartDate = startDate, EndDate = new DateTime(2020, 10, 14), OriginalExpectedEndDate = endDate }
        };

        var (_, _, priceKey) = BuildLearning(startDate, endDate, 7000m);

        var instalments = new List<ApprenticeshipInstalmentEntity>
        {
            new() { Key = Guid.NewGuid(), AcademicYear = 2021, DeliveryPeriod = 1, Amount = 400m, Type = InstalmentType.Regular.ToString(), EpisodePriceKey = priceKey },
            new() { Key = Guid.NewGuid(), AcademicYear = 2021, DeliveryPeriod = 2, Amount = 400m, Type = InstalmentType.Regular.ToString(), EpisodePriceKey = priceKey }
        };

        var (learning, episode, _) = BuildLearning(startDate, endDate, 7000m, instalments, pauseDate: pauseDate, priceKey: priceKey, fundingBandMaximum: 7000m, periodsInLearning: periodsInLearning);

        var result = _sut.Build(episode, learning, _fixture.Create<long>(), _fixture.Create<long>(), _fixture.Create<Guid>(), _fixture.Create<string>());

        var pricePeriod = result.Earnings.Single().PricePeriods.Single();
        pricePeriod.StartDate.Should().Be(startDate);
        pricePeriod.EndDate.Should().Be(endDate);
        pricePeriod.InstalmentAmount.Should().Be(400m);
        pricePeriod.NumberOfInstalments.Should().Be(2);
        result.Training.TrainingStatus.Should().Be(TrainingStatus.BreakInLearning);
    }
}
