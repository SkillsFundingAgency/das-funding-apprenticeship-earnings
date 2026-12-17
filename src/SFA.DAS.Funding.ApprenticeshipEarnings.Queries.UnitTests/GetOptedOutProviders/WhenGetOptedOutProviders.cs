using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Configuration;
using SFA.DAS.Funding.ApprenticeshipEarnings.Queries.GetOptedOutProviders;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Queries.UnitTests.GetOptedOutProviders;

[TestFixture]
public class WhenGetOptedOutProviders
{
    private ApprenticeshipEarningsDataContext _dbContext = null!;
    private ApprenticeshipOptInConfiguration _config = null!;
    private GetOptedOutProvidersQueryHandler _handler = null!;

    [SetUp]
    public void Setup()
    {
        var options = new DbContextOptionsBuilder<ApprenticeshipEarningsDataContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _dbContext = new ApprenticeshipEarningsDataContext(options);
        _config = new ApprenticeshipOptInConfiguration();
        _handler = new GetOptedOutProvidersQueryHandler(_dbContext, _config);
    }

    [TearDown]
    public void TearDown() => _dbContext.Dispose();

    private async Task Seed(params long[] ukprns)
    {
        foreach (var ukprn in ukprns)
        {
            var learningKey = Guid.NewGuid();
            _dbContext.ApprenticeshipLearnings.Add(new ApprenticeshipLearningEntity
            {
                LearningKey = learningKey,
                Uln = "1234567890",
                DateOfBirth = new DateTime(1990, 1, 1),
                Episodes = new List<ApprenticeshipEpisodeEntity>
                {
                    new() { Key = Guid.NewGuid(), LearningKey = learningKey, Ukprn = ukprn, TrainingCode = "1", LegalEntityName = "x" }
                }
            });
        }
        await _dbContext.SaveChangesAsync();
    }

    [Test]
    public async Task ThenOnlyProvidersWithEarningsThatAreNoLongerInTheConfigurationAreReturned()
    {
        _config.EarningsOptedInProviders = [111];
        _config.PaymentsOptedInProviders = [222];
        await Seed(111, 222, 333, 333, 444);

        var result = await _handler.Handle(new GetOptedOutProvidersRequest(), CancellationToken.None);

        result.Ukprns.Should().BeEquivalentTo(new List<long> { 333, 444 });
    }

    [Test]
    public async Task ThenAProviderWhoseOptOutIsCompletedIsNotReturnedButAnIncompleteOneIs()
    {
        await Seed(333, 444, 555);
        _dbContext.ProviderOptOuts.Add(new ProviderOptOutEntity { Ukprn = 333, EarningsCutOffDate = new DateTime(2027, 1, 1), OptedOutOn = DateTime.UtcNow, CompletedOn = DateTime.UtcNow });
        _dbContext.ProviderOptOuts.Add(new ProviderOptOutEntity { Ukprn = 444, EarningsCutOffDate = new DateTime(2027, 1, 1), OptedOutOn = DateTime.UtcNow });
        await _dbContext.SaveChangesAsync();

        var result = await _handler.Handle(new GetOptedOutProvidersRequest(), CancellationToken.None);

        result.Ukprns.Should().BeEquivalentTo(new List<long> { 444, 555 });
    }

    [Test]
    public async Task ThenNothingIsReturnedWhenAllProvidersWithEarningsAreStillOptedIn()
    {
        _config.EarningsOptedInProviders = [111];
        await Seed(111);

        var result = await _handler.Handle(new GetOptedOutProvidersRequest(), CancellationToken.None);

        result.Ukprns.Should().BeEmpty();
    }
}
