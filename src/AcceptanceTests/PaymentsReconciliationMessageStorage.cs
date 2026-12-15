using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.TestHelpers;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.AcceptanceTests;

[TestFixture]
public class PaymentsReconciliationMessageStorage
{
    private SqlDatabase _database = null!;

    [SetUp]
    public void SetUp() => _database = new SqlDatabase();

    [TearDown]
    public void TearDown() => _database.Dispose();

    [Test]
    public async Task TheSentDateIsStoredWithItsMicroseconds()
    {
        var sentDate = new DateTime(2026, 12, 15, 9, 30, 15, DateTimeKind.Utc).AddTicks(1234560);
        var message = new PaymentsReconciliationMessageEntity
        {
            Key = Guid.NewGuid(),
            CourseCode = "ZSC00001",
            LearningKey = Guid.NewGuid(),
            EarningsId = Guid.NewGuid(),
            CourseType = "ShortCourse",
            SentDate = sentDate,
            Periods = []
        };

        await new PaymentsReconciliationRepository(new Lazy<DataAccess.ApprenticeshipEarningsDataContext>(_database.DbContext)).Add(message);

        var stored = await _database.DbContext.PaymentsReconciliationMessages.AsNoTracking().SingleAsync(x => x.Key == message.Key);
        stored.SentDate.Should().Be(sentDate);
    }
}
